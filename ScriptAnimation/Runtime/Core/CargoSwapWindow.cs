using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 取放 Clip 内货物显隐停顿，时间相对 Clip 内容时长（速度估算），不是 Timeline 上的秒。
    /// 播放按归一化进度拉伸；Timeline 上的位置要用 <see cref="TryGetLocalRange"/>。
    /// </summary>
    public struct CargoSwapWindow
    {
        public float LocalStart;
        public float Duration;
        public float ContentDuration;

        public bool IsValid => Duration > 1e-5f && ContentDuration > 1e-5f;

        /// <summary>停顿在 Clip 本地时间轴上的区间（已按 Clip 时长相对内容时长拉伸）。</summary>
        public bool TryGetLocalRange(double clipDuration, out double localStart, out double localEnd)
            => TryGetLocalRange(clipDuration, 1d, 0d, out localStart, out localEnd);

        public bool TryGetLocalRange(
            double clipDuration,
            double timeScale,
            double clipIn,
            out double localStart,
            out double localEnd)
        {
            localStart = 0d;
            localEnd = 0d;
            if (!IsValid || clipDuration <= 1e-8d)
                return false;

            double scale = clipDuration / ContentDuration;
            double speed = timeScale > 1e-8d ? timeScale : 1d;
            double startOffset = clipIn > 0d ? clipIn : 0d;
            localStart = (LocalStart * scale - startOffset) / speed;
            localEnd = ((LocalStart + Duration) * scale - startOffset) / speed;
            return localEnd > localStart + 1e-8d;
        }

        /// <summary>
        /// 换算到 Timeline 上的片段局部时间（不含 clip.start）。
        /// 播放进度是 (timelineLocal * timeScale + clipIn) / clip.duration，
        /// 所以这里必须反解 timeScale 与 Clip In，否则倍速 / 裁剪后 Marker 会漂到动作后段。
        /// </summary>
        public bool TryGetLocalRange(TimelineClip clip, out double localStart, out double localEnd)
        {
            localStart = 0d;
            localEnd = 0d;
            if (clip == null)
                return false;

            return TryGetLocalRange(
                clip.duration, clip.timeScale, clip.clipIn, out localStart, out localEnd);
        }
    }

    /// <summary>能给出货物显隐停顿的 Clip。物体仍由别的轨道控制。</summary>
    public interface ICargoSwapSource
    {
        bool TryGetCargoSwapWindow(in DurationResolveContext context, out CargoSwapWindow window);
    }
}
