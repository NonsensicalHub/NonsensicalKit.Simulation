using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEditor.Timeline.Actions;
using UnityEngine;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    [MenuEntry("对齐到货物切换", MenuPriority.CustomClipActionSection.customClipAction)]
    class AlignToCargoSwapAction : ClipAction
    {
        public override ActionValidity Validate(IEnumerable<TimelineClip> clips)
        {
            return CargoSwapAlign.CanAlign(clips)
                ? ActionValidity.Valid
                : ActionValidity.NotApplicable;
        }

        public override bool Execute(IEnumerable<TimelineClip> clips)
        {
            return CargoSwapAlign.Align(clips);
        }
    }

    static class CargoSwapAlign
    {
        [MenuItem("Tools/ScriptAnimation/将选中片段对齐到货物切换", false, 110)]
        public static void AlignSelectedMenu()
        {
            if (!Align(TimelineEditor.selectedClips))
                Debug.LogWarning("[ScriptAnim] 没有可对齐的片段。请选中 Activation 片段；若未同时选中取放 Clip，则对齐到离它们最近的货物切换 Marker。");
        }

        [MenuItem("Tools/ScriptAnimation/将选中片段对齐到货物切换", true, 110)]
        public static bool AlignSelectedMenuValidate()
        {
            return TimelineEditor.inspectedAsset != null && CargoSwapAlign.CanAlign(TimelineEditor.selectedClips);
        }

        public static bool CanAlign(IEnumerable<TimelineClip> clips)
        {
            if (clips == null)
                return false;

            List<TimelineClip> list = clips.Where(c => c != null).ToList();
            if (list.Count == 0)
                return false;

            return TryResolve(list, sync: false, out _, out List<TimelineClip> targets) && targets.Count > 0;
        }

        public static bool Align(IEnumerable<TimelineClip> clips)
        {
            if (clips == null)
                return false;

            List<TimelineClip> list = clips.Where(c => c != null).ToList();
            if (list.Count == 0 || !TryResolve(list, sync: true, out double time, out List<TimelineClip> targets))
                return false;
            if (targets.Count == 0)
                return false;

            for (int i = 0; i < targets.Count; i++)
            {
                TimelineClip clip = targets[i];
                TrackAsset track = clip.GetParentTrack();
                if (track == null)
                    continue;

                Undo.RecordObject(track, "Align To Cargo Swap");
                clip.start = Math.Max(0d, time);
                EditorUtility.SetDirty(track);
            }

            TimelineEditor.Refresh(RefreshReason.ContentsModified);
            return true;
        }

        /// <summary>
        /// 把当前选中的显隐片段对齐到指定取放 Clip 的货物切换时刻。
        /// 选中项里的取放 Clip 自己不会被挪动。
        /// </summary>
        public static bool AlignSelectedToSource(TimelineClip source)
        {
            if (source?.asset is not ICargoSwapSource)
                return false;

            var targets = new List<TimelineClip>();
            TimelineClip[] selected = TimelineEditor.selectedClips;
            if (selected != null)
            {
                for (int i = 0; i < selected.Length; i++)
                {
                    TimelineClip clip = selected[i];
                    if (clip == null || clip == source || clip.asset is ICargoSwapSource)
                        continue;
                    TrackAsset track = clip.GetParentTrack();
                    if (track != null && track.lockedInHierarchy)
                        continue;
                    targets.Add(clip);
                }
            }

            if (targets.Count == 0)
                return false;

            TimelineAsset asset = source.GetParentTrack()?.timelineAsset;
            if (asset == null)
                return false;

            CargoSwapMarkerSync.SyncTimeline(asset);
            if (!CargoSwapMarkerSync.TryGetLocalRange(source, out _, out _, out double time))
                return false;

            for (int i = 0; i < targets.Count; i++)
            {
                TimelineClip clip = targets[i];
                TrackAsset track = clip.GetParentTrack();
                if (track == null)
                    continue;

                Undo.RecordObject(track, "Align To Cargo Swap");
                clip.start = Math.Max(0d, time);
                EditorUtility.SetDirty(track);
            }

            TimelineEditor.Refresh(RefreshReason.ContentsModified);
            return true;
        }

        static bool TryResolve(
            List<TimelineClip> selected,
            bool sync,
            out double time,
            out List<TimelineClip> targets)
        {
            time = 0d;
            targets = new List<TimelineClip>();
            TimelineAsset asset = selected[0].GetParentTrack()?.timelineAsset;
            if (asset == null)
                return false;

            if (sync)
                CargoSwapMarkerSync.SyncTimeline(asset);

            var sources = new List<TimelineClip>();
            for (int i = 0; i < selected.Count; i++)
            {
                if (selected[i].asset is ICargoSwapSource)
                    sources.Add(selected[i]);
            }

            TimelineClip anchor = null;
            if (sources.Count == 1)
            {
                anchor = sources[0];
            }
            else if (sources.Count > 1)
            {
                double hint = EarliestStart(selected, sources);
                double best = double.MaxValue;
                for (int i = 0; i < sources.Count; i++)
                {
                    double dist = Math.Abs(sources[i].start - hint);
                    if (dist < best)
                    {
                        best = dist;
                        anchor = sources[i];
                    }
                }
            }

            if (anchor != null)
            {
                if (!CargoSwapMarkerSync.TryGetLocalRange(anchor, out _, out _, out time))
                    return false;
            }
            else if (!TryNearestMarkerTime(asset, EarliestStart(selected, null), out time))
            {
                return false;
            }

            for (int i = 0; i < selected.Count; i++)
            {
                if (selected[i].asset is ICargoSwapSource)
                    continue;
                TrackAsset track = selected[i].GetParentTrack();
                if (track != null && track.lockedInHierarchy)
                    continue;
                targets.Add(selected[i]);
            }

            return true;
        }

        static double EarliestStart(List<TimelineClip> selected, List<TimelineClip> exclude)
        {
            double best = double.MaxValue;
            bool any = false;
            for (int i = 0; i < selected.Count; i++)
            {
                if (exclude != null && exclude.Contains(selected[i]))
                    continue;
                any = true;
                if (selected[i].start < best)
                    best = selected[i].start;
            }

            if (!any)
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    if (selected[i].start < best)
                        best = selected[i].start;
                }
            }

            return best;
        }

        static bool TryNearestMarkerTime(TimelineAsset asset, double hint, out double time)
        {
            time = 0d;
            MarkerTrack markerTrack = asset.markerTrack;
            if (markerTrack == null)
                return false;

            bool found = false;
            double best = double.MaxValue;
            foreach (IMarker marker in markerTrack.GetMarkers())
            {
                if (marker is not CargoSwapMarker)
                    continue;

                double dist = Math.Abs(marker.time - hint);
                if (dist < best)
                {
                    best = dist;
                    time = marker.time;
                    found = true;
                }
            }

            return found;
        }
    }
}
