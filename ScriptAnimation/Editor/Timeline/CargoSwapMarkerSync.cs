using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    /// <summary>
    /// 把叉车 / 潜伏车的货物切换停顿标到 Timeline 的 Marker 轨。不记录货物对象。
    /// </summary>
    public static class CargoSwapMarkerSync
    {
        const double TimeEpsilon = 0.0002d;

        static bool s_syncing;
        static bool s_queued;
        static TimelineAsset s_pending;
        static readonly HashSet<int> s_synced = new HashSet<int>();

        public static void Invalidate(TimelineAsset asset)
        {
            if (asset == null)
                return;

            s_synced.Remove(asset.GetInstanceID());
            RequestSync(asset);
        }

        public static void RequestSync(TimelineAsset asset)
        {
            if (asset == null || s_syncing)
                return;
            if (s_synced.Contains(asset.GetInstanceID()))
                return;

            s_pending = asset;
            if (s_queued)
                return;

            s_queued = true;
            EditorApplication.delayCall += Flush;
        }

        static void Flush()
        {
            s_queued = false;
            TimelineAsset asset = s_pending;
            s_pending = null;
            if (asset == null)
                return;

            if (SyncTimeline(asset))
                TimelineEditor.Refresh(RefreshReason.WindowNeedsRedraw);
        }

        public static bool SyncTimeline(TimelineAsset asset)
        {
            if (asset == null || s_syncing)
                return false;

            PlayableDirector director = FindDirector(asset);
            if (director == null)
                return false;

            return SyncTimeline(asset, director);
        }

        /// <summary>用指定 Director 写 Marker。生成场景时 Timeline 窗口未必正在检查该资源。</summary>
        public static bool SyncTimeline(TimelineAsset asset, PlayableDirector director)
        {
            if (asset == null || director == null || director.playableAsset != asset || s_syncing)
                return false;

            s_syncing = true;
            try
            {
                bool changed = Apply(asset, director);
                s_synced.Add(asset.GetInstanceID());
                return changed;
            }
            finally
            {
                s_syncing = false;
            }
        }

        public static bool TryGetLocalRange(
            TimelineClip clip,
            out double localStart,
            out double localEnd,
            out double snappedSwapTime)
        {
            localStart = 0d;
            localEnd = 0d;
            snappedSwapTime = 0d;
            if (!TryGetWindow(clip, out CargoSwapWindow window))
                return false;
            if (!window.TryGetLocalRange(clip, out localStart, out localEnd))
                return false;

            snappedSwapTime = MarkerTime(clip, localStart, localEnd);
            return true;
        }

        public static string Describe(TimelineClip clip)
        {
            if (!TryGetLocalRange(clip, out double localStart, out double localEnd, out double snapped))
                return null;

            return
                $"货物切换 Marker: {snapped:F3}s（停顿中点，区间 {localStart:F3}–{localEnd:F3}s）。" +
                "选中 Activation 片段后执行「对齐到货物切换」。";
        }

        public static void DrawBand(TimelineClip clip, ClipBackgroundRegion region)
        {
            if (!TryGetLocalRange(clip, out double localStart, out double localEnd, out _))
                return;

            double span = region.endTime - region.startTime;
            if (span <= 1e-8d)
                return;

            double vis0 = Math.Max(localStart, region.startTime);
            double vis1 = Math.Min(localEnd, region.endTime);
            if (vis1 <= vis0)
                return;

            Rect pos = region.position;
            float x0 = pos.xMin + (float)((vis0 - region.startTime) / span * pos.width);
            float x1 = pos.xMin + (float)((vis1 - region.startTime) / span * pos.width);
            EditorGUI.DrawRect(
                Rect.MinMaxRect(x0, pos.yMin, Mathf.Max(x1, x0 + 1f), pos.yMax),
                new Color(1f, 0.92f, 0.35f, 0.45f));

            double localMid = localStart + (localEnd - localStart) * 0.5d;
            if (localMid >= region.startTime && localMid <= region.endTime)
            {
                float xm = pos.xMin + (float)((localMid - region.startTime) / span * pos.width);
                EditorGUI.DrawRect(
                    new Rect(xm, pos.yMin, 2f, pos.height),
                    new Color(1f, 0.72f, 0.05f, 0.95f));
            }
        }

        static bool Apply(TimelineAsset asset, PlayableDirector director)
        {
            var desired = new List<DesiredMarker>(8);
            foreach (TrackAsset track in asset.GetOutputTracks())
            {
                if (track == null)
                    continue;

                UnityEngine.Object binding = director.GetGenericBinding(track);
                foreach (TimelineClip clip in track.GetClips())
                {
                    if (clip?.asset is not ICargoSwapSource source)
                        continue;
                    if (clip.asset is not PlayableAsset assetClip)
                        continue;

                    var context = new DurationResolveContext
                    {
                        TrackBinding = binding,
                        Resolver = director,
                        TimelineClip = clip
                    };
                    if (!source.TryGetCargoSwapWindow(context, out CargoSwapWindow window))
                        continue;
                    if (!window.TryGetLocalRange(clip, out double localStart, out double localEnd))
                        continue;

                    desired.Add(new DesiredMarker
                    {
                        Source = assetClip,
                        Time = MarkerTime(clip, localStart, localEnd),
                        Name = string.IsNullOrEmpty(clip.displayName)
                            ? "货物切换"
                            : clip.displayName + " 货物切换"
                    });
                }
            }

            if (asset.markerTrack == null)
            {
                if (desired.Count == 0)
                    return false;
                asset.CreateMarkerTrack();
            }

            MarkerTrack markerTrack = asset.markerTrack;
            if (markerTrack == null)
                return false;

            var existing = new List<CargoSwapMarker>();
            foreach (IMarker marker in markerTrack.GetMarkers())
            {
                if (marker is CargoSwapMarker cargo)
                    existing.Add(cargo);
            }

            var used = new HashSet<CargoSwapMarker>();
            bool changed = false;
            for (int i = 0; i < desired.Count; i++)
            {
                DesiredMarker item = desired[i];
                CargoSwapMarker found = null;
                for (int m = 0; m < existing.Count; m++)
                {
                    if (existing[m] != null && existing[m].SourceClip == item.Source && !used.Contains(existing[m]))
                    {
                        found = existing[m];
                        break;
                    }
                }

                if (found == null)
                {
                    found = markerTrack.CreateMarker<CargoSwapMarker>(item.Time);
                    found.SourceClip = item.Source;
                    found.name = item.Name;
                    used.Add(found);
                    changed = true;
                    continue;
                }

                used.Add(found);
                if (Math.Abs(found.time - item.Time) > TimeEpsilon)
                {
                    found.time = item.Time;
                    changed = true;
                }

                if (found.name != item.Name)
                {
                    found.name = item.Name;
                    changed = true;
                }
            }

            for (int i = 0; i < existing.Count; i++)
            {
                CargoSwapMarker marker = existing[i];
                if (marker == null || used.Contains(marker))
                    continue;
                markerTrack.DeleteMarker(marker);
                changed = true;
            }

            if (changed)
                EditorUtility.SetDirty(asset);

            return changed;
        }

        static bool TryGetWindow(TimelineClip clip, out CargoSwapWindow window)
        {
            window = default;
            if (clip?.asset is not ICargoSwapSource source)
                return false;

            TimelineAsset asset = clip.GetParentTrack()?.timelineAsset;
            PlayableDirector director = asset != null ? FindDirector(asset) : null;
            if (director == null)
                return false;

            UnityEngine.Object binding = director.GetGenericBinding(clip.GetParentTrack());
            var context = new DurationResolveContext
            {
                TrackBinding = binding,
                Resolver = director,
                TimelineClip = clip
            };
            return source.TryGetCargoSwapWindow(context, out window);
        }

        static PlayableDirector FindDirector(TimelineAsset asset)
        {
            if (asset == null)
                return null;

            PlayableDirector inspected = TimelineEditor.inspectedDirector;
            if (inspected != null && inspected.playableAsset == asset)
                return inspected;

            TrackAsset any = null;
            foreach (TrackAsset track in asset.GetOutputTracks())
            {
                any = track;
                break;
            }

            PlayableDirector resolved = ClipDurationSync.ResolveDirector(any);
            if (resolved != null && resolved.playableAsset == asset)
                return resolved;

            return null;
        }

        /// <summary>落在停顿区间中点：停顿是切货窗口，中点才代表实际切换时刻。</summary>
        static double MarkerTime(TimelineClip clip, double localStart, double localEnd)
        {
            double localMid = localStart + (localEnd - localStart) * 0.5d;
            return SnapToFrame(clip.start + localMid, clip.GetParentTrack()?.timelineAsset);
        }

        public static double SnapToFrame(double time, TimelineAsset asset)
        {
            float fps = TeleportSampler.ResolveFrameRate(asset);
            if (fps < 1f)
                fps = 60f;
            return Math.Round(time * fps) / fps;
        }

        struct DesiredMarker
        {
            public PlayableAsset Source;
            public double Time;
            public string Name;
        }
    }
}
