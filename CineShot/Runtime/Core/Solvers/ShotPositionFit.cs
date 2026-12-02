using UnityEngine;

namespace CineShot.Core
{
    /// <summary>
    /// 把世界机位反写回 RigParams / 样条起点。
    /// 位置在片段内相对锚点不变的机位：改计算参数；会走路径的机位：只改进起点。
    /// </summary>
    public static class ShotPositionFit
    {
        public struct Result
        {
            public RigParams Params;
            public bool WriteParams;
            public bool WriteSplineStart;
            public CineSpline Spline;
            public Vector3 SplineStart;
        }

        public static bool HasKnots(CineSpline spline)
        {
            return spline != null && spline.knots != null && spline.knots.Length > 0;
        }

        /// <summary>机位主体位置在片段内不随时间变（相对跟随锚点固定）。</summary>
        public static bool PositionIsAuthored(RigKind kind, in RigParams p, CineSpline cameraSpline)
        {
            switch (kind)
            {
                case RigKind.Static:
                case RigKind.Shoulder:
                case RigKind.Handheld:
                    return true;
                case RigKind.Pan:
                    return p.I0 == 0 || !HasKnots(cameraSpline);
                default:
                    return false;
            }
        }

        public static Vector3 StripComposition(Vector3 worldPos, Quaternion worldRot, Vector3 composition)
        {
            if (composition.sqrMagnitude <= 1e-10f)
                return worldPos;
            if (worldRot.x == 0f && worldRot.y == 0f && worldRot.z == 0f && worldRot.w == 0f)
                worldRot = Quaternion.identity;
            return worldPos - worldRot * composition;
        }

        public static Result Apply(
            RigKind kind,
            in RigParams current,
            Vector3 worldPosition,
            Quaternion worldRotation,
            Vector3 composition,
            Vector3 anchor,
            Quaternion anchorRot,
            bool followValid,
            CineSpline pathSpline,
            CineSpline cameraSpline)
        {
            if (anchorRot.x == 0f && anchorRot.y == 0f && anchorRot.z == 0f && anchorRot.w == 0f)
                anchorRot = Quaternion.identity;
            Vector3 desired = StripComposition(worldPosition, worldRotation, composition);
            var result = new Result
            {
                Params = current,
                WriteParams = true
            };

            switch (kind)
            {
                case RigKind.Static:
                case RigKind.Handheld:
                    result.Params.A = Quaternion.Inverse(anchorRot) * (desired - anchor);
                    break;
                case RigKind.Shoulder:
                    FitShoulder(ref result.Params, desired, anchor, anchorRot);
                    break;
                case RigKind.Pan:
                    if (!PositionIsAuthored(kind, in current, cameraSpline))
                    {
                        result.WriteParams = false;
                        result.WriteSplineStart = true;
                        result.Spline = cameraSpline;
                        result.SplineStart = desired;
                    }
                    else
                        result.Params.A = desired - anchor;
                    break;
                case RigKind.DollyTrack:
                    FitDollyStart(ref result.Params, desired);
                    break;
                case RigKind.Crane:
                    result.Params.A = desired - anchor;
                    break;
                case RigKind.PushPull:
                    FitPushPullStart(ref result.Params, desired, anchor, anchorRot, followValid);
                    break;
                case RigKind.Orbit:
                    FitOrbitStart(ref result.Params, desired, followValid ? anchor : current.B);
                    break;
                case RigKind.SplineDolly:
                    if (HasKnots(pathSpline))
                    {
                        result.WriteParams = false;
                        result.WriteSplineStart = true;
                        result.Spline = pathSpline;
                        result.SplineStart = desired;
                    }
                    else
                        result.Params.A = desired - Vector3.up * current.P3;
                    break;
                default:
                    result.WriteParams = false;
                    break;
            }

            return result;
        }

        static void FitShoulder(ref RigParams p, Vector3 desired, Vector3 anchor, Quaternion anchorRot)
        {
            p.P1 = desired.y - anchor.y;
            Vector3 horizontal = desired - anchor - Vector3.up * p.P1;
            horizontal -= anchorRot * (Vector3.back * 0.35f);
            Vector3 local = Quaternion.Inverse(anchorRot) * horizontal;
            p.P0 = Mathf.Abs(local.x);
            p.I0 = local.x >= 0f ? 1 : -1;
        }

        static void FitDollyStart(ref RigParams p, Vector3 desired)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 along, side, up;
                DollyTrackSolver.TrackFrame(p.A, p.B, out along, out side, out up);
                p.A = desired - side * p.P1 - up * p.P2;
            }
        }

        static void FitPushPullStart(ref RigParams p, Vector3 desired, Vector3 anchor, Quaternion anchorRot, bool followValid)
        {
            Vector3 back = followValid ? -(anchorRot * Vector3.forward) : Vector3.back;
            if (back.sqrMagnitude < 1e-6f)
                back = Vector3.back;
            back.Normalize();
            p.P0 = Mathf.Max(0.2f, Vector3.Dot(desired - anchor, back));
        }

        static void FitOrbitStart(ref RigParams p, Vector3 desired, Vector3 center)
        {
            Vector3 flat = desired - center;
            p.P3 = flat.y;
            flat.y = 0f;
            if (flat.sqrMagnitude <= 1e-8f)
                return;
            p.P2 = Mathf.Max(0.2f, flat.magnitude);
            p.P0 = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }
    }
}
