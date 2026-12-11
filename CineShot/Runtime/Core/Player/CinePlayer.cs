using System;
using UnityEngine;
using UnityEngine.Playables;

namespace CineShot.Core
{
    public enum CineState
    {
        Idle = 0,
        Playing = 1,
        BlendingOut = 2,
        PausedResumable = 3,
        Released = 4,
        BlendingIn = 5,
        Holding = 6
    }

    public sealed class CinePlayer
    {
        const float DefaultBlend = 0.35f;

        readonly ICameraOutput m_FixedOutput;
        readonly PlayableDirector m_Director;
        readonly CineShotRig m_Rig;
        CineState m_State = CineState.Idle;
        double m_ResumePoint;
        bool m_HasResume;
        bool m_KeepDirectorPlaying;
        bool m_IgnoreDirectorEvents;
        PlayableDirector m_ActiveDirector;
        ShotAsset m_CurrentShot;

        public event Action<ShotAsset, ShotAsset> OnShotChanged;
        public event Action<float> OnInterrupted;
        public event Action<ShotAsset> OnFinished;

        public CineState State { get { return m_State; } }
        public ShotAsset CurrentShot { get { return m_CurrentShot; } }
        public bool HasResume { get { return m_HasResume; } }
        public double ResumePoint { get { return m_ResumePoint; } }
        public PlayableDirector ActiveDirector
        {
            get { return m_ActiveDirector != null ? m_ActiveDirector : m_Director; }
        }

        /// <summary>输出随 Rig 走（Rig 重建适配器后仍有效）。</summary>
        public CinePlayer(PlayableDirector director, CineShotRig rig)
        {
            m_Director = director;
            m_Rig = rig;
        }

        /// <summary>不依赖 Rig 的输出，测试或自定义输出用。</summary>
        public CinePlayer(ICameraOutput output, PlayableDirector director, CineShotRig rig)
            : this(director, rig)
        {
            m_FixedOutput = output;
        }

        ICameraOutput Output
        {
            get
            {
                if (m_FixedOutput != null)
                    return m_FixedOutput;
                return m_Rig != null ? m_Rig.Output : NullCameraOutput.Instance;
            }
        }

        /// <summary>从 startTime 开播。任何状态都可调用，会丢弃续播点；要接着打断处播用 <see cref="Resume"/>。</summary>
        public bool Play(ShotAsset shot, double startTime)
        {
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            m_IgnoreDirectorEvents = true;
            EnterPlaying(shot, startTime, false);
            m_IgnoreDirectorEvents = false;
            return true;
        }

        public void Stop(bool immediate)
        {
            if (m_State == CineState.Idle)
                return;
            if (!immediate)
            {
                m_KeepDirectorPlaying = false;
                BeginBlend(m_State == CineState.Playing || m_State == CineState.Holding ? DefaultBlend : 0f, false, true);
                return;
            }
            EnterIdle(true);
        }

        /// <summary>关掉运镜并暂停导演，记住当前位置。续播从打断点开始。</summary>
        public bool Interrupt(float blendSeconds)
        {
            if (m_State == CineState.Idle)
                return false;
            if (m_State == CineState.Released)
            {
                PlayableDirector dir = ActiveDirector;
                if (dir != null)
                {
                    SaveResumePoint(dir.time);
                    m_IgnoreDirectorEvents = true;
                    dir.Pause();
                    m_IgnoreDirectorEvents = false;
                }
                m_KeepDirectorPlaying = false;
                RaiseInterrupted(blendSeconds);
                m_State = CineState.PausedResumable;
                return true;
            }
            if (m_State == CineState.PausedResumable)
                return true;
            if (m_State == CineState.Playing || m_State == CineState.Holding || m_State == CineState.BlendingIn)
            {
                PlayableDirector dir = ActiveDirector;
                if (dir != null)
                {
                    SaveResumePoint(dir.time);
                    m_IgnoreDirectorEvents = true;
                    if (dir.state == PlayState.Playing)
                        dir.Pause();
                    m_IgnoreDirectorEvents = false;
                }
                RaiseInterrupted(blendSeconds);
            }
            m_KeepDirectorPlaying = false;
            BeginBlend(blendSeconds, true, true);
            return true;
        }

        /// <summary>关掉运镜相机但导演继续走。续播跟当时的播放头，不闪回打断点。</summary>
        public bool Release(float blendSeconds)
        {
            if (m_State == CineState.Idle)
                return false;
            if (m_State == CineState.Released)
                return true;
            if (m_State == CineState.PausedResumable)
                return false;
            if (m_State == CineState.Playing || m_State == CineState.BlendingIn)
                RaiseInterrupted(blendSeconds);
            bool holdEnded = m_State == CineState.Holding;
            m_KeepDirectorPlaying = !holdEnded;
            BeginBlend(blendSeconds, m_KeepDirectorPlaying, false);
            return true;
        }

        /// <summary>再启用运镜相机。打断过则从打断点播；<see cref="Release"/> 过则跟当前播放头。</summary>
        public bool Resume(float blendSeconds = -1f)
        {
            if (m_State == CineState.Released)
            {
                BeginBlendIn(blendSeconds, false);
                return true;
            }
            if (m_State != CineState.PausedResumable || !m_HasResume)
                return false;
            BeginBlendIn(blendSeconds, true);
            return true;
        }

        public void SaveResumePoint(double directorTime)
        {
            m_ResumePoint = directorTime;
            m_HasResume = true;
        }

        /// <summary>PlayableDirector.played：不改 time、不再 Play。启用运镜相机。</summary>
        public void NotifyPlayed(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            SetFollowedDirector(director);
            TakeOverLive();
        }

        /// <summary>
        /// PlayableDirector.paused：播放头还在 CineShot 片段上才定格运镜。
        /// 片尾 Hold / 片段已结束：立刻关掉运镜相机，不定格最后一帧。
        /// </summary>
        public void NotifyPaused(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            if (m_State != CineState.Playing && m_State != CineState.Holding && m_State != CineState.BlendingIn)
                return;
            if (m_ActiveDirector != null && director != m_ActiveDirector)
                return;
            SetFollowedDirector(director);
            if (DirectorReachedEnd(director) || (m_Rig != null && m_Rig.LiveFrameEmpty))
            {
                RelinquishCamera();
                return;
            }
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(true);
            m_State = CineState.Holding;
        }

        /// <summary>
        /// Stop / 播完 / 导演被关掉：立刻关掉运镜虚拟相机。
        /// </summary>
        public void NotifyStopped(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            if (m_State == CineState.Idle)
                return;
            if (m_ActiveDirector != null && director != m_ActiveDirector)
                return;
            RelinquishCamera();
        }

        /// <summary>播放器或导演被隐藏：立刻关掉运镜。不改 Timeline 上的 CinemachineTrack 绑定。</summary>
        public void NotifyHidden()
        {
            if (m_State == CineState.Idle)
                return;
            RelinquishCamera();
        }

        public void Tick(float dt)
        {
            SyncControllingToLiveClips();

            if (m_State == CineState.Playing || m_State == CineState.Released || m_State == CineState.BlendingIn
                || (m_State == CineState.BlendingOut && m_KeepDirectorPlaying))
            {
                if (m_Rig != null)
                {
                    var active = m_Rig.ActiveShot;
                    if (active != m_CurrentShot)
                    {
                        var old = m_CurrentShot;
                        m_CurrentShot = active;
                        RaiseShotChanged(old, m_CurrentShot);
                    }
                }
            }

            if (m_State == CineState.BlendingOut)
                TickBlendOut(dt);
            else if (m_State == CineState.BlendingIn)
                TickBlendIn(dt);
        }

        /// <summary>
        /// 播放中但没有活跃 CineShot 片段：关掉运镜输出，避免锁在最后一帧。
        /// </summary>
        void SyncControllingToLiveClips()
        {
            if (m_Rig == null || !m_Rig.HasLiveFrame)
                return;
            if (m_State == CineState.Holding && m_Rig.LiveClipCount <= 0)
            {
                RelinquishCamera();
                return;
            }
            if (m_State != CineState.Playing)
                return;
            if (m_Rig.LiveClipCount <= 0)
                Output.SetControlling(false);
            else if (!m_Rig.OutputSuppressed)
                Output.SetControlling(true);
        }

        static bool DirectorReachedEnd(PlayableDirector director)
        {
            if (director == null)
                return false;
            if (director.extrapolationMode == DirectorWrapMode.Loop)
                return false;
            double duration = director.duration;
            if (double.IsInfinity(duration) || duration <= 1e-8)
                return director.time <= 1e-8;
            return director.time >= duration - 1e-5;
        }

        void SetFollowedDirector(PlayableDirector director)
        {
            m_ActiveDirector = director;
            if (m_Rig != null)
                m_Rig.SetActiveDirector(director);
        }

        void TakeOverLive()
        {
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(true);
            m_State = CineState.Playing;
        }

        void EnterPlaying(ShotAsset shot, double time, bool suppressOutput)
        {
            var old = m_CurrentShot;
            if (shot != null)
                m_CurrentShot = shot;
            SetFollowedDirector(m_Director);
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(suppressOutput);
            if (!suppressOutput)
                Output.SetControlling(true);
            if (m_Director != null)
            {
                m_Director.time = time;
                m_Director.Evaluate();
                m_Director.Play();
            }
            m_State = CineState.Playing;
            RaiseShotChanged(old, m_CurrentShot);
        }

        /// <summary>
        /// 关掉运镜虚拟相机。不改优先级，不在输出相机上插值位姿。
        /// <paramref name="seconds"/> 保留兼容，不再驱动交权。
        /// </summary>
        void BeginBlend(float seconds, bool keepResume, bool pauseDirector)
        {
            if (!keepResume)
                m_HasResume = false;
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            PlayableDirector dir = ActiveDirector;
            if (pauseDirector && dir != null && dir.state == PlayState.Playing)
            {
                m_IgnoreDirectorEvents = true;
                dir.Pause();
                m_IgnoreDirectorEvents = false;
            }
            Output.SetControlling(false);
            if (m_KeepDirectorPlaying)
                m_State = CineState.Released;
            else if (m_HasResume)
                m_State = CineState.PausedResumable;
            else
                EnterIdle(true);
        }

        /// <summary>
        /// 启用运镜虚拟相机。不改优先级。
        /// </summary>
        void BeginBlendIn(float seconds, bool rewindToResume)
        {
            PlayableDirector dir = ActiveDirector;
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(true);
            if (rewindToResume && dir != null)
            {
                m_IgnoreDirectorEvents = true;
                dir.time = m_ResumePoint;
                dir.Evaluate();
                dir.Play();
                m_IgnoreDirectorEvents = false;
            }
            m_KeepDirectorPlaying = false;
            m_State = CineState.Playing;
        }

        void TickBlendOut(float dt)
        {
            Output.SetControlling(false);
            if (m_KeepDirectorPlaying)
            {
                m_State = CineState.Released;
                return;
            }
            if (m_HasResume)
            {
                m_State = CineState.PausedResumable;
                return;
            }
            EnterIdle(true);
        }

        void TickBlendIn(float dt)
        {
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(true);
            m_KeepDirectorPlaying = false;
            m_State = CineState.Playing;
        }

        void EnterIdle(bool stopDirector)
        {
            if (stopDirector)
            {
                PlayableDirector dir = ActiveDirector;
                if (dir != null)
                {
                    m_IgnoreDirectorEvents = true;
                    dir.Stop();
                    m_IgnoreDirectorEvents = false;
                }
            }
            RelinquishCamera();
        }

        /// <summary>立刻关掉运镜输出。不改 Timeline 绑定，不 RebuildGraph。</summary>
        void RelinquishCamera()
        {
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(false);
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            if (m_Rig != null)
                m_Rig.SetActiveDirector(null);
            m_ActiveDirector = null;
            RaiseFinished();
            m_State = CineState.Idle;
        }

        void RaiseShotChanged(ShotAsset oldShot, ShotAsset newShot)
        {
            var handlers = OnShotChanged;
            if (handlers == null) return;
            foreach (Action<ShotAsset, ShotAsset> h in handlers.GetInvocationList())
            {
                try { h(oldShot, newShot); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        void RaiseInterrupted(float sec)
        {
            var handlers = OnInterrupted;
            if (handlers == null) return;
            foreach (Action<float> h in handlers.GetInvocationList())
            {
                try { h(sec); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        void RaiseFinished()
        {
            var handlers = OnFinished;
            if (handlers == null) return;
            foreach (Action<ShotAsset> h in handlers.GetInvocationList())
            {
                try { h(m_CurrentShot); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }
    }
}
