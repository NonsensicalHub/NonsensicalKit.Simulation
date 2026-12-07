using System.Text;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(StackerForkClip))]
    public class StackerForkClipEditor : UnityEditor.Editor
    {
        private static bool s_showMotion;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            ClipDataInspectorGui.DrawChildren(serializedObject.FindProperty("Data"));
            serializedObject.ApplyModifiedProperties();

            var clipAsset = (StackerForkClip)target;
            Object binding = null;
            TimelineClip timelineClip = FindTimelineClip(clipAsset, out binding);
            var director = TimelineEditor.inspectedDirector;
            float frameRate = TeleportSampler.ResolveFrameRate(timelineClip);

            EditorGUILayout.Space();
            s_showMotion = EditorGUILayout.Foldout(s_showMotion, "这段怎么动", true);
            if (s_showMotion)
            {
                EditorGUILayout.HelpBox(
                    "机身停在当前货位，一级/二级货叉沿各自本地伸缩轴做伸/缩，升降轴沿升降方向做抬升/放下。\n" +
                    "取货：伸叉到插入/放货位 → 停顿切货 → 抬升抬起量 → 收叉 → 降回货位高度。\n" +
                    "放货：先抬起抬起量 → 伸叉到插入/放货位 → 降回货位高度（货叉仍在插入位）→ 停顿切货 → 收叉。\n" +
                    "行驶位 / 插入放货位是货叉伸缩轴上的本地坐标（米）；抬起量是升降轴相对货位高度的增量（米）。\n" +
                    "货位高度基准在 Clip 开场锁存一次（有前序 StackerClip 时用其终点货位高度，否则用当前升降轴位置）。\n" +
                    "二级货叉通常是一级的子节点，它的伸缩位是相对父节点的额外位移；未绑定二级货叉时，二级参数整组忽略。\n" +
                    "停顿帧数按当前 Timeline 帧率换算，停顿处会生成货物切换 Marker。",
                    MessageType.None);
            }

            if (binding is StackerAnim anim && clipAsset.Data != null)
            {
                if (anim.PrimaryFork == null && anim.SecondaryFork == null)
                {
                    EditorGUILayout.HelpBox("StackerAnim 未指定一级或二级货叉。", MessageType.Warning);
                    return;
                }

                float est = StackerForkSampler.EstimateDuration(anim, clipAsset.Data, frameRate);
                if (StackerForkSampler.IsDegenerate(anim, clipAsset.Data))
                {
                    EditorGUILayout.HelpBox(
                        "货叉的行驶位和插入/放货位配成同一个值，货叉不会动。" +
                        $"已保留 {DurationUtility.DegeneratePathHoldDuration:F2} s 可见占位时长，" +
                        "否则新建 Clip 会缩成无法点选的一条缝。请检查两个位置配置。",
                        MessageType.Warning);
                }

                var sb = new StringBuilder();
                sb.AppendLine($"模式: {(clipAsset.Data.Mode == ForkliftMode.PickUp ? "取货" : "放货")}");
                sb.AppendLine($"估算时长: {(est > 0f ? est.ToString("F3") : "-")} s" +
                              $"（含货物切换停顿 {clipAsset.Data.CargoSwapHoldFrames} 帧 / {frameRate:F0} fps）");

                sb.AppendLine($"升降轴抬起量 {clipAsset.Data.LiftOffset:F2} m（相对货位高度，整机只抬一次）");

                if (anim.PrimaryFork != null)
                {
                    sb.AppendLine(
                        $"一级货叉轴 {anim.PrimaryForkAxisLocal}  速度 {clipAsset.Data.ForkSpeed:F2} m/s");
                    sb.AppendLine(
                        $"  行驶位 {clipAsset.Data.ForkTravelOffset:F2}  " +
                        $"插入/放货位 {clipAsset.Data.ForkPlaceOffset:F2}");
                }
                else
                {
                    sb.AppendLine("一级货叉: 未绑定");
                }

                if (anim.SecondaryFork != null)
                {
                    sb.AppendLine(
                        $"二级货叉轴 {anim.SecondaryForkAxisLocal}（相对父节点）  " +
                        $"速度 {clipAsset.Data.SecondaryForkSpeed:F2} m/s");
                    sb.AppendLine(
                        $"  行驶位 {clipAsset.Data.SecondaryForkTravelOffset:F2}  " +
                        $"插入/放货位 {clipAsset.Data.SecondaryForkPlaceOffset:F2}");
                }
                else
                {
                    sb.AppendLine("二级货叉: 未绑定（Clip 二级参数忽略）");
                }

                EditorGUILayout.HelpBox(sb.ToString().TrimEnd(), MessageType.Info);

                string swap = CargoSwapMarkerSync.Describe(timelineClip);
                if (!string.IsNullOrEmpty(swap))
                    EditorGUILayout.HelpBox(swap, MessageType.None);
            }
            else if (binding is ScriptAnimActor)
            {
                EditorGUILayout.HelpBox("StackerForkClip 需要绑定 StackerAnim。", MessageType.Warning);
            }

            DrawCargoAlign(timelineClip);
            ScriptAnimClipGui.DrawDurationAlign(timelineClip, binding, director);
        }

        private static void DrawCargoAlign(TimelineClip timelineClip)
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

        private static TimelineClip FindTimelineClip(StackerForkClip asset, out Object binding)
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

    [CustomTimelineEditor(typeof(StackerForkClip))]
    public class StackerForkClipTimelineEditor : ClipEditor
    {
        private static readonly Color s_pickUpColor = new Color(0.55f, 0.72f, 0.95f, 1f);
        private static readonly Color s_putDownColor = new Color(0.45f, 0.55f, 0.88f, 1f);

        public override ClipDrawOptions GetClipOptions(TimelineClip clip)
        {
            ClipDrawOptions options = base.GetClipOptions(clip);
            if (clip?.asset is StackerForkClip fork && fork.Data != null)
            {
                options.highlightColor = fork.Data.Mode == ForkliftMode.PickUp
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
            if (clip?.asset is not StackerForkClip forkClip || forkClip.Data == null)
                return;
            if (!forkClip.Data.AutoSyncDuration)
            {
                CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
                return;
            }

            ClipDurationSync.TryAutoSyncTrack(clip);
            CargoSwapMarkerSync.Invalidate(clip.GetParentTrack()?.timelineAsset);
        }
    }
}
