using UnityEngine;

namespace CineShot.Core
{
    [CreateAssetMenu(menuName = "CineShot/样条资产", fileName = "CineSpline_")]
    public class CineSpline : ScriptableObject
    {
        public Vector3[] knots = new Vector3[]
        {
            new Vector3(-4f, 1.6f, -3f),
            new Vector3(-1f, 1.8f, -4f),
            new Vector3(1f, 1.8f, -4f),
            new Vector3(4f, 1.6f, -3f)
        };
        public float tension = 0.5f;
        [Tooltip("开启=贝塞尔圆滑曲线；关闭=点间直线段")]
        public bool smooth = true;
        [Tooltip("首尾相连自动闭合成环")]
        public bool closed;
        [HideInInspector]
        public Vector3[] tangents;
        [HideInInspector]
        public Vector3[] tangentIn;

        Vector3[] m_ArcPos;
        float[] m_ArcDist;
        int m_ArcStamp = int.MinValue;

        public int SegmentCount
        {
            get
            {
                if (knots == null || knots.Length < 2)
                    return 0;
                return closed ? knots.Length : knots.Length - 1;
            }
        }

        public bool HasCustomTangents
        {
            get { return tangents != null && knots != null && tangents.Length == knots.Length; }
        }

        public bool HasIndependentIn
        {
            get { return tangentIn != null && knots != null && tangentIn.Length == knots.Length; }
        }

        public int ContentHash
        {
            get { return ComputeStamp(); }
        }

        public Vector3 Evaluate(float u)
        {
            if (knots == null || knots.Length == 0)
                return Vector3.zero;
            if (knots.Length == 1)
                return knots[0];

            u = Mathf.Clamp01(u);
            EnsureArc();
            float target = u * m_ArcDist[m_ArcDist.Length - 1];
            int hi = 1;
            int last = m_ArcDist.Length - 1;
            while (hi < last && m_ArcDist[hi] < target)
                hi++;
            int lo = hi - 1;
            float span = m_ArcDist[hi] - m_ArcDist[lo];
            float t = span > 1e-6f ? (target - m_ArcDist[lo]) / span : 0f;
            return Vector3.Lerp(m_ArcPos[lo], m_ArcPos[hi], t);
        }

        /// <summary>按段内参数取样（非弧长）。编辑器插点和 Catmull-Rom 等价测试用。</summary>
        public Vector3 EvaluateSegment(int segment, float t)
        {
            int segs = SegmentCount;
            if (segs <= 0)
                return knots != null && knots.Length > 0 ? knots[0] : Vector3.zero;
            if (segment < 0)
                segment = 0;
            else if (segment >= segs)
                segment = segs - 1;
            t = Mathf.Clamp01(t);
            int i1 = closed ? (segment + 1) % knots.Length : segment + 1;
            if (!smooth)
                return Vector3.Lerp(knots[segment], knots[i1], t);
            return BezierSeg(segment, i1, t);
        }

        public void ReplaceCurve(Vector3[] newKnots, Vector3[] newOut, Vector3[] newIn, bool newClosed)
        {
            knots = newKnots;
            tangents = newOut;
            tangentIn = newIn;
            closed = newClosed;
            m_ArcStamp = int.MinValue;
        }

        int ComputeStamp()
        {
            int n = knots != null ? knots.Length : 0;
            int stamp = n * 397 ^ tension.GetHashCode();
            stamp = stamp * 397 ^ (smooth ? 1 : 0);
            stamp = stamp * 397 ^ (closed ? 1 : 0);
            stamp = stamp * 397 ^ (tangents != null ? tangents.Length : 0);
            stamp = stamp * 397 ^ (tangentIn != null ? tangentIn.Length : 0);
            for (int i = 0; i < n; i++)
                stamp = stamp * 397 ^ knots[i].GetHashCode();
            if (HasCustomTangents)
            {
                for (int i = 0; i < tangents.Length; i++)
                    stamp = stamp * 397 ^ tangents[i].GetHashCode();
            }
            if (HasIndependentIn)
            {
                for (int i = 0; i < tangentIn.Length; i++)
                    stamp = stamp * 397 ^ tangentIn[i].GetHashCode();
            }
            return stamp;
        }

        void EnsureArc()
        {
            int stamp = ComputeStamp();
            if (stamp == m_ArcStamp && m_ArcPos != null)
                return;
            m_ArcStamp = stamp;
            const int steps = 24;
            int segments = SegmentCount;
            int count = segments * steps + 1;
            if (m_ArcPos == null || m_ArcPos.Length != count)
            {
                m_ArcPos = new Vector3[count];
                m_ArcDist = new float[count];
            }
            m_ArcPos[0] = EvaluateUniform(0f);
            m_ArcDist[0] = 0f;
            float denom = count - 1;
            for (int i = 1; i < count; i++)
            {
                m_ArcPos[i] = EvaluateUniform(i / denom);
                m_ArcDist[i] = m_ArcDist[i - 1] + Vector3.Distance(m_ArcPos[i - 1], m_ArcPos[i]);
            }
        }

        /// <summary>出柄偏移：自定义或按邻居自动（Catmull-Rom 等价）。</summary>
        public Vector3 Tangent(int i)
        {
            int n = knots != null ? knots.Length : 0;
            if (n == 0 || i < 0 || i >= n)
                return Vector3.zero;
            if (HasCustomTangents)
                return tangents[i];
            return AutoTangent(i);
        }

        /// <summary>入柄偏移（Unity 约定：从点指向入柄）。无独立入柄时为出柄的镜像。</summary>
        public Vector3 TangentIn(int i)
        {
            int n = knots != null ? knots.Length : 0;
            if (n == 0 || i < 0 || i >= n)
                return Vector3.zero;
            if (HasIndependentIn)
                return tangentIn[i];
            return -Tangent(i);
        }

        /// <summary>按邻居生成点 i 的出柄偏移（与历史 Catmull-Rom 曲线完全等价）。tension 越大柄越短、拐弯越硬。</summary>
        public Vector3 AutoTangent(int i)
        {
            int n = knots != null ? knots.Length : 0;
            if (n < 2)
                return Vector3.zero;
            float s = (1f - tension) * 0.5f / 3f;
            if (closed)
                return (knots[(i + 1) % n] - knots[(i - 1 + n) % n]) * s;
            if (i <= 0)
                return (knots[1] - knots[0]) * s;
            if (i >= n - 1)
                return (knots[n - 1] - knots[n - 2]) * s;
            return (knots[i + 1] - knots[i - 1]) * s;
        }

        Vector3 EvaluateUniform(float u)
        {
            int segs = SegmentCount;
            if (segs <= 0)
                return knots[0];
            int n = knots.Length;
            float scaled = Mathf.Clamp01(u) * segs;
            int i = Mathf.Min((int)scaled, segs - 1);
            float t = scaled - i;
            int i1 = closed ? (i + 1) % n : i + 1;
            if (!smooth)
                return Vector3.Lerp(knots[i], knots[i1], t);
            return BezierSeg(i, i1, t);
        }

        /// <summary>三次贝塞尔：P1 = knots[i0]+出柄，P2 = knots[i1]+入柄。</summary>
        Vector3 BezierSeg(int i0, int i1, float t)
        {
            Vector3 p0 = knots[i0];
            Vector3 p1 = p0 + Tangent(i0);
            Vector3 p3 = knots[i1];
            Vector3 p2 = p3 + TangentIn(i1);
            float u = 1f - t;
            float u2 = u * u;
            float t2 = t * t;
            return u2 * u * p0
                 + 3f * u2 * t * p1
                 + 3f * u * t2 * p2
                 + t2 * t * p3;
        }
    }
}
