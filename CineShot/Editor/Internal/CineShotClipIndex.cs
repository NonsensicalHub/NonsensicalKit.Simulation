using System.Collections.Generic;
using CineShot.Core;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CineShot.Editor
{
    /// <summary>
    /// 当前 Timeline 上 CineShot 片段的按开拍时间索引。
    /// 同一编辑器节拍内只建一次，避免 Scene/Timeline 热路径反复 GetClips。
    /// </summary>
    public static class CineShotClipIndex
    {
        static readonly StartComparer s_StartComparer = new StartComparer();
        static TimelineAsset s_Asset;
        static int s_Tick = -1;
        static int s_BuiltTick = -2;
        static TimelineClip[] s_Clips = new TimelineClip[64];
        static double[] s_Starts = new double[64];
        static double[] s_Ends = new double[64];
        static int s_Count;

        sealed class StartComparer : IComparer<TimelineClip>
        {
            public int Compare(TimelineClip a, TimelineClip b)
            {
                if (ReferenceEquals(a, b))
                    return 0;
                if (a == null)
                    return 1;
                if (b == null)
                    return -1;
                int cmp = a.start.CompareTo(b.start);
                if (cmp != 0)
                    return cmp;
                return a.end.CompareTo(b.end);
            }
        }

        public static void NextTick()
        {
            s_Tick++;
        }

        public static void Invalidate()
        {
            s_Asset = null;
            s_Count = 0;
            s_BuiltTick = -2;
        }

        /// <summary>
        /// 开拍时间已排序。返回覆盖 time 且开拍最晚的下标；没有则 -1。
        /// </summary>
        public static int FindCovering(double time, double[] starts, double[] ends, int count)
        {
            if (starts == null || ends == null || count <= 0)
                return -1;
            int lo = 0;
            int hi = count - 1;
            int last = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (starts[mid] <= time)
                {
                    last = mid;
                    lo = mid + 1;
                }
                else
                    hi = mid - 1;
            }
            for (int i = last; i >= 0; i--)
            {
                if (time >= starts[i] && time < ends[i])
                    return i;
            }
            return -1;
        }

        /// <summary>开拍严格早于 currentStart 的最后一条。</summary>
        public static int FindPrevious(double currentStart, double[] starts, int count)
        {
            if (starts == null || count <= 0)
                return -1;
            int lo = 0;
            int hi = count - 1;
            int last = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (starts[mid] < currentStart)
                {
                    last = mid;
                    lo = mid + 1;
                }
                else
                    hi = mid - 1;
            }
            return last;
        }

        public static TimelineClip AtTime(PlayableDirector director, double time)
        {
            if (!Ensure(director))
                return null;
            int i = FindCovering(time, s_Starts, s_Ends, s_Count);
            return i >= 0 ? s_Clips[i] : null;
        }

        public static TimelineClip Previous(PlayableDirector director, TimelineClip current)
        {
            if (current == null || !Ensure(director))
                return null;
            int i = FindPrevious(current.start, s_Starts, s_Count);
            if (i < 0)
                return null;
            if (s_Clips[i] == current)
            {
                i = FindPrevious(current.start, s_Starts, i);
                if (i < 0)
                    return null;
            }
            return s_Clips[i];
        }

        public static TimelineClip Last(PlayableDirector director)
        {
            if (!Ensure(director) || s_Count <= 0)
                return null;
            int best = 0;
            for (int i = 1; i < s_Count; i++)
            {
                double endDelta = s_Ends[i] - s_Ends[best];
                if (endDelta > 1e-8d || (endDelta > -1e-8d && s_Starts[i] >= s_Starts[best]))
                    best = i;
            }
            return s_Clips[best];
        }

        static bool Ensure(PlayableDirector director)
        {
            var asset = director != null ? director.playableAsset as TimelineAsset : null;
            if (asset == null)
            {
                s_Count = 0;
                return false;
            }
            if (s_Asset == asset && s_BuiltTick == s_Tick)
                return true;
            Rebuild(asset);
            s_Asset = asset;
            s_BuiltTick = s_Tick;
            return true;
        }

        static void Rebuild(TimelineAsset timeline)
        {
            int count = 0;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is CineShotTrack))
                    continue;
                foreach (var clip in track.GetClips())
                {
                    if (clip == null || !(clip.asset is CineShotClip))
                        continue;
                    if (count >= s_Clips.Length)
                        Grow();
                    s_Clips[count] = clip;
                    count++;
                }
            }
            s_Count = count;
            if (count > 1)
                System.Array.Sort(s_Clips, 0, count, s_StartComparer);
            for (int i = 0; i < count; i++)
            {
                s_Starts[i] = s_Clips[i].start;
                s_Ends[i] = s_Clips[i].end;
            }
        }

        static void Grow()
        {
            int next = s_Clips.Length * 2;
            System.Array.Resize(ref s_Clips, next);
            System.Array.Resize(ref s_Starts, next);
            System.Array.Resize(ref s_Ends, next);
        }
    }
}
