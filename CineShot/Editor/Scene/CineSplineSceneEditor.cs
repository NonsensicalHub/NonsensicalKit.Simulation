using CineShot.Core;
using UnityEditor;
using UnityEngine;

namespace CineShot.Editor
{
    /// <summary>
    /// 样条 Scene 编辑。ScriptableObject 收不到 OnSceneGUI，走 duringSceneGui。
    /// 时间轴预览也调 <see cref="Draw"/>，避免两套手柄。
    /// </summary>
    [InitializeOnLoad]
    static class CineSplineSceneEditor
    {
        static CineSplineSceneEditor()
        {
            SceneView.duringSceneGui += OnSceneGui;
            Selection.selectionChanged += () => SceneView.RepaintAll();
        }

        static void OnSceneGui(SceneView view)
        {
            var spline = Selection.activeObject as CineSpline;
            if (spline == null)
                return;
            Draw(spline, CineGizmoColors.Default, true);
        }

        internal static void Draw(CineSpline spline, in CineGizmoColors colors, bool editPoints)
        {
            if (spline == null || spline.knots == null || spline.knots.Length == 0)
                return;

#if CINE_SPLINES
            if (CineUnitySplineEditor.TryDraw(spline, editPoints))
                return;
#endif

            int n = spline.knots.Length;
            DrawFallbackCurve(spline, colors);

            if (!editPoints)
                return;

            for (int i = 0; i < n; i++)
            {
                bool selected = i == CineSplineEditor.s_SelectedPoint;
                Vector3 pos = spline.knots[i];
                Handles.color = selected ? colors.lookAt : colors.splinePath;
                float size = HandleUtility.GetHandleSize(pos) * (selected ? 0.10f : 0.08f);

                int id = GUIUtility.GetControlID(FocusType.Passive);
                EditorGUI.BeginChangeCheck();
                Vector3 moved = FreeMove(id, pos, size, Handles.SphereHandleCap);
                if (GUIUtility.hotControl == id)
                    CineSplineEditor.s_SelectedPoint = i;
                if (EditorGUI.EndChangeCheck())
                    CineSplineEditor.MovePoint(spline, i, moved);

                if (selected)
                {
                    EditorGUI.BeginChangeCheck();
                    moved = Handles.PositionHandle(spline.knots[i], Quaternion.identity);
                    if (EditorGUI.EndChangeCheck())
                        CineSplineEditor.MovePoint(spline, i, moved);
                }

                CineShotSceneEditor.DrawGizmoLabel(spline.knots[i], " 点" + (i + 1), colors.label);
            }

            if (spline.smooth && n >= 2)
            {
                for (int i = 0; i < n; i++)
                    DrawFallbackTangents(spline, i, colors);
            }

            DrawInsertButtons(spline, colors);
        }

        static void DrawInsertButtons(CineSpline spline, in CineGizmoColors colors)
        {
            int segments = spline.SegmentCount;
            if (segments <= 0)
                return;
            Handles.color = colors.follow;
            for (int i = 0; i < segments; i++)
            {
                Vector3 mid = spline.EvaluateSegment(i, 0.5f);
                float size = HandleUtility.GetHandleSize(mid) * 0.05f;
                if (Handles.Button(mid, Quaternion.identity, size, size * 1.3f, Handles.DotHandleCap))
                    CineSplineEditor.InsertPointAt(spline, i + 1, mid);
                CineShotSceneEditor.DrawGizmoLabel(mid + Vector3.up * size, "＋", colors.label);
            }
        }

        static void DrawFallbackCurve(CineSpline spline, in CineGizmoColors colors)
        {
            int segs = spline.SegmentCount;
            if (segs <= 0)
                return;
            const int per = 16;
            int count = segs * per + 1;
            var pts = new Vector3[count];
            int w = 0;
            pts[w++] = spline.EvaluateSegment(0, 0f);
            for (int s = 0; s < segs; s++)
            {
                for (int k = 1; k <= per; k++)
                    pts[w++] = spline.EvaluateSegment(s, k / (float)per);
            }
            Handles.color = colors.splinePath;
            Handles.DrawAAPolyLine(3f, pts);
        }

        static void DrawFallbackTangents(CineSpline spline, int i, in CineGizmoColors colors)
        {
            Vector3 pos = spline.knots[i];
            Vector3 outPos = pos + spline.Tangent(i);
            Vector3 inPos = pos + spline.TangentIn(i);
            Handles.color = colors.rigGuide;
            Handles.DrawLine(pos, outPos);
            Handles.DrawLine(pos, inPos);
            float hs = HandleUtility.GetHandleSize(pos) * 0.045f;

            EditorGUI.BeginChangeCheck();
            Vector3 movedOut = FreeMove(GUIUtility.GetControlID(FocusType.Passive), outPos, hs, Handles.DotHandleCap);
            if (EditorGUI.EndChangeCheck())
                CineSplineEditor.SetTangent(spline, i, movedOut - pos);

            EditorGUI.BeginChangeCheck();
            Vector3 movedIn = FreeMove(GUIUtility.GetControlID(FocusType.Passive), inPos, hs, Handles.DotHandleCap);
            if (EditorGUI.EndChangeCheck())
                CineSplineEditor.SetTangentIn(spline, i, movedIn - pos);
        }

        static Vector3 FreeMove(int id, Vector3 position, float size, Handles.CapFunction cap)
        {
#if UNITY_2022_1_OR_NEWER
            return Handles.FreeMoveHandle(id, position, size, Vector3.zero, cap);
#else
            return Handles.FreeMoveHandle(id, position, Quaternion.identity, size, Vector3.zero, cap);
#endif
        }
    }
}
