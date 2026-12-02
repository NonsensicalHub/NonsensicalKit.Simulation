using CineShot.Core;
using NUnit.Framework;
using UnityEngine;

namespace CineShot.Tests
{
    public class SolverTests
    {
        [Test]
        public void Orbit_IsDeterministic_ForSameSeed()
        {
            var ctx = new ShotContext
            {
                LocalTime = 1.25f,
                Duration = 5f,
                LookAt = new TargetSample { Position = Vector3.zero, Valid = true },
                Follow = new TargetSample { Position = Vector3.zero, Valid = true },
                Seed = 12345
            };
            var p = RigParams.DefaultFor(RigKind.Orbit);
            var a = CameraPose.Identity;
            var b = CameraPose.Identity;
            OrbitSolver.Solve(in ctx, in p, ref a);
            OrbitSolver.Solve(in ctx, in p, ref b);
            Assert.AreEqual(a.Position, b.Position);
            Assert.AreEqual(a.Rotation, b.Rotation);
        }

        [Test]
        public void Handheld_SameSeedSameResult()
        {
            var ctx = new ShotContext
            {
                LocalTime = 2f,
                Duration = 4f,
                Seed = 99,
                LookAt = new TargetSample { Position = Vector3.forward * 2f, Valid = true },
                Follow = new TargetSample { Position = Vector3.zero, Valid = true }
            };
            var p = RigParams.DefaultFor(RigKind.Handheld);
            var a = CameraPose.Identity;
            var b = CameraPose.Identity;
            HandheldSolver.Solve(in ctx, in p, ref a);
            HandheldSolver.Solve(in ctx, in p, ref b);
            Assert.AreEqual(a.Position, b.Position);
            Assert.AreNotEqual(Vector3.zero, a.Position);
        }

        [Test]
        public void Handheld_ShakeMovesOffBasePose()
        {
            var ctx = new ShotContext
            {
                LocalTime = 1.3f,
                Duration = 4f,
                Seed = 7,
                LookAt = new TargetSample { Position = Vector3.forward * 3f, Valid = true },
                Follow = new TargetSample { Position = Vector3.zero, Valid = true }
            };
            var p = RigParams.DefaultFor(RigKind.Handheld);
            p.P0 = 0.2f;
            p.P1 = 8f;
            var basePose = CameraPose.Identity;
            Vector3 anchor = SolverMath.Anchor(in ctx);
            basePose.Position = anchor + p.A;
            var shaken = basePose;
            float nx, ny, nz;
            HandheldSolver.ApplyShake(in ctx, in p, ref shaken, out nx, out ny, out nz);
            Assert.Greater((shaken.Position - basePose.Position).sqrMagnitude, 1e-8f);
        }

        [Test]
        public void Handheld_HighFrequencyStillLooksAtTarget()
        {
            var target = new Vector3(0f, 1.6f, 2f);
            var ctx = new ShotContext
            {
                LocalTime = 1.7f,
                Duration = 4f,
                Seed = 3,
                LookAt = new TargetSample { Position = target, Valid = true },
                Follow = new TargetSample { Position = Vector3.zero, Valid = true }
            };
            var p = RigParams.DefaultFor(RigKind.Handheld);
            p.P0 = 0.12f;
            p.P1 = 12f;
            p.P2 = 2f;
            var pose = CameraPose.Identity;
            HandheldSolver.Solve(in ctx, in p, ref pose);
            Vector3 fwd = pose.Rotation * Vector3.forward;
            Vector3 to = (target - pose.Position).normalized;
            Assert.Greater(Vector3.Dot(fwd, to), 0.98f);
        }

        [Test]
        public void Spline_SameLookAndFollowStillAims()
        {
            var target = new Vector3(1f, 1.6f, 0f);
            var sample = new TargetSample { Position = target, Valid = true };
            var ctx = new ShotContext
            {
                LocalTime = 0.5f,
                Duration = 2f,
                LookAt = sample,
                Follow = sample,
                CompositionOffset = new Vector3(0.2f, 0f, 0f)
            };
            var p = RigParams.DefaultFor(RigKind.SplineDolly);
            p.A = new Vector3(-2f, 1.6f, -3f);
            p.B = new Vector3(2f, 1.6f, -3f);
            p.P2 = 0f;
            var pose = CameraPose.Identity;
            SplineDollySolver.Solve(in ctx, in p, ref pose);
            Vector3 fwd = pose.Rotation * Vector3.forward;
            Vector3 to = (target - pose.Position).normalized;
            Assert.Greater(Vector3.Dot(fwd, to), 0.995f);
        }

        [Test]
        public void EasingAsset_Lut_Endpoints()
        {
            var ease = ScriptableObject.CreateInstance<EasingAsset>();
            ease.kind = EasingAsset.EaseKind.EaseInOutCubic;
            ease.Rebuild();
            Assert.AreEqual(0f, ease.Evaluate(0f), 1e-5f);
            Assert.AreEqual(1f, ease.Evaluate(1f), 1e-5f);
            Object.DestroyImmediate(ease);
        }

        [Test]
        public void SolverDispatch_TableLengthMatchesRigKind()
        {
            Assert.NotNull(SolverDispatch.Get(RigKind.Static));
            Assert.NotNull(SolverDispatch.Get(RigKind.SplineDolly));
            Assert.NotNull(SolverDispatch.Get(RigKind.Pan));
        }

        [Test]
        public void ShotBlend_LaterStartBeatsHigherPriority()
        {
            Assert.Greater(ShotBlend.CompareActive(2.0, 0, 1.0, 99), 0);
            Assert.Less(ShotBlend.CompareActive(1.0, 99, 2.0, 0), 0);
        }

        [Test]
        public void ShotBlend_LerpSettingsAperture()
        {
            var a = FocusSettings.Default;
            var b = FocusSettings.Default;
            a.aperture = 1.2f;
            b.aperture = 16f;
            Assert.AreEqual(1.2f, ShotBlend.LerpSettings(in a, in b, 0f).aperture, 0.01f);
            Assert.AreEqual(16f, ShotBlend.LerpSettings(in a, in b, 1f).aperture, 0.01f);
            Assert.AreEqual(8.6f, ShotBlend.LerpSettings(in a, in b, 0.5f).aperture, 0.01f);
        }

        [Test]
        public void ShotBlend_SameStartUsesPriority()
        {
            Assert.Greater(ShotBlend.CompareActive(1.0, 5, 1.0, 1), 0);
            Assert.Less(ShotBlend.CompareActive(1.0, 1, 1.0, 5), 0);
            Assert.AreEqual(0, ShotBlend.CompareActive(1.0, 3, 1.0, 3));
        }

        [Test]
        public void Pan_DefaultSweepsGazeAndKeepsCamera()
        {
            var p = RigParams.DefaultFor(RigKind.Pan);
            var startCtx = new ShotContext { Duration = 4f, LocalTime = 0f };
            var endCtx = new ShotContext { Duration = 4f, LocalTime = 4f };
            var start = CameraPose.Identity;
            var end = CameraPose.Identity;
            PanSolver.Solve(in startCtx, in p, ref start);
            PanSolver.Solve(in endCtx, in p, ref end);
            Assert.AreEqual(start.Position, end.Position);
            Assert.Greater(Quaternion.Angle(start.Rotation, end.Rotation), 1f);
        }

        [Test]
        public void Focus_HyperfocalFollowsLensFormula()
        {
            var s = FocusSettings.Default;
            Assert.AreEqual(14.93f, s.HyperfocalDistance, 0.05f);
            s.aperture = 11f;
            Assert.Less(s.HyperfocalDistance, 8f);
        }

        [Test]
        public void HandheldLayer_KeepsTargetInFrame()
        {
            var ctx = new ShotContext
            {
                LocalTime = 2.3f,
                Duration = 6f,
                LookAt = new TargetSample { Position = new Vector3(0f, 1.5f, 0f), Valid = true },
                Seed = 7
            };
            var p = RigParams.DefaultFor(RigKind.Static);
            var pose = CameraPose.Identity;
            StaticSolver.Solve(in ctx, in p, ref pose);
            Vector3 before = pose.Position;
            var layer = RigParams.DefaultFor(RigKind.Handheld);
            HandheldSolver.ApplyLayer(in ctx, in layer, ref pose);
            Assert.Greater(Vector3.Distance(before, pose.Position), 1e-4f);
            Vector3 toTarget = (ctx.LookAt.Position - pose.Position).normalized;
            Assert.Less(Vector3.Angle(pose.Rotation * Vector3.forward, toTarget), 5f);
        }

        [Test]
        public void MatchFrame_HoldsThenBlendsFromMatchPoint()
        {
            var match = new MatchPoint
            {
                valid = true,
                position = new Vector3(10f, 2f, 0f),
                rotation = Quaternion.LookRotation(Vector3.left),
                fov = 30f
            };
            var current = CameraPose.Identity;
            current.Position = Vector3.zero;
            current.Rotation = Quaternion.identity;
            current.Fov = 40f;

            var held = ShotBlend.ApplyMatch(ShotBlendMode.MatchFrame, in match, 0.4f, 1f, 0d, 0.2d, null, in current);
            Assert.AreEqual(match.position, held.Position);
            Assert.AreEqual(30f, held.Fov, 0.01f);

            var mid = ShotBlend.ApplyMatch(ShotBlendMode.MatchFrame, in match, 0.4f, 1f, 0d, 0.7d, null, in current);
            Assert.Greater(Vector3.Distance(match.position, mid.Position), 0.1f);
            Assert.Greater(Vector3.Distance(current.Position, mid.Position), 0.1f);

            var done = ShotBlend.ApplyMatch(ShotBlendMode.MatchFrame, in match, 0.4f, 1f, 0d, 1.0d, null, in current);
            Assert.AreEqual(current.Position, done.Position);
            Assert.AreEqual(40f, done.Fov, 0.01f);
        }

        [Test]
        public void MatchFrame_HoldExceedsWindow_HardCutsToCurrent()
        {
            var match = new MatchPoint
            {
                valid = true,
                position = Vector3.one * 5f,
                rotation = Quaternion.identity,
                fov = 25f
            };
            var current = CameraPose.Identity;
            current.Position = Vector3.forward;
            Assert.IsTrue(ShotBlend.MatchHoldExceedsWindow(1f, 0d, 0.5f));
            var pose = ShotBlend.ApplyMatch(ShotBlendMode.MatchFrame, in match, 1f, 0.5f, 0d, 0.1d, null, in current);
            Assert.AreEqual(current.Position, pose.Position);
        }

        [Test]
        public void Dolly_AlwaysAimsAtLookAt_IgnoringLookAheadParam()
        {
            var p = RigParams.DefaultFor(RigKind.DollyTrack);
            p.A = new Vector3(0f, 8f, -4f);
            p.B = new Vector3(6f, 7.2f, -4f);
            p.P0 = 5.75f;
            p.P1 = 0f;
            p.P2 = 0f;
            var target = new Vector3(3f, 1.2f, 0f);
            var ctx = new ShotContext
            {
                LocalTime = 1.2f,
                Duration = 5.7f,
                LookAt = new TargetSample
                {
                    Position = target,
                    Velocity = Vector3.forward * 2f,
                    Valid = true
                }
            };
            var pose = CameraPose.Identity;
            DollyTrackSolver.Solve(in ctx, in p, ref pose);
            Vector3 to = (target - pose.Position).normalized;
            Assert.Greater(Vector3.Dot(pose.Rotation * Vector3.forward, to), 0.999f);
        }

        [Test]
        public void Dolly_ReAimAfterBlendKeepsLookAt()
        {
            var target = new Vector3(161.24f, 9.786f, -134.426f);
            var from = CameraPose.Identity;
            from.Position = new Vector3(161.27f, 11.885f, -132.221f);
            from.Rotation = Quaternion.LookRotation((target - from.Position).normalized, Vector3.up);
            var current = CameraPose.Identity;
            current.Position = new Vector3(158.161f, 10.923f, -134.797f);
            current.Rotation = Quaternion.LookRotation((target - current.Position).normalized, Vector3.up);

            var mixed = CameraPose.Lerp(from, current, 0.5f);
            float mixedError = Vector3.Angle(mixed.Rotation * Vector3.forward, (target - mixed.Position).normalized);
            Assert.Greater(mixedError, 2f);

            var look = new TargetSample { Position = target, Valid = true };
            var ctx = new ShotContext { LookAt = look };
            var p = RigParams.DefaultFor(RigKind.DollyTrack);
            var fromAim = SolverMath.CaptureBlendAim(RigKind.DollyTrack, in p, in look, default(TargetSample));
            SolverMath.ReAimAfterBlend(
                ShotBlendMode.Blend, RigKind.DollyTrack, in p, ref ctx, 0.5f, in fromAim, ref mixed);
            float aimedError = Vector3.Angle(mixed.Rotation * Vector3.forward, (target - mixed.Position).normalized);
            Assert.Less(aimedError, 0.05f);
        }

        [Test]
        public void DollyBlend_LookAtLerpsInsteadOfHardCut()
        {
            var lookA = new TargetSample { Position = new Vector3(0f, 1.6f, 0f), Valid = true };
            var lookB = new TargetSample { Position = new Vector3(8f, 1.6f, 0f), Valid = true };
            var p = RigParams.DefaultFor(RigKind.DollyTrack);
            var from = CameraPose.Identity;
            var current = CameraPose.Identity;
            var ctxA = new ShotContext { LocalTime = 0f, Duration = 2f, LookAt = lookA };
            var ctxB = new ShotContext { LocalTime = 0f, Duration = 2f, LookAt = lookB };
            DollyTrackSolver.Solve(in ctxA, in p, ref from);
            DollyTrackSolver.Solve(in ctxB, in p, ref current);
            var mixed = CameraPose.Lerp(from, current, 0.5f);
            var ctx = new ShotContext { LookAt = lookB };
            var fromAim = SolverMath.CaptureBlendAim(RigKind.DollyTrack, in p, in lookA, default(TargetSample));
            SolverMath.ReAimAfterBlend(
                ShotBlendMode.Blend, RigKind.DollyTrack, in p, ref ctx, 0.5f, in fromAim, ref mixed);

            Vector3 midAim = Vector3.Lerp(lookA.Position, lookB.Position, 0.5f);
            Vector3 fwd = mixed.Rotation * Vector3.forward;
            Assert.Less(Vector3.Angle(fwd, midAim - mixed.Position), 0.5f);
            Assert.Greater(Vector3.Angle(fwd, lookB.Position - mixed.Position), 2f);
        }

        [Test]
        public void Spline_StillPredictsWhenMoving()
        {
            var origin = new Vector3(1f, 1.6f, 0f);
            var p = RigParams.DefaultFor(RigKind.SplineDolly);
            p.A = new Vector3(-2f, 1.6f, -3f);
            p.B = new Vector3(2f, 1.6f, -3f);
            p.P2 = 0.5f;
            var ctx = new ShotContext
            {
                LocalTime = 0.5f,
                Duration = 2f,
                LookAt = new TargetSample
                {
                    Position = origin,
                    Velocity = Vector3.forward * 2f,
                    Valid = true
                }
            };
            var pose = CameraPose.Identity;
            SplineDollySolver.Solve(in ctx, in p, ref pose);
            Vector3 predicted = origin + Vector3.forward;
            Vector3 toPredicted = (predicted - pose.Position).normalized;
            Vector3 toOrigin = (origin - pose.Position).normalized;
            Assert.Greater(Vector3.Dot(pose.Rotation * Vector3.forward, toPredicted), 0.999f);
            Assert.Less(Vector3.Dot(pose.Rotation * Vector3.forward, toOrigin), 0.999f);
        }

        [Test]
        public void ShotOverride_ResolveMatchPoint_UsesMask()
        {
            var shot = ScriptableObject.CreateInstance<ShotAsset>();
            shot.matchPoint = new MatchPoint { valid = true, position = Vector3.right, fov = 35f };
            var over = new ShotOverride
            {
                mask = ShotOverrideMask.MatchPoint,
                matchPoint = new MatchPoint { valid = true, position = Vector3.up, fov = 50f }
            };
            Assert.AreEqual(Vector3.up, over.ResolveMatchPoint(shot).position);
            over.mask = ShotOverrideMask.None;
            Assert.AreEqual(Vector3.right, over.ResolveMatchPoint(shot).position);
            UnityEngine.Object.DestroyImmediate(shot);
        }

        [Test]
        public void Anchor_UsesFollowOnly()
        {
            var ctx = new ShotContext
            {
                LookAt = new TargetSample { Position = Vector3.one * 10f, Valid = true }
            };
            Assert.AreEqual(Vector3.zero, SolverMath.Anchor(in ctx));
            ctx.Follow = new TargetSample { Position = Vector3.right * 3f, Valid = true };
            Assert.AreEqual(Vector3.right * 3f, SolverMath.Anchor(in ctx));
        }

        [Test]
        public void BodyRigs_LookAtOnlyDoesNotTranslate()
        {
            var lookA = new TargetSample { Position = new Vector3(0f, 1.6f, 0f), Valid = true };
            var lookB = new TargetSample { Position = new Vector3(8f, 2f, 5f), Valid = true };
            var kinds = new[] { RigKind.Static, RigKind.Handheld, RigKind.Shoulder, RigKind.PushPull };
            for (int i = 0; i < kinds.Length; i++)
            {
                RigKind kind = kinds[i];
                CameraPose a = SolveBody(kind, lookA, default(TargetSample));
                CameraPose b = SolveBody(kind, lookB, default(TargetSample));
                Assert.AreEqual(a.Position, b.Position, kind + " 无跟随时注视点移动不应带动机位");
                Assert.Greater(Vector3.Dot(a.Rotation * Vector3.forward, (lookA.Position - a.Position).normalized), 0.99f, kind.ToString());
                Assert.Greater(Vector3.Dot(b.Rotation * Vector3.forward, (lookB.Position - b.Position).normalized), 0.99f, kind.ToString());
            }
        }

        [Test]
        public void Static_TranslatesWhenFollowBound()
        {
            var look = new TargetSample { Position = new Vector3(0f, 1.6f, 0f), Valid = true };
            var followA = new TargetSample { Position = Vector3.zero, Rotation = Quaternion.identity, Valid = true };
            var followB = new TargetSample { Position = new Vector3(4f, 0f, 2f), Rotation = Quaternion.identity, Valid = true };
            CameraPose a = SolveBody(RigKind.Static, look, followA);
            CameraPose b = SolveBody(RigKind.Static, look, followB);
            Assert.AreEqual(followB.Position - followA.Position, b.Position - a.Position);
        }

        [Test]
        public void SameLookAndFollow_WorldMoveKeepsTargetStableInCamera()
        {
            var lookOffset = new Vector3(0f, 1.6f, 0f);
            var followA = new TargetSample { Position = Vector3.zero, Rotation = Quaternion.identity, Valid = true };
            var lookA = new TargetSample { Position = lookOffset, Rotation = Quaternion.identity, Valid = true };
            var delta = new Vector3(5f, 0f, 3f);
            var followB = new TargetSample { Position = followA.Position + delta, Rotation = Quaternion.identity, Valid = true };
            var lookB = new TargetSample { Position = lookA.Position + delta, Rotation = Quaternion.identity, Valid = true };
            CameraPose a = SolveBody(RigKind.Static, lookA, followA);
            CameraPose b = SolveBody(RigKind.Static, lookB, followB);
            Assert.AreEqual(delta, b.Position - a.Position);
            Vector3 localA = Quaternion.Inverse(a.Rotation) * (lookA.Position - a.Position);
            Vector3 localB = Quaternion.Inverse(b.Rotation) * (lookB.Position - b.Position);
            Assert.AreEqual(localA.x, localB.x, 1e-4f);
            Assert.AreEqual(localA.y, localB.y, 1e-4f);
            Assert.AreEqual(localA.z, localB.z, 1e-4f);
        }

        [Test]
        public void SameSubjectBlend_ReAimKeepsLookAt()
        {
            var look = new TargetSample { Position = new Vector3(0f, 1.6f, 0f), Valid = true };
            var follow = new TargetSample { Position = Vector3.zero, Rotation = Quaternion.identity, Valid = true };
            var p = RigParams.DefaultFor(RigKind.Static);
            var current = SolveBody(RigKind.Static, look, follow);
            var from = CameraPose.Identity;
            from.Position = current.Position + Vector3.right * 2f;
            from.Rotation = Quaternion.LookRotation((look.Position - from.Position).normalized, Vector3.up);
            var mixed = CameraPose.Lerp(from, current, 0.4f);
            var ctx = new ShotContext
            {
                LookAt = look,
                Follow = follow,
                CompositionOffset = Vector3.zero
            };
            var fromAim = SolverMath.CaptureBlendAim(RigKind.Static, in p, in look, in follow);
            SolverMath.ReAimAfterBlend(
                ShotBlendMode.Blend, RigKind.Static, in p, ref ctx, 0.4f, in fromAim, ref mixed);
            Vector3 to = (look.Position - mixed.Position).normalized;
            Assert.Greater(Vector3.Dot(mixed.Rotation * Vector3.forward, to), 0.995f);
        }

        [Test]
        public void StaticBlend_LookAtLerpsInsteadOfHardCut()
        {
            var lookA = new TargetSample { Position = new Vector3(0f, 1.6f, 0f), Valid = true };
            var lookB = new TargetSample { Position = new Vector3(8f, 1.6f, 0f), Valid = true };
            var follow = default(TargetSample);
            CameraPose from = SolveBody(RigKind.Static, lookA, follow);
            CameraPose current = SolveBody(RigKind.Static, lookB, follow);
            var mixed = CameraPose.Lerp(from, current, 0.5f);
            var p = RigParams.DefaultFor(RigKind.Static);
            var ctx = new ShotContext { LookAt = lookB, CompositionOffset = Vector3.zero };
            var fromAim = SolverMath.CaptureBlendAim(RigKind.Static, in p, in lookA, in follow);
            SolverMath.ReAimAfterBlend(
                ShotBlendMode.Blend, RigKind.Static, in p, ref ctx, 0.5f, in fromAim, ref mixed);

            Vector3 midAim = Vector3.Lerp(lookA.Position, lookB.Position, 0.5f);
            Vector3 toMid = (midAim - mixed.Position).normalized;
            Vector3 toIncoming = (lookB.Position - mixed.Position).normalized;
            Assert.Greater(Vector3.Dot(mixed.Rotation * Vector3.forward, toMid), 0.995f);
            Assert.Less(Vector3.Dot(mixed.Rotation * Vector3.forward, toIncoming), 0.98f);
        }

        [Test]
        public void LiveFrame_SameLookAndFollow_UsesLatestTargetPosition()
        {
            var rigGo = new GameObject("CineShotRigTest");
            var targetGo = new GameObject("Hero");
            var shot = ScriptableObject.CreateInstance<ShotAsset>();
            var clip = ScriptableObject.CreateInstance<CineShotClip>();
            try
            {
                var rig = rigGo.AddComponent<CineShotRig>();
                Transform target = targetGo.transform;
                shot.rigKind = RigKind.Static;
                shot.rigParams = RigParams.DefaultFor(RigKind.Static);
                shot.targetBinding = TargetBinding.LookAtDefault;
                clip.shot = shot;
                clip.blendMode = ShotBlendMode.Cut;

                var input = new CineShotRig.LiveClipInput
                {
                    Clip = clip,
                    Shot = shot,
                    RigParams = shot.rigParams,
                    Fov = 40f,
                    Near = 0.1f,
                    Far = 1000f,
                    FocusMode = FocusMode.None,
                    FocusHint = 10f,
                    FocusSettings = FocusSettings.Default,
                    LookTr = target,
                    FollowTr = target,
                    LookOffset = new Vector3(0f, 1.6f, 0f),
                    FollowOffset = Vector3.zero,
                    Local = 0.5d,
                    Start = 0d,
                    Duration = 4d
                };

                target.position = Vector3.zero;
                rig.BeginLiveFrame();
                rig.PushLiveClip(in input);
                rig.EvaluateLiveFrame(0.02f);
                Vector3 p0 = rig.LastPose.Position;

                target.position = new Vector3(4f, 0f, 2f);
                rig.BeginLiveFrame();
                rig.PushLiveClip(in input);
                rig.EvaluateLiveFrame(0.02f);
                Vector3 p1 = rig.LastPose.Position;

                Assert.AreEqual(new Vector3(4f, 0f, 2f), p1 - p0);
                Vector3 look = target.TransformPoint(input.LookOffset);
                Vector3 to = (look - p1).normalized;
                Assert.Greater(Vector3.Dot(rig.LastPose.Rotation * Vector3.forward, to), 0.995f);
            }
            finally
            {
                Object.DestroyImmediate(rigGo);
                Object.DestroyImmediate(targetGo);
                Object.DestroyImmediate(clip);
                Object.DestroyImmediate(shot);
            }
        }

        static CameraPose SolveBody(RigKind kind, TargetSample look, TargetSample follow)
        {
            var ctx = new ShotContext
            {
                LocalTime = 0.5f,
                Duration = 4f,
                LookAt = look,
                Follow = follow,
                Seed = 1
            };
            var p = RigParams.DefaultFor(kind);
            if (kind == RigKind.Handheld)
            {
                p.P0 = 0f;
                p.P2 = 0f;
                p.P3 = 0f;
            }
            var pose = CameraPose.Identity;
            SolverDispatch.Solve(kind, in ctx, in p, ref pose);
            return pose;
        }
    }
}
