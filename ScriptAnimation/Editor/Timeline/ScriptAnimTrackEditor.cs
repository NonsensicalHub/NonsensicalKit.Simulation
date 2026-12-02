using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [CustomEditor(typeof(ScriptAnimTrackBase), true)]
    public class ScriptAnimTrackEditor : UnityEditor.Editor
    {
        static int s_checkedAssetId = int.MinValue;
        static List<ScriptAnimAuditIssue> s_issues;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var track = (ScriptAnimTrackBase)target;
            var director = ClipDurationSync.ResolveDirector(track);
            Object binding = director != null ? director.GetGenericBinding(track) : null;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                ScriptAnimBindingCopy.InspectorMessage(track, binding) + "\n" +
                "播放结束后：Revert 还原开始位姿，LeaveAsIs 停在结束位姿。",
                ScriptAnimBindingCopy.InspectorKind(track, binding));

            if (track is ScriptDedicatedTrack dedicated)
            {
                string mixWarning = dedicated.GetMixedClipTypesWarning();
                if (!string.IsNullOrEmpty(mixWarning))
                    EditorGUILayout.HelpBox(mixWarning, MessageType.Warning);
            }

            if (!HasClips(track))
            {
                EditorGUILayout.HelpBox(
                    "接下来：绑定组件，右键轨道添加片段，再在片段上指定路网、节点或货点。",
                    MessageType.None);
            }

            using (new EditorGUI.DisabledScope(director == null || binding == null))
            {
                if (GUILayout.Button("按速度刷新本轨时长"))
                {
                    int updated = ClipDurationSync.TryApplyTrack(track, binding, out int failed);
                    LogDuration("本轨", updated, failed, track);
                }
            }

            TimelineAsset asset = track.timelineAsset;
            using (new EditorGUI.DisabledScope(asset == null || director == null))
            {
                if (GUILayout.Button("刷新本 Timeline 全部脚本轨时长"))
                {
                    int updated = ClipDurationSync.TryApplyTimeline(
                        asset, out int failed, out int trackCount);
                    LogDuration($"全部脚本轨（{trackCount} 条）", updated, failed, asset);
                }
            }

            using (new EditorGUI.DisabledScope(asset == null))
            {
                if (GUILayout.Button("检查这条 Timeline"))
                {
                    PlayableDirector auditDirector = director;
                    if (auditDirector != null && auditDirector.playableAsset != asset)
                        auditDirector = ScriptAnimTimelineAudit.FindDirector(asset);
                    s_issues = ScriptAnimTimelineAudit.Collect(asset, auditDirector ?? director);
                    s_checkedAssetId = asset.GetInstanceID();
                    int count = s_issues != null ? s_issues.Count : 0;
                    if (count == 0)
                        Debug.Log($"[ScriptAnim] 「{asset.name}」检查通过。", asset);
                    else
                        Debug.Log($"[ScriptAnim] 「{asset.name}」有 {count} 条需要看，已列在轨道 Inspector。", asset);
                }
            }

            DrawAudit(track, asset);
        }

        static void DrawAudit(ScriptAnimTrackBase track, TimelineAsset asset)
        {
            if (asset == null || s_issues == null || asset.GetInstanceID() != s_checkedAssetId)
                return;

            int shown = 0;
            int hidden = 0;
            for (int i = 0; i < s_issues.Count; i++)
            {
                ScriptAnimAuditIssue issue = s_issues[i];
                if (!BelongsTo(issue, track))
                    continue;
                if (shown >= 8)
                {
                    hidden++;
                    continue;
                }

                shown++;
                EditorGUILayout.HelpBox(issue.Message, MessageType.Warning);
            }

            if (shown == 0 && hidden == 0)
            {
                EditorGUILayout.HelpBox("这条轨道上一次检查没有问题。", MessageType.Info);
                return;
            }

            if (hidden > 0)
                EditorGUILayout.HelpBox($"这条轨道另有 {hidden} 条没列在这里。", MessageType.None);
        }

        static bool BelongsTo(ScriptAnimAuditIssue issue, TrackAsset track)
        {
            if (issue == null)
                return false;
            if (issue.Clip != null)
                return issue.Clip.GetParentTrack() == track;
            return issue.Context == track;
        }

        static bool HasClips(TrackAsset track)
        {
            foreach (TimelineClip clip in track.GetClips())
            {
                if (clip != null)
                    return true;
            }

            return false;
        }

        static void LogDuration(string scope, int updated, int failed, Object context)
        {
            if (updated > 0 || failed == 0)
                Debug.Log($"[ScriptAnim] {scope}时长已刷新：成功 {updated}，失败 {failed}", context);
            else
                Debug.LogWarning(
                    $"[ScriptAnim] {scope}时长只刷新了一部分：成功 {updated}，失败 {failed}（绑定、路网或货点）",
                    context);
        }
    }

    [CustomTimelineEditor(typeof(ScriptMovementTrack))]
    class ScriptMovementTrackTimelineEditor : TrackEditor
    {
        public override TrackDrawOptions GetTrackOptions(TrackAsset track, Object binding)
        {
            TrackDrawOptions options = base.GetTrackOptions(track, binding);
            if (string.IsNullOrEmpty(options.errorText))
                options.errorText = ScriptAnimBindingCopy.TrackError(track as ScriptAnimTrackBase, binding);
            return options;
        }

        public override void OnCreate(TrackAsset track, TrackAsset copiedFrom)
        {
            PreferName(track, copiedFrom, "移动轨");
        }

        public override bool IsBindingAssignableFrom(Object candidate, TrackAsset track) =>
            ResolveBinding(candidate) != null;

        public override Object GetBindingFrom(Object candidate, TrackAsset track) =>
            ResolveBinding(candidate);

        static Object ResolveBinding(Object candidate)
        {
            switch (candidate)
            {
                case ScriptMovementActor actor:
                    return actor;
                case GameObject go:
                    return go.GetComponent<ScriptMovementActor>();
                case Component component:
                    return component.GetComponent<ScriptMovementActor>();
                default:
                    return null;
            }
        }

        internal static void PreferName(TrackAsset track, TrackAsset copiedFrom, string preferred)
        {
            if (track == null || copiedFrom != null || string.IsNullOrEmpty(preferred))
                return;

            string nicified = ObjectNames.NicifyVariableName(track.GetType().Name);
            if (track.name == nicified)
                track.name = preferred;
            else if (track.name.StartsWith(nicified + " ("))
                track.name = preferred + track.name.Substring(nicified.Length);
        }
    }

    [CustomTimelineEditor(typeof(ScriptDedicatedTrack))]
    class ScriptDedicatedTrackTimelineEditor : TrackEditor
    {
        public override TrackDrawOptions GetTrackOptions(TrackAsset track, Object binding)
        {
            TrackDrawOptions options = base.GetTrackOptions(track, binding);
            if (string.IsNullOrEmpty(options.errorText))
                options.errorText = ScriptAnimBindingCopy.TrackError(track as ScriptAnimTrackBase, binding);
            return options;
        }

        public override void OnCreate(TrackAsset track, TrackAsset copiedFrom)
        {
            ScriptMovementTrackTimelineEditor.PreferName(track, copiedFrom, "专用轨");
        }

        public override bool IsBindingAssignableFrom(Object candidate, TrackAsset track) =>
            ResolveBinding(candidate) != null;

        public override Object GetBindingFrom(Object candidate, TrackAsset track) =>
            ResolveBinding(candidate);

        static Object ResolveBinding(Object candidate)
        {
            switch (candidate)
            {
                case ScriptDedicatedActor actor:
                    return actor;
                case GameObject go:
                    return go.GetComponent<ScriptDedicatedActor>();
                case Component component:
                    return component.GetComponent<ScriptDedicatedActor>();
                default:
                    return null;
            }
        }
    }
}
