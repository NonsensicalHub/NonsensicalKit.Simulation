using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace TemperatureVisualization.Editor
{
    /// <summary>
    /// 仅当本次打包内容实际用到温度可视化时，才把 ShaderVariantCollection
    /// 写入 Graphics Settings 的 Preloaded Shaders；未使用则移除，避免只导包就带上。
    /// </summary>
    public class TemperatureVisualizationBuildPreprocessor : IPreprocessBuildWithReport
    {
        private const string ShaderVariantCollectionGuid = "9d04612110ea794478bf407012c05dea";
        private const string ShaderVariantCollectionResourceName = "TemperatureVisualizationShaderVariants";

        private static readonly string[] FeatureScriptGuids =
        {
            "6a4c931ec652c994a801b85dabeeb2ad", // TemperatureVisualizationController
            "35b30d178fb9d154c89667bc9f989d19", // TemperatureVolumeRenderer
            "be535211fd38d7e4fac0f2ca9a907729", // TemperatureSliceRenderer
            "4138ee177e6a7c346b266bed5c14534b", // TemperatureIsosurfaceRenderer
        };

        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            bool used = IsFeatureUsedInBuild();
            ShaderVariantCollection collection = LoadShaderVariantCollection();
            if (collection == null)
            {
                if (used)
                {
                    Debug.LogError(
                        "[TemperatureVisualization] 未找到 TemperatureVisualizationShaderVariants.shadervariants，无法加入 Graphics Settings。");
                }

                return;
            }

            if (used) AddCollectionIfMissing(collection);
            else RemoveCollectionIfPresent(collection);
        }

        private static bool IsFeatureUsedInBuild()
        {
            var featurePaths = new HashSet<string>();
            foreach (string guid in FeatureScriptGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path)) featurePaths.Add(path);
            }

            if (featurePaths.Count == 0) return false;

            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled || string.IsNullOrEmpty(scene.path)) continue;

                string[] dependencies = AssetDatabase.GetDependencies(scene.path, true);
                foreach (string dependency in dependencies)
                {
                    if (featurePaths.Contains(dependency)) return true;
                }
            }

            return false;
        }

        private static void AddCollectionIfMissing(ShaderVariantCollection collection)
        {
            if (!TryGetPreloadedShaders(out SerializedObject serialized, out SerializedProperty preloaded,
                    out Object graphicsSettings))
            {
                return;
            }

            if (ContainsCollection(preloaded, collection)) return;

            int index = preloaded.arraySize;
            preloaded.InsertArrayElementAtIndex(index);
            preloaded.GetArrayElementAtIndex(index).objectReferenceValue = collection;
            ApplyGraphicsSettings(serialized, graphicsSettings);
        }

        private static void RemoveCollectionIfPresent(ShaderVariantCollection collection)
        {
            if (!TryGetPreloadedShaders(out SerializedObject serialized, out SerializedProperty preloaded,
                    out Object graphicsSettings))
            {
                return;
            }

            var kept = new List<Object>();
            bool removed = false;
            for (int i = 0; i < preloaded.arraySize; i++)
            {
                Object existing = preloaded.GetArrayElementAtIndex(i).objectReferenceValue;
                if (IsSameCollection(existing, collection))
                {
                    removed = true;
                    continue;
                }

                kept.Add(existing);
            }

            if (!removed) return;

            preloaded.arraySize = kept.Count;
            for (int i = 0; i < kept.Count; i++)
            {
                preloaded.GetArrayElementAtIndex(i).objectReferenceValue = kept[i];
            }

            ApplyGraphicsSettings(serialized, graphicsSettings);
        }

        private static bool TryGetPreloadedShaders(
            out SerializedObject serialized,
            out SerializedProperty preloaded,
            out Object graphicsSettings)
        {
            serialized = null;
            preloaded = null;
            graphicsSettings = GraphicsSettings.GetGraphicsSettings();
            if (graphicsSettings == null)
            {
                Debug.LogError("[TemperatureVisualization] 无法读取 GraphicsSettings。");
                return false;
            }

            serialized = new SerializedObject(graphicsSettings);
            preloaded = serialized.FindProperty("m_PreloadedShaders");
            if (preloaded == null || !preloaded.isArray)
            {
                Debug.LogError("[TemperatureVisualization] GraphicsSettings 中找不到 m_PreloadedShaders。");
                return false;
            }

            return true;
        }

        private static void ApplyGraphicsSettings(SerializedObject serialized, Object graphicsSettings)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(graphicsSettings);
            AssetDatabase.SaveAssetIfDirty(graphicsSettings);
        }

        private static ShaderVariantCollection LoadShaderVariantCollection()
        {
            string path = AssetDatabase.GUIDToAssetPath(ShaderVariantCollectionGuid);
            if (!string.IsNullOrEmpty(path))
            {
                var byGuid = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
                if (byGuid != null) return byGuid;
            }

            var fromResources = Resources.Load<ShaderVariantCollection>(ShaderVariantCollectionResourceName);
            if (fromResources != null) return fromResources;

            string[] guids = AssetDatabase.FindAssets($"{ShaderVariantCollectionResourceName} t:ShaderVariantCollection");
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static bool ContainsCollection(SerializedProperty array, ShaderVariantCollection collection)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                if (IsSameCollection(array.GetArrayElementAtIndex(i).objectReferenceValue, collection))
                    return true;
            }

            return false;
        }

        private static bool IsSameCollection(Object existing, ShaderVariantCollection collection)
        {
            if (existing == collection) return true;
            if (existing == null || collection == null) return false;

            string collectionPath = AssetDatabase.GetAssetPath(collection);
            string existingPath = AssetDatabase.GetAssetPath(existing);
            if (existingPath == collectionPath) return true;

            string collectionGuid = AssetDatabase.AssetPathToGUID(collectionPath);
            return !string.IsNullOrEmpty(collectionGuid) &&
                   AssetDatabase.AssetPathToGUID(existingPath) == collectionGuid;
        }
    }
}
