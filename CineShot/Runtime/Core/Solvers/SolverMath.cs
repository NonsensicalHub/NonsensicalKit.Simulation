using UnityEngine;

namespace CineShot.Core
{
    public static class SolverMath
    {
        public static float FrameRateIndependentAlpha(float dt, float tau)
        {
            if (tau <= 1e-5f)
                return 1f;
            return 1f - Mathf.Exp(-dt / tau);
        }

        public static Vector3 Anchor(in ShotContext ctx)
        {
            // 只认跟随。注视点移动不带动锚点；要整机跟着走，把跟随和注视绑成同一个物体。
            if (ctx.Follow.Valid)
                return ctx.Follow.Position;
            return Vector3.zero;
        }

        public static Vector3 AimPoint(in ShotContext ctx, in Vector3 fallbackFrom)
        {
            if (ctx.LookAt.Valid)
                return ctx.LookAt.Position;
            if (ctx.Follow.Valid)
                return ctx.Follow.Position;
            return fallbackFrom + Vector3.forward;
        }

        public static void LookAtTarget(in ShotContext ctx, ref CameraPose pose, float yawBiasDeg, float pitchBiasDeg)
        {
            Vector3 target = AimPoint(in ctx, pose.Position);
            Vector3 fwd = target - pose.Position;
            if (fwd.sqrMagnitude > 1e-6f)
            {
                Quaternion look = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                pose.Rotation = look * Quaternion.Euler(pitchBiasDeg, yawBiasDeg, 0f);
            }
            else if (pose.Rotation == default(Quaternion))
            {
                pose.Rotation = Quaternion.identity;
            }
        }

        public static void ApplyComposition(ref CameraPose pose, in Vector3 compositionOffset)
        {
            pose.Position += pose.Rotation * compositionOffset;
        }

        /// <summary>构图偏移后重注视，避免机位挪了却不再看目标。</summary>
        public static void AimWithComposition(in ShotContext ctx, ref CameraPose pose, float yawBiasDeg, float pitchBiasDeg)
        {
            LookAtTarget(in ctx, ref pose, yawBiasDeg, pitchBiasDeg);
            if (ctx.CompositionOffset.sqrMagnitude <= 1e-10f)
                return;
            ApplyComposition(ref pose, ctx.CompositionOffset);
            LookAtTarget(in ctx, ref pose, yawBiasDeg, pitchBiasDeg);
        }

        public static void ClampOptics(ref CameraPose pose)
        {
            pose.Fov = Mathf.Clamp(pose.Fov, 1f, 179f);
            pose.NearClip = Mathf.Clamp(pose.NearClip, 0.01f, 1f);
            pose.FarClip = Mathf.Max(pose.FarClip, pose.NearClip + 0.1f);
            pose.FocusDistance = Mathf.Max(0.1f, pose.FocusDistance);
        }

        public static void KeepMinDistance(ref CameraPose pose, in TargetSample target, float minDistance)
        {
            if (!target.Valid || minDistance <= 0f)
                return;
            Vector3 d = pose.Position - target.Position;
            float sqr = d.sqrMagnitude;
            float minSqr = minDistance * minDistance;
            if (sqr < minSqr && sqr > 1e-8f)
                pose.Position = target.Position + d.normalized * minDistance;
        }

        public static float NormalizedTime(in ShotContext ctx)
        {
            return ctx.Duration > 1e-5f ? Mathf.Clamp01(ctx.LocalTime / ctx.Duration) : 0f;
        }

        public static bool ShouldPredict(in TargetSample sample, float lookAhead)
        {
            // 静止/微抖不前馈，避免与真实注视点「抢」瞄准
            return lookAhead > 0.01f && sample.Valid && sample.Velocity.sqrMagnitude > 0.25f;
        }

        public static Vector3 Predict(in TargetSample sample, float lookAhead)
        {
            if (!ShouldPredict(in sample, lookAhead))
                return sample.Valid ? sample.Position : Vector3.zero;
            return sample.Position + sample.Velocity * lookAhead;
        }

        public static bool IsSingleSubject(Transform look, Transform follow)
        {
            if (look == null && follow == null)
                return false;
            if (look == null || follow == null)
                return true;
            return look == follow;
        }

        public static TargetSample ResolvedAim(in TargetSample lookAt, in TargetSample follow)
        {
            if (lookAt.Valid)
                return lookAt;
            return follow;
        }

        public struct BlendAimFrom
        {
            public bool Valid;
            public TargetSample Aim;
            public float Yaw;
            public float Pitch;
        }

        public static BlendAimFrom CaptureBlendAim(
            RigKind kind, in RigParams p, in TargetSample lookAt, in TargetSample follow)
        {
            var from = new BlendAimFrom();
            from.Aim = ResolvedAim(in lookAt, in follow);
            from.Valid = from.Aim.Valid;
            if (from.Valid)
                TryBodyAimBias(kind, in p, out from.Yaw, out from.Pitch);
            return from;
        }

        public static BlendAimFrom CaptureBlendAimFromPose(in CameraPose pose, in TargetSample currentAim)
        {
            var from = new BlendAimFrom();
            if (!currentAim.Valid)
                return from;
            float dist = Vector3.Distance(pose.Position, currentAim.Position);
            if (dist < 0.35f)
                dist = 0.35f;
            from.Aim = new TargetSample
            {
                Position = pose.Position + pose.Rotation * Vector3.forward * dist,
                Valid = true
            };
            from.Valid = true;
            return from;
        }

        /// <summary>
        /// 叠化后只改朝向：窗口内注视点跟机位走同一条曲线，不要一上来就盯后一条。
        /// 同一主体时插值点仍落在目标上，Slerp 抄近路把人甩出画面的问题还在。
        /// 不把构图再加一遍（位姿已经是两条合成结果）。
        /// </summary>
        public static void ReAimAfterBlend(
            ShotBlendMode mode,
            RigKind kind,
            in RigParams parms,
            ref ShotContext aimCtx,
            float u,
            in BlendAimFrom from,
            ref CameraPose pose)
        {
            if (mode == ShotBlendMode.MatchFrame)
                return;
            if (!TryBodyAimBias(kind, in parms, out float yaw, out float pitch))
                return;

            TargetSample look = ResolvedAim(in aimCtx.LookAt, in aimCtx.Follow);
            if (!look.Valid)
                return;

            if (mode == ShotBlendMode.Blend && from.Valid && u < 0.999f)
            {
                look.Position = Vector3.Lerp(from.Aim.Position, look.Position, u);
                yaw = Mathf.LerpAngle(from.Yaw, yaw, u);
                pitch = Mathf.LerpAngle(from.Pitch, pitch, u);
            }

            aimCtx.LookAt = look;
            LookAtTarget(in aimCtx, ref pose, yaw, pitch);
        }

        /// <summary>
        /// 机位相对跟随刚体绑定时，叠化后的朝向必须重新看目标。
        /// 手持/摇镜/样条/轨道有自己的朝向语义，这里不处理。
        /// </summary>
        public static bool TryBodyAimBias(RigKind kind, in RigParams p, out float yaw, out float pitch)
        {
            yaw = 0f;
            pitch = 0f;
            switch (kind)
            {
                case RigKind.Static:
                    yaw = p.P0;
                    pitch = p.P1;
                    return true;
                case RigKind.Shoulder:
                    yaw = p.P2;
                    return true;
                case RigKind.Orbit:
                case RigKind.PushPull:
                case RigKind.Crane:
                case RigKind.DollyTrack:
                    return true;
                default:
                    return false;
            }
        }
    }
}
