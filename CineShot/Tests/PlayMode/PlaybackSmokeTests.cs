using System.Collections;
using CineShot.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;

namespace CineShot.Tests
{
    public class PlaybackSmokeTests
    {
        [UnityTest]
        public IEnumerator CinePlayer_Interrupt_Then_Resume_StateMachine()
        {
            var go = new GameObject("CineTest");
            var rig = go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            var player = new CinePlayer(NullCameraOutput.Instance, director, rig);
            Assert.AreEqual(CineState.Idle, player.State);
            Assert.IsTrue(player.Play(null, 0.0));
            Assert.AreEqual(CineState.Playing, player.State);
            Assert.IsTrue(player.Interrupt(0.1f));
            // 关掉运镜后立刻可续播
            Assert.AreEqual(CineState.PausedResumable, player.State);
            Assert.AreEqual(PlayState.Paused, director.state);
            Assert.IsTrue(player.Resume());
            Assert.AreEqual(CineState.Playing, player.State);
            player.Stop(true);
            Assert.AreEqual(CineState.Idle, player.State);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinePlayer_Release_DoesNotPause_Resume_FollowsPlayhead()
        {
            var go = new GameObject("CineReleaseTest");
            var rig = go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            var player = new CinePlayer(NullCameraOutput.Instance, director, rig);
            Assert.IsTrue(player.Play(null, 0.0));
            PlayState afterPlay = director.state;
            Assert.IsTrue(player.Release(0f));
            Assert.AreEqual(CineState.Released, player.State);
            Assert.AreEqual(afterPlay, director.state);
            Assert.AreNotEqual(CineState.PausedResumable, player.State);
            Assert.IsTrue(player.Resume());
            Assert.AreEqual(CineState.Playing, player.State);
            player.Stop(true);
            Assert.AreEqual(CineState.Idle, player.State);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CineShotPlayer_FollowsDirectorPlayPauseStop()
        {
            var go = new GameObject("CineDirectorEvents");
            go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            var timeline = ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
            director.playableAsset = timeline;
            var shotPlayer = go.AddComponent<CineShotPlayer>();
            director.extrapolationMode = DirectorWrapMode.Loop;
            yield return null;
            Assert.AreEqual(CineState.Idle, shotPlayer.Player.State);
            director.Play();
            yield return null;
            Assert.AreEqual(CineState.Playing, shotPlayer.Player.State);
            director.Pause();
            Assert.AreEqual(CineState.Holding, shotPlayer.Player.State);
            director.Play();
            yield return null;
            Assert.AreEqual(CineState.Playing, shotPlayer.Player.State);
            director.Stop();
            Assert.AreEqual(CineState.Idle, shotPlayer.Player.State);
            Object.Destroy(timeline);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinePlayer_PauseWhileClipActive_HoldsCineCamera()
        {
            var go = new GameObject("CinePauseHold");
            var rig = go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            director.extrapolationMode = DirectorWrapMode.Loop;
            var output = new RecordingCameraOutput();
            var player = new CinePlayer(output, director, rig);
            var shot = ScriptableObject.CreateInstance<ShotAsset>();
            var clip = ScriptableObject.CreateInstance<CineShotClip>();
            shot.rigKind = RigKind.Static;
            shot.rigParams = RigParams.DefaultFor(RigKind.Static);
            clip.shot = shot;
            clip.blendMode = ShotBlendMode.Cut;
            Assert.IsTrue(player.Play(null, 0.0));
            rig.BeginLiveFrame();
            rig.PushLiveClip(new CineShotRig.LiveClipInput
            {
                Clip = clip,
                Shot = shot,
                RigParams = shot.rigParams,
                Fov = 40f,
                Near = 0.1f,
                Far = 1000f,
                FocusMode = FocusMode.None,
                FocusHint = 10f,
                FocusSettings = FocusSettings.Default,
                Local = 0.5d,
                Start = 0d,
                Duration = 4d
            });
            rig.EndLiveFrame(0.02f, 0.5);
            player.NotifyPaused(director);
            Assert.AreEqual(CineState.Holding, player.State);
            Assert.IsTrue(output.Controlling);
            player.Stop(true);
            Object.Destroy(clip);
            Object.Destroy(shot);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinePlayer_EmptyLiveFrame_ReleasesCineCameraWithoutHold()
        {
            var go = new GameObject("CineEmptyLive");
            var rig = go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            director.extrapolationMode = DirectorWrapMode.Loop;
            var output = new RecordingCameraOutput();
            var player = new CinePlayer(output, director, rig);
            Assert.IsTrue(player.Play(null, 0.0));
            Assert.AreEqual(CineState.Playing, player.State);
            Assert.IsTrue(output.Controlling);

            rig.BeginLiveFrame();
            rig.EndLiveFrame(0.02f, 2.0);
            player.Tick(0.02f);

            Assert.AreEqual(CineState.Playing, player.State);
            Assert.IsFalse(output.Controlling);
            player.Stop(true);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CinePlayer_PauseAtTimelineEnd_ReleasesInsteadOfHolding()
        {
            var go = new GameObject("CineHoldEnd");
            var rig = go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            director.extrapolationMode = DirectorWrapMode.Hold;
            var output = new RecordingCameraOutput();
            var player = new CinePlayer(output, director, rig);
            Assert.IsTrue(player.Play(null, 0.0));
            Assert.AreEqual(CineState.Playing, player.State);
            Assert.IsTrue(output.Controlling);

            player.NotifyPaused(director);

            Assert.AreEqual(CineState.Idle, player.State);
            Assert.IsFalse(output.Controlling);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CineShotPlayer_HoldWrapAtEnd_ReleasesCineCamera()
        {
            var go = new GameObject("CineDirectorHoldEnd");
            go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            var timeline = ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
            director.playableAsset = timeline;
            director.extrapolationMode = DirectorWrapMode.Hold;
            var shotPlayer = go.AddComponent<CineShotPlayer>();
            yield return null;
            director.Play();
            yield return null;
            if (director.state == PlayState.Playing)
                director.Pause();
            Assert.AreEqual(CineState.Idle, shotPlayer.Player.State);
            Object.Destroy(timeline);
            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CineShotPlayer_HideDirector_ReleasesCineCamera()
        {
            var go = new GameObject("CineHideDirector");
            go.AddComponent<CineShotRig>();
            var director = go.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
            director.playableAsset = timeline;
            director.extrapolationMode = DirectorWrapMode.Loop;
            var shotPlayer = go.AddComponent<CineShotPlayer>();
            yield return null;
            director.Play();
            yield return null;
            Assert.AreEqual(CineState.Playing, shotPlayer.Player.State);
            go.SetActive(false);
            Assert.AreEqual(CineState.Idle, shotPlayer.Player.State);
            go.SetActive(true);
            Object.Destroy(timeline);
            Object.Destroy(go);
            yield return null;
        }
    }

    sealed class RecordingCameraOutput : ICameraOutput
    {
        public bool Controlling;

        public void Apply(in CameraPose pose) { }

        public void SetControlling(bool controlling)
        {
            Controlling = controlling;
        }
    }
}
