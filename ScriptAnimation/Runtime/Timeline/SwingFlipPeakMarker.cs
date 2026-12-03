using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 摇摆翻转两次到达峰值的时间点。由编辑器按相位维护，运行时不发通知。
    /// PeakIndex：0 首次摇摆到位，1 二次摇摆到位。
    /// </summary>
    [HideInMenu]
    public class SwingFlipPeakMarker : Marker
    {
        public PlayableAsset SourceClip;
        public int PeakIndex;
    }
}
