using UnityEditor;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(StackerAnim))]
    public class StackerAnimEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var stacker = (StackerAnim)target;
            if (stacker.HasHome)
            {
                EditorGUILayout.HelpBox(
                    $"Home 已捕获：{stacker.HomePosition}。没指定起点货位时从这里开始。",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Home 还没捕获。把堆垛机摆到开工货位后点下面的按钮。",
                    MessageType.Warning);
            }

            if (stacker.Warehouse == null && stacker.CellTable == null)
            {
                EditorGUILayout.HelpBox(
                    "还没有仓库或货位坐标表，堆垛机无法把货位坐标换成世界位置。",
                    MessageType.Warning);
            }

            if (GUILayout.Button("从当前位置捕获 Home"))
            {
                Undo.RecordObject(stacker, "从当前位置捕获 Home");
                stacker.CaptureHomeFromCurrent();
                EditorUtility.SetDirty(stacker);
            }

            DrawDefaultInspector();
        }
    }
}
