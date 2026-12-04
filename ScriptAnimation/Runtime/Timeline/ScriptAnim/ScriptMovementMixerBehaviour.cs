using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 移动轨 Mixer：位移类 Clip 推进位姿后，若存在 Target 属于本 Actor 层级的
    /// WorldRotationLock，再写一次锁定旋转（Lock 本身由专用轨驱动，此处仅防父节点转动带偏）。
    /// </summary>
    public class ScriptMovementMixerBehaviour : ScriptAnimMixerBase
    {
        readonly List<WorldRotationLockUtility.ActorLockSpan> m_lockSpans =
            new List<WorldRotationLockUtility.ActorLockSpan>(4);
        TimelineAsset m_lockTimeline;
        ScriptAnimActor m_lockActor;

        protected override void AfterNoActiveClip(Playable playable, ScriptAnimActor actor, FrameData info)
        {
            // 轨上还没有任何会写位置的 Clip，且接下来是「仅旋转」：不要钉 Home，
            // 否则 Clip 开始前物体已被拉回落点，仅旋转看起来和维持位置一样。
            if (LeavesPositionUntouched())
                return;

            // 首个 Clip 之前：车体/机构回到组件 Home 与行驶默认态，避免任意 seek 残留
            if (actor is ForkliftAnim forklift)
                forklift.ApplyDefaultTravelPose();
            else if (actor is LatentAgvAnim latent)
                latent.ApplyDefaultTravelPose();
            else if (actor is CtuAnim ctu)
                ctu.ApplyDefaultTravelPose();
            else if (actor is ShuttleAnim shuttle)
                shuttle.ApplyDefaultTravelPose();
            else if (actor is StackerAnim stacker)
                stacker.ApplyDefaultTravelPose();
            else if (actor is PathMoveActor rail)
                rail.ApplyHomePose("首 Clip 之前");
        }

        public override void OnGraphStart(Playable playable)
        {
            m_lockTimeline = null;
            m_lockActor = null;
        }

        /// <summary>
        /// 位移后补写：专用轨上的 Lock 可能先于本轨评估；父节点一转，子节点世界旋转会被带偏。
        /// 仅处理 Target 在本 Actor 层级下的 Lock，与 WorldRotationLockAnim 挂在哪无关。
        /// 锁定区间在图重建或换绑定时收集一次。
        /// </summary>
        private void TryApplyWorldRotationLock(ScriptAnimActor actor)
        {
            if (Director == null || actor == null)
                return;

            var timeline = Director.playableAsset as TimelineAsset;
            if (timeline == null)
                return;

            if (m_lockTimeline != timeline || m_lockActor != actor)
            {
                m_lockTimeline = timeline;
                m_lockActor = actor;
                WorldRotationLockUtility.CollectActorLocks(timeline, Director, actor, m_lockSpans);
            }

            double time = Director.time;
            for (int i = 0; i < m_lockSpans.Count; i++)
            {
                WorldRotationLockUtility.ActorLockSpan span = m_lockSpans[i];
                if (span.Anim == null || span.Data == null || !span.Data.Enabled)
                    continue;
                if (time + 1e-9 < span.Start || time >= span.End - 1e-9)
                    continue;

                span.Anim.ApplyWorldRotation(Quaternion.Euler(span.Data.LockEulerAngles));
                return;
            }
        }

        static float TimelineFrameRate(TimelineClip timelineClip)
        {
            return timelineClip != null ? TeleportSampler.ResolveFrameRate(timelineClip) : 60f;
        }

        protected override bool TryProcessInput(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            Type type = input.GetPlayableType();
            if (type == typeof(PathMoveBehaviour))
                return ProcessPathMove(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(DirectMoveBehaviour))
                return ProcessDirectMove(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(RotateBehaviour))
                return ProcessRotate(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(ThreePointTurnBehaviour))
                return ProcessThreePointTurn(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(BezierCornerBehaviour))
                return ProcessBezierCorner(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(BezierDualCornerBehaviour))
                return ProcessBezierDualCorner(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(ReverseUTurnBehaviour))
                return ProcessReverseUTurn(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(TeleportBehaviour))
                return ProcessTeleport(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(ForkliftBehaviour))
                return ProcessForklift(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(LatentAgvBehaviour))
                return ProcessLatentAgv(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(CtuBehaviour))
                return ProcessCtu(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(ShuttleBehaviour))
                return ProcessShuttle(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(StackerBehaviour))
                return ProcessStacker(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(StackerForkBehaviour))
                return ProcessStackerFork(input, actor, info, holdEnd, timelineClip);
            if (type == typeof(CommentBehaviour))
                return false;
            return false;
        }

        private bool ProcessPathMove(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] PathMoveClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<PathMoveBehaviour>)input;
            PathMoveBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            // 开场朝向只取决于前序 Clip，与播放头在本段内的位置无关。
            // 拖动时间轴时 seekOccurred 每帧为真，此处若清缓存会把前序 PathMove 整链重新寻路。
            // 图重建（OnGraphStart）和再次进入 Clip（OnBehaviourPlay）时仍会重解。
            _ = info;
            if (!behaviour.EnsureIncomingResolved(timelineClip, rail, resolver))
                return true;
            PathMoveSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedPoints,
                behaviour.CachedAccum,
                behaviour.CachedTotalLen,
                NormalizedTime(inputPlayable, holdEnd),
                behaviour.IncomingRotation,
                behaviour.CachedPauses,
                behaviour.CachedFaceRotations);
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessDirectMove(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] DirectMoveClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<DirectMoveBehaviour>)input;
            DirectMoveBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.IncomingResolved = false;
            if (!behaviour.EnsureIncomingResolved(timelineClip, rail, resolver))
                return true;
            DirectMoveSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedStart,
                behaviour.CachedEnd,
                NormalizedTime(inputPlayable, holdEnd),
                behaviour.IncomingRotation);
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessRotate(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] RotateClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<RotateBehaviour>)input;
            RotateBehaviour behaviour = inputPlayable.GetBehaviour();
            RotateClipData data = behaviour?.Data;
            if (timelineClip?.asset is RotateClip rotateAsset && rotateAsset.Data != null)
                data = rotateAsset.Data;
            if (behaviour == null || data == null)
                return true;

            float normalized = NormalizedTime(inputPlayable, holdEnd);
            if (!RotateSampler.HoldsPosition(data))
            {
                RotateSampler.Sample(rail, data, normalized);
                TryApplyWorldRotationLock(rail);
                return true;
            }

            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (behaviour.Data == null)
                behaviour.Data = data;
            if (info.seekOccurred)
                behaviour.PositionResolved = false;

            // 维持位置：任意 seek 都钉住开场落点，不读场景当前位置
            if (!behaviour.EnsurePositionResolved(timelineClip, rail, resolver))
                return true;
            RotateSampler.Sample(
                rail,
                data,
                behaviour.CachedPosition,
                normalized);

            TryApplyWorldRotationLock(rail);
            return true;
        }

        /// <summary>
        /// 当前时间还没到任何会写位置的 Clip，且下一支是仅旋转：本轨不拥有位置。
        /// </summary>
        bool LeavesPositionUntouched()
        {
            if (Director == null || Clips == null)
                return false;

            double time = Director.time;
            bool poseOwnerFinished = false;
            TimelineClip next = null;
            for (int i = 0; i < Clips.Length; i++)
            {
                TimelineClip clip = Clips[i];
                if (clip == null || clip.asset is CommentClip)
                    continue;

                if (clip.end <= time + 1e-9)
                {
                    if (!IsRotationOnly(clip))
                        poseOwnerFinished = true;
                    continue;
                }

                if (next == null || clip.start < next.start)
                    next = clip;
            }

            return !poseOwnerFinished && IsRotationOnly(next);
        }

        static bool IsRotationOnly(TimelineClip clip)
        {
            return clip?.asset is RotateClip rotate &&
                   rotate.Data != null &&
                   rotate.Data.PositionMode == RotatePositionMode.RotationOnly;
        }

        private bool ProcessThreePointTurn(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] ThreePointTurnClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<ThreePointTurnBehaviour>)input;
            ThreePointTurnBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.PoseResolved = false;
            if (!behaviour.EnsurePoseResolved(timelineClip, rail, resolver))
                return true;
            ThreePointTurnSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedPlan,
                NormalizedTime(inputPlayable, holdEnd));
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessBezierCorner(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] BezierCornerClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<BezierCornerBehaviour>)input;
            BezierCornerBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null ? Director : null;
            // 开场位姿只取决于前序 Clip 终点。拖动时间轴时 seekOccurred 每帧为真，
            // 这里清缓存会把弯道几何和前序链每帧重建一遍。
            _ = info;
            if (!behaviour.EnsurePoseResolved(timelineClip, rail, resolver))
                return true;
            BezierCornerSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedPlayback,
                NormalizedTime(inputPlayable, holdEnd));
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessBezierDualCorner(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] BezierDualCornerClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<BezierDualCornerBehaviour>)input;
            BezierDualCornerBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null ? Director : null;
            _ = info;
            if (!behaviour.EnsurePoseResolved(timelineClip, rail, resolver))
                return true;
            BezierDualCornerSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedPlayback,
                NormalizedTime(inputPlayable, holdEnd));
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessReverseUTurn(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] ReverseUTurnClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<ReverseUTurnBehaviour>)input;
            ReverseUTurnBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null ? Director : null;
            _ = info;
            if (!behaviour.EnsurePoseResolved(timelineClip, rail, resolver))
                return true;
            ReverseUTurnSampler.Sample(
                rail,
                behaviour.Data,
                behaviour.CachedPlayback,
                NormalizedTime(inputPlayable, holdEnd));
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessTeleport(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var rail = actor as PathMoveActor;
            if (rail == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] TeleportClip 需要绑定 PathMoveActor（或 ForkliftAnim）");
                return true;
            }
            var inputPlayable = (ScriptPlayable<TeleportBehaviour>)input;
            TeleportBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            // Clip 覆盖区间与 hold 终点均每帧写入落点，保证任意 seek 状态唯一
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            Quaternion fallback = ScriptAnimHomeResolver.ResolveTeleportFallbackRotation(
                timelineClip, rail, resolver);
            if (!TeleportSampler.TryResolvePose(
                    behaviour.TargetNode,
                    behaviour.Data,
                    fallback,
                    out Vector3 position,
                    out Quaternion rotation,
                    rail))
            {
                ScriptAnimWarn.Once(
                    rail,
                    $"[Teleport] 未解析目标 target={behaviour.TargetNode} useWorld={behaviour.Data.UseWorldPosition}");
                return true;
            }
            TeleportSampler.Sample(rail, behaviour.Data, position, rotation);
            TryApplyWorldRotationLock(rail);
            return true;
        }

        private bool ProcessForklift(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as ForkliftAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] ForkliftClip 需要绑定 ForkliftAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<ForkliftBehaviour>)input;
            ForkliftBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            if (behaviour.Station == null)
            {
                ScriptAnimWarn.Once(anim, "[Forklift] Station ExposedReference 未解析到 ScriptAnimPoint");
                return true;
            }
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.HomeResolved = false;
            if (!behaviour.EnsureHomeResolved(timelineClip, anim, resolver))
                return true;
            ForkliftSampler.Sample(
                anim,
                behaviour.Data,
                ScriptAnimPointUtility.AsTransform(behaviour.Station),
                behaviour.CachedHomePos,
                behaviour.CachedHomeRot,
                behaviour.CachedRotateMode,
                NormalizedTime(inputPlayable, holdEnd),
                TimelineFrameRate(timelineClip));
            TryApplyWorldRotationLock(anim);
            return true;
        }

        private bool ProcessLatentAgv(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as LatentAgvAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] LatentAgvClip 需要绑定 LatentAgvAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<LatentAgvBehaviour>)input;
            LatentAgvBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            if (behaviour.MovePoint == null)
            {
                ScriptAnimWarn.Once(anim, "[LatentAgv] MovePoint ExposedReference 未解析到 ScriptAnimPoint");
                return true;
            }
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.HomeResolved = false;
            if (!behaviour.EnsureHomeResolved(timelineClip, anim, resolver))
                return true;
            LatentAgvSampler.Sample(
                anim,
                behaviour.Data,
                ScriptAnimPointUtility.AsTransform(behaviour.MovePoint),
                behaviour.CachedHomePos,
                behaviour.CachedHomeRot,
                behaviour.CachedRotateMode,
                NormalizedTime(inputPlayable, holdEnd),
                TimelineFrameRate(timelineClip));
            TryApplyWorldRotationLock(anim);
            return true;
        }

        private bool ProcessCtu(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as CtuAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] CtuClip 需要绑定 CtuAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<CtuBehaviour>)input;
            CtuBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            if (behaviour.Station == null)
            {
                ScriptAnimWarn.Once(anim, "[CTU] Station ExposedReference 未解析到 ScriptAnimPoint");
                return true;
            }
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.HomeResolved = false;
            if (!behaviour.EnsureHomeResolved(timelineClip, anim, resolver))
                return true;
            CtuSampler.Sample(
                anim,
                behaviour.Data,
                ScriptAnimPointUtility.AsTransform(behaviour.Station),
                behaviour.CachedHomePos,
                behaviour.CachedHomeRot,
                behaviour.CachedStartRotateAngle,
                behaviour.CachedStartLiftHeight,
                behaviour.CachedStartClawExtend,
                behaviour.CachedStartPaddleAngle,
                NormalizedTime(inputPlayable, holdEnd));
            return true;
        }

        private bool ProcessShuttle(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as ShuttleAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] ShuttleClip 需要绑定 ShuttleAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<ShuttleBehaviour>)input;
            ShuttleBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            IExposedPropertyTable resolver = Director != null
                ? Director
                : (IExposedPropertyTable)null;
            if (info.seekOccurred)
                behaviour.HomeResolved = false;
            if (!behaviour.EnsureHomeResolved(timelineClip, anim, resolver))
                return true;
            ShuttleSampler.Sample(
                anim,
                behaviour.Data,
                behaviour.CachedHomePos,
                behaviour.CachedHomeRot,
                behaviour.CachedStartClawExtend,
                behaviour.CachedStartClampOffset,
                behaviour.CachedStartPaddleAngle,
                NormalizedTime(inputPlayable, holdEnd));
            return true;
        }

        private bool ProcessStacker(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as StackerAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] StackerClip 需要绑定 StackerAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<StackerBehaviour>)input;
            StackerBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            if (info.seekOccurred)
            {
                behaviour.EndpointsResolved = false;
                behaviour.ResolveFailed = false;
            }
            if (!behaviour.EnsureEndpointsResolved(anim, timelineClip))
                return true;
            StackerSampler.Sample(
                anim,
                behaviour.Data,
                behaviour.CachedStart,
                behaviour.CachedEnd,
                NormalizedTime(inputPlayable, holdEnd));
            return true;
        }

        private bool ProcessStackerFork(
            Playable input, ScriptAnimActor actor, FrameData info, bool holdEnd, TimelineClip timelineClip)
        {
            var anim = actor as StackerAnim;
            if (anim == null)
            {
                ScriptAnimWarn.Once(actor, "[ScriptAnim] StackerForkClip 需要绑定 StackerAnim");
                return true;
            }
            var inputPlayable = (ScriptPlayable<StackerForkBehaviour>)input;
            StackerForkBehaviour behaviour = inputPlayable.GetBehaviour();
            if (behaviour?.Data == null)
                return true;
            if (anim.PrimaryFork == null && anim.SecondaryFork == null)
            {
                ScriptAnimWarn.Once(anim, "[StackerFork] StackerAnim 未绑定一级或二级货叉");
                return true;
            }

            // 货叉 Clip 不改车体；seek 时仍须钉住前序 Stacker 终点或 Home，避免槽位粘滞
            var fallback = StackerSampler.ResolvePreviousClipEnd(anim, timelineClip);
            bool pinned = fallback.HasValue || anim.HasHome;
            if (fallback.HasValue)
                anim.ApplySlotPosition(fallback.Value);
            else if (anim.HasHome)
                anim.ApplyHomePose();

            // 钉好后再锁存货位高度：整段 Clip 都用这个基准。
            // 没有前序 StackerClip 也没有 Home 时升降轴不会被钉住，
            // 若每帧读活的高度，抬升量会被逐帧叠加。
            // 钉位时每帧重新取也无妨（钉位后的值就是货位高度），钉不住时只在开场取一次。
            float normalized = NormalizedTime(inputPlayable, holdEnd);
            if (pinned || info.seekOccurred || normalized <= 1e-4f)
                behaviour.SlotHeightResolved = false;
            float slotHeight = behaviour.EnsureSlotHeight(anim);

            StackerForkSampler.Sample(
                anim,
                behaviour.Data,
                normalized,
                slotHeight,
                TimelineFrameRate(timelineClip));
            return true;
        }
    }
}
