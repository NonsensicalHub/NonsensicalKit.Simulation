#if CINE_SPLINES
using System.Collections.Generic;
using CineShot.Core;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Splines;
using UnityEngine;
using UnityEngine.Splines;

namespace CineShot.Editor
{
    /// <summary>
    /// 有 com.unity.splines 时：用官方 SplineHandles 编曲线，把 BezierKnot 烘焙回 CineSpline。
    /// 隐藏 SplineContainer 只给 SplineInfo 用，不进场景、不进播放。
    /// </summary>
    [InitializeOnLoad]
    static class CineUnitySplineEditor
    {
        class Session
        {
            public GameObject Go;
            public SplineContainer Container;
            public int AssetStamp;
        }

        static readonly Dictionary<int, Session> s_Sessions = new Dictionary<int, Session>();
        static readonly SplineInfo[] s_Info = new SplineInfo[1];
        static readonly List<SelectableKnot> s_SelectedKnots = new List<SelectableKnot>();
        static Session s_Active;
        static bool s_Dirty;

        static CineUnitySplineEditor()
        {
            Spline.Changed += OnSplineChanged;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeAll;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
                DisposeAll();
        }

        static void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
        {
            if (s_Active == null || s_Active.Container == null)
                return;
            if (spline == s_Active.Container.Spline)
                s_Dirty = true;
        }

        public static bool TryDraw(CineSpline cine, bool editPoints)
        {
            if (cine == null || cine.knots == null || cine.knots.Length == 0)
                return true;

            Session session = Bind(cine);
            if (session == null || session.Container == null || session.Container.Spline == null)
                return false;

            s_Info[0] = new SplineInfo(session.Container, 0);
            s_Active = session;
            s_Dirty = false;

            if (!editPoints)
            {
                SplineHandles.DoSpline(session.Container.Spline);
                s_Active = null;
                return true;
            }

            EditorGUI.BeginChangeCheck();
            SplineHandles.DoHandles(s_Info);
            bool changed = EditorGUI.EndChangeCheck() || s_Dirty;
            if (DrawSelectedPointHandle())
                changed = true;
            s_Active = null;
            if (changed)
                Bake(cine, session, true);
            return true;
        }

        static bool DrawSelectedPointHandle()
        {
            SplineSelection.GetElements(s_Info, s_SelectedKnots);
            if (s_SelectedKnots.Count == 0)
                return false;

            int index = s_SelectedKnots[0].KnotIndex;
            Vector3 pivot = ToVector3(s_SelectedKnots[0].Position);
            ISelectableElement active = SplineSelection.GetActiveElement(s_Info);
            if (active is SelectableKnot ak && ak.IsValid())
            {
                index = ak.KnotIndex;
                pivot = ToVector3(ak.Position);
            }
            CineSplineEditor.s_SelectedPoint = index;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(pivot, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck())
                return false;

            float3 delta = ToFloat3(moved - pivot);
            for (int i = 0; i < s_SelectedKnots.Count; i++)
            {
                SelectableKnot knot = s_SelectedKnots[i];
                knot.Position = knot.Position + delta;
            }
            return true;
        }

        static Session Bind(CineSpline cine)
        {
            int id = cine.GetInstanceID();
            Session session;
            if (!s_Sessions.TryGetValue(id, out session) || session.Go == null || session.Container == null)
            {
                session = CreateProxy();
                s_Sessions[id] = session;
                Refresh(cine, session);
            }
            else if (session.AssetStamp != cine.ContentHash)
                Refresh(cine, session);

            return session;
        }

        static void Refresh(CineSpline cine, Session session)
        {
            WriteUnity(cine, session);
            if (cine.smooth && !cine.HasCustomTangents)
                Bake(cine, session, false);
            else
                session.AssetStamp = cine.ContentHash;
        }

        static Session CreateProxy()
        {
            var go = new GameObject("CineSpline Unity Proxy");
            go.hideFlags = HideFlags.HideAndDontSave;
            var container = go.AddComponent<SplineContainer>();
            return new Session { Go = go, Container = container };
        }

        static void WriteUnity(CineSpline cine, Session session)
        {
            Spline spline = session.Container.Spline;
            if (spline == null)
            {
                session.Container.AddSpline();
                spline = session.Container.Spline;
            }

            int n = cine.knots.Length;
            spline.Clear();
            spline.Closed = cine.closed;
            if (!cine.smooth)
            {
                for (int i = 0; i < n; i++)
                    spline.Add(ToFloat3(cine.knots[i]), TangentMode.Linear);
                return;
            }

            if (!cine.HasCustomTangents)
            {
                for (int i = 0; i < n; i++)
                    spline.Add(ToFloat3(cine.knots[i]), TangentMode.AutoSmooth);
                return;
            }

            for (int i = 0; i < n; i++)
            {
                var knot = new BezierKnot(
                    ToFloat3(cine.knots[i]),
                    ToFloat3(cine.TangentIn(i)),
                    ToFloat3(cine.Tangent(i)),
                    quaternion.identity);
                spline.Add(knot, TangentMode.Broken);
            }
        }

        static void Bake(CineSpline cine, Session session, bool recordUndo)
        {
            Spline spline = session.Container.Spline;
            if (spline == null)
                return;

            if (recordUndo)
                Undo.RecordObject(cine, "编辑样条");
            int n = spline.Count;
            var knots = new Vector3[n];
            var tout = new Vector3[n];
            var tin = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                BezierKnot knot = spline[i];
                float3 pos = knot.Position;
                float3 pin = math.rotate(knot.Rotation, knot.TangentIn);
                float3 pout = math.rotate(knot.Rotation, knot.TangentOut);
                knots[i] = new Vector3(pos.x, pos.y, pos.z);
                tin[i] = new Vector3(pin.x, pin.y, pin.z);
                tout[i] = new Vector3(pout.x, pout.y, pout.z);
            }

            cine.ReplaceCurve(knots, tout, tin, spline.Closed);
            session.AssetStamp = cine.ContentHash;
            EditorUtility.SetDirty(cine);
            SceneView.RepaintAll();
        }

        static float3 ToFloat3(Vector3 v)
        {
            return new float3(v.x, v.y, v.z);
        }

        static Vector3 ToVector3(float3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        static void DisposeAll()
        {
            foreach (var pair in s_Sessions)
            {
                if (pair.Value.Go != null)
                    Object.DestroyImmediate(pair.Value.Go);
            }
            s_Sessions.Clear();
        }
    }
}
#endif
