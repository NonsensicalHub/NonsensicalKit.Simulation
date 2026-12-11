using UnityEngine;

namespace CineShot.Core
{
    public sealed partial class CineShotRig
    {
        public struct LiveClipInput
        {
            public CineShotClip Clip;
            public ShotAsset Shot;
            public RigParams RigParams;
            public Vector3 Composition;
            public float Fov;
            public float Near;
            public float Far;
            public FocusMode FocusMode;
            public float FocusHint;
            public FocusSettings FocusSettings;
            public Transform LookTr;
            public Transform FollowTr;
            public Vector3 LookOffset;
            public Vector3 FollowOffset;
            public HandheldLayer Handheld;
            public int Priority;
            public double Local;
            public double Start;
            public double Duration;
        }

        struct SolvedClip
        {
            public CineShotClip Clip;
            public ShotAsset Shot;
            public RigParams RigParams;
            public CameraPose Pose;
            public double Local;
            public double Start;
            public double Duration;
            public FocusMode FocusMode;
            public float FocusHint;
            public FocusSettings FocusSettings;
            public Transform LookTr;
            public Transform FollowTr;
            public TargetSample LookAt;
            public TargetSample Follow;
            public Vector3 Composition;
            public HandheldLayer Handheld;
            public int Priority;
        }

        readonly LiveClipInput[] m_LiveInputs = new LiveClipInput[16];
        readonly SolvedClip[] m_Solved = new SolvedClip[16];
        int m_LiveCount;
        bool m_HasLive;
        int m_LiveFrame = -1;
        int m_EvaluatedFrame = -1;
        float m_LiveDt;
        double m_DirectorTime;
        CameraPose m_PrevPose;
        bool m_HasPrev;
        CineShotClip m_LatchedClip;
        CameraPose m_LatchPose;
        bool m_HasLatch;
        double m_HeldOverlap;

        public bool HasLiveFrame { get { return m_HasLive; } }
        public int LiveClipCount { get { return m_LiveCount; } }
        public bool LiveFrameEmpty { get { return m_HasLive && m_LiveCount <= 0; } }

        public void BeginLiveFrame()
        {
            m_LiveCount = 0;
            m_HasLive = true;
        }

        public void PushLiveClip(in LiveClipInput input)
        {
            if (m_LiveCount >= m_LiveInputs.Length)
                return;
            m_LiveInputs[m_LiveCount++] = input;
        }

        public void EndLiveFrame(float dt, double directorTime)
        {
            m_LiveDt = dt;
            m_DirectorTime = directorTime;
            m_HasLive = true;
            m_LiveFrame = Time.frameCount;
            if (!Application.isPlaying || m_EvaluatedFrame == Time.frameCount)
                EvaluateLiveFrame(dt);
        }

        public void ClearLiveFrame()
        {
            m_LiveCount = 0;
            m_HasLive = false;
            m_LiveFrame = -1;
            m_HasPrev = false;
            m_HasLatch = false;
            m_LatchedClip = null;
            m_HeldOverlap = 0d;
        }

        void LateUpdate()
        {
            // 排在 Timeline 评图之后、CinemachineBrain（常见 100）之前。
            // ScriptAnimation 只在 ProcessFrame 写车体/货叉，这里采到的是本帧最终位姿。
            if (!Application.isPlaying || !m_HasLive)
                return;
            if (m_LiveFrame != Time.frameCount)
                return;
            if (m_EvaluatedFrame == Time.frameCount)
                return;
            float dt = Time.deltaTime > 1e-8f ? Time.deltaTime : m_LiveDt;
            EvaluateLiveFrame(dt);
        }

        public void EvaluateLiveFrame(float dt)
        {
            CinePerfProbe.BeginSolve();
            m_EvaluatedFrame = Time.frameCount;
            int count = 0;
            for (int i = 0; i < m_LiveCount && count < m_Solved.Length; i++)
            {
                LiveClipInput input = m_LiveInputs[i];
                if (input.Clip == null || input.Shot == null)
                    continue;

                TargetSample look = SampleLookAt(input.LookTr, input.LookOffset, dt);
                TargetSample follow = SampleFollow(input.FollowTr, input.FollowOffset, dt);
                var ctx = input.Clip.BuildContext((float)input.Local, (float)input.Duration, in look, in follow, input.Composition);
                var pose = CameraPose.Identity;
                pose.Fov = input.Fov;
                pose.NearClip = input.Near;
                pose.FarClip = input.Far;
                pose.FocusDistance = input.FocusHint;
                SolverDispatch.Solve(input.Shot.rigKind, in ctx, in input.RigParams, ref pose);

                m_Solved[count++] = new SolvedClip
                {
                    Clip = input.Clip,
                    Shot = input.Shot,
                    RigParams = input.RigParams,
                    Pose = pose,
                    Local = input.Local,
                    Start = input.Start,
                    Duration = input.Duration,
                    FocusMode = input.FocusMode,
                    FocusHint = input.FocusHint,
                    FocusSettings = input.FocusSettings,
                    LookTr = input.LookTr,
                    FollowTr = input.FollowTr,
                    LookAt = look,
                    Follow = follow,
                    Composition = input.Composition,
                    Handheld = input.Handheld,
                    Priority = input.Priority
                };
            }

            if (count == 0)
            {
                SetActiveShot(null);
                CinePerfProbe.EndSolve();
                return;
            }

            int current = 0;
            for (int i = 1; i < count; i++)
            {
                if (ShotBlend.CompareActive(m_Solved[i].Start, m_Solved[i].Priority,
                        m_Solved[current].Start, m_Solved[current].Priority) > 0)
                    current = i;
            }
            int previous = -1;
            for (int i = 0; i < count; i++)
            {
                if (i == current)
                    continue;
                if (previous < 0
                    || ShotBlend.CompareActive(m_Solved[i].Start, m_Solved[i].Priority,
                        m_Solved[previous].Start, m_Solved[previous].Priority) > 0)
                    previous = i;
            }

            SolvedClip active = m_Solved[current];
            if (active.Clip != m_LatchedClip)
            {
                m_LatchPose = m_PrevPose;
                m_HasLatch = m_HasPrev;
                m_LatchedClip = active.Clip;
                m_HeldOverlap = 0d;
            }

            double overlap = 0d;
            if (previous >= 0)
            {
                overlap = (m_Solved[previous].Start + m_Solved[previous].Duration) - active.Start;
                if (overlap > 0.01d)
                    m_HeldOverlap = overlap;
                m_LatchPose = m_Solved[previous].Pose;
                m_HasLatch = true;
            }
            else
                overlap = m_HeldOverlap;

            bool hasFrom = previous >= 0 || m_HasLatch;
            CameraPose from = previous >= 0 ? m_Solved[previous].Pose : m_LatchPose;
            EasingAsset curve = ShotBlend.BlendCurve(active.Clip, previous >= 0 ? m_Solved[previous].Clip : null);
            float u = 1f;
            CameraPose blended = active.Pose;
            if (active.Clip.blendMode == ShotBlendMode.Blend && hasFrom)
            {
                u = ShotBlend.Factor(ShotBlend.Window(overlap, active.Clip.blendDuration), active.Local, curve);
                blended = ShotBlend.Apply(in from, in active.Pose, u);
            }
            MatchPoint matchPoint = active.Clip.overrides.ResolveMatchPoint(active.Shot);
            blended = ShotBlend.ApplyMatch(
                active.Clip.blendMode,
                in matchPoint,
                active.Clip.matchHoldDuration,
                active.Clip.blendDuration,
                overlap,
                active.Local,
                curve,
                in blended);

            var aimCtx = new ShotContext
            {
                LocalTime = (float)m_DirectorTime,
                Seed = active.Shot.Seed,
                LookAt = active.LookAt,
                Follow = active.Follow,
                CompositionOffset = active.Composition
            };
            var fromAim = default(SolverMath.BlendAimFrom);
            if (active.Clip.blendMode == ShotBlendMode.Blend && hasFrom)
            {
                if (previous >= 0)
                    fromAim = SolverMath.CaptureBlendAim(
                        m_Solved[previous].Shot.rigKind,
                        in m_Solved[previous].RigParams,
                        in m_Solved[previous].LookAt,
                        in m_Solved[previous].Follow);
                if (!fromAim.Valid)
                    fromAim = SolverMath.CaptureBlendAimFromPose(
                        in from, SolverMath.ResolvedAim(in active.LookAt, in active.Follow));
            }
            SolverMath.ReAimAfterBlend(
                active.Clip.blendMode,
                active.Shot.rigKind,
                in active.RigParams,
                ref aimCtx,
                u,
                in fromAim,
                ref blended);
            if (active.Handheld.enabled)
                HandheldSolver.ApplyLayer(in aimCtx, in active.Handheld.parameters, ref blended);

            FocusSettings blendedFocus = active.FocusSettings;
            float focusHint = active.FocusHint;
            FocusMode focusMode = active.FocusMode;
            Transform focusTarget = active.LookTr != null ? active.LookTr : active.FollowTr;
            if (active.Clip.blendMode == ShotBlendMode.Blend && previous >= 0)
            {
                var prev = m_Solved[previous];
                blendedFocus = ShotBlend.LerpSettings(in prev.FocusSettings, in active.FocusSettings, u);
                if (prev.FocusMode == FocusMode.FixedDistance && focusMode == FocusMode.FixedDistance)
                    focusHint = Mathf.Lerp(prev.FocusHint, active.FocusHint, u);
                else if (u < 0.5f)
                {
                    focusMode = prev.FocusMode;
                    focusHint = prev.FocusHint;
                    focusTarget = prev.LookTr != null ? prev.LookTr : prev.FollowTr;
                }
            }

            Vector3 aimPoint = SolverMath.AimPoint(in aimCtx, blended.Position);
            bool hasAim = active.LookAt.Valid || active.Follow.Valid;
            SetActiveShot(active.Shot);
            SubmitPose(in blended, dt, focusHint, focusMode, focusTarget, in blendedFocus, aimPoint, hasAim);
            m_PrevPose = blended;
            m_HasPrev = true;
            CinePerfProbe.EndSolve();
        }
    }
}
