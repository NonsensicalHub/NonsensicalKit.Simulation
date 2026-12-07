using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class ShuttleBehaviour : PlayableBehaviour
    {
        public ShuttleClipData Data = new ShuttleClipData();

        [NonSerialized] public ShuttleClip ClipAsset;

        /// <summary>
        /// 开场车体位姿与机构状态只解析一次并缓存。
        /// 无前序时车体用组件 Home（未配置则用 Clip 首次采样时的场景当前位姿）；机构默认按本 Clip 模式（取=松开、放=夹持）。
        /// </summary>
        [NonSerialized] public bool HomeResolved;
        [NonSerialized] public Vector3 CachedHomePos;
        [NonSerialized] public Quaternion CachedHomeRot;
        [NonSerialized] public float CachedStartClawExtend;
        [NonSerialized] public float CachedStartClampOffset;
        [NonSerialized] public float CachedStartPaddleAngle;

        public override void OnGraphStart(Playable playable)
        {
            HomeResolved = false;
        }

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            HomeResolved = false;
        }

        public bool EnsureHomeResolved(
            TimelineClip timelineClip,
            ShuttleAnim anim,
            IExposedPropertyTable resolver)
        {
            if (HomeResolved)
                return true;
            if (anim == null || ClipAsset == null || Data == null)
                return false;

            var source = ScriptAnimHomeResolver.ResolveShuttleBodyHome(
                timelineClip,
                ClipAsset,
                anim,
                resolver,
                out CachedHomePos,
                out CachedHomeRot,
                out _);

            // 前序解析失败时不要用原点开场（会瞬移），退回组件 Home 或场景当前位姿。
            if (source == ScriptAnimHomeSource.Failed)
            {
                ScriptAnimHomeResolver.ApplyComponentHome(
                    anim,
                    out CachedHomePos,
                    out CachedHomeRot,
                    out _,
                    $"Clip「{timelineClip?.displayName}」前序位姿解析失败");
            }

            ScriptAnimHomeResolver.ResolveShuttleMechanismStart(
                timelineClip,
                ClipAsset,
                anim,
                out CachedStartClawExtend,
                out CachedStartClampOffset,
                out CachedStartPaddleAngle);

            HomeResolved = true;
            return true;
        }
    }
}
