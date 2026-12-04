using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 取放 Clip 货物切换时刻（停顿区间中点）。由编辑器按相位维护，不引用货物对象，运行时不发通知。
    /// </summary>
    [HideInMenu]
    public class CargoSwapMarker : Marker
    {
        public PlayableAsset SourceClip;
    }
}
