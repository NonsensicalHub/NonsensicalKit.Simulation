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
            // 未指定游戏虚拟相机：不做交权混合，立刻可续播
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
}
