using UnityEditor;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(PathNetwork))]
    public class PathNetworkEditor : UnityEditor.Editor
    {
        static bool s_showGenerate;
        static bool s_showGizmos;

        static readonly string[] GeneratePropertyNames =
        {
            "m_nodes",
            "m_autoCollectFromChildren",
            "m_autoLinkOnAwake",
            "m_clearBeforeAutoLink",
            "m_autoLinkBidirectional",
            "m_maxCorridorLength",
            "m_orthogonalTolerance",
            "m_corridorClearance",
        };

        static readonly string[] GizmoPropertyNames =
        {
            "m_showNodeGizmos",
            "m_showNodeLabels",
            "m_gizmoColor",
            "m_labelColor",
            "m_labelHeight",
        };

        public override void OnInspectorGUI()
        {
            var network = (PathNetwork)target;
            EditorGUILayout.HelpBox(
                "先收集子节点，再按邻近自动连边。最短路径改写、断开和插入节点在路网图里做。",
                MessageType.None);

            if (GUILayout.Button("收集子节点", GUILayout.Height(24f)))
                PathNetworkEditActions.CollectNodes(network);
            if (GUILayout.Button("按位置排序子节点", GUILayout.Height(24f)))
                PathNetworkEditActions.SortNodesByPosition(network);
            if (GUILayout.Button("按名字排序子节点", GUILayout.Height(24f)))
                PathNetworkEditActions.SortNodesByName(network);
            if (GUILayout.Button("按邻近自动连边", GUILayout.Height(24f)))
                PathNetworkEditActions.AutoLinkNeighbors(network);
            if (GUILayout.Button("打开路网图", GUILayout.Height(28f)))
                PathNetworkGraphWindow.Open(network);

            serializedObject.Update();
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_renamePrefix"),
                new GUIContent("命名前缀", "自动命名时加在「类型序号」前面。为空则不加。"));
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("按连接状态自动命名", GUILayout.Height(24f)))
                PathNetworkEditActions.AutoRenameNodes(network, serializedObject);

            serializedObject.Update();
            bool refreshCache = false;
            s_showGenerate = EditorGUILayout.Foldout(s_showGenerate, "生成参数", true);
            if (s_showGenerate)
            {
                EditorGUI.indentLevel++;
                DrawProperties(GeneratePropertyNames);
                refreshCache = GUILayout.Button("刷新扩展缓存");
                EditorGUI.indentLevel--;
            }

            s_showGizmos = EditorGUILayout.Foldout(s_showGizmos, "场景显示", true);
            if (s_showGizmos)
            {
                EditorGUI.indentLevel++;
                DrawProperties(GizmoPropertyNames);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
            if (refreshCache)
                network.BindNodesNetwork();
        }

        void DrawProperties(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                SerializedProperty property = serializedObject.FindProperty(names[i]);
                if (property != null)
                    EditorGUILayout.PropertyField(property, true);
            }
        }
    }
}
