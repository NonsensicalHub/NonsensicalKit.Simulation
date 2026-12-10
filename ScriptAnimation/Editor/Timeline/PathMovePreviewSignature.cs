using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    /// <summary>
    /// 路径预览的失效签名。拖动播放头不改变签名，Scene / Inspector 可复用上一次解析结果。
    /// </summary>
    static class PathMovePreviewSignature
    {
        public static int ForScenePath(
            PathMoveClip clip, PlayableDirector director, PathMoveActor actor)
        {
            unchecked
            {
                int hash = clip != null ? clip.GetInstanceID() : 0;
                if (clip == null || director == null)
                    return hash;

                PathNetwork network = clip.Network.Resolve(director);
                PathNode start = clip.StartNode.Resolve(director);
                PathNode end = clip.EndNode.Resolve(director);
                hash = Mix(hash, Id(network));
                hash = Mix(hash, Id(start));
                hash = Mix(hash, Id(end));
                Vector3 destination = clip.Data != null ? clip.Data.DestinationOffset : default;
                Vector3 relative = clip.Data != null ? clip.Data.RelativeOffset : default;
                hash = Mix(hash, destination);
                hash = Mix(hash, relative);
                hash = Mix(hash, actor != null ? actor.PathOffset : default);
                hash = Mix(hash, HashNetwork(network));
                return hash;
            }
        }

        public static int ForInspector(
            PathMoveClip clip,
            TimelineClip timelineClip,
            PathMoveActor actor,
            PlayableDirector director)
        {
            unchecked
            {
                int hash = ForScenePath(clip, director, actor);
                PathMoveClipData data = clip != null ? clip.Data : null;
                if (data != null)
                {
                    hash = Mix(hash, (int)data.MoveMode);
                    hash = Mix(hash, data.MoveSpeed);
                    hash = Mix(hash, data.RotateSpeed);
                    hash = Mix(hash, data.ReverseFacing ? 1 : 0);
                    hash = Mix(hash, data.FollowMoveDirection ? 1 : 0);
                    hash = Mix(hash, HashCurve(data.MoveCurve));
                }

                if (actor != null)
                {
                    hash = Mix(hash, actor.GetInstanceID());
                    hash = Mix(hash, actor.HasHome ? 1 : 0);
                    hash = Mix(hash, actor.HomePosition);
                    hash = Mix(hash, actor.HomeYawDegrees);
                    hash = Mix(hash, (int)actor.UpAxis);
                    hash = Mix(hash, (int)actor.ForwardAxis);
                }

                TrackAsset track = timelineClip != null ? timelineClip.GetParentTrack() : null;
                if (track != null)
                {
                    foreach (TimelineClip other in track.GetClips())
                    {
                        if (other == null)
                            continue;

                        hash = Mix(hash, other.start);
                        hash = Mix(hash, other.duration);
                        Object asset = other.asset;
                        hash = Mix(hash, asset != null ? asset.GetInstanceID() : 0);
                        if (asset != null)
                            hash = Mix(hash, EditorUtility.GetDirtyCount(asset));
                    }
                }

                if (timelineClip != null && director != null &&
                    WorldRotationLockUtility.IsActiveDuringClip(timelineClip, director))
                    hash = Mix(hash, 1);

                return hash;
            }
        }

        public static int HashNetwork(PathNetwork network)
        {
            unchecked
            {
                if (network == null)
                    return 0;

                var nodes = network.Nodes;
                int hash = nodes != null ? nodes.Count : 0;
                if (nodes == null)
                    return hash;

                for (int i = 0; i < nodes.Count; i++)
                {
                    PathNode node = nodes[i];
                    if (node == null)
                    {
                        hash = Mix(hash, 0);
                        continue;
                    }

                    hash = Mix(hash, node.GetInstanceID());
                    hash = Mix(hash, node.Position);
                    hash = Mix(hash, node.PauseDuration);
                    var neighbors = node.Neighbors;
                    int neighborCount = neighbors != null ? neighbors.Count : 0;
                    hash = Mix(hash, neighborCount);
                    for (int n = 0; n < neighborCount; n++)
                        hash = Mix(hash, neighbors[n] != null ? neighbors[n].GetInstanceID() : 0);
                }

                return hash;
            }
        }

        static int HashCurve(AnimationCurve curve)
        {
            unchecked
            {
                if (curve == null)
                    return 0;

                int hash = curve.length;
                for (int i = 0; i < curve.length; i++)
                {
                    Keyframe key = curve[i];
                    hash = Mix(hash, key.time);
                    hash = Mix(hash, key.value);
                    hash = Mix(hash, key.inTangent);
                    hash = Mix(hash, key.outTangent);
                }

                return hash;
            }
        }

        static int Id(Object obj) => obj != null ? obj.GetInstanceID() : 0;

        static int Mix(int hash, int value) => unchecked(hash * 31 + value);

        static int Mix(int hash, float value) => Mix(hash, value.GetHashCode());

        static int Mix(int hash, double value) => Mix(hash, value.GetHashCode());

        static int Mix(int hash, Vector3 value)
        {
            hash = Mix(hash, value.x);
            hash = Mix(hash, value.y);
            hash = Mix(hash, value.z);
            return hash;
        }
    }
}
