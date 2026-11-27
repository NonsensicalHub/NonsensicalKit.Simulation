using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// ScriptAnimation 共用 Mixer：权重仲裁、scrub 保持、归一化时间、位姿快照。
    /// Clip 分发见 <see cref="ScriptMovementMixerBehaviour"/>、
    /// <see cref="ScriptDedicatedMixerBehaviour"/>。
    /// </summary>
    public abstract class ScriptAnimMixerBase : PlayableBehaviour
    {
        public PlayableDirector Director;
        public TimelineClip[] Clips;
        public ScriptAnimTrackBase.PostPlaybackState PostPlaybackState =
            ScriptAnimTrackBase.PostPlaybackState.Revert;

        protected ScriptAnimActor BoundActor;
        protected ScriptAnimControlledPose.Snapshot InitialPose;
        protected bool HasInitialPose;

        int[] m_rejectedInputs;
        int m_rejectToken;

        public override void OnPlayableDestroy(Playable playable)
        {
            OnMixerDestroy(playable);
        }

        protected virtual void OnMixerDestroy(Playable playable)
        {
            if (HasInitialPose && BoundActor != null &&
                PostPlaybackState == ScriptAnimTrackBase.PostPlaybackState.Revert)
            {
                InitialPose.Restore();
            }

            OnMixerDestroyAfterPoseRestore(playable);
        }

        protected virtual void OnMixerDestroyAfterPoseRestore(Playable playable) { }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var actor = playerData as ScriptAnimActor;
            if (actor == null)
                return;

            if (BoundActor == null)
            {
                BoundActor = actor;
                InitialPose = ScriptAnimControlledPose.Snapshot.Capture(actor);
                HasInitialPose = true;
            }

            BeforeProcessInputs(playable, actor, info);

            if (TryProcessBestInput(playable, actor, info))
                return;

            if (TryHoldLastFinishedClip(playable, actor, info))
                return;

            AfterNoActiveClip(playable, actor, info);
        }

        protected virtual void BeforeProcessInputs(Playable playable, ScriptAnimActor actor, FrameData info) { }

        protected virtual void AfterNoActiveClip(Playable playable, ScriptAnimActor actor, FrameData info) { }

        protected bool TryProcessBestInput(Playable playable, ScriptAnimActor actor, FrameData info)
        {
            int inputCount = playable.GetInputCount();
            if (m_rejectedInputs == null || m_rejectedInputs.Length < inputCount)
                m_rejectedInputs = new int[Mathf.Max(inputCount, 4)];

            m_rejectToken++;
            if (m_rejectToken == 0)
            {
                Array.Clear(m_rejectedInputs, 0, m_rejectedInputs.Length);
                m_rejectToken = 1;
            }

            // 注释不参与仲裁。权重相同取开场更晚的片段，避免交叠时前面的片段挡住后面的动作。
            // 选中的输入若表示“不驱动”（例如关掉的锁定），继续看下一个，不能把这一帧丢掉。
            for (int attempt = 0; attempt < inputCount; attempt++)
            {
                int bestIndex = -1;
                float bestWeight = 0.001f;
                double bestStart = double.NegativeInfinity;

                for (int i = 0; i < inputCount; i++)
                {
                    if (m_rejectedInputs[i] == m_rejectToken)
                        continue;

                    TimelineClip clip = ClipAt(i);
                    if (clip != null && clip.asset is CommentClip)
                        continue;

                    float weight = playable.GetInputWeight(i);
                    if (weight <= 0.001f)
                        continue;

                    double start = clip != null ? clip.start : i;
                    if (bestIndex >= 0)
                    {
                        if (weight < bestWeight - 1e-5f)
                            continue;
                        if (weight <= bestWeight + 1e-5f && start < bestStart)
                            continue;
                    }

                    bestWeight = weight;
                    bestStart = start;
                    bestIndex = i;
                }

                if (bestIndex < 0)
                    return false;

                if (TryProcessInput(
                        playable.GetInput(bestIndex), actor, info, holdEnd: false, ClipAt(bestIndex)))
                    return true;

                m_rejectedInputs[bestIndex] = m_rejectToken;
            }

            return false;
        }

        protected bool TryHoldLastFinishedClip(Playable playable, ScriptAnimActor actor, FrameData info)
        {
            if (Director == null || Clips == null)
                return false;

            double time = Director.time;
            int best = -1;
            double bestEnd = double.NegativeInfinity;
            int count = Mathf.Min(Clips.Length, playable.GetInputCount());

            for (int i = 0; i < count; i++)
            {
                TimelineClip clip = Clips[i];
                if (clip == null)
                    continue;

                if (clip.asset is CommentClip)
                    continue;

                if (clip.end > time + 1e-9)
                    continue;

                if (clip.end < bestEnd - 1e-9)
                    continue;

                if (clip.end > bestEnd + 1e-9 ||
                    best < 0 ||
                    clip.start >= Clips[best].start)
                {
                    bestEnd = clip.end;
                    best = i;
                }
            }

            if (best < 0)
                return false;

            return TryProcessInput(
                playable.GetInput(best), actor, info, holdEnd: true, ClipAt(best));
        }

        protected TimelineClip ClipAt(int index)
        {
            if (Clips == null || index < 0 || index >= Clips.Length)
                return null;
            return Clips[index];
        }

        protected TimelineClip FindTimelineClip(PlayableAsset asset)
        {
            if (Clips == null || asset == null)
                return null;

            for (int i = 0; i < Clips.Length; i++)
            {
                if (Clips[i] != null && Clips[i].asset == asset)
                    return Clips[i];
            }

            return null;
        }

        protected abstract bool TryProcessInput(
            Playable input,
            ScriptAnimActor actor,
            FrameData info,
            bool holdEnd,
            TimelineClip timelineClip);

        protected static float NormalizedTime(Playable inputPlayable, bool holdEnd)
        {
            if (holdEnd)
                return 1f;

            double duration = inputPlayable.GetDuration();
            double time = inputPlayable.GetTime();
            if (duration > 1e-6 && !double.IsInfinity(duration) && !double.IsNaN(duration))
                return Mathf.Clamp01((float)(time / duration));
            return 1f;
        }

        /// <summary>
        /// 片段内容进度。与 <see cref="TimelineClip.ToLocalTime"/> 一致：
        /// 时间轴局部时间乘速度倍率，再加上 Clip In。分母是片段在时间轴上的时长，
        /// 因此 2 倍速会在片段一半处走到结尾。
        /// </summary>
        public static float ClipNormalizedTime(
            double timelineLocal,
            double clipDuration,
            double timeScale,
            double clipIn)
        {
            if (clipDuration <= 1e-6 || double.IsNaN(clipDuration) || double.IsInfinity(clipDuration))
                return 1f;

            if (timeScale < 1e-8 || double.IsNaN(timeScale) || double.IsInfinity(timeScale))
                timeScale = 1d;

            if (timelineLocal < 0d)
                timelineLocal = 0d;

            double content = timelineLocal * timeScale + clipIn;
            return Mathf.Clamp01((float)(content / clipDuration));
        }

        protected float NormalizedClipTime(
            TimelineClip clip,
            Playable inputPlayable,
            bool holdEnd)
        {
            if (holdEnd)
                return 1f;

            if (clip != null && Director != null && clip.duration > 1e-6)
            {
                return ClipNormalizedTime(
                    Director.time - clip.start,
                    clip.duration,
                    clip.timeScale,
                    clip.clipIn);
            }

            return NormalizedTime(inputPlayable, holdEnd);
        }
    }
}
