using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class ClassicMusicTests
    {
        private CGPage _room;
        private AudioSource _output;
        private AudioClip _signal;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Classic/UI/Screens/Extra/Prefabs/CGPage.prefab");
            _room = Object.Instantiate(prefab).GetComponent<CGPage>();
            _room.EnsureInitialized();
            _output = _room.GetComponent<AudioSource>();
            _signal = AudioClip.Create("signal", 44100, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_room != null)
            {
                _room.StopListening();
                Object.DestroyImmediate(_room.gameObject);
            }
            Object.DestroyImmediate(_signal);
        }

        private T Part<T>(string name) where T : Component =>
            _room.GetComponentsInChildren<T>(true).Single(item => item.name == name);

        [Test]
        public void LockedMusicNeverLoadsOrDisclosesItsTitle()
        {
            var row = new CGPage.Track
            {
                Title = "Secret", Genre = "BGM", Fresh = true,
                Load = () => throw new AssertionException("Locked audio requested"),
                Cover = () => throw new AssertionException("Locked art requested")
            };
            _room.ShowTracks(new[] { row }, true, null);
            Assert.That(Part<TMP_Text>("SongText0").text, Is.EqualTo("Locked"));
            Assert.That(Part<Button>("Song0").interactable, Is.False);
            Assert.That(Part<Button>("PlayPause").interactable, Is.False);
            Assert.That(Part<Slider>("Seek").interactable, Is.False);
            Assert.That(Part<RectTransform>("Fresh0").gameObject.activeSelf, Is.False);
            Assert.That(_output.clip, Is.Null);
        }

        [Test]
        public void FirstUnlockedTrackChoosesItsPageAndCleanupReleasesSharedClip()
        {
            var locked = new CGPage.Track { Genre = "BGM" };
            var track = new CGPage.Track
            {
                Title = "Signal", Genre = "BGM", Unlocked = true, Load = () => _signal
            };
            _room.ShowTracks(new[] { locked, locked, locked, track }, false, null);
            Assert.That(_output.outputAudioMixerGroup, Is.Not.Null);
            Assert.That(_output.playOnAwake, Is.False);
            Assert.That(_output.clip, Is.SameAs(_signal));
            Assert.That(Part<TMP_Text>("SongText0").text, Is.EqualTo("Signal"));
            Assert.That(Part<TMP_Text>("Number0").text, Is.EqualTo("04"));
            Assert.That(Part<Button>("PageBack").interactable, Is.True);
            Assert.That(Part<Button>("PageForward").interactable, Is.False);
            Assert.That(Part<Button>("NextTrack").interactable, Is.False);
            Part<Button>("PageBack").onClick.Invoke();
            Assert.That(Part<TMP_Text>("SongText0").text, Is.Not.EqualTo("Signal"));
            Assert.That(_output.clip, Is.SameAs(_signal));
            _room.StopListening();
            _room.StopListening();
            Assert.That(_output.clip, Is.Null);
            Assert.That(_signal.samples, Is.EqualTo(44100));
        }

        [Test]
        public void SeekAndRepeatWorkBeforePlaybackAndResetOnReopen()
        {
            var tracks = new[] { new CGPage.Track { Title = "Test", Genre = "BGM", Unlocked = true, Load = () => _signal } };
            _room.ShowTracks(tracks, true, null);
            Part<Slider>("Seek").value = .5f;
            Assert.That(_output.isPlaying, Is.False);
            Part<Button>("RepeatOne").onClick.Invoke();
            Assert.That(_output.loop, Is.True);
            _room.ShowTracks(tracks, true, null);
            Assert.That(_output.loop, Is.False);
            Assert.That(Part<Slider>("Seek").value, Is.Zero);
            Part<Button>("RepeatOne").onClick.Invoke();
            Assert.That(_output.loop, Is.True);
        }
    }
}
