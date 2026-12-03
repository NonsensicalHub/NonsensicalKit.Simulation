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
    /// 把 SwingFlip 两次摇摆峰值标到 Timeline 的 Marker 轨。
    /// </summary>
    public static class SwingFlipPeakMarkerSync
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

            s_syncing = true;
            try
            {
                bool changed = Apply(asset);
                s_synced.Add(asset.GetInstanceID());
                return changed;
            }
            finally
            {
                s_syncing = false;
            }
        }

        public static string Describe(TimelineClip clip)
        {
            if (!TryGetPeakTimes(clip, out double first, out double second, out double abs0, out double abs1))
                return null;

            return
                $"摇摆峰值 Marker: {abs0:F3}s / {abs1:F3}s（本地 {first:F3}s、{second:F3}s，与组件首次/二次摇摆到位一致）。";
        }

        public static void DrawPeaks(TimelineClip clip, ClipBackgroundRegion region)
        {
            if (!TryGetPeakTimes(clip, out double first, out double second, out _, out _))
                return;

            DrawLine(region, first);
            DrawLine(region, second);
        }

        static void DrawLine(ClipBackgroundRegion region, double localTime)
        {
            double span = region.endTime - region.startTime;
            if (span <= 1e-8d)
                return;
            if (localTime < region.startTime || localTime > region.endTime)
                return;

            Rect pos = region.position;
            float x = pos.xMin + (float)((localTime - region.startTime) / span * pos.width);
            EditorGUI.DrawRect(
                new Rect(x, pos.yMin, 2f, pos.height),
                new Color(1f, 0.72f, 0.05f, 0.95f));
        }

        static bool Apply(TimelineAsset asset)
        {
            var desired = new List<DesiredMarker>(8);
            foreach (TrackAsset track in asset.GetOutputTracks())
            {
                if (track == null)
                    continue;

                foreach (TimelineClip clip in track.GetClips())
                {
                    if (clip?.asset is not SwingFlipClip swing)
                        continue;
                    if (!TryGetPeakTimes(clip, out _, out _, out double abs0, out double abs1))
                        continue;

                    string baseName = string.IsNullOrEmpty(clip.displayName)
                        ? "SwingFlip"
                        : clip.displayName;
                    desired.Add(new DesiredMarker
                    {
                        Source = swing,
                        PeakIndex = 0,
                        Time = abs0,
                        Name = baseName + " 首次摇摆峰值"
                    });
                    desired.Add(new DesiredMarker
                    {
                        Source = swing,
                        PeakIndex = 1,
                        Time = abs1,
                        Name = baseName + " 二次摇摆峰值"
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

            var existing = new List<SwingFlipPeakMarker>();
            foreach (IMarker marker in markerTrack.GetMarkers())
            {
                if (marker is SwingFlipPeakMarker peak)
                    existing.Add(peak);
            }

            var used = new HashSet<SwingFlipPeakMarker>();
            bool changed = false;
            for (int i = 0; i < desired.Count; i++)
            {
                DesiredMarker item = desired[i];
                SwingFlipPeakMarker found = null;
                for (int m = 0; m < existing.Count; m++)
                {
                    SwingFlipPeakMarker candidate = existing[m];
                    if (candidate != null &&
                        candidate.SourceClip == item.Source &&
                        candidate.PeakIndex == item.PeakIndex &&
                        !used.Contains(candidate))
                    {
                        found = candidate;
                        break;
                    }
                }

                if (found == null)
                {
                    found = markerTrack.CreateMarker<SwingFlipPeakMarker>(item.Time);
                    found.SourceClip = item.Source;
                    found.PeakIndex = item.PeakIndex;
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
                SwingFlipPeakMarker marker = existing[i];
                if (marker == null || used.Contains(marker))
                    continue;
                markerTrack.DeleteMarker(marker);
                changed = true;
            }

            if (changed)
                EditorUtility.SetDirty(asset);

            return changed;
        }

        static bool TryGetPeakTimes(
            TimelineClip clip,
            out double localFirst,
            out double localSecond,
            out double absoluteFirst,
            out double absoluteSecond)
        {
            localFirst = 0d;
            localSecond = 0d;
            absoluteFirst = 0d;
            absoluteSecond = 0d;
            if (clip?.asset is not SwingFlipClip swing)
                return false;
            if (!SwingFlipSampler.TryGetPeakLocalTimes(
                    null, swing.Data, clip.duration, out localFirst, out localSecond))
                return false;

            TimelineAsset asset = clip.GetParentTrack()?.timelineAsset;
            absoluteFirst = CargoSwapMarkerSync.SnapToFrame(clip.start + localFirst, asset);
            absoluteSecond = CargoSwapMarkerSync.SnapToFrame(clip.start + localSecond, asset);
            return true;
        }

        struct DesiredMarker
        {
            public PlayableAsset Source;
            public int PeakIndex;
            public double Time;
            public string Name;
        }
    }
}
