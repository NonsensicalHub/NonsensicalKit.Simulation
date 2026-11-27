using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(ForkliftClip))]
    public class ForkliftClipEditor : UnityEditor.Editor
    {
        static bool s_showMotion;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("Station"), new GUIContent("取放货点"), true);
            ClipDataInspectorGui.DrawChildren(serializedObject.FindProperty("Data"));
            serializedObject.ApplyModifiedProperties();

            var clipAsset = (ForkliftClip)target;
            Object binding = null;
            TimelineClip timelineClip = FindTimelineClip(clipAsset, out binding);
            var director = TimelineEditor.inspectedDirector;

            EditorGUILayout.Space();
            s_showMotion = EditorGUILayout.Foldout(s_showMotion, "这段怎么动", true);
            if (s_showMotion)
            {
                EditorGUILayout.HelpBox(
                    "开场旋转：无前序用组件 Home，瞬间转向；前序移动或机动按转角计入旋转；前序取放货不再转向。\n" +
                    "取货：空载 → 插入并停顿 → 抬起 → 后退 → 载货行驶高度。\n" +
                    "放货：载货行驶 → 抬起 → 前进 → 放置并停顿 → 后退 → 空载。\n" +
                    "反向行驶：车头背对货点。停顿帧数按当前 Timeline 帧率换算。",
                    MessageType.None);
            }

            if (binding is ForkliftAnim anim && clipAsset.Data != null && director != null)
            {
                var station = ScriptAnimPointUtility.AsTransform(
                    ScriptAnimPointUtility.Resolve(clipAsset.Station, director));
                var source = ScriptAnimHomeResolver.Resolve(
                    timelineClip,
                    clipAsset,
                    anim,
                    director,
                    out Vector3 homePos,
                    out Quaternion homeRot,
                    out ForkliftRotateMode rotateMode,
                    out string sourceLabel);

                float est = ForkliftSampler.EstimateDuration(
                    anim, clipAsset.Data, station, homePos, homeRot, rotateMode);

                MessageType msgType = source == ScriptAnimHomeSource.Failed
                    ? MessageType.Warning
                    : MessageType.Info;

                string lockNote = timelineClip != null &&
                    WorldRotationLockUtility.IsActiveDuringClip(
                        timelineClip, TimelineEditor.inspectedDirector)
                    ? "\n世界旋转锁定：已有锁定轨与本段重叠"
                    : "";

                EditorGUILayout.HelpBox(
                    $"开场旋转: {sourceLabel}\n模式: {DescribeRotate(rotateMode)}\n" +
                    $"运动: 叉车 / {(clipAsset.Data.Mode == ForkliftMode.PickUp ? "取货" : "放货")}\n" +
                    $"反向行驶: {(clipAsset.Data.ReverseFacing ? "开" : "关")}\n" +
                    $"起点: {homePos}  yaw≈{homeRot.eulerAngles.y:F1}°{lockNote}\n" +
                    $"估算时长: {(est > 0f ? est.ToString("F3") : "-")} s\n" +
                    $"移动 {clipAsset.Data.MoveSpeed:F2} m/s  货叉 {clipAsset.Data.ForkSpeed:F2} m/s  " +
                    $"旋转 {clipAsset.Data.RotateSpeed:F0} °/s",
                    msgType);

                string swap = CargoSwapMarkerSync.Describe(timelineClip);
                if (!string.IsNullOrEmpty(swap))
                    EditorGUILayout.HelpBox(swap, MessageType.None);
            }
            else if (timelineClip != null && binding is ScriptAnimActor)
            {
                EditorGUILayout.HelpBox("ForkliftClip 需要绑定 ForkliftAnim（继承 PathMoveActor）。", MessageType.Warning);
            }

            DrawCargoAlign(timelineClip);
            ScriptAnimClipGui.DrawDurationAlign(timelineClip, binding, director);
        }

        static void DrawCargoAlign(TimelineClip timelineClip)
        {
            if (timelineClip == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "先点 Inspector 右上角的锁，锁住这段取放。再在 Timeline 选中货物的显隐片段，然后点下面的按钮。",
                MessageType.None);
            if (!GUILayout.Button("把选中的显隐片段对齐到本次货物切换"))
                return;

            if (CargoSwapAlign.AlignSelectedToSource(timelineClip))
                return;

            EditorUtility.DisplayDialog(
                "无法对齐",
                "请先选中要挪动的显隐片段。取放片段自己不会被移动。这段还需要有货物切换停顿。",
                "确定");
        }

        private static string DescribeRotate(ForkliftRotateMode mode)
        {
            return mode switch
            {
                ForkliftRotateMode.Instant => "瞬间转向（不计时）",
                ForkliftRotateMode.Timed => "按角度计旋转时长",
                ForkliftRotateMode.Skip => "不旋转",
                _ => mode.ToString()
            };
        }

        private static TimelineClip FindTimelineClip(ForkliftClip asset, out Object binding)
        {
            binding = null;
            var director = TimelineEditor.inspectedDirector;
            var timeline = TimelineEditor.inspectedAsset;
            if (director == null || timeline == null || asset == null)
                return null;

            foreach (var track in timeline.GetOutputTracks())
            {
                if (track is not ScriptAnimTrackBase)
                    continue;

                foreach (var clip in track.GetClips())
                {
                    if (clip.asset != asset)
                        continue;
                    binding = director.GetGenericBinding(track);
                    return clip;
                }
            }

            return null;
        }
    }

    [CustomTimelineEditor(typeof(ForkliftClip))]
    public class ForkliftClipTimelineEditor : ClipEditor
    {
        private static readonly Color s_pickUpColor = new Color(0.92f, 0.58f, 0.18f, 1f);
        private static readonly Color s_putDownColor = new Color(0.32f, 0.72f, 0.38f, 1f);

        public override ClipDrawOptions GetClipOptions(TimelineClip clip)
        {
            ClipDrawOptions options = base.GetClipOptions(clip);
            if (clip?.asset is ForkliftClip forklift && forklift.Data != null)
            {
                options.highlightColor = forklift.Data.Mode == ForkliftMode.PickUp
                    ? s_pickUpColor
                    : s_putDownColor;
                CargoSwapMarkerSync.RequestSync(clip.GetParentTrack()?.timelineAsset);
            }

            return options;
        }

        public override void DrawBackground(TimelineClip clip, ClipBackgroundRegion region)
        {
            CargoSwapMarkerSync.DrawBand(clip, region);
        }

        public override void OnClipChanged(TimelineClip clip)
        {
            if (clip?.asset is not ForkliftClip forkliftClip || forkliftClip.Data == null)
                return;
            if (!forkliftClip.Data.AutoSyncDuration)
            {
                CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
                return;
            }

            ClipDurationSync.TryAutoSyncTrack(clip);
            CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
        }
    }
}
