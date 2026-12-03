using CineShot.Core;
using NUnit.Framework;
using UnityEngine;

namespace CineShot.Tests
{
    public class CineSplineTests
    {
        CineSpline NewSpline(Vector3[] knots)
        {
            var s = ScriptableObject.CreateInstance<CineSpline>();
            s.knots = knots;
            return s;
        }

        [Test]
        public void OpenSmooth_EndpointsPassThrough()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(2f, 1f, 0f),
                new Vector3(3f, 0f, 0f)
            });
            try
            {
                Assert.Less((s.Evaluate(0f) - new Vector3(0f, 0f, 0f)).sqrMagnitude, 1e-6f);
                Assert.Less((s.Evaluate(1f) - new Vector3(3f, 0f, 0f)).sqrMagnitude, 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void Linear_MidpointOnStraightLine()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(3f, 0f, 0f)
            });
            s.smooth = false;
            try
            {
                Assert.Less((s.Evaluate(0.5f) - new Vector3(1.5f, 0f, 0f)).sqrMagnitude, 1e-4f);
                Assert.Less((s.EvaluateSegment(1, 0.5f) - new Vector3(1.5f, 0f, 0f)).sqrMagnitude, 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void Closed_LoopsBackToStart()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 0f, 1f),
                new Vector3(0f, 0f, 1f)
            });
            s.closed = true;
            try
            {
                Vector3 start = s.Evaluate(0f);
                Vector3 end = s.Evaluate(1f);
                Assert.Less((end - start).sqrMagnitude, 1e-6f);
                var open = NewSpline(new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(1f, 0f, 1f),
                    new Vector3(0f, 0f, 1f)
                });
                try
                {
                    Assert.Greater(ArcLength(s), ArcLength(open) + 0.5f);
                }
                finally
                {
                    Object.DestroyImmediate(open);
                }
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void ClosedLinear_MidpointsOnLoopSegments()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 0f, 1f),
                new Vector3(0f, 0f, 1f)
            });
            s.smooth = false;
            s.closed = true;
            try
            {
                Assert.Less((s.Evaluate(0.125f) - new Vector3(0.5f, 0f, 0f)).sqrMagnitude, 1e-4f);
                Assert.Less((s.Evaluate(0.875f) - new Vector3(0f, 0f, 0.5f)).sqrMagnitude, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void AutoTangents_MatchLegacyCatmullRom()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(2f, 1f, 0f),
                new Vector3(3f, 0f, 0f)
            });
            s.tension = 0.35f;
            try
            {
                int n = s.knots.Length;
                for (int seg = 0; seg < n - 1; seg++)
                {
                    Vector3 p0 = s.knots[Mathf.Max(seg - 1, 0)];
                    Vector3 p1 = s.knots[seg];
                    Vector3 p2 = s.knots[seg + 1];
                    Vector3 p3 = s.knots[Mathf.Min(seg + 2, n - 1)];
                    for (int k = 0; k <= 8; k++)
                    {
                        float t = k / 8f;
                        Vector3 expected = CatmullRom(p0, p1, p2, p3, t, s.tension);
                        Vector3 actual = s.EvaluateSegment(seg, t);
                        Assert.Less((actual - expected).sqrMagnitude, 1e-6f);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void AutoTangents_MatchMaterializedCurve()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(2f, 1f, 0f),
                new Vector3(3f, 0f, 0f)
            });
            try
            {
                var samples = new Vector3[9];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = s.Evaluate(i / (samples.Length - 1f));
                s.tangents = new Vector3[s.knots.Length];
                for (int i = 0; i < s.knots.Length; i++)
                    s.tangents[i] = s.AutoTangent(i);
                for (int i = 0; i < samples.Length; i++)
                {
                    Vector3 again = s.Evaluate(i / (samples.Length - 1f));
                    Assert.Less((again - samples[i]).sqrMagnitude, 1e-6f);
                }
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void IndependentIn_BreaksMirror()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f)
            });
            s.tangents = new[] { new Vector3(0.3f, 0f, 0f), new Vector3(0.3f, 0f, 0f) };
            s.tangentIn = new[] { new Vector3(-0.3f, 0f, 0f), new Vector3(0f, 0.8f, 0f) };
            try
            {
                Vector3 mirrored = default(Vector3);
                var other = NewSpline(new[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f)
                });
                other.tangents = new[] { new Vector3(0.3f, 0f, 0f), new Vector3(0.3f, 0f, 0f) };
                try
                {
                    mirrored = other.Evaluate(0.8f);
                }
                finally
                {
                    Object.DestroyImmediate(other);
                }

                Assert.Greater(s.Evaluate(0.8f).y, mirrored.y + 0.02f);
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void TangentHandle_AffectsCurve()
        {
            var s = NewSpline(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f)
            });
            s.tangents = new[]
            {
                new Vector3(0f, 1f, 0f),
                Vector3.zero
            };
            try
            {
                Assert.Greater(s.Evaluate(0.2f).y, 0.02f);
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t, float tension)
        {
            float s = (1f - tension) * 0.5f;
            Vector3 m1 = (p2 - p0) * s;
            Vector3 m2 = (p3 - p1) * s;
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * p1
                 + (t3 - 2f * t2 + t) * m1
                 + (-2f * t3 + 3f * t2) * p2
                 + (t3 - t2) * m2;
        }

        static float ArcLength(CineSpline s)
        {
            float len = 0f;
            Vector3 prev = s.Evaluate(0f);
            const int steps = 64;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = s.Evaluate(i / (float)steps);
                len += Vector3.Distance(prev, p);
                prev = p;
            }
            return len;
        }
    }
}
