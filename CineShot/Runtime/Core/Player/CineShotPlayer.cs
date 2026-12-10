using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CineShot.Core
{
    /// <summary>场景里的播放入口。也可只听 PlayableDirector 的 Play/Pause/Stop，不必经过本组件的 Play()。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(90)]
    public sealed class CineShotPlayer : MonoBehaviour
    {
        [SerializeField] PlayableDirector m_Director;
        [SerializeField] CineShotRig m_Rig;
        [SerializeField] float m_DefaultInterruptBlend = 0.35f;

        readonly List<PlayableDirector> m_Watched = new List<PlayableDirector>();
        CinePlayer m_Player;

        public CinePlayer Player { get { return EnsurePlayer(); } }
        public PlayableDirector Director { get { return m_Director; } }
        public CineShotRig Rig { get { return m_Rig; } }

        void Awake()
        {
            if (m_Director == null)
                m_Director = GetComponent<PlayableDirector>();
            if (m_Rig == null)
                m_Rig = GetComponent<CineShotRig>();
            EnsurePlayer();
            WatchDirectors();
        }

        CinePlayer EnsurePlayer()
        {
            if (m_Player == null)
                m_Player = new CinePlayer(m_Director, m_Rig);
            return m_Player;
        }

        void OnEnable()
        {
            EnsurePlayer();
            WatchDirectors();
        }

        void OnDisable()
        {
            if (m_Player != null)
                m_Player.NotifyHidden();
            UnwatchDirectors();
        }

        void LateUpdate()
        {
            if (m_Player != null)
            {
                SyncFromDirectorState();
                m_Player.Tick(Time.deltaTime);
            }
        }

        /// <summary>
        /// 无 Timeline 资产时 Play() 可能不发 played。只补 Idle/Holding → Playing，
        /// 避免和 Released（导演仍在播）抢镜头。导演被关掉则放开运镜。
        /// </summary>
        void SyncFromDirectorState()
        {
            CineState state = m_Player.State;
            if (state == CineState.Playing || state == CineState.Holding || state == CineState.BlendingIn)
            {
                PlayableDirector active = m_Player.ActiveDirector;
                if (active == null || !active.isActiveAndEnabled)
                {
                    m_Player.NotifyHidden();
                    return;
                }
            }
            if (state != CineState.Idle && state != CineState.Holding)
                return;
            for (int i = 0; i < m_Watched.Count; i++)
            {
                PlayableDirector director = m_Watched[i];
                if (director != null && director.isActiveAndEnabled && director.state == PlayState.Playing)
                {
                    m_Player.NotifyPlayed(director);
                    return;
                }
            }
        }

        void OnDestroy()
        {
            if (m_Player != null)
                m_Player.RestoreTimelineCameraTracks();
        }

        public bool Play(double startTime = 0.0)
        {
            if (m_Rig != null)
                m_Rig.RebuildOutputs();
            return EnsurePlayer().Play(null, startTime);
        }

        public void Stop(bool immediate = true)
        {
            EnsurePlayer().Stop(immediate);
        }

        /// <summary>交还游戏相机并暂停 Timeline。续播从打断点开始。</summary>
        public bool Interrupt(float blendSeconds = -1f)
        {
            if (blendSeconds < 0f)
                blendSeconds = m_DefaultInterruptBlend;
            return EnsurePlayer().Interrupt(blendSeconds);
        }

        /// <summary>交还游戏相机，Timeline 继续走。续播混到当时的播放头，不闪现。</summary>
        public bool Release(float blendSeconds = -1f)
        {
            if (blendSeconds < 0f)
                blendSeconds = m_DefaultInterruptBlend;
            return EnsurePlayer().Release(blendSeconds);
        }

        /// <summary>从游戏相机混回运镜。打断过则回到打断点；交还过则跟当前播放头。</summary>
        public bool Resume(float blendSeconds = -1f)
        {
            if (blendSeconds < 0f)
                blendSeconds = m_DefaultInterruptBlend;
            return EnsurePlayer().Resume(blendSeconds);
        }

        void WatchDirectors()
        {
            UnwatchDirectors();
            if (m_Director != null)
                Watch(m_Director);
            if (m_Rig == null)
                return;
#if UNITY_2023_1_OR_NEWER
            PlayableDirector[] dirs = Object.FindObjectsByType<PlayableDirector>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            PlayableDirector[] dirs = Object.FindObjectsOfType<PlayableDirector>(true);
#endif
            for (int i = 0; i < dirs.Length; i++)
            {
                PlayableDirector dir = dirs[i];
                if (dir == null || dir == m_Director)
                    continue;
                if (BindsRig(dir, m_Rig))
                    Watch(dir);
            }
        }

        void Watch(PlayableDirector director)
        {
            if (director == null || m_Watched.Contains(director))
                return;
            director.played += OnDirectorPlayed;
            director.paused += OnDirectorPaused;
            director.stopped += OnDirectorStopped;
            m_Watched.Add(director);
        }

        void UnwatchDirectors()
        {
            for (int i = 0; i < m_Watched.Count; i++)
            {
                PlayableDirector director = m_Watched[i];
                if (director == null)
                    continue;
                director.played -= OnDirectorPlayed;
                director.paused -= OnDirectorPaused;
                director.stopped -= OnDirectorStopped;
            }
            m_Watched.Clear();
        }

        void OnDirectorPlayed(PlayableDirector director)
        {
            EnsurePlayer().NotifyPlayed(director);
        }

        void OnDirectorPaused(PlayableDirector director)
        {
            EnsurePlayer().NotifyPaused(director);
        }

        void OnDirectorStopped(PlayableDirector director)
        {
            EnsurePlayer().NotifyStopped(director);
        }

        static bool BindsRig(PlayableDirector director, CineShotRig rig)
        {
            if (director == null || rig == null)
                return false;
            var timeline = director.playableAsset as TimelineAsset;
            if (timeline == null)
                return false;
            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                var cineTrack = track as CineShotTrack;
                if (cineTrack == null)
                    continue;
                var bound = director.GetGenericBinding(cineTrack) as CineShotRig;
                if (bound == rig)
                    return true;
            }
            return false;
        }
    }
}
