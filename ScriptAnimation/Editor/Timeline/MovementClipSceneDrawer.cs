using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    /// <summary>
    /// Timeline 选中会改车体位置的 Clip 时，在 Scene 视图画出该 Clip 的移动轨迹。
    /// </summary>
    [InitializeOnLoad]
    static class MovementClipSceneDrawer
    {
        static readonly List<TimelineClip> s_selected = new List<TimelineClip>(8);
        static readonly List<Vector3> s_points = new List<Vector3>(64);
        static readonly List<float> s_pauses = new List<float>(32);
        static readonly Color[] s_colors =
        {
            new Color(0.15f, 0.82f, 1f, 1f),
            new Color(1f, 0.72f, 0.18f, 1f),
            new Color(0.45f, 0.95f, 0.42f, 1f),
            new Color(0.95f, 0.4f, 0.72f, 1f),
        };

        const float CornerMarkerAngle = 8f;

        static GUIStyle s_labelStyle;
        static int s_selectionSignature;
        static readonly Dictionary<int, CachedPath> s_pathCache = new Dictionary<int, CachedPath>(4);

        sealed class CachedPath
        {
            public int Signature;
            public bool HasPath;
            public Vector3[] Points;
            public float[] Pauses;
        }

        static MovementClipSceneDrawer()
        {
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.update += WatchSelection;
        }

        static void WatchSelection()
        {
            int signature = 17;
            TimelineClip[] selected = TimelineEditor.selectedClips;
            if (selected != null)
            {
                for (int i = 0; i < selected.Length; i++)
                {
                    Object asset = selected[i]?.asset;
                    signature = signature * 31 + (asset != null ? asset.GetInstanceID() : 0);
                }
            }

            Object active = Selection.activeObject;
            signature = signature * 31 + (active != null ? active.GetInstanceID() : 0);
            if (signature == s_selectionSignature)
                return;

            s_selectionSignature = signature;
            s_pathCache.Clear();
            SceneView.RepaintAll();
        }

        static void OnSceneGui(SceneView view)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            PlayableDirector director = TimelineEditor.inspectedDirector;
            if (director == null)
                return;

            CollectSelected(s_selected);
            if (s_selected.Count == 0)
                return;

            CompareFunction previousZTest = Handles.zTest;
            Color previousColor = Handles.color;
            Handles.zTest = CompareFunction.Always;

            for (int i = 0; i < s_selected.Count; i++)
            {
                TimelineClip clip = s_selected[i];
                if (!TryGetDrawPath(clip, director, out Vector3[] points, out float[] pauses))
                    continue;

                DrawPath(points, pauses, s_colors[i % s_colors.Length], clip.displayName);
            }

            Handles.zTest = previousZTest;
            Handles.color = previousColor;
        }

        static void CollectSelected(List<TimelineClip> result)
        {
            result.Clear();
            TimelineClip[] selected = TimelineEditor.selectedClips;
            if (selected != null)
            {
                for (int i = 0; i < selected.Length; i++)
                {
                    if (IsMovementClip(selected[i]))
                        result.Add(selected[i]);
                }
            }

            if (result.Count > 0)
                return;

            TimelineAsset timeline = TimelineEditor.inspectedAsset;
            if (timeline == null)
                return;

            Object[] objects = Selection.objects;
            for (int i = 0; i < objects.Length; i++)
            {
                Object obj = objects[i];
                if (!IsMovementAsset(obj))
                    continue;

                foreach (TrackAsset track in timeline.GetOutputTracks())
                {
                    foreach (TimelineClip clip in track.GetClips())
                    {
                        if (clip != null && clip.asset == obj)
                            result.Add(clip);
                    }
                }
            }
        }

        static bool IsMovementClip(TimelineClip clip)
        {
            return clip != null && IsMovementAsset(clip.asset);
        }

        static bool IsMovementAsset(Object asset)
        {
            return asset is PathMoveClip
                || asset is DirectMoveClip
                || asset is BezierCornerClip
                || asset is BezierDualCornerClip
                || asset is ReverseUTurnClip
                || asset is ThreePointTurnClip
                || asset is ForkliftClip
                || asset is LatentAgvClip
                || asset is StackerClip;
        }

        static bool TryGetDrawPath(
            TimelineClip clip, PlayableDirector director, out Vector3[] points, out float[] pauses)
        {
            points = null;
            pauses = null;
            if (clip?.asset is not PathMoveClip pathClip)
            {
                s_points.Clear();
                s_pauses.Clear();
                if (!TryCollectPath(clip, director, s_points, s_pauses))
                    return false;

                points = s_points.ToArray();
                pauses = s_pauses.ToArray();
                return true;
            }

            int key = pathClip.GetInstanceID();
            TrackAsset track = clip.GetParentTrack();
            Object binding = track != null ? director.GetGenericBinding(track) : null;
            int signature = PathMovePreviewSignature.ForScenePath(
                pathClip, director, binding as PathMoveActor);
            if (s_pathCache.TryGetValue(key, out CachedPath cached) && cached.Signature == signature)
            {
                if (!cached.HasPath)
                    return false;

                points = cached.Points;
                pauses = cached.Pauses;
                return true;
            }

            s_points.Clear();
            s_pauses.Clear();
            bool hasPath = TryCollectPath(clip, director, s_points, s_pauses);
            cached = new CachedPath
            {
                Signature = signature,
                HasPath = hasPath,
                Points = hasPath ? s_points.ToArray() : null,
                Pauses = hasPath ? s_pauses.ToArray() : null
            };
            s_pathCache[key] = cached;
            if (!hasPath)
                return false;

            points = cached.Points;
            pauses = cached.Pauses;
            return true;
        }

        static bool TryCollectPath(
            TimelineClip clip,
            PlayableDirector director,
            List<Vector3> points,
            List<float> pauses)
        {
            TrackAsset track = clip.GetParentTrack();
            Object binding = track != null ? director.GetGenericBinding(track) : null;

            switch (clip.asset)
            {
                case PathMoveClip path:
                    return CollectPathMove(path, binding as PathMoveActor, director, points, pauses);
                case DirectMoveClip direct:
                    return CollectDirectMove(direct, binding as PathMoveActor, director, points);
                case BezierCornerClip bezier:
                    return CollectBezier(clip, bezier, binding as PathMoveActor, director, points);
                case BezierDualCornerClip dual:
                    return CollectBezierDual(clip, dual, binding as PathMoveActor, director, points);
                case ReverseUTurnClip uturn:
                    return CollectReverseUTurn(clip, uturn, binding as PathMoveActor, director, points);
                case ThreePointTurnClip turn:
                    return CollectThreePointTurn(clip, turn, binding as PathMoveActor, director, points);
                case ForkliftClip forklift:
                    return CollectForklift(clip, forklift, binding as ForkliftAnim, director, points);
                case LatentAgvClip latent:
                    return CollectLatent(clip, latent, binding as LatentAgvAnim, director, points);
                case StackerClip stacker:
                    return CollectStacker(clip, stacker, binding as StackerAnim, points);
                default:
                    return false;
            }
        }

        static bool CollectPathMove(
            PathMoveClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points,
            List<float> pauses)
        {
            if (actor == null || asset?.Data == null)
                return false;

            PathNetwork network = asset.Network.Resolve(director);
            PathNode start = asset.StartNode.Resolve(director);
            PathNode end = asset.EndNode.Resolve(director);
            return PathMoveSampler.TryResolveWorldPoints(
                network, start, end, asset.Data, points, actor.PathOffset, pauses);
        }

        static bool CollectDirectMove(
            DirectMoveClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (actor == null || asset?.Data == null)
                return false;

            Transform start = ScriptAnimPointUtility.AsTransform(
                ScriptAnimPointUtility.Resolve(asset.StartNode, director));
            Transform end = ScriptAnimPointUtility.AsTransform(
                ScriptAnimPointUtility.Resolve(asset.EndNode, director));
            if (!DirectMoveSampler.TryResolveEndpoints(
                    start, end, asset.Data, out Vector3 startPos, out Vector3 endPos, actor.PathOffset))
                return false;

            points.Add(startPos);
            points.Add(endPos);
            return true;
        }

        static bool CollectBezier(
            TimelineClip clip,
            BezierCornerClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (actor == null || asset?.Data == null)
                return false;
            if (!ManeuverHomeUtility.TryResolveIncomingPose(
                    clip, actor, director, out Vector3 pos, out Quaternion rot))
                return false;

            return BezierCornerSampler.TryAppendPreviewPath(
                actor,
                asset.Data,
                asset.CornerNode.Resolve(director),
                asset.PrevNode.Resolve(director),
                asset.NextNode.Resolve(director),
                pos,
                rot,
                points);
        }

        static bool CollectBezierDual(
            TimelineClip clip,
            BezierDualCornerClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (actor == null || asset?.Data == null)
                return false;
            if (!ManeuverHomeUtility.TryResolveIncomingPose(
                    clip, actor, director, out Vector3 pos, out Quaternion rot))
                return false;

            return BezierDualCornerSampler.TryAppendPreviewPath(
                actor,
                asset.Data,
                asset.CornerNodeA.Resolve(director),
                asset.CornerNodeB.Resolve(director),
                asset.PrevNode.Resolve(director),
                asset.NextNode.Resolve(director),
                pos,
                rot,
                points);
        }

        static bool CollectReverseUTurn(
            TimelineClip clip,
            ReverseUTurnClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (actor == null || asset?.Data == null)
                return false;
            if (!ManeuverHomeUtility.TryResolveIncomingPose(
                    clip, actor, director, out Vector3 pos, out Quaternion rot))
                return false;

            return ReverseUTurnSampler.TryAppendPreviewPath(
                actor,
                asset.Data,
                asset.CornerNode.Resolve(director),
                asset.PrevNode.Resolve(director),
                asset.NextNode.Resolve(director),
                pos,
                rot,
                points);
        }

        static bool CollectThreePointTurn(
            TimelineClip clip,
            ThreePointTurnClip asset,
            PathMoveActor actor,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (actor == null || asset?.Data == null)
                return false;
            if (!ManeuverHomeUtility.TryResolveIncomingPose(
                    clip, actor, director, out Vector3 pos, out Quaternion rot))
                return false;

            return ThreePointTurnSampler.TryAppendPreviewPath(
                actor, asset.Data, pos, rot, points);
        }

        static bool CollectForklift(
            TimelineClip clip,
            ForkliftClip asset,
            ForkliftAnim anim,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (anim == null || asset?.Data == null)
                return false;

            Transform station = ScriptAnimPointUtility.AsTransform(
                ScriptAnimPointUtility.Resolve(asset.Station, director));
            if (station == null)
                return false;

            ScriptAnimHomeSource source = ScriptAnimHomeResolver.Resolve(
                clip, asset, anim, director,
                out Vector3 homePos, out _, out _, out _);
            if (source == ScriptAnimHomeSource.Failed)
                return false;
            if (!ForkliftSampler.TryGetTravelSegment(
                    anim, asset.Data, station, homePos, out Vector3 approach))
                return false;

            points.Add(homePos);
            points.Add(approach);
            return true;
        }

        static bool CollectLatent(
            TimelineClip clip,
            LatentAgvClip asset,
            LatentAgvAnim anim,
            PlayableDirector director,
            List<Vector3> points)
        {
            if (anim == null || asset?.Data == null)
                return false;

            Transform movePoint = ScriptAnimPointUtility.AsTransform(
                ScriptAnimPointUtility.Resolve(asset.MovePoint, director));
            ScriptAnimHomeSource source = ScriptAnimHomeResolver.Resolve(
                clip, asset, anim, director,
                out Vector3 homePos, out _, out _, out _);
            if (source == ScriptAnimHomeSource.Failed || movePoint == null)
                return false;
            if (!LatentAgvSampler.TryGetTravelSegment(anim, movePoint, homePos, out Vector3 target))
                return false;

            points.Add(homePos);
            points.Add(target);
            return true;
        }

        static bool CollectStacker(
            TimelineClip clip,
            StackerClip asset,
            StackerAnim anim,
            List<Vector3> points)
        {
            if (anim == null || asset?.Data == null)
                return false;
            if (!StackerSampler.TryResolveEndWorld(anim, asset.Data, out Vector3 endPos))
                return false;

            StackerSampler.TimelineStartFallback fallback =
                StackerSampler.ResolvePreviousClipEnd(anim, clip);
            if (!StackerSampler.TryResolveStartWorld(anim, asset.Data, fallback, out Vector3 startPos))
                return false;

            return StackerSampler.TryAppendPreviewPath(anim, asset.Data, startPos, endPos, points);
        }

        static void DrawPath(IList<Vector3> points, IList<float> pauses, Color color, string label)
        {
            if (points == null || points.Count == 0)
                return;

            Handles.color = color;
            if (points.Count >= 2)
                Handles.DrawAAPolyLine(4f, AsPointArray(points));

            float startSize = HandleUtility.GetHandleSize(points[0]) * 0.12f;
            Handles.color = new Color(0.25f, 1f, 0.45f, 1f);
            Handles.SphereHandleCap(0, points[0], Quaternion.identity, startSize, EventType.Repaint);
            Handles.Label(points[0] + Vector3.up * startSize * 2.2f, label, LabelStyle(color));

            if (points.Count >= 2)
            {
                Vector3 end = points[points.Count - 1];
                float endSize = HandleUtility.GetHandleSize(end) * 0.14f;
                Handles.color = new Color(1f, 0.45f, 0.2f, 1f);
                Handles.SphereHandleCap(0, end, Quaternion.identity, endSize, EventType.Repaint);
                DrawArrow(points);
            }

            Handles.color = color;
            int pauseCount = pauses != null ? pauses.Count : 0;
            for (int i = 1; i < points.Count - 1; i++)
            {
                bool pause = i < pauseCount && pauses[i] > 1e-4f;
                if (!pause && !IsCorner(points, i))
                    continue;

                float size = HandleUtility.GetHandleSize(points[i]) * (pause ? 0.1f : 0.05f);
                Handles.color = pause ? new Color(1f, 0.92f, 0.2f, 1f) : color;
                if (pause)
                    Handles.DrawWireDisc(points[i], Vector3.up, size * 2.4f);
                Handles.SphereHandleCap(0, points[i], Quaternion.identity, size, EventType.Repaint);
            }
        }

        static bool IsCorner(IList<Vector3> points, int index)
        {
            Vector3 incoming = points[index] - points[index - 1];
            Vector3 outgoing = points[index + 1] - points[index];
            Vector3 inFlat = incoming;
            inFlat.y = 0f;
            Vector3 outFlat = outgoing;
            outFlat.y = 0f;
            if (inFlat.sqrMagnitude > 1e-8f && outFlat.sqrMagnitude > 1e-8f)
                return Vector3.Angle(inFlat, outFlat) > CornerMarkerAngle;

            if (incoming.sqrMagnitude > 1e-8f && outgoing.sqrMagnitude > 1e-8f)
                return Vector3.Angle(incoming, outgoing) > CornerMarkerAngle;

            return false;
        }

        static Vector3[] AsPointArray(IList<Vector3> points)
        {
            if (points is Vector3[] array)
                return array;

            var copy = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
                copy[i] = points[i];
            return copy;
        }

        static void DrawArrow(IList<Vector3> points)
        {
            Vector3 tip = points[points.Count - 1];
            Vector3 from = points[points.Count - 2];
            Vector3 dir = tip - from;
            if (dir.sqrMagnitude < 1e-8f)
            {
                for (int i = points.Count - 3; i >= 0; i--)
                {
                    dir = tip - points[i];
                    if (dir.sqrMagnitude > 1e-8f)
                        break;
                }
            }

            if (dir.sqrMagnitude < 1e-8f)
                return;

            dir.Normalize();
            float length = HandleUtility.GetHandleSize(tip) * 0.55f;
            Handles.color = new Color(1f, 0.45f, 0.2f, 1f);
            Handles.ArrowHandleCap(
                0,
                tip - dir * length,
                Quaternion.LookRotation(dir),
                length,
                EventType.Repaint);
        }

        static GUIStyle LabelStyle(Color color)
        {
            if (s_labelStyle == null)
            {
                s_labelStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    alignment = TextAnchor.LowerCenter,
                    fontSize = 12
                };
            }

            s_labelStyle.normal.textColor = color;
            return s_labelStyle;
        }
    }
}
