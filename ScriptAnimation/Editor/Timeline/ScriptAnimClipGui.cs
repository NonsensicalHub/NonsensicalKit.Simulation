using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    static class ScriptAnimClipGui
    {
        static int s_durationAssetId;
        static int s_durationSignature;
        static float s_cachedDuration;
        static bool s_durationReady;

        public static void DrawDurationAlign(TimelineClip clip, Object binding, PlayableDirector director)
        {
            if (clip?.asset is not IDurationResolvable resolvable)
                return;

            float resolved = ResolveDuration(resolvable, clip, binding, director);
            if (resolved < 0f)
                return;

            float expected = ScriptAnimTrackBase.ClampDuration(clip, resolved);
            float actual = (float)clip.duration;
            if (Mathf.Abs(actual - expected) <= ScriptAnimTimelineAudit.DurationMismatchSeconds)
                return;

            EditorGUILayout.HelpBox(
                $"时长和速度估算不一致：当前 {actual:0.###} 秒，估算 {expected:0.###} 秒。",
                MessageType.Warning);
            if (GUILayout.Button("对齐到估算时长"))
            {
                ClipDurationSync.TryApply(
                    clip,
                    binding,
                    out _,
                    recordUndo: true,
                    refreshTimeline: true,
                    resolver: director);
            }
        }

        public static void DrawDurationAlign(Object clipAsset)
        {
            if (clipAsset == null)
                return;

            TimelineClip clip = FindTimelineClip(clipAsset, out Object binding);
            DrawDurationAlign(clip, binding, TimelineEditor.inspectedDirector);
        }

        static TimelineClip FindTimelineClip(Object asset, out Object binding)
        {
            binding = null;
            PlayableDirector director = TimelineEditor.inspectedDirector;
            TimelineAsset timeline = TimelineEditor.inspectedAsset;
            if (director == null || timeline == null || asset == null)
                return null;

            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (track is not ScriptAnimTrackBase)
                    continue;

                foreach (TimelineClip clip in track.GetClips())
                {
                    if (clip?.asset != asset)
                        continue;
                    binding = director.GetGenericBinding(track);
                    return clip;
                }
            }

            return null;
        }

        static float ResolveDuration(
            IDurationResolvable resolvable,
            TimelineClip clip,
            Object binding,
            PlayableDirector director)
        {
            if (clip.asset is PathMoveClip path &&
                binding is PathMoveActor actor &&
                director != null)
            {
                int signature = PathMovePreviewSignature.ForInspector(path, clip, actor, director);
                int assetId = path.GetInstanceID();
                if (s_durationReady &&
                    assetId == s_durationAssetId &&
                    signature == s_durationSignature)
                    return s_cachedDuration;

                s_cachedDuration = resolvable.ResolveDuration(new DurationResolveContext
                {
                    TrackBinding = binding,
                    Resolver = director,
                    TimelineClip = clip
                });
                s_durationAssetId = assetId;
                s_durationSignature = signature;
                s_durationReady = true;
                return s_cachedDuration;
            }

            return resolvable.ResolveDuration(new DurationResolveContext
            {
                TrackBinding = binding,
                Resolver = director,
                TimelineClip = clip
            });
        }
    }
}
