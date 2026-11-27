using System.Collections.Generic;
using UnityEngine;

namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 贝塞尔直角弯：沿 Prev→Corner 入弯、二次贝塞尔切 Corner，再直线到达 Next。
    /// </summary>
    public static class BezierCornerSampler
    {
        internal enum PhaseKind
        {
            Line,
            Bezier,
        }

        internal struct Phase
        {
            internal PhaseKind kind;
            public Vector3 p0;
            public Vector3 p1;
            public Vector3 control;
            public Quaternion rotStart;
            public Quaternion rotEnd;
            public float length;
        }

        static readonly List<Phase> s_phases = new List<Phase>(8);
        static float[] s_dur;

        /// <summary>进入 Clip 时从静态相位缓冲拷出，播放采样不再重建几何。</summary>
        public sealed class Playback
        {
            internal readonly List<Phase> Phases = new List<Phase>(4);
            internal bool Valid;

            public void Clear()
            {
                Phases.Clear();
                Valid = false;
            }
        }

        public static void Capture(Playback playback)
        {
            if (playback == null)
                return;

            playback.Phases.Clear();
            for (int i = 0; i < s_phases.Count; i++)
                playback.Phases.Add(s_phases[i]);
            playback.Valid = playback.Phases.Count > 0;
        }

        public struct Plan
        {
            public bool Valid;
            public Vector3 EndPosition;
            public Quaternion EndRotation;
        }

        public static float ResolveEarlyDistance(BezierCornerClipData data, PathMoveActor actor)
        {
            _ = actor;
            if (data != null)
                return Mathf.Max(0.01f, data.EarlyTurnDistance);

            return 1f;
        }

        public static float ResolveMoveSpeed(BezierCornerClipData data, PathMoveActor actor)
        {
            _ = actor;
            if (data != null)
                return DurationUtility.SafeSpeed(data.MoveSpeed);

            return DurationUtility.SafeSpeed(2f);
        }

        public static bool TryBuildPlan(
            PathMoveActor actor,
            BezierCornerClipData data,
            PathNode corner,
            PathNode prev,
            PathNode next,
            Vector3 incomingPos,
            Quaternion incomingRot,
            out Plan plan)
        {
            plan = default;
            if (data == null || actor == null)
                return false;

            Vector3 pathOffset = actor.PathOffset;
            if (!CornerManeuverUtility.TryResolveAxes(
                    actor, corner, prev, next, pathOffset,
                    out Vector3 pivot, out Vector3 dirIn, out Vector3 dirOut,
                    out float lenIn, out float lenOut))
                return false;

            float early = ResolveEarlyDistance(data, actor);
            float trimIn = ManeuverGeometry.TrimDistance(lenIn, early);
            float trimOut = ManeuverGeometry.TrimDistance(lenOut, early);
            Vector3 entry = pivot - dirIn * trimIn;
            Vector3 exit = pivot + dirOut * trimOut;
            Vector3 nextTarget = pivot + dirOut * lenOut;

            bool reverse = data.ReverseFacing;
            Vector3 faceOut = PathMoveSampler.FacingDirection(dirOut, reverse);
            Quaternion rotStart = actor.FlattenRotation(incomingRot, incomingRot);
            Quaternion rotEnd = actor.LookRotation(faceOut, rotStart);

            s_phases.Clear();
            Vector3 cur = actor.WithUpHeight(incomingPos, pivot);
            entry = actor.WithUpHeight(entry, pivot);
            exit = actor.WithUpHeight(exit, pivot);
            nextTarget = actor.WithUpHeight(nextTarget, pivot);
            pivot = actor.WithUpHeight(pivot, pivot);

            if (Vector3.Distance(cur, entry) > 1e-4f)
            {
                s_phases.Add(new Phase
                {
                    kind = PhaseKind.Line,
                    p0 = cur,
                    p1 = entry,
                    rotStart = rotStart,
                    rotEnd = rotStart,
                    length = Vector3.Distance(cur, entry),
                });
            }

            float bezierLen = ManeuverGeometry.QuadBezierLength(entry, pivot, exit);
            s_phases.Add(new Phase
            {
                kind = PhaseKind.Bezier,
                p0 = entry,
                p1 = exit,
                control = pivot,
                rotStart = rotStart,
                rotEnd = rotEnd,
                length = bezierLen,
            });

            // 出弯提前点之后沿出弯方向直线走到 Next，否则 Clip 永远到不了配置的下一节点。
            if (Vector3.Distance(exit, nextTarget) > 1e-4f)
            {
                s_phases.Add(new Phase
                {
                    kind = PhaseKind.Line,
                    p0 = exit,
                    p1 = nextTarget,
                    rotStart = rotEnd,
                    rotEnd = rotEnd,
                    length = Vector3.Distance(exit, nextTarget),
                });
            }

            plan = new Plan
            {
                Valid = s_phases.Count > 0,
                EndPosition = nextTarget,
                EndRotation = rotEnd,
            };
            return plan.Valid;
        }

        public static bool TryGetEndPose(
            PathMoveActor actor,
            BezierCornerClipData data,
            PathNode corner,
            PathNode prev,
            PathNode next,
            Vector3 incomingPos,
            Quaternion incomingRot,
            out Vector3 position,
            out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (!TryBuildPlan(
                    actor, data, corner, prev, next, incomingPos, incomingRot, out Plan plan))
                return false;

            position = plan.EndPosition;
            rotation = plan.EndRotation;
            return true;
        }

        /// <summary>
        /// 把本次机动的世界轨迹写入 <paramref name="points"/>（直线段 + 二次贝塞尔采样）。
        /// 依赖 <see cref="TryBuildPlan"/> 的静态相位缓冲，调用期间不要再嵌套构建其它贝塞尔计划。
        /// </summary>
        public static bool TryAppendPreviewPath(
            PathMoveActor actor,
            BezierCornerClipData data,
            PathNode corner,
            PathNode prev,
            PathNode next,
            Vector3 incomingPos,
            Quaternion incomingRot,
            List<Vector3> points,
            int curveSteps = 16)
        {
            if (points == null)
                return false;
            if (!TryBuildPlan(
                    actor, data, corner, prev, next, incomingPos, incomingRot, out _))
                return false;

            curveSteps = Mathf.Max(4, curveSteps);
            int before = points.Count;
            for (int i = 0; i < s_phases.Count; i++)
            {
                Phase phase = s_phases[i];
                if (phase.kind == PhaseKind.Line)
                {
                    AppendPreview(points, phase.p0);
                    AppendPreview(points, phase.p1);
                }
                else
                {
                    for (int s = 0; s <= curveSteps; s++)
                    {
                        float t = s / (float)curveSteps;
                        AppendPreview(
                            points,
                            ManeuverGeometry.QuadBezierPoint(phase.p0, phase.control, phase.p1, t));
                    }
                }
            }

            return points.Count - before >= 2;
        }

        static void AppendPreview(List<Vector3> points, Vector3 point)
        {
            if (points.Count > 0 && (points[points.Count - 1] - point).sqrMagnitude < 1e-8f)
                return;
            points.Add(point);
        }

        public static float EstimateDuration(
            BezierCornerClipData data,
            PathMoveActor actor,
            PathNode corner,
            PathNode prev,
            PathNode next,
            Vector3 incomingPos,
            Quaternion incomingRot)
        {
            if (!TryBuildPlan(
                    actor, data, corner, prev, next, incomingPos, incomingRot, out _))
                return -1f;

            float speed = ResolveMoveSpeed(data, actor);
            float total = 0f;
            for (int i = 0; i < s_phases.Count; i++)
            {
                float len = s_phases[i].length;
                total += len > 1e-6f
                    ? DurationUtility.TimeForDistance(len, speed)
                    : 0.01f;
            }

            return Mathf.Max(0.01f, total);
        }

        public static void Sample(
            PathMoveActor actor,
            BezierCornerClipData data,
            PathNode corner,
            PathNode prev,
            PathNode next,
            Vector3 incomingPos,
            Quaternion incomingRot,
            float normalizedTime)
        {
            if (actor == null || data == null)
                return;

            if (!TryBuildPlan(
                    actor, data, corner, prev, next, incomingPos, incomingRot, out _))
                return;

            SamplePhases(actor, data, s_phases, normalizedTime);
        }

        public static void Sample(
            PathMoveActor actor,
            BezierCornerClipData data,
            Playback playback,
            float normalizedTime)
        {
            if (actor == null || data == null || playback == null || !playback.Valid)
                return;

            SamplePhases(actor, data, playback.Phases, normalizedTime);
        }

        static void SamplePhases(
            PathMoveActor actor,
            BezierCornerClipData data,
            List<Phase> phases,
            float normalizedTime)
        {
            float speed = ResolveMoveSpeed(data, actor);
            AnimationCurve curve = DurationUtility.CurveOrLinear(data.MoveCurve);

            EnsureDurBuffer(phases.Count);
            float total = 0f;
            for (int i = 0; i < phases.Count; i++)
            {
                float len = phases[i].length;
                s_dur[i] = len > 1e-6f
                    ? Mathf.Max(0.01f, DurationUtility.TimeForDistance(len, speed))
                    : 0.01f;
                total += s_dur[i];
            }

            float elapsed = curve.Evaluate(Mathf.Clamp01(normalizedTime)) * total;
            float cursor = 0f;
            Transform tr = actor.MoverTransform;
            bool reverse = data.ReverseFacing;

            for (int i = 0; i < phases.Count; i++)
            {
                float dur = s_dur[i];
                if (elapsed < cursor + dur || (dur <= 1e-8f && elapsed <= cursor + 1e-8f))
                {
                    float local = dur > 1e-5f ? (elapsed - cursor) / dur : 1f;
                    local = Mathf.Clamp01(local);
                    Phase p = phases[i];
                    if (p.kind == PhaseKind.Line)
                    {
                        tr.position = Vector3.Lerp(p.p0, p.p1, local);
                        tr.rotation = p.rotEnd;
                    }
                    else
                    {
                        tr.position = ManeuverGeometry.QuadBezierPoint(p.p0, p.control, p.p1, local);
                        Vector3 tangent = ManeuverGeometry.QuadBezierTangent(p.p0, p.control, p.p1, local);
                        Vector3 faceDir = PathMoveSampler.FacingDirection(tangent, reverse);
                        if (faceDir.sqrMagnitude > 1e-8f)
                            tr.rotation = actor.LookRotation(faceDir, p.rotStart);
                        else
                            tr.rotation = Quaternion.Slerp(p.rotStart, p.rotEnd, local);
                    }

                    return;
                }

                cursor += dur;
            }

            Phase last = phases[phases.Count - 1];
            tr.position = last.p1;
            tr.rotation = last.rotEnd;
        }

        static void EnsureDurBuffer(int count)
        {
            if (s_dur == null || s_dur.Length < count)
                s_dur = new float[count];
        }
    }
}
