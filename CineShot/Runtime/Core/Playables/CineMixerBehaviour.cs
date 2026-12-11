using UnityEngine;
using UnityEngine.Playables;

namespace CineShot.Core
{
    public class CineMixerBehaviour : PlayableBehaviour
    {
        CineShotRig m_Rig;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var rig = playerData as CineShotRig;
            if (rig == null)
                return;

            var director = playable.GetGraph().GetResolver() as PlayableDirector;
            if (rig.ActiveDirector != null && director != null && director != rig.ActiveDirector)
                return;

            m_Rig = rig;
            rig.BeginLiveFrame();
            float dt = info.deltaTime;
            double directorTime = playable.GetTime();
            var resolver = playable.GetGraph().GetResolver();
            int n = playable.GetInputCount();

            for (int j = 0; j < n; j++)
            {
                if (playable.GetInputWeight(j) <= 0f)
                    continue;
                var input = (ScriptPlayable<CineShotBehaviour>)playable.GetInput(j);
                var beh = input.GetBehaviour();
                if (beh == null || beh.Clip == null || beh.Clip.shot == null)
                    continue;

                var clip = beh.Clip;
                var shot = clip.shot;
                double local = input.GetTime();
                double dur = input.GetDuration();

                RigParams rigParams;
                Vector3 composition;
                float fov, near, far, focusDistance;
                FocusMode mode;
                FocusSettings focusSettings;
                clip.overrides.ApplyTo(shot, out rigParams, out composition, out fov, out near, out far,
                    out mode, out focusDistance, out focusSettings);

                Transform lookTr = clip.lookAt.Resolve(resolver);
                Transform followTr = clip.follow.Resolve(resolver);
                rig.PushLiveClip(new CineShotRig.LiveClipInput
                {
                    Clip = clip,
                    Shot = shot,
                    RigParams = rigParams,
                    Composition = composition,
                    Fov = fov,
                    Near = near,
                    Far = far,
                    FocusMode = mode,
                    FocusHint = focusDistance,
                    FocusSettings = focusSettings,
                    LookTr = lookTr,
                    FollowTr = followTr,
                    LookOffset = clip.overrides.ResolveLookOffset(shot),
                    FollowOffset = clip.overrides.ResolveFollowOffset(shot),
                    Handheld = clip.overrides.ResolveHandheld(shot),
                    Priority = clip.overrides.ResolvePriority(shot),
                    Local = local,
                    Start = directorTime - local,
                    Duration = dur
                });
            }

            rig.EndLiveFrame(dt, directorTime);
        }

        public override void OnGraphStop(Playable playable)
        {
            if (m_Rig == null)
                return;
            PlayableDirector director = null;
            if (playable.GetGraph().IsValid())
                director = playable.GetGraph().GetResolver() as PlayableDirector;
            if (m_Rig.ActiveDirector != null && director != null && director != m_Rig.ActiveDirector)
                return;
            m_Rig.ClearLiveFrame();
            if (!Application.isPlaying)
                m_Rig.SetControlling(false);
        }
    }
}
