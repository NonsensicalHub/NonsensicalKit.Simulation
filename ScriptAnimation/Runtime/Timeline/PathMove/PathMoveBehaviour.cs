using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation
{
    [Serializable]
    public class PathMoveBehaviour : PlayableBehaviour
    {
        public PathMoveClipData Data = new PathMoveClipData();

        [NonSerialized] public PathMoveClip ClipAsset;
        [NonSerialized] public PathNetwork Network;
        [NonSerialized] public PathNode StartNode;
        [NonSerialized] public PathNode EndNode;

        [NonSerialized] public readonly List<Vector3> CachedPoints = new List<Vector3>(32);
        [NonSerialized] public readonly List<float> CachedAccum = new List<float>(32);
        [NonSerialized] public readonly List<float> CachedPauses = new List<float>(32);
        [NonSerialized] public readonly List<Quaternion> CachedFaceRotations = new List<Quaternion>(64);
        [NonSerialized] public float CachedTotalLen;
        /// <summary>路径第一段朝向（几何）。</summary>
        [NonSerialized] public Quaternion PathStartRotation;
        /// <summary>
        /// 开场朝向（前序 Clip 结束朝向；无前序时为组件 Home）。
        /// 进入 Clip 时解析一次并缓存。拖动播放头不重新解析。
        /// </summary>
        [NonSerialized] public Quaternion IncomingRotation;
        [NonSerialized] public bool Resolved;
        [NonSerialized] public bool ResolveFailed;
        [NonSerialized] public bool IncomingResolved;

        public override void OnGraphStart(Playable playable)
        {
            // 图重建时清空，保证重新按 Clip 数据解析
            Resolved = false;
            ResolveFailed = false;
            IncomingResolved = false;
            CachedPoints.Clear();
            CachedAccum.Clear();
            CachedPauses.Clear();
            CachedFaceRotations.Clear();
        }

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            // 循环 / 再次进入时重解析前序结束朝向（确定性，不读 Body）
            IncomingResolved = false;
        }

        public bool EnsureResolved(ScriptAnimActor actor)
        {
            if (Resolved)
                return !ResolveFailed;
            if (ResolveFailed || actor == null || Data == null)
                return false;

            var rail = actor as PathMoveActor;
            Vector3 pathOffset = rail != null ? rail.PathOffset : default;
            if (!PathMoveSampler.TryResolveWorldPoints(
                    Network, StartNode, EndNode, Data, CachedPoints, pathOffset, CachedPauses) ||
                CachedPoints.Count < 2)
            {
                ResolveFailed = true;
                Resolved = true;
                // 编辑 Timeline 时图会反复重建。路网或起终点还没拖齐时，Inspector 已有提示，控制台不报。
                // 三者都在仍找不到路时，同一对象同一条文案只报一次，避免预览刷屏。
                if (Network != null && StartNode != null && EndNode != null)
                {
                    ScriptAnimWarn.Once(
                        actor,
                        $"[PathMove] 路径解析失败（路网中找不到 Start→End） net={Network} start={StartNode} end={EndNode}");
                }
                return false;
            }

            PathQuery.BuildAccum(CachedPoints, CachedAccum, out CachedTotalLen);
            PathStartRotation = PathMoveSampler.GetPathStartRotation(
                CachedPoints, rail, Data != null && Data.ReverseFacing);
            IncomingRotation = PathStartRotation;
            Resolved = true;
            return true;
        }

        public bool EnsureIncomingResolved(
            TimelineClip timelineClip,
            PathMoveActor actor,
            IExposedPropertyTable resolver)
        {
            if (IncomingResolved)
                return EnsureResolved(actor);
            if (!EnsureResolved(actor))
                return false;

            IncomingRotation = ScriptAnimHomeResolver.ResolvePathMoveIncomingRotation(
                timelineClip, actor, resolver, CachedPoints,
                Data != null && Data.ReverseFacing);
            if (PathMoveModeUtility.ResolveMode(Data, actor) == PathMoveMode.FaceWhileMove)
            {
                PathMoveSampler.BuildFaceWhileMoveRotations(
                    actor, Data, CachedPoints, CachedAccum, CachedTotalLen,
                    IncomingRotation, CachedFaceRotations);
            }
            else
                CachedFaceRotations.Clear();

            IncomingResolved = true;
            return true;
        }
    }
}
