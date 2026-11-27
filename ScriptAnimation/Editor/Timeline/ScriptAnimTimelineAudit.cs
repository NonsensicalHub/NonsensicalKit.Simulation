using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace NonsensicalKit.ScriptAnimation.Editor
{
    public enum ScriptAnimAuditKind
    {
        ExposedReference,
        Duration,
        Overlap,
        Binding
    }

    public sealed class ScriptAnimAuditIssue
    {
        public ScriptAnimAuditKind Kind;
        public string Message;
        public TimelineClip Clip;
        public Object Context;
    }

    /// <summary>
    /// 检查 Timeline：未解析的场景引用、自动同步时长和估算不一致、同一轨上的片段交叠。
    /// </summary>
    public static class ScriptAnimTimelineAudit
    {
        public const float DurationMismatchSeconds = 0.02f;
        const int MaxLoggedIssues = 40;

        [MenuItem("Tools/ScriptAnimation/检查当前 Timeline", false, 101)]
        public static void CheckInspectedTimeline()
        {
            TimelineAsset asset = TimelineEditor.inspectedAsset;
            if (asset == null)
            {
                Debug.LogWarning("[ScriptAnim] 请先在 Timeline 窗口打开要检查的 TimelineAsset。");
                return;
            }

            PlayableDirector director = TimelineEditor.inspectedDirector;
            if (director != null && director.playableAsset != asset)
                director = null;
            Log(asset, director);
        }

        [MenuItem("Tools/ScriptAnimation/检查当前 Timeline", true, 101)]
        public static bool CheckInspectedTimelineValidate()
        {
            return TimelineEditor.inspectedAsset != null;
        }

        public static int Log(TimelineAsset asset, PlayableDirector director = null)
        {
            if (asset == null)
            {
                Debug.LogWarning("[ScriptAnim] 没有可检查的 TimelineAsset。");
                return 0;
            }

            if (director == null || director.playableAsset != asset)
                director = FindDirector(asset);

            List<ScriptAnimAuditIssue> issues = Collect(asset, director);
            if (issues.Count == 0)
            {
                Debug.Log(
                    $"[ScriptAnim] 「{asset.name}」检查通过：没有未解析引用、时长偏差或片段交叠。",
                    asset);
                return 0;
            }

            int shown = Mathf.Min(issues.Count, MaxLoggedIssues);
            for (int i = 0; i < shown; i++)
            {
                ScriptAnimAuditIssue issue = issues[i];
                Debug.LogWarning(
                    "[ScriptAnim] " + issue.Message,
                    issue.Context != null ? issue.Context : asset);
            }

            if (issues.Count > shown)
            {
                Debug.LogWarning(
                    $"[ScriptAnim] 另有 {issues.Count - shown} 条未列出。",
                    asset);
            }

            Debug.Log(
                $"[ScriptAnim] 「{asset.name}」检查结束：共 {issues.Count} 条" +
                $"（引用 {Count(issues, ScriptAnimAuditKind.ExposedReference)}，" +
                $"时长 {Count(issues, ScriptAnimAuditKind.Duration)}，" +
                $"交叠 {Count(issues, ScriptAnimAuditKind.Overlap)}，" +
                $"绑定 {Count(issues, ScriptAnimAuditKind.Binding)}）。",
                asset);
            return issues.Count;
        }

        public static List<ScriptAnimAuditIssue> Collect(TimelineAsset asset, PlayableDirector director)
        {
            var issues = new List<ScriptAnimAuditIssue>();
            if (asset == null)
                return issues;

            foreach (TrackAsset track in asset.GetOutputTracks())
            {
                if (track is not ScriptAnimTrackBase)
                    continue;

                Object binding = director != null ? director.GetGenericBinding(track) : null;
                List<TimelineClip> clips = OrderedClips(track);
                bool wantsDuration = false;

                for (int i = 0; i < clips.Count; i++)
                {
                    TimelineClip clip = clips[i];
                    if (clip?.asset == null || clip.asset is CommentClip)
                        continue;

                    if (clip.asset is IDurationResolvable && ReadAutoSync(clip.asset) == true)
                        wantsDuration = true;

                    WalkExposed(clip.asset, string.Empty, clip, director, issues, 0);
                }

                if (wantsDuration && binding == null)
                {
                    issues.Add(new ScriptAnimAuditIssue
                    {
                        Kind = ScriptAnimAuditKind.Binding,
                        Message = $"{TrackLabel(track)}未绑定对象，已跳过时长核对。",
                        Context = track
                    });
                }
                else if (wantsDuration)
                {
                    CheckDurations(track, clips, binding, director, issues);
                }

                CheckOverlaps(track, clips, issues);
            }

            return issues;
        }

        public static PlayableDirector FindDirector(TimelineAsset asset)
        {
            if (asset == null)
                return null;

            PlayableDirector inspected = TimelineEditor.inspectedDirector;
            if (inspected != null && inspected.playableAsset == asset)
                return inspected;

            PlayableDirector[] directors = Object.FindObjectsByType<PlayableDirector>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < directors.Length; i++)
            {
                PlayableDirector director = directors[i];
                if (director != null && director.playableAsset == asset)
                    return director;
            }

            return null;
        }

        static void CheckDurations(
            TrackAsset track,
            List<TimelineClip> clips,
            Object binding,
            PlayableDirector director,
            List<ScriptAnimAuditIssue> issues)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                TimelineClip clip = clips[i];
                if (clip?.asset is not IDurationResolvable resolvable)
                    continue;
                if (ReadAutoSync(clip.asset) != true)
                    continue;

                float resolved = resolvable.ResolveDuration(new DurationResolveContext
                {
                    TrackBinding = binding,
                    Resolver = director,
                    TimelineClip = clip
                });
                if (resolved < 0f)
                {
                    if (HasKind(issues, clip, ScriptAnimAuditKind.ExposedReference))
                        continue;

                    issues.Add(new ScriptAnimAuditIssue
                    {
                        Kind = ScriptAnimAuditKind.Duration,
                        Clip = clip,
                        Context = clip.asset,
                        Message =
                            $"{ClipLabel(clip)}已开启自动同步时长，但按当前绑定和引用算不出时长。"
                    });
                    continue;
                }

                float expected = ScriptAnimTrackBase.ClampDuration(clip, resolved);
                float actual = (float)clip.duration;
                if (Mathf.Abs(actual - expected) <= DurationMismatchSeconds)
                    continue;

                string scale = Mathf.Abs((float)clip.timeScale - 1f) > 0.001f
                    ? $"，时间缩放 {clip.timeScale:0.###}"
                    : string.Empty;
                issues.Add(new ScriptAnimAuditIssue
                {
                    Kind = ScriptAnimAuditKind.Duration,
                    Clip = clip,
                    Context = clip.asset,
                    Message =
                        $"{ClipLabel(clip)}时长与速度估算不一致：当前 {actual:0.###}s，估算 {expected:0.###}s{scale}。"
                });
            }
        }

        static void CheckOverlaps(
            TrackAsset track,
            List<TimelineClip> clips,
            List<ScriptAnimAuditIssue> issues)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                TimelineClip left = clips[i];
                if (left?.asset is CommentClip)
                    continue;

                for (int j = i + 1; j < clips.Count; j++)
                {
                    TimelineClip right = clips[j];
                    if (right == null)
                        continue;
                    if (right.start >= left.end - 1e-4d)
                        break;
                    if (right.asset is CommentClip)
                        continue;
                    if (left.start >= right.end - 1e-4d)
                        continue;

                    issues.Add(new ScriptAnimAuditIssue
                    {
                        Kind = ScriptAnimAuditKind.Overlap,
                        Clip = left,
                        Context = track,
                        Message =
                            $"{TrackLabel(track)}片段交叠：「{ClipName(left)}」" +
                            $"[{left.start:0.###}, {left.end:0.###}) 与「{ClipName(right)}」" +
                            $"[{right.start:0.###}, {right.end:0.###})。同一帧只播放权重最高的一段。"
                    });
                }
            }
        }

        static void WalkExposed(
            object owner,
            string prefix,
            TimelineClip clip,
            IExposedPropertyTable resolver,
            List<ScriptAnimAuditIssue> issues,
            int depth)
        {
            if (owner == null || depth > 5)
                return;

            FieldInfo[] fields = owner.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.IsStatic)
                    continue;

                Type fieldType = field.FieldType;
                if (IsExposedReference(fieldType))
                {
                    ConsiderExposed(owner, field, prefix, clip, resolver, issues);
                    continue;
                }

                if (fieldType == typeof(string) || fieldType.IsPrimitive || fieldType.IsEnum)
                    continue;
                if (typeof(Object).IsAssignableFrom(fieldType))
                    continue;
                if (fieldType.IsValueType)
                    continue;

                object value = field.GetValue(owner);
                if (value == null)
                    continue;

                string next = Join(prefix, field.Name);
                if (value is IList list)
                {
                    WalkList(list, fieldType, next, clip, resolver, issues, depth + 1);
                    continue;
                }

                if (fieldType.Namespace != null && fieldType.Namespace.StartsWith("UnityEngine"))
                    continue;

                WalkExposed(value, next, clip, resolver, issues, depth + 1);
            }
        }

        static void WalkList(
            IList list,
            Type listType,
            string prefix,
            TimelineClip clip,
            IExposedPropertyTable resolver,
            List<ScriptAnimAuditIssue> issues,
            int depth)
        {
            if (!listType.IsGenericType)
                return;

            Type elementType = listType.GetGenericArguments()[0];
            if (elementType == null || elementType.IsValueType || typeof(Object).IsAssignableFrom(elementType))
                return;
            if (elementType.Namespace != null && elementType.Namespace.StartsWith("UnityEngine"))
                return;

            for (int i = 0; i < list.Count; i++)
            {
                object element = list[i];
                if (element == null)
                    continue;
                WalkExposed(element, prefix + "[" + i + "]", clip, resolver, issues, depth);
            }
        }

        static void ConsiderExposed(
            object owner,
            FieldInfo field,
            string prefix,
            TimelineClip clip,
            IExposedPropertyTable resolver,
            List<ScriptAnimAuditIssue> issues)
        {
            if (IsIgnoredByClipMode(owner, field.Name))
                return;

            object boxed = field.GetValue(owner);
            FieldInfo nameField = field.FieldType.GetField("exposedName");
            bool named = false;
            if (nameField != null)
                named = HasExposedName((PropertyName)nameField.GetValue(boxed));

            if (!named && IsOptionalWaypoint(owner))
                return;

            MethodInfo resolve = field.FieldType.GetMethod("Resolve");
            object resolved = resolve != null
                ? resolve.Invoke(boxed, new object[] { resolver })
                : null;
            if (resolved != null)
                return;

            string why;
            if (!named)
                why = "未指定";
            else if (resolver == null)
                why = "已指定，但没有 PlayableDirector 可解析";
            else
                why = "已指定，但当前 Director 解析不到";

            issues.Add(new ScriptAnimAuditIssue
            {
                Kind = ScriptAnimAuditKind.ExposedReference,
                Clip = clip,
                Context = clip != null ? clip.asset : null,
                Message = $"{ClipLabel(clip)}{Join(prefix, field.Name)}：{why}。"
            });
        }

        static bool IsIgnoredByClipMode(object owner, string fieldName)
        {
            if (owner is TeleportClip teleport &&
                fieldName == nameof(TeleportClip.TargetNode) &&
                teleport.Data != null &&
                teleport.Data.UseWorldPosition)
                return true;

            if (owner is DirectMoveClip direct && direct.Data != null)
            {
                if (fieldName == nameof(DirectMoveClip.StartNode) && direct.Data.UseStartWorldPosition)
                    return true;
                if (fieldName == nameof(DirectMoveClip.EndNode) && direct.Data.UseEndWorldPosition)
                    return true;
            }

            return false;
        }

        static bool IsOptionalWaypoint(object owner) =>
            owner is RobotArmWaypointTarget || owner is RobotArm5WaypointTarget;

        static bool? ReadAutoSync(Object asset)
        {
            if (asset == null)
                return null;

            FieldInfo dataField = asset.GetType().GetField("Data");
            if (dataField == null)
                return null;

            object data = dataField.GetValue(asset);
            if (data == null)
                return null;

            FieldInfo flag = data.GetType().GetField("AutoSyncDuration");
            if (flag == null || flag.FieldType != typeof(bool))
                return null;

            return (bool)flag.GetValue(data);
        }

        static bool IsExposedReference(Type type)
        {
            return type.IsValueType &&
                   type.IsGenericType &&
                   type.GetGenericTypeDefinition() == typeof(ExposedReference<>);
        }

        static bool HasExposedName(PropertyName name)
        {
            return !string.IsNullOrEmpty(name.ToString());
        }

        static List<TimelineClip> OrderedClips(TrackAsset track)
        {
            var list = new List<TimelineClip>();
            foreach (TimelineClip clip in track.GetClips())
            {
                if (clip != null)
                    list.Add(clip);
            }

            list.Sort((a, b) => a.start.CompareTo(b.start));
            return list;
        }

        static bool HasKind(List<ScriptAnimAuditIssue> issues, TimelineClip clip, ScriptAnimAuditKind kind)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Kind == kind && issues[i].Clip == clip)
                    return true;
            }

            return false;
        }

        static int Count(List<ScriptAnimAuditIssue> issues, ScriptAnimAuditKind kind)
        {
            int count = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Kind == kind)
                    count++;
            }

            return count;
        }

        static string Join(string prefix, string name)
        {
            return string.IsNullOrEmpty(prefix) ? name : prefix + "." + name;
        }

        static string TrackLabel(TrackAsset track)
        {
            string mute = track != null && track.muted ? "（静音）" : string.Empty;
            string name = track != null ? track.name : "?";
            return $"轨「{name}」{mute}";
        }

        static string ClipName(TimelineClip clip)
        {
            if (clip == null)
                return "?";
            return string.IsNullOrEmpty(clip.displayName) ? clip.asset.name : clip.displayName;
        }

        static string ClipLabel(TimelineClip clip)
        {
            TrackAsset track = clip != null ? clip.GetParentTrack() : null;
            return $"{TrackLabel(track)}片段「{ClipName(clip)}」";
        }
    }
}
