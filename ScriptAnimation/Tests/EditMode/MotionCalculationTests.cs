using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using NonsensicalKit.ScriptAnimation;

namespace NonsensicalKit.ScriptAnimation.Tests
{
    public class MotionCalculationTests
    {
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _owned.Count - 1; i >= 0; i--)
            {
                if (_owned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_owned[i]);
            }

            _owned.Clear();
        }

        [Test]
        public void Polyline_LengthAndSampleIncludeHeight()
        {
            var points = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 6f, 8f)
            };
            var accum = new List<float>();

            Assert.AreEqual(10f, PathQuery.GetPolylineLength(points), 1e-4f);
            PathQuery.BuildAccum(points, accum, out float total);
            Assert.AreEqual(10f, total, 1e-4f);

            Vector3 mid = PathQuery.SampleByNormalized(points, accum, total, 0.5f);
            Assert.AreEqual(0f, mid.x, 1e-4f);
            Assert.AreEqual(3f, mid.y, 1e-4f);
            Assert.AreEqual(4f, mid.z, 1e-4f);
        }

        [Test]
        public void Polyline_SampleHitsSegmentBoundaries()
        {
            var points = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                new Vector3(10f, 0f, 10f),
                new Vector3(10f, 0f, 30f)
            };
            var accum = new List<float>();
            PathQuery.BuildAccum(points, accum, out float total);
            Assert.AreEqual(40f, total, 1e-4f);

            Vector3 atCorner = PathQuery.SampleByNormalized(points, accum, total, 10f / 40f);
            Assert.AreEqual(10f, atCorner.x, 1e-4f);
            Assert.AreEqual(0f, atCorner.z, 1e-4f);

            Vector3 midSecond = PathQuery.SampleByNormalized(points, accum, total, 15f / 40f);
            Assert.AreEqual(10f, midSecond.x, 1e-4f);
            Assert.AreEqual(5f, midSecond.z, 1e-4f);

            Vector3 midThird = PathQuery.SampleByNormalized(points, accum, total, 30f / 40f);
            Assert.AreEqual(10f, midThird.x, 1e-4f);
            Assert.AreEqual(20f, midThird.z, 1e-4f);

            Vector3 end = PathQuery.SampleByNormalized(points, accum, total, 1f);
            Assert.AreEqual(30f, end.z, 1e-4f);

            Vector3 startTan = PathQuery.TangentAtNormalized(points, accum, total, 0f, Vector3.up);
            Assert.AreEqual(1f, startTan.x, 1e-3f);
            Assert.AreEqual(0f, startTan.z, 1e-3f);

            Vector3 endTan = PathQuery.TangentAtNormalized(points, accum, total, 1f, Vector3.up);
            Assert.AreEqual(0f, endTan.x, 1e-3f);
            Assert.Greater(endTan.z, 0.9f);
        }

        [Test]
        public void Path_UsesThreeDimensionalDistance()
        {
            PathNetwork network = CreateNetwork();
            PathNode start = CreateNode(network.transform, "A", new Vector3(0f, 0f, 0f));
            PathNode goal = CreateNode(network.transform, "B", new Vector3(0f, 3f, 4f));
            start.Connect(goal);
            network.CollectNodesFromChildren();

            var points = new List<Vector3>();
            Assert.IsTrue(network.TryBuildWorldPoints(start, goal, points));
            Assert.AreEqual(5f, PathQuery.GetPolylineLength(points), 1e-4f);
        }

        [Test]
        public void PathMove_RelativeOffsetShiftsEveryPoint()
        {
            PathNetwork network = CreateNetwork();
            PathNode start = CreateNode(network.transform, "A", new Vector3(0f, 1f, 0f));
            PathNode mid = CreateNode(network.transform, "B", new Vector3(2f, 1f, 0f));
            PathNode end = CreateNode(network.transform, "C", new Vector3(2f, 1f, 3f));
            start.Connect(mid);
            mid.Connect(end);
            network.CollectNodesFromChildren();

            var data = new PathMoveClipData
            {
                RelativeOffset = new Vector3(0.5f, -0.25f, 1f),
                DestinationOffset = new Vector3(0f, 0f, 0.1f)
            };
            Vector3 actorOffset = new Vector3(10f, 0f, 0f);

            var points = new List<Vector3>();
            Assert.IsTrue(PathMoveSampler.TryResolveWorldPoints(
                network, start, end, data, points, actorOffset));
            Assert.AreEqual(3, points.Count);

            Vector3 shift = data.RelativeOffset + actorOffset;
            Assert.AreEqual(new Vector3(0f, 1f, 0f) + shift, points[0]);
            Assert.AreEqual(new Vector3(2f, 1f, 0f) + shift, points[1]);
            Assert.AreEqual(new Vector3(2f, 1f, 3f) + data.DestinationOffset + shift, points[2]);
        }

        [Test]
        public void OneWayEdges_AreNotTraversableBackward()
        {
            PathNetwork network = CreateNetwork();
            PathNode a = CreateNode(network.transform, "A", new Vector3(0f, 0f, 0f));
            PathNode b = CreateNode(network.transform, "B", new Vector3(1f, 0f, 0f));
            PathNode c = CreateNode(network.transform, "C", new Vector3(2f, 0f, 0f));
            a.Connect(b, bidirectional: false);
            b.Connect(c, bidirectional: false);
            network.CollectNodesFromChildren();

            var forward = new List<PathNode>();
            Assert.IsTrue(network.TryFindPath(a, c, forward));
            CollectionAssert.AreEqual(new[] { a, b, c }, forward);

            var backward = new List<PathNode>();
            Assert.IsFalse(network.TryFindPath(c, a, backward));
            Assert.AreEqual(0, backward.Count);
        }

        [Test]
        public void ClipProgress_AppliesSpeedAndClipIn()
        {
            Assert.AreEqual(0.5f, ScriptAnimMixerBase.ClipNormalizedTime(2d, 4d, 1d, 0d), 1e-4f);
            Assert.AreEqual(1f, ScriptAnimMixerBase.ClipNormalizedTime(2d, 4d, 2d, 0d), 1e-4f);
            Assert.AreEqual(0.25f, ScriptAnimMixerBase.ClipNormalizedTime(0d, 4d, 1d, 1d), 1e-4f);
            Assert.AreEqual(1f, ScriptAnimMixerBase.ClipNormalizedTime(3d, 4d, 1d, 1d), 1e-4f);
        }

        [Test]
        public void ShortSegmentsWithPause_ReachTheEnd()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("ShortSeg");
            var points = new List<Vector3>(21);
            for (int i = 0; i <= 20; i++)
                points.Add(new Vector3(0f, 0f, i * 0.01f));

            var pauses = new List<float>(points.Count);
            for (int i = 0; i < points.Count; i++)
                pauses.Add(0f);
            pauses[10] = 0.5f;

            var accum = new List<float>(points.Count);
            PathQuery.BuildAccum(points, accum, out float total);
            var data = new PathMoveClipData
            {
                MoveSpeed = 2f,
                MoveMode = PathMoveMode.MoveOnly
            };

            PathMoveSampler.Sample(
                actor, data, points, accum, total, 1f, Quaternion.identity, pauses);

            Assert.AreEqual(points[points.Count - 1].z, actor.transform.position.z, 1e-3f);
        }

        [Test]
        public void Slope_FollowMoveDirectionPitchesOntoTheRamp()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("Slope");
            var points = new List<Vector3>
            {
                Vector3.zero,
                new Vector3(0f, 3f, 4f)
            };
            var accum = new List<float>();
            PathQuery.BuildAccum(points, accum, out float total);
            Vector3 slope = new Vector3(0f, 3f, 4f).normalized;
            Quaternion incoming = actor.LookRotation(Vector3.forward, Quaternion.identity);

            var level = new PathMoveClipData
            {
                MoveSpeed = 2f,
                RotateSpeed = 180f,
                MoveMode = PathMoveMode.RotateThenMove
            };
            PathMoveSampler.Sample(actor, level, points, accum, total, 1f, incoming);
            Vector3 flatForward = actor.transform.rotation * actor.Forward;
            Assert.Less(Mathf.Abs(flatForward.y), 0.05f);
            Assert.Greater(Vector3.Dot(actor.transform.rotation * actor.Up, Vector3.up), 0.99f);

            var sloped = new PathMoveClipData
            {
                MoveSpeed = 2f,
                RotateSpeed = 180f,
                MoveMode = PathMoveMode.RotateThenMove,
                FollowMoveDirection = true
            };
            PathMoveSampler.Sample(actor, sloped, points, accum, total, 1f, incoming);
            Assert.Greater(Vector3.Dot(actor.transform.rotation * actor.Forward, slope), 0.99f);

            PathMoveSampler.Sample(actor, sloped, points, accum, total, 0.8f, incoming);
            Assert.Greater(actor.transform.position.y, 0.2f);
            Assert.Greater(Vector3.Dot(actor.transform.rotation * actor.Forward, slope), 0.99f);

            sloped.MoveMode = PathMoveMode.MoveOnly;
            PathMoveSampler.Sample(actor, sloped, points, accum, total, 0.5f, incoming);
            Assert.AreEqual(1.5f, actor.transform.position.y, 0.05f);
            Assert.Greater(Vector3.Dot(actor.transform.rotation * actor.Forward, slope), 0.99f);

            sloped.MoveMode = PathMoveMode.FaceWhileMove;
            sloped.RotateSpeed = 360f;
            var baked = new List<Quaternion>(16);
            PathMoveSampler.BuildFaceWhileMoveRotations(
                actor, sloped, points, accum, total, incoming, baked);
            Quaternion live = PathMoveSampler.EvaluateFaceWhileMoveRotation(
                actor, sloped, points, accum, total, 1f, incoming);
            Assert.Greater(baked.Count, 1);
            Assert.Less(Quaternion.Angle(live, baked[baked.Count - 1]), 0.01f);

            PathMoveSampler.Sample(actor, sloped, points, accum, total, 1f, incoming, null, baked);
            Assert.Greater(Vector3.Dot(actor.transform.rotation * actor.Forward, slope), 0.99f);

            float levelDuration = PathMoveSampler.EstimateDuration(
                level, actor, points, incoming);
            float slopedDuration = PathMoveSampler.EstimateDuration(
                new PathMoveClipData
                {
                    MoveSpeed = 2f,
                    RotateSpeed = 180f,
                    MoveMode = PathMoveMode.RotateThenMove,
                    FollowMoveDirection = true
                },
                actor, points, incoming);
            Assert.Greater(slopedDuration, levelDuration + 0.1f);
        }

        [Test]
        public void TurnPause_AddsDurationOnlyWhenAngleExceedsThreshold()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("Rail");
            PathMoveClipData data = new PathMoveClipData
            {
                MoveSpeed = 2f,
                MoveMode = PathMoveMode.FaceWhileMove,
                RotateSpeed = 90f
            };

            float straight = Estimate(actor, data, false);
            float corner = Estimate(actor, data, true);

            Assert.AreEqual(2f, straight, 1e-3f);
            Assert.AreEqual(3.5f, corner, 1e-3f);
            Assert.AreEqual(1.5f, corner - straight, 1e-3f);
        }

        [Test]
        public void Forklift_CargoWindowSitsOnTheHold()
        {
            ForkliftAnim anim = CreateActor<ForkliftAnim>("Forklift");
            Transform station = CreatePoint("Station", new Vector3(0f, 0f, 5f));
            var data = new ForkliftClipData
            {
                Mode = ForkliftMode.PickUp,
                MoveSpeed = 1.5f,
                ForkSpeed = 0.8f,
                RotateSpeed = 90f,
                ApproachDistance = 1.2f,
                ForkEmptyHeight = 0.15f,
                ForkLoadedTravelHeight = 0.15f,
                ForkPlaceHeight = 0f,
                ForkLiftHeight = 0.5f,
                CargoSwapHoldFrames = 5
            };

            Assert.IsTrue(ForkliftSampler.TryGetCargoSwapWindow(
                anim, data, station, Vector3.zero, Quaternion.identity,
                ForkliftRotateMode.Skip, 60f, out CargoSwapWindow pickUp));

            float pre = DurationUtility.TimeForDistance(0.15f, 0.8f);
            float travel = DurationUtility.TimeForDistance(3.8f, 1.5f);
            float hold = DurationUtility.TimeForFrames(5, 60f);
            float action = DurationUtility.TimeForDistance(0.5f, 0.8f);
            float post = DurationUtility.TimeForDistance(0.35f, 0.8f);
            float content = pre + travel + hold + action + travel + post;

            Assert.AreEqual(pre + travel, pickUp.LocalStart, 1e-3f);
            Assert.AreEqual(hold, pickUp.Duration, 1e-4f);
            Assert.AreEqual(content, pickUp.ContentDuration, 1e-3f);
            Assert.IsTrue(pickUp.TryGetLocalRange(content * 2d, out double start, out double end));
            Assert.AreEqual(pickUp.LocalStart * 2d, start, 1e-3d);
            Assert.AreEqual((pickUp.LocalStart + pickUp.Duration) * 2d, end, 1e-3d);

            data.Mode = ForkliftMode.PutDown;
            Assert.IsTrue(ForkliftSampler.TryGetCargoSwapWindow(
                anim, data, station, Vector3.zero, Quaternion.identity,
                ForkliftRotateMode.Skip, 60f, out CargoSwapWindow putDown));
            float putPre = DurationUtility.TimeForDistance(0.35f, 0.8f);
            float putAction = DurationUtility.TimeForDistance(0.5f, 0.8f);
            Assert.AreEqual(putPre + travel + putAction, putDown.LocalStart, 1e-3f);
            Assert.Greater(putDown.LocalStart, pickUp.LocalStart);
            Assert.AreEqual(hold, putDown.Duration, 1e-4f);

            data.CargoSwapHoldFrames = 0;
            Assert.IsFalse(ForkliftSampler.TryGetCargoSwapWindow(
                anim, data, station, Vector3.zero, Quaternion.identity,
                ForkliftRotateMode.Skip, 60f, out _));
        }

        [Test]
        public void CargoSwapWindow_MapsThroughSpeedAndClipIn()
        {
            var window = new CargoSwapWindow
            {
                LocalStart = 1f,
                Duration = 0.5f,
                ContentDuration = 4f
            };

            Assert.IsTrue(window.TryGetLocalRange(4d, 1d, 0d, out double start, out double end));
            Assert.AreEqual(1d, start, 1e-6d);
            Assert.AreEqual(1.5d, end, 1e-6d);

            // 2 倍速：内容 1s 处在时间轴 0.5s
            Assert.IsTrue(window.TryGetLocalRange(4d, 2d, 0d, out start, out end));
            Assert.AreEqual(0.5d, start, 1e-6d);
            Assert.AreEqual(0.75d, end, 1e-6d);

            // Clip In 1s：时间轴位置整体前移 1s
            Assert.IsTrue(window.TryGetLocalRange(4d, 1d, 1d, out start, out end));
            Assert.AreEqual(0d, start, 1e-6d);
            Assert.AreEqual(0.5d, end, 1e-6d);
        }

        [Test]
        public void LatentAgv_CargoWindowSitsOnTheHold()
        {
            LatentAgvAnim anim = CreateActor<LatentAgvAnim>("Latent");
            Transform point = CreatePoint("MovePoint", new Vector3(0f, 0f, 4f));
            var data = new LatentAgvClipData
            {
                Mode = ForkliftMode.PickUp,
                MoveSpeed = 2f,
                PlatformSpeed = 0.8f,
                RotateSpeed = 90f,
                PlatformEmptyHeight = 0.15f,
                PlatformLoadedTravelHeight = 0.15f,
                PlatformPlaceHeight = 0f,
                PlatformLiftHeight = 0.5f,
                CargoSwapHoldFrames = 5
            };

            Assert.IsTrue(LatentAgvSampler.TryGetCargoSwapWindow(
                anim, data, point, Vector3.zero, Quaternion.identity,
                ForkliftRotateMode.Skip, 60f, out CargoSwapWindow pickUp));

            float pre = DurationUtility.TimeForDistance(0.15f, 0.8f);
            float hold = DurationUtility.TimeForFrames(5, 60f);
            float lift = DurationUtility.TimeForDistance(0.5f, 0.8f);
            float move = DurationUtility.TimeForDistance(4f, 2f);
            float post = DurationUtility.TimeForDistance(0.35f, 0.8f);

            Assert.AreEqual(pre, pickUp.LocalStart, 1e-3f);
            Assert.AreEqual(hold, pickUp.Duration, 1e-4f);
            Assert.AreEqual(pre + hold + lift + move + post, pickUp.ContentDuration, 1e-3f);

            data.Mode = ForkliftMode.PutDown;
            Assert.IsTrue(LatentAgvSampler.TryGetCargoSwapWindow(
                anim, data, point, Vector3.zero, Quaternion.identity,
                ForkliftRotateMode.Skip, 60f, out CargoSwapWindow putDown));
            float putPre = DurationUtility.TimeForDistance(0.35f, 0.8f);
            float putAction = DurationUtility.TimeForDistance(0.5f, 0.8f);
            Assert.AreEqual(putPre + putAction + move, putDown.LocalStart, 1e-3f);
            Assert.AreEqual(hold, putDown.Duration, 1e-4f);
        }

        [Test]
        public void StackerFork_CargoWindowSitsOnTheHold()
        {
            StackerAnim anim = CreateActor<StackerAnim>("StackerFork");
            Transform primary = CreateFork("PrimaryFork", anim.transform);
            Transform secondary = CreateFork("SecondaryFork", primary);
            SetPrivateField(anim, "m_primaryFork", primary);
            SetPrivateField(anim, "m_secondaryFork", secondary);
            // 升降轴默认与行走轴相同（本物体）。货位高度基准 = 当前升降轴 Y = 0。

            var data = new StackerForkClipData
            {
                Mode = ForkliftMode.PickUp,
                LiftOffset = 0.3f,           // 升降轴抬升量（单一，只抬一次）
                ForkTravelOffset = 0f,
                ForkPlaceOffset = 0.8f,
                ForkSpeed = 0.8f,
                SecondaryForkTravelOffset = 0f,
                SecondaryForkPlaceOffset = 0.4f,
                SecondaryForkSpeed = 0.4f,
                CargoSwapHoldFrames = 5
            };

            // 取货五段：伸叉(0→0.8) → 停顿 → 抬升(0→0.3) → 收叉(0.8→0) → 降下(0.3→0)
            // 一级伸叉：|0.8-0|/0.8=1s；二级伸叉：|0.4-0|/0.4=1s → S1(伸叉)=1s
            // 升降：|0.3|/LiftSpeed(1.2)=0.25s → S3(抬升)=S5(降下)=0.25s
            // 收叉：一级1s、二级1s → S4(收叉)=1s
            float hold = DurationUtility.TimeForFrames(5, 60f);
            Assert.IsTrue(StackerForkSampler.TryGetCargoSwapWindow(
                anim, data, 60f, out CargoSwapWindow pickUp));
            Assert.AreEqual(1f, pickUp.LocalStart, 1e-3f);          // S1 伸叉
            Assert.AreEqual(hold, pickUp.Duration, 1e-4f);           // S2 停顿
            Assert.AreEqual(1f + hold + 0.25f + 1f + 0.25f, pickUp.ContentDuration, 1e-3f);
            Assert.AreEqual(
                pickUp.ContentDuration, StackerForkSampler.EstimateDuration(anim, data, 60f), 1e-3f);

            // 停顿中点：货叉停在插入/放货位，升降轴仍在货位高度(0)
            SampleAtLocalTime(anim, data, 1f + hold * 0.5f, pickUp.ContentDuration);
            Assert.AreEqual(0.8f, primary.localPosition.z, 1e-3f);
            Assert.AreEqual(0.4f, secondary.localPosition.z, 1e-3f);
            Assert.AreEqual(0f, anim.transform.position.y, 1e-3f);  // 尚未抬升

            // 取货抬升段中点（S3 中段）：货叉仍在插入位，升降轴抬升途中
            SampleAtLocalTime(anim, data, 1f + hold + 0.25f * 0.5f, pickUp.ContentDuration);
            Assert.AreEqual(0.8f, primary.localPosition.z, 1e-3f);   // 货叉仍插入
            Assert.AreEqual(0.15f, anim.transform.position.y, 1e-3f); // (0 + 0.3)/2

            // 取货收叉段中点（S4 中段）：货叉收到一半，升降轴保持抬起高度(0.3)
            SampleAtLocalTime(anim, data, 1f + hold + 0.25f + 1f * 0.5f, pickUp.ContentDuration);
            Assert.AreEqual(0.4f, primary.localPosition.z, 1e-3f);   // (0.8 + 0)/2
            Assert.AreEqual(0.3f, anim.transform.position.y, 1e-3f); // 保持抬起高度

            // 取货末尾：货叉回行驶位，升降轴降回货位高度(0)
            SampleAtLocalTime(anim, data, pickUp.ContentDuration, pickUp.ContentDuration);
            Assert.AreEqual(0f, primary.localPosition.z, 1e-3f);
            Assert.AreEqual(0f, secondary.localPosition.z, 1e-3f);
            Assert.AreEqual(0f, anim.transform.position.y, 1e-3f);   // 降回货位高度

            // 放货五段：抬起(0→0.3) → 伸叉(0→0.8) → 降下(0.3→0) → 停顿 → 收叉(0.8→0)
            data.Mode = ForkliftMode.PutDown;
            Assert.IsTrue(StackerForkSampler.TryGetCargoSwapWindow(
                anim, data, 60f, out CargoSwapWindow putDown));
            Assert.AreEqual(0.25f + 1f + 0.25f, putDown.LocalStart, 1e-3f); // S1(抬起)+S2(伸叉)+S3(降下)
            Assert.AreEqual(hold, putDown.Duration, 1e-4f);                  // S4 停顿
            Assert.AreEqual(pickUp.ContentDuration, putDown.ContentDuration, 1e-3f);

            // 放货停顿中点：升降轴已降回货位高度(0)，货叉仍在插入位（尚未收叉）
            SampleAtLocalTime(anim, data, 1.5f + hold * 0.5f, putDown.ContentDuration);
            Assert.AreEqual(0.8f, primary.localPosition.z, 1e-3f);
            Assert.AreEqual(0.4f, secondary.localPosition.z, 1e-3f);
            Assert.AreEqual(0f, anim.transform.position.y, 1e-3f);   // 已落到货位高度

            // 放货抬起段中点（S1 中段）：货叉仍在行驶位(0)，升降轴抬升途中
            SampleAtLocalTime(anim, data, 0.25f * 0.5f, putDown.ContentDuration);
            Assert.AreEqual(0f, primary.localPosition.z, 1e-3f);      // 货叉未伸出
            Assert.AreEqual(0.15f, anim.transform.position.y, 1e-3f); // 抬升途中 (0+0.3)/2

            // 放货伸叉段中点（S2 中段）：升降轴已到抬起高度(0.3)，货叉伸到一半
            SampleAtLocalTime(anim, data, 0.25f + 1f * 0.5f, putDown.ContentDuration);
            Assert.AreEqual(0.4f, primary.localPosition.z, 1e-3f);   // (0 + 0.8)/2
            Assert.AreEqual(0.2f, secondary.localPosition.z, 1e-3f); // (0 + 0.4)/2
            Assert.AreEqual(0.3f, anim.transform.position.y, 1e-3f); // 已抬起到位

            // 放货降下段中点（S3 中段）：货叉仍在插入位，升降轴降到一半
            SampleAtLocalTime(anim, data, 0.25f + 1f + 0.25f * 0.5f, putDown.ContentDuration);
            Assert.AreEqual(0.8f, primary.localPosition.z, 1e-3f);   // 货叉仍插入
            Assert.AreEqual(0.15f, anim.transform.position.y, 1e-3f); // (0.3 + 0)/2

            // 放货收叉段中点（S5 中段）：货物已放下，货叉收到一半，升降保持货位高度
            SampleAtLocalTime(anim, data, 1.5f + hold + 1f * 0.5f, putDown.ContentDuration);
            Assert.AreEqual(0.4f, primary.localPosition.z, 1e-3f);   // (0.8 + 0)/2
            Assert.AreEqual(0f, anim.transform.position.y, 1e-3f);

            // 放货末尾：货叉收回，升降轴仍在货位高度(0)
            SampleAtLocalTime(anim, data, putDown.ContentDuration, putDown.ContentDuration);
            Assert.AreEqual(0f, primary.localPosition.z, 1e-3f);
            Assert.AreEqual(0f, anim.transform.position.y, 1e-3f);

            data.CargoSwapHoldFrames = 0;
            Assert.IsFalse(StackerForkSampler.TryGetCargoSwapWindow(anim, data, 60f, out _));
        }

        /// <summary>
        /// 按 Clip 本地秒数采样。货位高度基准显式传 0（等价 Clip 开场锁存值），
        /// 与 Mixer 用 <see cref="StackerForkBehaviour.EnsureSlotHeight"/> 一致，采样顺序不再互相污染。
        /// </summary>
        static void SampleAtLocalTime(
            StackerAnim anim, StackerForkClipData data, float localTime, float contentDuration)
        {
            StackerForkSampler.Sample(anim, data, localTime / contentDuration, 0f, 60f);
        }

        [Test]
        public void StackerFork_LockedSlotHeightKeepsLiftStable()
        {
            StackerAnim anim = CreateActor<StackerAnim>("StackerForkLock");
            Transform primary = CreateFork("PrimaryFork", anim.transform);
            SetPrivateField(anim, "m_primaryFork", primary);

            var data = new StackerForkClipData
            {
                Mode = ForkliftMode.PickUp,
                LiftOffset = 0.3f,
                ForkTravelOffset = 0f,
                ForkPlaceOffset = 0.8f,
                ForkSpeed = 0.8f,
                CargoSwapHoldFrames = 5
            };

            float duration = StackerForkSampler.EstimateDuration(anim, data, 60f);
            float hold = DurationUtility.TimeForFrames(5, 60f);
            float liftMidTime = 1f + hold + 0.125f; // S3 抬升段中点

            // 锁存基准：同一时刻连续采样多次，升降高度必须一致（旧实现每帧把当前高度当基准，会越叠越高）
            StackerForkSampler.Sample(anim, data, liftMidTime / duration, 0f, 60f);
            float first = anim.transform.position.y;
            StackerForkSampler.Sample(anim, data, liftMidTime / duration, 0f, 60f);
            StackerForkSampler.Sample(anim, data, liftMidTime / duration, 0f, 60f);
            Assert.AreEqual(0.15f, first, 1e-3f);
            Assert.AreEqual(first, anim.transform.position.y, 1e-4f);

            // 缓存在 Behaviour 上：锁存后即使升降轴被别处挪动，本 Clip 仍用开场值
            var behaviour = new StackerForkBehaviour();
            anim.transform.position = new Vector3(0f, 0f, 0f);
            float cached = behaviour.EnsureSlotHeight(anim);
            anim.transform.position = new Vector3(0f, 5f, 0f);
            Assert.AreEqual(cached, behaviour.EnsureSlotHeight(anim), 1e-4f);
        }

        [Test]
        public void StackerFork_DegenerateOffsetsKeepVisibleDuration()
        {
            StackerAnim anim = CreateActor<StackerAnim>("StackerForkDegenerate");
            Transform primary = CreateFork("PrimaryFork", anim.transform);
            SetPrivateField(anim, "m_primaryFork", primary);

            var data = new StackerForkClipData
            {
                LiftOffset = 0f,
                ForkTravelOffset = 0f,
                ForkPlaceOffset = 0f,
                CargoSwapHoldFrames = 0
            };

            Assert.IsTrue(StackerForkSampler.IsDegenerate(anim, data));
            Assert.AreEqual(
                DurationUtility.DegeneratePathHoldDuration,
                StackerForkSampler.EstimateDuration(anim, data, 60f),
                1e-3f);

            // 退化时放货也要能取到停顿窗口（原来停顿段固定在 S2，放货取不到）
            data.Mode = ForkliftMode.PutDown;
            Assert.IsTrue(StackerForkSampler.TryGetCargoSwapWindow(
                anim, data, 60f, out CargoSwapWindow degeneratePutDown));
            Assert.AreEqual(0f, degeneratePutDown.LocalStart, 1e-3f);
            Assert.AreEqual(
                DurationUtility.DegeneratePathHoldDuration,
                degeneratePutDown.ContentDuration,
                1e-3f);
            data.Mode = ForkliftMode.PickUp;

            data.ForkPlaceOffset = 0.8f;
            Assert.IsFalse(StackerForkSampler.IsDegenerate(anim, data));
            Assert.Greater(
                StackerForkSampler.EstimateDuration(anim, data, 60f),
                DurationUtility.DegeneratePathHoldDuration);
        }

        [Test]
        public void Stacker_StartFallsBackToCurrentSlotWhenNothingConfigured()
        {
            StackerAnim anim = CreateActor<StackerAnim>("StackerNoStart");
            anim.transform.position = new Vector3(3f, 1.5f, 4f);

            var data = new StackerClipData(); // HasStartCell = false
            Assert.IsFalse(data.HasStartCell);

            // 无 StartCell / 前序 / Home：原来直接返回 false，整段 Clip 不采样（机器卡死），
            // 现在退回当前货位，至少能从场景摆放位置走起来。
            Assert.IsTrue(StackerSampler.TryResolveStartWorld(
                anim, data, StackerSampler.TimelineStartFallback.None, out Vector3 start));
            Assert.AreEqual(3f, start.x, 1e-3f);
            Assert.AreEqual(4f, start.z, 1e-3f);
        }

        [Test]
        public void PathMoveActor_NoHomeUsesCapturedScenePose()
        {
            PathMoveActor rail = CreateActor<PathMoveActor>("RailNoHome");
            rail.transform.position = new Vector3(2f, 0f, 3f);

            rail.ResolveHomePoseOrFallback(out Vector3 first, out _, "test");
            Assert.AreEqual(2f, first.x, 1e-3f);
            Assert.AreEqual(3f, first.z, 1e-3f);

            // 模拟采样已把 Body 驱动到别处：锁存值不能跟着走，否则 scrub 时起点会漂。
            rail.transform.position = new Vector3(10f, 0f, 10f);
            rail.ResolveHomePoseOrFallback(out Vector3 second, out _, "test");
            Assert.AreEqual(first.x, second.x, 1e-4f);
            Assert.AreEqual(first.z, second.z, 1e-4f);

            // 显式重置后重新按当前位置捕获。
            rail.ResetLiveHomeCapture();
            rail.ResolveHomePoseOrFallback(out Vector3 third, out _, "test");
            Assert.AreEqual(10f, third.x, 1e-3f);
        }

        [Test]
        public void PathMoveActor_ApplyClipDefaultsCopiesModeAndFacing()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("ClipDefaults");
            SetPrivateField(actor, "m_moveMode", PathMoveMode.RotateThenMove);
            SetPrivateField(actor, "m_reverseFacing", true);
            SetPrivateField(actor, "m_followMoveDirection", true);
            SetPrivateField(actor, "m_autoSyncDuration", false);

            var path = new PathMoveClipData();
            actor.ApplyClipDefaults(path);
            Assert.AreEqual(PathMoveMode.RotateThenMove, path.MoveMode);
            Assert.IsTrue(path.ReverseFacing);
            Assert.IsTrue(path.FollowMoveDirection);
            Assert.IsFalse(path.AutoSyncDuration);

            var corner = new BezierCornerClipData();
            actor.ApplyClipDefaults(corner);
            Assert.IsTrue(corner.ReverseFacing);
            Assert.IsFalse(corner.AutoSyncDuration);
        }

        [Test]
        public void StackerFork_LegacyClipDataGetsDefaultHold()
        {
            var data = new StackerForkClipData
            {
                CargoSwapHoldFrames = 0,
                HoldMigrated = false
            };

            Assert.AreEqual(5, data.ResolveCargoSwapHoldFrames());
            data.HoldMigrated = true;
            Assert.AreEqual(0, data.ResolveCargoSwapHoldFrames());
        }

        [Test]
        public void WarnOnce_SuppressesRepeatedHomeMessage()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("HomeWarn");
            ScriptAnimWarn.Clear();
            int count = 0;
            Application.LogCallback handler = (condition, stack, type) =>
            {
                if (type == LogType.Warning && condition.Contains("未配置默认 Home"))
                    count++;
            };

            Application.logMessageReceived += handler;
            try
            {
                actor.ResolveHomePoseOrFallback(out _, out _, "HomeWarn");
                actor.ResolveHomePoseOrFallback(out _, out _, "HomeWarn");
                actor.ResolveHomePositionOrFallback("HomeWarn");
            }
            finally
            {
                Application.logMessageReceived -= handler;
                ScriptAnimWarn.Clear();
            }

            Assert.AreEqual(2, count);
        }

        [Test]
        public void DegeneratePath_KeepsVisibleHoldDuration()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("DegeneratePath");

            // 起点终点同一个节点：TryFindPath 返回单节点，采样器补成两个重合点。
            PathNetwork network = CreateNetwork();
            PathNode same = CreateNode(network.transform, "Same", new Vector3(2f, 1f, 3f));
            var data = new PathMoveClipData
            {
                MoveSpeed = 2f,
                RotateSpeed = 90f,
                MoveMode = PathMoveMode.FaceWhileMove
            };

            var points = new List<Vector3>();
            var pauses = new List<float>();
            Assert.IsTrue(PathMoveSampler.TryResolveWorldPoints(
                network, same, same, data, points, default, pauses));
            Assert.AreEqual(2, points.Count);
            Assert.Less(PathQuery.GetPolylineLength(points), 1e-6f);

            // 零长度路径必须保留可见占位时长，不能压到 0.01s 让 Clip 看不见。
            float expected = DurationUtility.DegeneratePathHoldDuration;
            Assert.Greater(expected, 0.5f);
            Assert.AreEqual(
                expected,
                PathMoveSampler.EstimateDuration(data, actor, points, Quaternion.identity, pauses),
                1e-4f);

            // 三种转向方式统一处理。
            data.MoveMode = PathMoveMode.RotateThenMove;
            Assert.AreEqual(
                expected,
                PathMoveSampler.EstimateDuration(data, actor, points, Quaternion.identity, pauses),
                1e-4f);
            data.MoveMode = PathMoveMode.MoveOnly;
            Assert.AreEqual(
                expected,
                PathMoveSampler.EstimateDuration(data, actor, points, Quaternion.identity, pauses),
                1e-4f);

            // 采样不抛异常，位置停在重合点。
            var accum = new List<float>();
            PathQuery.BuildAccum(points, accum, out float total);
            PathMoveSampler.Sample(actor, data, points, accum, total, 1f, Quaternion.identity);
            Assert.AreEqual(2f, actor.transform.position.x, 1e-4f);
        }

        [Test]
        public void DegenerateDirectMove_KeepsVisibleHoldDuration()
        {
            PathMoveActor actor = CreateActor<PathMoveActor>("DegenerateDirect");
            Transform point = CreatePoint("Same", new Vector3(4f, 1f, 2f));
            var data = new DirectMoveClipData { MoveSpeed = 2f };

            Assert.IsTrue(DirectMoveSampler.TryResolveEndpoints(
                point, point, data, out Vector3 start, out Vector3 end));
            Assert.AreEqual(start, end);

            Assert.AreEqual(
                DurationUtility.DegeneratePathHoldDuration,
                DirectMoveSampler.EstimateDuration(data, actor, start, end),
                1e-4f);
        }

        float Estimate(PathMoveActor actor, PathMoveClipData data, bool corner)
        {
            PathNetwork network = CreateNetwork();
            PathNode start = CreateNode(network.transform, "S", Vector3.zero);
            PathNode mid = CreateNode(network.transform, "M", new Vector3(0f, 0f, 2f));
            PathNode end = CreateNode(
                network.transform,
                "E",
                corner ? new Vector3(2f, 0f, 2f) : new Vector3(0f, 0f, 4f));
            SetPause(mid, 1.5f);
            start.Connect(mid);
            mid.Connect(end);
            network.CollectNodesFromChildren();

            var points = new List<Vector3>();
            var pauses = new List<float>();
            Assert.IsTrue(PathMoveSampler.TryResolveWorldPoints(
                network, start, end, data, points, default, pauses));
            return PathMoveSampler.EstimateDuration(
                data, actor, points, Quaternion.identity, pauses);
        }

        [Test]
        public void SwingFlip_PeakTimesMatchFirstExtremeOfEachSway()
        {
            var data = new SwingFlipClipData
            {
                StartDelay = 0.2f,
                SwayDuration = 0.4f,
                FlipDuration = 0.5f
            };

            var p = SwingFlipSampler.Resolve(null, data);
            Assert.AreEqual(0.2f + 0.4f * 0.25f, p.FirstPeakTime, 1e-4f);
            Assert.AreEqual(0.2f + 0.4f + 0.5f + 0.4f * 0.25f, p.SecondPeakTime, 1e-4f);

            Assert.IsTrue(SwingFlipSampler.TryGetPeakLocalTimes(
                null, data, p.TotalDuration, out double first, out double second));
            Assert.AreEqual(p.FirstPeakTime, (float)first, 1e-4f);
            Assert.AreEqual(p.SecondPeakTime, (float)second, 1e-4f);

            Assert.IsTrue(SwingFlipSampler.TryGetPeakLocalTimes(
                null, data, p.TotalDuration * 2f, out double scaledFirst, out double scaledSecond));
            Assert.AreEqual(p.FirstPeakTime * 2f, (float)scaledFirst, 1e-4f);
            Assert.AreEqual(p.SecondPeakTime * 2f, (float)scaledSecond, 1e-4f);
        }

        [Test]
        public void SwingFlip_ClearBaseThenRecaptureUsesNewRotation()
        {
            var anim = CreateActor<SwingFlipAnim>("SwingFlip");
            anim.transform.localRotation = Quaternion.Euler(0f, 10f, 0f);

            anim.ApplyPose(0f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);
            anim.ApplySampledPose(25f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);
            Assert.Greater(Quaternion.Angle(anim.transform.localRotation, Quaternion.Euler(0f, 10f, 0f)), 1f);

            anim.ClearBase();
            anim.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            anim.ApplySampledPose(0f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);

            Assert.Less(Quaternion.Angle(anim.transform.localRotation, Quaternion.Euler(0f, 90f, 0f)), 0.1f);
            anim.ApplySampledPose(0f, 180f, SwingFlipAxis.X, SwingFlipAxis.Y);
            Assert.Less(
                Quaternion.Angle(
                    anim.transform.localRotation,
                    Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 180f, 0f)),
                0.2f);
        }

        [Test]
        public void SwingFlip_ExternalRotationChangeRebasesPreview()
        {
            var anim = CreateActor<SwingFlipAnim>("SwingFlipRebase");
            anim.transform.localRotation = Quaternion.identity;
            anim.ApplySampledPose(0f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);

            anim.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            anim.ApplySampledPose(0f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);

            Assert.Less(Quaternion.Angle(anim.transform.localRotation, Quaternion.Euler(0f, 45f, 0f)), 0.1f);
            anim.ApplySampledPose(20f, 0f, SwingFlipAxis.X, SwingFlipAxis.Y);
            Assert.Less(
                Quaternion.Angle(
                    anim.transform.localRotation,
                    Quaternion.Euler(0f, 45f, 0f) * Quaternion.Euler(20f, 0f, 0f)),
                0.2f);
        }

        PathNetwork CreateNetwork()
        {
            var go = new GameObject("Network");
            _owned.Add(go);
            var network = go.AddComponent<PathNetwork>();
            network.AutoLinkOnAwake = false;
            return network;
        }

        PathNode CreateNode(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.AddComponent<PathNode>();
        }

        Transform CreatePoint(string name, Vector3 position)
        {
            var go = new GameObject(name);
            _owned.Add(go);
            go.transform.position = position;
            go.AddComponent<ScriptAnimPoint>();
            return go.transform;
        }

        T CreateActor<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _owned.Add(go);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            return go.AddComponent<T>();
        }

        Transform CreateFork(string name, Transform parent)
        {
            var go = new GameObject(name);
            _owned.Add(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        static void SetPrivateField(object target, string name, object value)
        {
            target.GetType()
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
        }

        static void SetPause(PathNode node, float duration)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            node.GetType().GetField("m_pauseOnPass", flags).SetValue(node, true);
            node.GetType().GetField("m_pauseDuration", flags).SetValue(node, duration);
        }
    }
}
