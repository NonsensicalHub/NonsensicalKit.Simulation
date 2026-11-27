using System;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomPropertyDrawer(typeof(SceneExposedAttribute))]
    public sealed class SceneExposedDrawer : PropertyDrawer
    {
        const float HelpLines = 3.6f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty nameProp = property.FindPropertyRelative("exposedName");
            if (nameProp == null)
            {
                EditorGUI.LabelField(position, label);
                return;
            }

            PlayableDirector director = ResolveDirector(property);
            string key = nameProp.stringValue;
            Object current = null;
            if (director != null && !string.IsNullOrEmpty(key))
                current = director.GetReferenceValue(key, out _);

            bool warn = NeedsWarning(property, director, key, current);
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;

            EditorGUI.BeginProperty(position, label, property);
            Color previous = GUI.backgroundColor;
            if (warn)
                GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);

            EditorGUI.BeginChangeCheck();
            Object picked = EditorGUI.ObjectField(fieldRect, label, current, ObjectType, true);
            GUI.backgroundColor = previous;
            if (EditorGUI.EndChangeCheck())
                Assign(property, nameProp, director, key, picked);

            EditorGUI.EndProperty();

            if (!warn)
                return;

            Rect helpRect = fieldRect;
            helpRect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            helpRect.height = position.height - EditorGUIUtility.singleLineHeight - EditorGUIUtility.standardVerticalSpacing;
            EditorGUI.HelpBox(helpRect, WarningText(director, key, current), MessageType.Error);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            SerializedProperty nameProp = property.FindPropertyRelative("exposedName");
            if (nameProp == null)
                return EditorGUIUtility.singleLineHeight;

            PlayableDirector director = ResolveDirector(property);
            string key = nameProp.stringValue;
            Object current = null;
            if (director != null && !string.IsNullOrEmpty(key))
                current = director.GetReferenceValue(key, out _);

            float height = EditorGUIUtility.singleLineHeight;
            if (NeedsWarning(property, director, key, current))
            {
                height += EditorGUIUtility.standardVerticalSpacing +
                          EditorGUIUtility.singleLineHeight * HelpLines;
            }

            return height;
        }

        Type ObjectType
        {
            get
            {
                if (fieldInfo != null && fieldInfo.FieldType.IsGenericType)
                    return fieldInfo.FieldType.GetGenericArguments()[0];
                return typeof(Object);
            }
        }

        bool IsRequired => ((SceneExposedAttribute)attribute).Required;

        static PlayableDirector ResolveDirector(SerializedProperty property)
        {
            PlayableDirector inspected = TimelineEditor.inspectedDirector;
            if (inspected != null)
                return inspected;
            if (property.serializedObject.context is PlayableDirector contextDirector)
                return contextDirector;
            return null;
        }

        bool NeedsWarning(SerializedProperty property, PlayableDirector director, string key, Object current)
        {
            if (director == null)
                return true;
            if (current != null)
                return false;
            if (!string.IsNullOrEmpty(key))
                return true;
            if (!IsRequired || SuppressedByWorldPosition(property))
                return false;
            return true;
        }

        static bool SuppressedByWorldPosition(SerializedProperty property)
        {
            SerializedProperty data = property.serializedObject.FindProperty("Data");
            if (data == null)
                return false;

            if (property.name == "StartNode")
            {
                SerializedProperty flag = data.FindPropertyRelative("UseStartWorldPosition");
                return flag != null && flag.boolValue;
            }

            if (property.name == "EndNode")
            {
                SerializedProperty flag = data.FindPropertyRelative("UseEndWorldPosition");
                return flag != null && flag.boolValue;
            }

            if (property.name == "TargetNode")
            {
                SerializedProperty flag = data.FindPropertyRelative("UseWorldPosition");
                return flag != null && flag.boolValue;
            }

            return false;
        }

        static string WarningText(PlayableDirector director, string key, Object current)
        {
            if (director == null)
                return "先在 Timeline 窗口打开正在播放这条 Timeline 的物体，再把场景物体拖到这里。";
            if (current == null && !string.IsNullOrEmpty(key))
                return "这里曾经指定过物体，但当前 Director 解析不到。请重新拖一次。";
            return "还没有指定。";
        }

        static void Assign(
            SerializedProperty property,
            SerializedProperty nameProp,
            PlayableDirector director,
            string key,
            Object picked)
        {
            if (director == null)
            {
                Debug.LogWarning(
                    "[ScriptAnim] 请先在 Timeline 窗口打开使用此片段的 PlayableDirector，再指定场景物体。");
                return;
            }

            Undo.RecordObject(director, "指定场景引用");
            string nextKey = key;
            if (picked == null)
            {
                if (!string.IsNullOrEmpty(key))
                    ((IExposedPropertyTable)director).ClearReferenceValue(key);
                nameProp.stringValue = string.Empty;
            }
            else
            {
                if (string.IsNullOrEmpty(nextKey))
                    nextKey = GUID.Generate().ToString();
                nameProp.stringValue = nextKey;
                director.SetReferenceValue(nextKey, picked);
            }

            EditorUtility.SetDirty(director);
        }
    }
}
