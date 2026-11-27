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
        {
            localStart = 0d;
            localEnd = 0d;
            if (!IsValid || clipDuration <= 1e-8d)
                return false;

            double scale = clipDuration / ContentDuration;
            localStart = LocalStart * scale;
            localEnd = (LocalStart + Duration) * scale;
            return localEnd > localStart + 1e-8d;
        }
    }

    /// <summary>能给出货物显隐停顿的 Clip。物体仍由别的轨道控制。</summary>
    public interface ICargoSwapSource
    {
        bool TryGetCargoSwapWindow(in DurationResolveContext context, out CargoSwapWindow window);
    }
}
