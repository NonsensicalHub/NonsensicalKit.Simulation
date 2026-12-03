using System;
using CineShot.Core;
using UnityEditor;
using UnityEngine;

namespace CineShot.Editor
{
    [CustomEditor(typeof(EasingAsset))]
    public sealed class EasingAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            CineHelp.Prop(CineTips.Easing, serializedObject.FindProperty("kind"), CineGuiContent.Get("缓动类型"));
            var kind = (EasingAsset.EaseKind)serializedObject.FindProperty("kind").enumValueIndex;
            using (new EditorGUI.DisabledScope(kind != EasingAsset.EaseKind.Custom))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("custom"), CineGuiContent.Get("自定义曲线"));
            if (GUILayout.Button("重建查找表"))
            {
                foreach (var t in targets)
                {
                    var ease = t as EasingAsset;
                    if (ease != null)
                    {
                        ease.Rebuild();
                        EditorUtility.SetDirty(ease);
                    }
                }
            }
            serializedObject.ApplyModifiedProperties();
            if (GUI.changed)
            {
                foreach (var t in targets)
                {
                    var ease = t as EasingAsset;
                    if (ease != null)
                        ease.Rebuild();
                }
            }
        }
    }

    [CustomEditor(typeof(CineSpline))]
    public sealed class CineSplineEditor : UnityEditor.Editor
    {
        internal static int s_SelectedPoint = -1;

        public override void OnInspectorGUI()
        {
            var spline = (CineSpline)target;
            serializedObject.Update();
            CineHelp.Prop(CineTips.SplineSmooth, serializedObject.FindProperty("smooth"), CineGuiContent.Get("圆滑"));
            CineHelp.Prop(CineTips.SplineClosed, serializedObject.FindProperty("closed"), CineGuiContent.Get("自动闭合"));
#if CINE_SPLINES
            EditorGUILayout.LabelField("Scene 用 Unity 样条手柄，结果写入本资产", EditorStyles.miniLabel);
#endif
            using (new EditorGUI.DisabledScope(spline.HasCustomTangents))
                CineHelp.Prop(CineTips.SplineTension, serializedObject.FindProperty("tension"), CineGuiContent.Get("张力"));
            if (serializedObject.ApplyModifiedProperties())
                SceneView.RepaintAll();
            DrawPointTools(spline);
        }

        void DrawPointTools(CineSpline spline)
        {
            int n = spline.knots != null ? spline.knots.Length : 0;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("点位", n + " 个", EditorStyles.miniLabel);
            if (n > 0)
            {
                if (s_SelectedPoint >= n)
                    s_SelectedPoint = n - 1;
                if (s_SelectedPoint < 0)
                    s_SelectedPoint = 0;
                s_SelectedPoint = EditorGUILayout.IntSlider("选中点", s_SelectedPoint, 0, n - 1);
                EditorGUI.BeginChangeCheck();
                Vector3 pos = EditorGUILayout.Vector3Field("选中点坐标", spline.knots[s_SelectedPoint]);
                if (EditorGUI.EndChangeCheck())
                    MovePoint(spline, s_SelectedPoint, pos);
            }
            else
                s_SelectedPoint = -1;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("追加点"))
                    InsertPointAt(spline, n, InsertPosition(spline, n));
                using (new EditorGUI.DisabledScope(n == 0))
                {
                    if (GUILayout.Button("插入（选中后）"))
                        InsertPointAt(spline, s_SelectedPoint + 1, InsertPosition(spline, s_SelectedPoint + 1));
                    if (GUILayout.Button("删除选中点"))
                        RemovePointAt(spline, s_SelectedPoint);
                }
            }

            if (!spline.smooth || n == 0 || s_SelectedPoint < 0)
                return;
            EditorGUILayout.LabelField("控制柄",
                spline.HasCustomTangents ? "自定义（张力不再生效）" : "自动（跟随张力）",
                EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            Vector3 tangent = EditorGUILayout.Vector3Field("选中点控制柄", spline.Tangent(s_SelectedPoint));
            if (EditorGUI.EndChangeCheck())
                SetTangent(spline, s_SelectedPoint, tangent);
            if (spline.HasCustomTangents)
            {
#if CINE_SPLINES
                if (GUILayout.Button("恢复 Unity 自动平滑"))
#else
                if (GUILayout.Button("重置为自动控制柄"))
#endif
                    ClearTangents(spline);
            }
        }

        /// <summary>index 处的自然插入位置：两端外推，中间取该段曲线中点。</summary>
        internal static Vector3 InsertPosition(CineSpline spline, int index)
        {
            var k = spline.knots;
            int n = k != null ? k.Length : 0;
            if (n == 0)
                return Vector3.zero;
            if (index <= 0)
                return n >= 2 ? k[0] + (k[0] - k[1]) : k[0] + Vector3.right;
            if (index >= n)
                return n >= 2 ? k[n - 1] + (k[n - 1] - k[n - 2]) : k[0] + Vector3.right;
            return spline.EvaluateSegment(index - 1, 0.5f);
        }

        internal static void MovePoint(CineSpline spline, int index, Vector3 position)
        {
            if (spline.knots == null || index < 0 || index >= spline.knots.Length)
                return;
            Undo.RecordObject(spline, "调整样条点");
            spline.knots[index] = position;
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        internal static void InsertPointAt(CineSpline spline, int index, Vector3 position)
        {
            Undo.RecordObject(spline, "插入样条点");
            int n = spline.knots != null ? spline.knots.Length : 0;
            index = Mathf.Clamp(index, 0, n);
            spline.knots = Insert(spline.knots, index, position);
            if (spline.tangents != null && spline.tangents.Length == n)
                spline.tangents = Insert(spline.tangents, index, spline.AutoTangent(index));
            if (spline.tangentIn != null && spline.tangentIn.Length == n)
                spline.tangentIn = Insert(spline.tangentIn, index, -spline.AutoTangent(index));
            s_SelectedPoint = index;
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        internal static void RemovePointAt(CineSpline spline, int index)
        {
            if (spline.knots == null || index < 0 || index >= spline.knots.Length)
                return;
            Undo.RecordObject(spline, "删除样条点");
            int oldCount = spline.knots.Length;
            spline.knots = Remove(spline.knots, index);
            if (spline.tangents != null && spline.tangents.Length == oldCount)
                spline.tangents = Remove(spline.tangents, index);
            if (spline.tangentIn != null && spline.tangentIn.Length == oldCount)
                spline.tangentIn = Remove(spline.tangentIn, index);
            int next = spline.knots.Length;
            s_SelectedPoint = next == 0 ? -1 : Mathf.Clamp(index, 0, next - 1);
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        /// <summary>写点 i 的控制柄偏移（镜像对）；首次自定义时把自动值固化到整条 tangents。</summary>
        internal static void SetTangent(CineSpline spline, int index, Vector3 tangent)
        {
            int n = spline.knots != null ? spline.knots.Length : 0;
            if (n == 0 || index < 0 || index >= n)
                return;
            Undo.RecordObject(spline, "调整样条控制柄");
            EnsureOutTangents(spline, n);
            spline.tangents[index] = tangent;
            if (!spline.HasIndependentIn)
                spline.tangentIn = null;
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        internal static void SetTangentIn(CineSpline spline, int index, Vector3 tangentIn)
        {
            int n = spline.knots != null ? spline.knots.Length : 0;
            if (n == 0 || index < 0 || index >= n)
                return;
            Undo.RecordObject(spline, "调整样条入柄");
            EnsureOutTangents(spline, n);
            if (!spline.HasIndependentIn)
            {
                var arr = new Vector3[n];
                for (int i = 0; i < n; i++)
                    arr[i] = -spline.tangents[i];
                spline.tangentIn = arr;
            }
            spline.tangentIn[index] = tangentIn;
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        static void EnsureOutTangents(CineSpline spline, int n)
        {
            if (spline.HasCustomTangents)
                return;
            var arr = new Vector3[n];
            for (int i = 0; i < n; i++)
                arr[i] = spline.AutoTangent(i);
            spline.tangents = arr;
        }

        internal static void ClearTangents(CineSpline spline)
        {
            Undo.RecordObject(spline, "重置样条控制柄");
            spline.tangents = null;
            spline.tangentIn = null;
            EditorUtility.SetDirty(spline);
            SceneView.RepaintAll();
        }

        static Vector3[] Insert(Vector3[] src, int index, Vector3 value)
        {
            int n = src != null ? src.Length : 0;
            index = Mathf.Clamp(index, 0, n);
            var dst = new Vector3[n + 1];
            if (src != null && index > 0)
                Array.Copy(src, 0, dst, 0, index);
            dst[index] = value;
            if (src != null && index < n)
                Array.Copy(src, index, dst, index + 1, n - index);
            return dst;
        }

        static Vector3[] Remove(Vector3[] src, int index)
        {
            int n = src.Length;
            var dst = new Vector3[n - 1];
            if (index > 0)
                Array.Copy(src, 0, dst, 0, index);
            if (index < n - 1)
                Array.Copy(src, index + 1, dst, index, n - index - 1);
            return dst;
        }
    }

    [CustomEditor(typeof(CineSequenceAsset))]
    public sealed class CineSequenceAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            CineHelp.Prop(CineTips.Sequence, serializedObject.FindProperty("timeline"), CineGuiContent.Get("关联 Timeline"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("rows"), CineGuiContent.Get("分镜行"), true);
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("打开分镜表窗口"))
                StoryboardWindow.Open();
        }
    }
}
