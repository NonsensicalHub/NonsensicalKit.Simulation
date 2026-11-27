using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(LatentAgvClip))]
    public class LatentAgvClipEditor : UnityEditor.Editor
    {
        static bool s_showMotion;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("MovePoint"), new GUIContent("移动点"), true);
            ClipDataInspectorGui.DrawChildren(serializedObject.FindProperty("Data"));
            serializedObject.ApplyModifiedProperties();

            var clipAsset = (LatentAgvClip)target;
            Object binding = null;
            TimelineClip timelineClip = FindTimelineClip(clipAsset, out binding);
            var director = TimelineEditor.inspectedDirector;

            EditorGUILayout.Space();
            s_showMotion = EditorGUILayout.Foldout(s_showMotion, "这段怎么动", true);
            if (s_showMotion)
            {
                EditorGUILayout.HelpBox(
                    "须绑定移动点。四高度：空载 / 载货行驶 / 货物放置 / 货物抬起。\n" +
                    "取货：空载 → 放置并停顿 → 抬起 → 驶到移动点 → 载货行驶高度。\n" +
                    "放货：载货行驶 → 转向移动点 → 抬起 → 驶到移动点 → 放置并停顿 → 空载。\n" +
                    "放货开场：无前序瞬间转向；前序移动或机动计入旋转；前序取放货不再转向。\n" +
                    "停顿帧数按当前 Timeline 帧率换算。",
                    MessageType.None);
            }

            if (binding is LatentAgvAnim anim && clipAsset.Data != null && director != null)
            {
                var movePoint = ScriptAnimPointUtility.AsTransform(
                    ScriptAnimPointUtility.Resolve(clipAsset.MovePoint, director));
                var source = ScriptAnimHomeResolver.Resolve(
                    timelineClip,
                    clipAsset,
                    anim,
                    director,
                    out Vector3 homePos,
                    out Quaternion homeRot,
                    out ForkliftRotateMode rotateMode,
                    out string sourceLabel);

                float est = LatentAgvSampler.EstimateDuration(
                    anim, clipAsset.Data, movePoint, homePos, homeRot, rotateMode);

                MessageType msgType = source == ScriptAnimHomeSource.Failed || movePoint == null
                    ? MessageType.Warning
                    : MessageType.Info;

                string lockNote = timelineClip != null &&
                    WorldRotationLockUtility.IsActiveDuringClip(
                        timelineClip, TimelineEditor.inspectedDirector)
                    ? "\n世界旋转锁定：已有锁定轨与本段重叠"
                    : "";

                string moveLabel = movePoint != null
                    ? movePoint.name
                    : "未绑定";

                EditorGUILayout.HelpBox(
                    $"开场: {sourceLabel}\n模式: {DescribeRotate(rotateMode)}\n" +
                    $"动作: 潜伏车 / {(clipAsset.Data.Mode == ForkliftMode.PickUp ? "取货" : "放货")}\n" +
                    $"移动点: {moveLabel}\n" +
                    $"起点: {homePos}  yaw≈{homeRot.eulerAngles.y:F1}°{lockNote}\n" +
                    $"估算时长: {(est > 0f ? est.ToString("F3") : "-")} s\n" +
                    $"移动 {clipAsset.Data.MoveSpeed:F2} m/s  平台 {clipAsset.Data.PlatformSpeed:F2} m/s  " +
                    $"转向 {clipAsset.Data.RotateSpeed:F0} °/s",
                    msgType);

                string swap = CargoSwapMarkerSync.Describe(timelineClip);
                if (!string.IsNullOrEmpty(swap))
                    EditorGUILayout.HelpBox(swap, MessageType.None);
            }
            else if (timelineClip != null && binding is ScriptAnimActor)
            {
                EditorGUILayout.HelpBox("LatentAgvClip 需要绑定 LatentAgvAnim（继承 PathMoveActor）。", MessageType.Warning);
            }

            if (timelineClip != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(
                    "先点 Inspector 右上角的锁，锁住这段取放。再在 Timeline 选中货物的显隐片段，然后点下面的按钮。",
                    MessageType.None);
                if (GUILayout.Button("把选中的显隐片段对齐到本次货物切换") &&
                    !CargoSwapAlign.AlignSelectedToSource(timelineClip))
                {
                    EditorUtility.DisplayDialog(
                        "无法对齐",
                        "请先选中要挪动的显隐片段。取放片段自己不会被移动。这段还需要有货物切换停顿。",
                        "确定");
                }
            }

            ScriptAnimClipGui.DrawDurationAlign(timelineClip, binding, director);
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

        private static TimelineClip FindTimelineClip(LatentAgvClip asset, out Object binding)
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

    [CustomTimelineEditor(typeof(LatentAgvClip))]
    public class LatentAgvClipTimelineEditor : ClipEditor
    {
        private static readonly Color s_pickUpColor = new Color(0.92f, 0.58f, 0.18f, 1f);
        private static readonly Color s_putDownColor = new Color(0.32f, 0.72f, 0.38f, 1f);

        public override ClipDrawOptions GetClipOptions(TimelineClip clip)
        {
            ClipDrawOptions options = base.GetClipOptions(clip);
            if (clip?.asset is LatentAgvClip latent && latent.Data != null)
            {
                options.highlightColor = latent.Data.Mode == ForkliftMode.PickUp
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
            if (clip?.asset is not LatentAgvClip latentClip || latentClip.Data == null)
                return;
            if (!latentClip.Data.AutoSyncDuration)
            {
                CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
                return;
            }

            ClipDurationSync.TryAutoSyncTrack(clip);
            CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
        }
    }
}
