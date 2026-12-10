using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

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
        const string CinemachineTrackTypeName = "CinemachineTrack";

        readonly ICameraOutput m_FixedOutput;
        readonly PlayableDirector m_Director;
        readonly CineShotRig m_Rig;
        readonly List<TrackAsset> m_CameraTracks = new List<TrackAsset>();
        readonly List<UnityEngine.Object> m_CameraBindings = new List<UnityEngine.Object>();
        CineState m_State = CineState.Idle;
        float m_BlendRemaining;
        float m_BlendTotal;
        double m_ResumePoint;
        bool m_HasResume;
        bool m_KeepDirectorPlaying;
        bool m_CameraTracksDriving = true;
        bool m_IgnoreDirectorEvents;
        PlayableDirector m_ActiveDirector;
        PlayableDirector m_UnboundDirector;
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

        bool FromGameCamera
        {
            get
            {
                return m_State == CineState.Idle || m_State == CineState.Released
                    || m_State == CineState.PausedResumable;
            }
        }

        /// <summary>从 startTime 开播。任何状态都可调用，会丢弃续播点；要接着打断处播用 <see cref="Resume"/>。</summary>
        public bool Play(ShotAsset shot, double startTime)
        {
            bool blendIn = FromGameCamera;
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            m_IgnoreDirectorEvents = true;
            EnterPlaying(shot, startTime, blendIn);
            m_IgnoreDirectorEvents = false;
            if (blendIn)
                BeginBlendIn(DefaultBlend, false);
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

        /// <summary>交还画面并暂停导演，记住当前位置。续播从打断点开始。</summary>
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

        /// <summary>交还画面但导演继续走。续播从游戏相机混到当时的播放头，不闪回打断点。</summary>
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

        /// <summary>
        /// 接回运镜。打断过则从打断点播；<see cref="Release"/> 过则跟当前播放头。
        /// 画面从游戏相机混到运镜位姿，避免闪现。
        /// </summary>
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

        public void RestoreTimelineCameraTracks()
        {
            SetCinemachineTracksDriving(ActiveDirector, true);
        }

        /// <summary>PlayableDirector.played：不改 time、不再 Play。从游戏相机来则混入。</summary>
        public void NotifyPlayed(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            bool blendIn = FromGameCamera;
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            SetFollowedDirector(director);
            if (blendIn)
                BeginBlendIn(DefaultBlend, false);
            else
                TakeOverLive(director);
        }

        /// <summary>PlayableDirector.paused：运镜冻在当前帧，继续占画面。</summary>
        public void NotifyPaused(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            if (m_State != CineState.Playing && m_State != CineState.Holding && m_State != CineState.BlendingIn)
                return;
            if (m_ActiveDirector != null && director != m_ActiveDirector)
                return;
            SetFollowedDirector(director);
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(true);
            m_State = CineState.Holding;
        }

        /// <summary>
        /// Stop / 播完 / 导演被关掉：立刻放开运镜虚拟相机，不混到游戏相机，
        /// 避免两台虚拟相机继续压场景里其它相机。
        /// </summary>
        public void NotifyStopped(PlayableDirector director)
        {
            if (m_IgnoreDirectorEvents || director == null)
                return;
            if (m_State == CineState.Idle)
                return;
            if (m_ActiveDirector != null && director != m_ActiveDirector)
                return;
            RelinquishCamera(director.state == PlayState.Playing);
        }

        /// <summary>
        /// 播放器或导演被隐藏：立刻放开运镜。导演若还在播，解开渲染相机轨以免占 Brain。
        /// </summary>
        public void NotifyHidden()
        {
            if (m_State == CineState.Idle)
                return;
            PlayableDirector dir = ActiveDirector;
            bool stillPlaying = dir != null && dir.isActiveAndEnabled && dir.state == PlayState.Playing;
            RelinquishCamera(stillPlaying);
        }

        public void Tick(float dt)
        {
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

        void SetFollowedDirector(PlayableDirector director)
        {
            m_ActiveDirector = director;
            if (m_Rig != null)
                m_Rig.SetActiveDirector(director);
        }

        void TakeOverLive(PlayableDirector director)
        {
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            SetCinemachineTracksDriving(director, true);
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
            {
                SetCinemachineTracksDriving(m_Director, true);
                Output.SetControlling(true);
            }
            if (m_Director != null)
            {
                m_Director.time = time;
                m_Director.Evaluate();
                m_Director.Play();
            }
            m_State = CineState.Playing;
            RaiseShotChanged(old, m_CurrentShot);
        }

        void BeginBlend(float seconds, bool keepResume, bool pauseDirector)
        {
            if (m_Rig == null || !m_Rig.CanBlendToGameCamera)
                seconds = 0f;
            m_BlendTotal = Mathf.Max(0f, seconds);
            m_BlendRemaining = m_BlendTotal;
            if (!keepResume)
                m_HasResume = false;
            if (m_Rig != null)
            {
                m_Rig.BeginHandoffBlend();
                m_Rig.SetOutputSuppressed(true);
            }
            PlayableDirector dir = ActiveDirector;
            if (pauseDirector && dir != null && dir.state == PlayState.Playing)
            {
                m_IgnoreDirectorEvents = true;
                dir.Pause();
                m_IgnoreDirectorEvents = false;
            }
            m_State = CineState.BlendingOut;
            if (m_BlendTotal <= 0f)
                Tick(0f);
        }

        void BeginBlendIn(float seconds, bool rewindToResume)
        {
            if (seconds < 0f)
                seconds = DefaultBlend;
            if (m_Rig == null || m_Rig.GameVcam == null)
                seconds = 0f;
            m_BlendTotal = Mathf.Max(0f, seconds);
            m_BlendRemaining = m_BlendTotal;
            PlayableDirector dir = ActiveDirector;
            if (m_Rig != null)
            {
                m_Rig.CaptureBlendFromGameCamera();
                m_Rig.SetOutputSuppressed(true);
                m_Rig.BlendToSolvedPose(0f);
            }
            Output.SetControlling(true);
            SetCinemachineTracksDriving(dir, true);
            if (rewindToResume && dir != null)
            {
                m_IgnoreDirectorEvents = true;
                dir.time = m_ResumePoint;
                dir.Evaluate();
                dir.Play();
                m_IgnoreDirectorEvents = false;
            }
            m_State = CineState.BlendingIn;
            if (m_BlendTotal <= 0f)
                Tick(0f);
        }

        void TickBlendOut(float dt)
        {
            if (m_Rig == null || !m_Rig.CanBlendToGameCamera)
                m_BlendRemaining = 0f;
            m_BlendRemaining -= dt;
            float k = m_BlendTotal > 0f ? 1f - Mathf.Clamp01(m_BlendRemaining / m_BlendTotal) : 1f;
            if (m_Rig != null)
                m_Rig.BlendToGameCamera(k);
            if (m_BlendRemaining > 0f)
                return;

            SetCinemachineTracksDriving(ActiveDirector, false);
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
            if (m_Rig != null && !m_Rig.HasPose && m_BlendTotal > 0f)
            {
                m_Rig.BlendToSolvedPose(0f);
                return;
            }
            m_BlendRemaining -= dt;
            float k = m_BlendTotal > 0f ? 1f - Mathf.Clamp01(m_BlendRemaining / m_BlendTotal) : 1f;
            if (m_Rig != null)
                m_Rig.BlendToSolvedPose(k);
            if (m_BlendRemaining > 0f)
                return;
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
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
            RelinquishCamera(false);
        }

        /// <summary>
        /// 立刻关掉运镜输出，不插值到游戏相机。
        /// <paramref name="unbindCameraTracks"/> 为 true 时解开 CinemachineTrack（导演还在播）；
        /// 否则把绑定恢复回去。
        /// </summary>
        void RelinquishCamera(bool unbindCameraTracks)
        {
            if (m_Rig != null)
                m_Rig.SetOutputSuppressed(false);
            Output.SetControlling(false);
            PlayableDirector dir = ActiveDirector;
            SetCinemachineTracksDriving(dir, !unbindCameraTracks);
            m_HasResume = false;
            m_KeepDirectorPlaying = false;
            if (m_Rig != null)
                m_Rig.SetActiveDirector(null);
            m_ActiveDirector = null;
            RaiseFinished();
            m_State = CineState.Idle;
        }

        void SetCinemachineTracksDriving(PlayableDirector director, bool driving)
        {
            if (director == null)
            {
                m_CameraTracksDriving = driving;
                return;
            }

            if (driving)
            {
                if (m_UnboundDirector == director)
                    RestoreCameraTracks(director);
                m_CameraTracksDriving = true;
                return;
            }

            if (!m_CameraTracksDriving && m_UnboundDirector == director)
                return;
            UnbindCameraTracks(director);
            m_CameraTracksDriving = false;
        }

        void UnbindCameraTracks(PlayableDirector director)
        {
            var timeline = director.playableAsset as TimelineAsset;
            if (timeline == null)
            {
                m_UnboundDirector = director;
                return;
            }
            m_CameraTracks.Clear();
            m_CameraBindings.Clear();
            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (!IsCinemachineTrack(track))
                    continue;
                m_CameraTracks.Add(track);
                m_CameraBindings.Add(director.GetGenericBinding(track));
                director.SetGenericBinding(track, null);
            }
            m_UnboundDirector = director;
            if (m_CameraTracks.Count > 0)
                RebuildGraphPreserveTime(director);
        }

        void RestoreCameraTracks(PlayableDirector director)
        {
            int n = m_CameraTracks.Count;
            for (int i = 0; i < n; i++)
            {
                TrackAsset track = m_CameraTracks[i];
                if (track == null)
                    continue;
                director.SetGenericBinding(track, m_CameraBindings[i]);
            }
            m_CameraTracks.Clear();
            m_CameraBindings.Clear();
            m_UnboundDirector = null;
            RebuildGraphPreserveTime(director);
        }

        static bool IsCinemachineTrack(TrackAsset track)
        {
            if (track == null)
                return false;
            System.Type type = track.GetType();
            if (type.Name == CinemachineTrackTypeName)
                return true;
            string full = type.FullName;
            return full != null && full.IndexOf(CinemachineTrackTypeName, StringComparison.Ordinal) >= 0;
        }

        void RebuildGraphPreserveTime(PlayableDirector director)
        {
            if (director == null || !director.isActiveAndEnabled || !director.playableGraph.IsValid())
                return;
            double time = director.time;
            PlayState state = director.state;
            m_IgnoreDirectorEvents = true;
            try
            {
                director.RebuildGraph();
                director.time = time;
                if (state == PlayState.Playing)
                    director.Play();
                else
                    director.Evaluate();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            m_IgnoreDirectorEvents = false;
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
