using CineShot.Core;
using NUnit.Framework;
using UnityEngine;

namespace CineShot.Tests
{
    public class ShotPositionFitTests
    {
        static ShotContext Ctx(TargetSample look, TargetSample follow, float t, Vector3 composition)
        {
            return new ShotContext
            {
                LocalTime = t,
                Duration = 4f,
                LookAt = look,
                Follow = follow,
                CompositionOffset = composition,
                Seed = 1
            };
        }

        static ShotContext Ctx(TargetSample look, TargetSample follow, float t = 0f)
        {
            return Ctx(look, follow, t, Vector3.zero);
        }

        static CameraPose Solve(RigKind kind, in RigParams p, in ShotContext ctx)
        {
            var pose = CameraPose.Identity;
            SolverDispatch.Solve(kind, in ctx, in p, ref pose);
            return pose;
        }

        static void AssertNear(Vector3 a, Vector3 b, float eps, string msg)
        {
            Assert.Less((a - b).sqrMagnitude, eps * eps, msg + "  got " + a + " expected " + b);
        }

        static TargetSample FollowAt(Vector3 pos, Quaternion rot)
        {
            return new TargetSample { Position = pos, Rotation = rot, Valid = true };
        }

        static TargetSample LookAt(Vector3 pos)
        {
            return new TargetSample { Position = pos, Valid = true };
        }

        [Test]
        public void Static_WritesOffsetAndKeepsYawPitch()
        {
            var follow = FollowAt(new Vector3(2f, 0f, 1f), Quaternion.Euler(0f, 25f, 0f));
            var look = LookAt(follow.Position + Vector3.up * 1.6f);
            var ctx = Ctx(look, follow);
            var p = RigParams.DefaultFor(RigKind.Static);
            p.P0 = 8f;
            p.P1 = -4f;
            Vector3 target = new Vector3(-1.5f, 2.2f, -6f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Static, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(8f, result.Params.P0);
            Assert.AreEqual(-4f, result.Params.P1);
            CameraPose pose = Solve(RigKind.Static, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-4f, "静态粘贴后机位");
        }

        [Test]
        public void Static_StripsDestinationComposition()
        {
            var follow = FollowAt(Vector3.zero, Quaternion.identity);
            var look = LookAt(new Vector3(0f, 1.6f, 2f));
            Vector3 composition = new Vector3(0.4f, 0.1f, 0f);
            var ctx = Ctx(look, follow, 0f, composition);
            var p = RigParams.DefaultFor(RigKind.Static);
            Vector3 target = new Vector3(1f, 1.8f, -3f);
            Quaternion hint = Quaternion.LookRotation((look.Position - target).normalized, Vector3.up);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Static, in p, target, hint, composition,
                follow.Position, follow.Rotation, true, null, null);
            CameraPose pose = Solve(RigKind.Static, in result.Params, in ctx);
            AssertNear(pose.Position, target, 0.05f, "静态扣构图后机位");
        }

        [Test]
        public void Handheld_WritesBaseKeepsShake()
        {
            var follow = FollowAt(Vector3.zero, Quaternion.identity);
            var look = LookAt(new Vector3(0f, 1.6f, 2f));
            var ctx = Ctx(look, follow);
            var p = RigParams.DefaultFor(RigKind.Handheld);
            p.P0 = 0.2f;
            p.P1 = 3f;
            p.P2 = 1.1f;
            p.P3 = 0.4f;
            Vector3 target = new Vector3(0.5f, 1.7f, -4f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Handheld, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(0.2f, result.Params.P0);
            Assert.AreEqual(3f, result.Params.P1);
            var quiet = result.Params;
            quiet.P0 = 0f;
            quiet.P2 = 0f;
            quiet.P3 = 0f;
            CameraPose pose = Solve(RigKind.Handheld, in quiet, in ctx);
            AssertNear(pose.Position, target, 1e-4f, "手持基座");
        }

        [Test]
        public void Shoulder_WritesSideHeightKeepsYawDutch()
        {
            var follow = FollowAt(new Vector3(1f, 0f, 0f), Quaternion.Euler(0f, 40f, 0f));
            var look = LookAt(follow.Position + new Vector3(0f, 1.6f, 2f));
            var ctx = Ctx(look, follow);
            var p = RigParams.DefaultFor(RigKind.Shoulder);
            p.P2 = 7f;
            p.P3 = 3f;
            CameraPose original = Solve(RigKind.Shoulder, in p, in ctx);
            p.P0 = 1.2f;
            p.P1 = 0.4f;
            p.I0 = -1;
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Shoulder, in p, original.Position, original.Rotation, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(7f, result.Params.P2);
            Assert.AreEqual(3f, result.Params.P3);
            CameraPose pose = Solve(RigKind.Shoulder, in result.Params, in ctx);
            AssertNear(pose.Position, original.Position, 1e-4f, "过肩反解");
        }

        [Test]
        public void Pan_WritesCameraOffsetKeepsLookArc()
        {
            var follow = FollowAt(new Vector3(0f, 0f, 1f), Quaternion.identity);
            var look = LookAt(new Vector3(0f, 1.5f, 1f));
            var ctx = Ctx(look, follow);
            var p = RigParams.DefaultFor(RigKind.Pan);
            Vector3 target = new Vector3(2f, 2f, -5f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Pan, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(p.B, result.Params.B);
            Assert.AreEqual(p.C, result.Params.C);
            Assert.AreEqual(p.P1, result.Params.P1);
            CameraPose pose = Solve(RigKind.Pan, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-4f, "摇镜机位");
        }

        [Test]
        public void Crane_OnlyChangesStart_StartMatches()
        {
            var follow = FollowAt(new Vector3(3f, 0f, -1f), Quaternion.identity);
            var look = LookAt(follow.Position + Vector3.up * 1.6f);
            var ctx = Ctx(look, follow, 0f);
            var p = RigParams.DefaultFor(RigKind.Crane);
            Vector3 oldB = p.B;
            float oldP0 = p.P0;
            Vector3 target = new Vector3(6f, 2.4f, -3f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Crane, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(oldB, result.Params.B);
            Assert.AreEqual(oldP0, result.Params.P0);
            CameraPose pose = Solve(RigKind.Crane, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-4f, "摇臂起点");
        }

        [Test]
        public void Dolly_OnlyChangesStart_StartCameraMatches()
        {
            var look = LookAt(new Vector3(0f, 1.6f, 0f));
            var ctx = Ctx(look, default(TargetSample), 0f);
            var p = RigParams.DefaultFor(RigKind.DollyTrack);
            p.P1 = 0.8f;
            p.P2 = 0.4f;
            Vector3 oldB = p.B;
            float oldP1 = p.P1;
            float oldP2 = p.P2;
            Vector3 target = new Vector3(-2f, 2f, -5f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.DollyTrack, in p, target, Quaternion.identity, Vector3.zero,
                Vector3.zero, Quaternion.identity, false, null, null);
            Assert.AreEqual(oldB, result.Params.B);
            Assert.AreEqual(oldP1, result.Params.P1);
            Assert.AreEqual(oldP2, result.Params.P2);
            CameraPose pose = Solve(RigKind.DollyTrack, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-3f, "轨道起点相机");
        }

        [Test]
        public void PushPull_OnlyChangesStartDistance()
        {
            var follow = FollowAt(Vector3.zero, Quaternion.identity);
            var look = LookAt(new Vector3(0f, 1.6f, 2f));
            var p = RigParams.DefaultFor(RigKind.PushPull);
            float oldP1 = p.P1;
            float oldP2 = p.P2;
            Vector3 target = new Vector3(0f, 3f, -8f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.PushPull, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(oldP1, result.Params.P1);
            Assert.AreEqual(oldP2, result.Params.P2);
            Assert.Greater(result.Params.P0, 7f);
        }

        [Test]
        public void Orbit_FitsStartKeepsAngularSpeed()
        {
            var follow = FollowAt(new Vector3(1f, 0f, 1f), Quaternion.identity);
            var look = LookAt(follow.Position + Vector3.up * 1.2f);
            var ctx = Ctx(look, follow, 0f);
            var p = RigParams.DefaultFor(RigKind.Orbit);
            float oldP1 = p.P1;
            Vector3 target = new Vector3(1f, 2.5f, 1f) + new Vector3(0f, 0f, 6f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.Orbit, in p, target, Quaternion.identity, Vector3.zero,
                follow.Position, follow.Rotation, true, null, null);
            Assert.AreEqual(oldP1, result.Params.P1);
            CameraPose pose = Solve(RigKind.Orbit, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-3f, "环绕起点");
        }

        [Test]
        public void SplineFallback_OnlyChangesStartA()
        {
            var look = LookAt(Vector3.up);
            var ctx = Ctx(look, default(TargetSample), 0f);
            var p = RigParams.DefaultFor(RigKind.SplineDolly);
            p.A = new Vector3(-4f, 1.6f, -3f);
            p.B = new Vector3(4f, 1.6f, -3f);
            p.P3 = 0.5f;
            Vector3 oldB = p.B;
            Vector3 target = new Vector3(0f, 2.1f, -6f);
            ShotPositionFit.Result result = ShotPositionFit.Apply(
                RigKind.SplineDolly, in p, target, Quaternion.identity, Vector3.zero,
                Vector3.zero, Quaternion.identity, false, null, null);
            Assert.IsTrue(result.WriteParams);
            Assert.IsFalse(result.WriteSplineStart);
            Assert.AreEqual(oldB, result.Params.B);
            CameraPose pose = Solve(RigKind.SplineDolly, in result.Params, in ctx);
            AssertNear(pose.Position, target, 1e-4f, "无样条直线起点");
        }

        [Test]
        public void AuthoredKinds_MatchExpected()
        {
            Assert.IsTrue(ShotPositionFit.PositionIsAuthored(RigKind.Static, RigParams.DefaultFor(RigKind.Static), null));
            Assert.IsTrue(ShotPositionFit.PositionIsAuthored(RigKind.Shoulder, RigParams.DefaultFor(RigKind.Shoulder), null));
            Assert.IsTrue(ShotPositionFit.PositionIsAuthored(RigKind.Handheld, RigParams.DefaultFor(RigKind.Handheld), null));
            Assert.IsTrue(ShotPositionFit.PositionIsAuthored(RigKind.Pan, RigParams.DefaultFor(RigKind.Pan), null));
            Assert.IsFalse(ShotPositionFit.PositionIsAuthored(RigKind.Crane, RigParams.DefaultFor(RigKind.Crane), null));
            Assert.IsFalse(ShotPositionFit.PositionIsAuthored(RigKind.DollyTrack, RigParams.DefaultFor(RigKind.DollyTrack), null));
            Assert.IsFalse(ShotPositionFit.PositionIsAuthored(RigKind.Orbit, RigParams.DefaultFor(RigKind.Orbit), null));
            Assert.IsFalse(ShotPositionFit.PositionIsAuthored(RigKind.PushPull, RigParams.DefaultFor(RigKind.PushPull), null));
            Assert.IsFalse(ShotPositionFit.PositionIsAuthored(RigKind.SplineDolly, RigParams.DefaultFor(RigKind.SplineDolly), null));
        }
    }
}
