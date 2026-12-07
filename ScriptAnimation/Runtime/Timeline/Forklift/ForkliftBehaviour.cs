using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class ForkliftBehaviour : PlayableBehaviour
    {
        public ForkliftClipData Data = new ForkliftClipData();

        [NonSerialized] public ForkliftClip ClipAsset;
        [NonSerialized] public ScriptAnimPoint Station;

        /// <summary>
        /// 开场 Home 只解析一次并缓存。无前序时用组件 Home；未配置则用 Clip 首次采样时的场景当前位姿。
        /// </summary>
        [NonSerialized] public bool HomeResolved;
        [NonSerialized] public Vector3 CachedHomePos;
        [NonSerialized] public Quaternion CachedHomeRot;
        [NonSerialized] public ForkliftRotateMode CachedRotateMode;

        public override void OnGraphStart(Playable playable)
        {
            HomeResolved = false;
        }

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            // 循环 / 再次进入时重解析前序结束位姿（确定性，不读 Body）
            HomeResolved = false;
        }

        public bool EnsureHomeResolved(
            TimelineClip timelineClip,
            ForkliftAnim anim,
            IExposedPropertyTable resolver)
        {
            if (HomeResolved)
                return true;
            if (anim == null || ClipAsset == null)
                return false;

            var source = ScriptAnimHomeResolver.Resolve(
                timelineClip,
                ClipAsset,
                anim,
                resolver,
                out CachedHomePos,
                out CachedHomeRot,
                out CachedRotateMode,
                out _);

            // 前序存在但解析失败（节点未配 / 引用了不存在的货位）时不能留在原点，
            // 否则车会瞬移到世界原点再开始动作。退回组件 Home 或场景当前位姿。
            if (source == ScriptAnimHomeSource.Failed)
            {
                CachedRotateMode = ForkliftRotateMode.Instant;
                ScriptAnimHomeResolver.ApplyComponentHome(
                    anim,
                    out CachedHomePos,
                    out CachedHomeRot,
                    out _,
                    $"Clip「{timelineClip?.displayName}」前序位姿解析失败");
            }

            HomeResolved = true;
            return true;
        }
    }
}
