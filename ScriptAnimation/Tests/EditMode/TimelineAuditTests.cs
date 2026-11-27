using System.Collections.Generic;
using NonsensicalKit.ScriptAnimation;
using NonsensicalKit.ScriptAnimation.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NonsensicalKit.ScriptAnimation.Tests
{
    public class TimelineAuditTests
    {
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _owned.Count - 1; i >= 0; i--)
            {
                if (_owned[i] != null)
                    UnityEngine.Object.DestroyImmediate(_owned[i]);
            }

            _owned.Clear();
        }

        [Test]
        public void Collect_ReportsMissingReferences_UnboundTrack_AndOverlap()
        {
            TimelineAsset asset = CreateAsset();
            ScriptMovementTrack track = asset.CreateTrack<ScriptMovementTrack>(null, "Move");
            TimelineClip first = track.CreateClip<PathMoveClip>();
            TimelineClip second = track.CreateClip<PathMoveClip>();
            PreparePathClip(first, 0d, 2d);
            PreparePathClip(second, 1d, 2d);

            List<ScriptAnimAuditIssue> issues = ScriptAnimTimelineAudit.Collect(asset, null);

            Assert.GreaterOrEqual(Count(issues, ScriptAnimAuditKind.ExposedReference), 1);
            Assert.IsTrue(HasMessage(issues, ScriptAnimAuditKind.ExposedReference, "StartNode"));
            Assert.IsTrue(HasMessage(issues, ScriptAnimAuditKind.ExposedReference, "未指定"));
            Assert.AreEqual(1, Count(issues, ScriptAnimAuditKind.Binding));
            Assert.AreEqual(1, Count(issues, ScriptAnimAuditKind.Overlap));
            Assert.AreEqual(0, Count(issues, ScriptAnimAuditKind.Duration));
        }

        [Test]
        public void Collect_IgnoresClipsThatOnlyTouch()
        {
            TimelineAsset asset = CreateAsset();
            ScriptMovementTrack track = asset.CreateTrack<ScriptMovementTrack>(null, "Move");
            PreparePathClip(track.CreateClip<PathMoveClip>(), 0d, 2d);
            PreparePathClip(track.CreateClip<PathMoveClip>(), 2d, 2d);

            List<ScriptAnimAuditIssue> issues = ScriptAnimTimelineAudit.Collect(asset, null);
            Assert.AreEqual(0, Count(issues, ScriptAnimAuditKind.Overlap));
        }

        [Test]
        public void Collect_ReportsDurationMismatch_OnlyWhenAutoSyncIsOn()
        {
            var root = new GameObject("Audit");
            _owned.Add(root);
            var director = root.AddComponent<PlayableDirector>();
            var actor = root.AddComponent<PathMoveActor>();
            TimelineAsset asset = CreateAsset();
            director.playableAsset = asset;

            ScriptMovementTrack track = asset.CreateTrack<ScriptMovementTrack>(null, "Move");
            director.SetGenericBinding(track, actor);
            TimelineClip timelineClip = track.CreateClip<DirectMoveClip>();
            timelineClip.start = 0d;
            timelineClip.duration = 5d;
            var clip = (DirectMoveClip)timelineClip.asset;
            clip.Data = new DirectMoveClipData
            {
                UseStartWorldPosition = true,
                UseEndWorldPosition = true,
                StartWorldPosition = Vector3.zero,
                EndWorldPosition = new Vector3(0f, 0f, 4f),
                MoveSpeed = 2f,
                AutoSyncDuration = true
            };

            List<ScriptAnimAuditIssue> mismatch = ScriptAnimTimelineAudit.Collect(asset, director);
            Assert.AreEqual(0, Count(mismatch, ScriptAnimAuditKind.ExposedReference));
            Assert.AreEqual(1, Count(mismatch, ScriptAnimAuditKind.Duration));
            Assert.IsTrue(HasMessage(mismatch, ScriptAnimAuditKind.Duration, "不一致"));

            clip.Data.AutoSyncDuration = false;
            List<ScriptAnimAuditIssue> manual = ScriptAnimTimelineAudit.Collect(asset, director);
            Assert.AreEqual(0, Count(manual, ScriptAnimAuditKind.Duration));
        }

        TimelineAsset CreateAsset()
        {
            var asset = ScriptableObject.CreateInstance<TimelineAsset>();
            _owned.Add(asset);
            return asset;
        }

        static void PreparePathClip(TimelineClip timelineClip, double start, double duration)
        {
            timelineClip.start = start;
            timelineClip.duration = duration;
            var clip = (PathMoveClip)timelineClip.asset;
            clip.Data ??= new PathMoveClipData();
            clip.Data.AutoSyncDuration = true;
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

        static bool HasMessage(List<ScriptAnimAuditIssue> issues, ScriptAnimAuditKind kind, string text)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Kind == kind &&
                    issues[i].Message != null &&
                    issues[i].Message.Contains(text))
                    return true;
            }

            return false;
        }
    }
}
