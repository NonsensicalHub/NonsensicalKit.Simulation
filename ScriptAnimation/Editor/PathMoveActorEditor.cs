using UnityEditor;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(PathMoveActor), true)]
    public class PathMoveActorEditor : UnityEditor.Editor
    {
        static bool s_showClipDefaults = true;

        static readonly string[] ClipDefaultFields =
        {
            "m_moveSpeed",
            "m_moveMode",
            "m_rotateSpeed",
            "m_reverseFacing",
            "m_followMoveDirection",
            "m_autoSyncDuration",
            "m_earlyTurnDistance",
            "m_backDistance",
            "m_moveCurve",
            "m_forkSpeed",
            "m_approachDistance",
            "m_defaultReverseFacing",
            "m_defaultForkEmptyHeight",
            "m_defaultForkLoadedTravelHeight",
            "m_defaultForkPlaceHeight",
            "m_defaultForkLiftHeight",
            "m_defaultCargoSwapHoldFrames",
            "m_platformSpeed",
            "m_defaultPlatformEmptyHeight",
            "m_defaultPlatformLoadedTravelHeight",
            "m_defaultPlatformPlaceHeight",
            "m_defaultPlatformLiftHeight",
            "m_turretRotateSpeed",
            "m_liftSpeed",
            "m_clawSpeed",
            "m_paddleSpeed",
            "m_clampSpeed",
            "m_defaultLiftTravelHeight",
            "m_defaultLiftPlaceHeight",
            "m_defaultClawRetracted",
            "m_defaultClawExtended",
            "m_defaultReturnRotateToTravel",
            "m_defaultReturnLiftToTravel",
            "m_defaultSide",
            "m_defaultClawLeft",
            "m_defaultClawRight",
            "m_defaultClampLeft",
            "m_defaultClampRight",
            "m_defaultClampReleased",
            "m_defaultClampClosed",
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var actor = (PathMoveActor)target;
            DrawStatus(actor);

            if (GUILayout.Button("从当前位姿捕获 Home"))
            {
                Undo.RecordObject(actor, "从当前位姿捕获 Home");
                actor.CaptureHomeFromCurrent();
                EditorUtility.SetDirty(actor);
                serializedObject.Update();
            }

            if (actor is CtuAnim ctu && GUILayout.Button("捕获转台零位（先对准车头）"))
            {
                Undo.RecordObject(ctu, "捕获转台零位");
                ctu.CaptureRotateBase();
                EditorUtility.SetDirty(ctu);
                serializedObject.Update();
            }

            DrawPropertiesExcluding(serializedObject, ExcludeNames());
            DrawClipDefaults();
            serializedObject.ApplyModifiedProperties();
        }

        static void DrawStatus(PathMoveActor actor)
        {
            if (actor.HasHome)
            {
                EditorGUILayout.HelpBox(
                    $"Home 已捕获：{actor.HomePosition}，偏航 {actor.HomeYawDegrees:0.#}°。首段没有前序时从这里开始。",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Home 还没捕获。播放时首段会回到原点，并在 Console 里提示。把车摆到开工位置后点下面的按钮。",
                    MessageType.Warning);
            }

            switch (actor)
            {
                case ForkliftAnim forklift when forklift.Fork == null:
                    EditorGUILayout.HelpBox("还没有指定货叉，取放时货叉不会动。", MessageType.Warning);
                    break;
                case LatentAgvAnim latent when latent.Platform == null:
                    EditorGUILayout.HelpBox("还没有指定举升平台，取放时平台不会动。", MessageType.Warning);
                    break;
                case CtuAnim ctu:
                    if (ctu.Lift == null || ctu.Rotate == null || ctu.Claw == null)
                    {
                        EditorGUILayout.HelpBox(
                            "举升、转台、夹爪需要都指定。缺了的机构在取放时不会动。",
                            MessageType.Warning);
                    }
                    break;
                case ShuttleAnim shuttle when shuttle.ClawLeft == null && shuttle.ClawRight == null:
                    EditorGUILayout.HelpBox("左右夹爪都还没指定。", MessageType.Warning);
                    break;
            }
        }

        void DrawClipDefaults()
        {
            bool any = false;
            for (int i = 0; i < ClipDefaultFields.Length; i++)
            {
                if (serializedObject.FindProperty(ClipDefaultFields[i]) != null)
                {
                    any = true;
                    break;
                }
            }

            if (!any)
                return;

            EditorGUILayout.Space();
            s_showClipDefaults = EditorGUILayout.Foldout(
                s_showClipDefaults, "写入新 Clip 的默认值", true);
            if (!s_showClipDefaults)
                return;

            EditorGUILayout.HelpBox("新建片段时会复制这些数。片段上还能再改。", MessageType.None);
            EditorGUI.indentLevel++;
            for (int i = 0; i < ClipDefaultFields.Length; i++)
            {
                SerializedProperty property = serializedObject.FindProperty(ClipDefaultFields[i]);
                if (property != null)
                    EditorGUILayout.PropertyField(property, true);
            }

            EditorGUI.indentLevel--;
        }

        static string[] ExcludeNames()
        {
            var names = new string[ClipDefaultFields.Length + 1];
            names[0] = "m_Script";
            for (int i = 0; i < ClipDefaultFields.Length; i++)
                names[i + 1] = ClipDefaultFields[i];
            return names;
        }
    }
}
