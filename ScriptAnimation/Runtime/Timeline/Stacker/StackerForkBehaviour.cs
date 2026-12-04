using System;
using UnityEngine.Playables;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class StackerForkBehaviour : PlayableBehaviour
    {
        public StackerForkClipData Data = new StackerForkClipData();

        [NonSerialized] public StackerForkClip ClipAsset;

        /// <summary>
        /// 货位高度基准（升降轴起始高度）只在 Clip 开场锁存一次。
        /// 采样若每帧读活的升降轴位置，抬升量会被逐帧叠加（没有前序 StackerClip 钉位时尤其明显）。
        /// Mixer 在有前序 / Home 时每帧都会钉位，钉位后重新锁存的值仍然正确。
        /// </summary>
        [NonSerialized] public bool SlotHeightResolved;
        [NonSerialized] public float CachedSlotHeight;

        public override void OnGraphStart(Playable playable)
        {
            SlotHeightResolved = false;
        }

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            SlotHeightResolved = false;
        }

        /// <summary>取开场货位高度：未锁存时读当前升降轴位置并缓存，之后整段 Clip 都用它。</summary>
        public float EnsureSlotHeight(StackerAnim anim)
        {
            if (!SlotHeightResolved)
            {
                CachedSlotHeight = anim != null ? anim.CurrentLiftHeight : 0f;
                SlotHeightResolved = true;
            }

            return CachedSlotHeight;
        }
    }
}
