using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 기존 CGPage의 프리팹과 프레젠테이션 키는 유지한다. 음악 자료와 해금은 작품에서 전달한다.
    [UIViewKey("Ked.CGPage"), RequireComponent(typeof(AudioSource))]
    public sealed class CGPage : UIPage<CGPage.Refs>
    {
        public enum Refs
        {
            MusicHeading, PlaylistName, Side, Genre, MusicTitle, PlayerState, Position,
            Jacket, Radio, Seek, SeekFocus, MusicHint,
            Pager, PageBack, PageForward, PageIndex, PlayPause, StopMusic, PreviousTrack, NextTrack, RepeatOne,
            Song0, Song1, Song2, Number0, Number1, Number2, Type0, Type1, Type2,
            Fresh0, Fresh1, Fresh2, Action0, Action1, Action2
        }

        public sealed class Track
        {
            public string Title, Genre;
            public bool Unlocked, Fresh;
            public Func<AudioClip> Load;
            public Func<Sprite> Cover;
            public bool RadioCrop;
            public Func<bool> Listen;
        }

        [SerializeField] private Sprite playIcon, pauseIcon, lockIcon;

        private enum State { Ready, Playing, Paused }
        private const int Rows = 3;
        private AudioSource _source;
        private TitleMusic _title;
        private Slider _seek;
        private IReadOnlyList<Track> _tracks;
        private int _index, _first, _lastSecond;
        private State _state;
        private bool _english;
        private float _cue;
        private Track Current => _index < 0 || _tracks == null ? null : _tracks[_index];

        private string T(string ko, string en) => _english ? en : ko;
        private KedButton Look(Refs key) => View.Component<KedButton>(key);
        private void Put(Refs key, string caption) => View.Text(key).text = caption;

        protected override void OnInitialize()
        {
            _source = GetComponent<AudioSource>();
            _seek = View.Component<Slider>(Refs.Seek);
            _seek.onValueChanged.AddListener(Cue);
            for (int n = 0; n < Rows; n++)
            {
                int row = n;
                KedUIUtil.OnClick(View.Button(Refs.Song0 + n), () => Choose(_first + row));
            }
            KedUIUtil.OnClick(View.Button(Refs.PageBack), () => Page(-Rows));
            KedUIUtil.OnClick(View.Button(Refs.PageForward), () => Page(Rows));
            KedUIUtil.OnClick(View.Button(Refs.PreviousTrack), () => Step(-1));
            KedUIUtil.OnClick(View.Button(Refs.NextTrack), () => Step(1));
            KedUIUtil.OnClick(View.Button(Refs.PlayPause), Toggle);
            KedUIUtil.OnClick(View.Button(Refs.StopMusic), StopPlayback);
            KedUIUtil.OnClick(View.Button(Refs.RepeatOne), () =>
            {
                _source.loop = !_source.loop;
                Draw();
            });
        }

        public void ShowTracks(IReadOnlyList<Track> tracks, bool english, TitleMusic title)
        {
            StopListening();
            _english = english;
            _tracks = tracks ?? Array.Empty<Track>();
            _index = -1;
            _first = 0;
            _source.loop = false;
            if (title != null && title.SuspendForMusicRoom()) _title = title;
            int count = _tracks.Count(t => t.Unlocked);
            Put(Refs.MusicHeading, T("방송 음원", "Soundtrack") + $"     {count:00} / {_tracks.Count:00}");
            Put(Refs.PlaylistName, T("선곡표", "Track list"));
            Look(Refs.StopMusic).SetLabel(T("정지", "Stop"));
            Look(Refs.PreviousTrack).SetInteractable(count > 1);
            Look(Refs.NextTrack).SetInteractable(count > 1);
            for (int i = 0; i < _tracks.Count; i++)
                if (_tracks[i].Unlocked) { SelectTrack(i); return; }
            SetArt(null);
            Draw();
        }

        public void FocusFirst()
        {
            if (_tracks == null) return;
            if (_index >= _first && _index < _first + Rows)
            {
                KedUIUtil.Focus(View.Button(Refs.Song0 + (_index - _first)));
                return;
            }
            for (int i = 0; i < Rows && i + _first < _tracks.Count; i++)
                if (_tracks[_first + i].Unlocked)
                {
                    KedUIUtil.Focus(View.Button(Refs.Song0 + i));
                    return;
                }
            if (_tracks.Count > Rows)
                KedUIUtil.Focus(View.Button(_first > 0 ? Refs.PageBack : Refs.PageForward));
        }

        private void Page(int delta)
        {
            if (_tracks == null || _first + delta < 0 || _first + delta >= _tracks.Count) return;
            _first += delta;
            Draw();
            FocusFirst();
        }

        private void Step(int delta)
        {
            if (Current == null) return;
            for (int n = 1; n < _tracks.Count; n++)
            {
                int i = (_index + _tracks.Count + n * delta) % _tracks.Count;
                if (_tracks[i].Unlocked) { Choose(i); return; }
            }
        }

        private void Choose(int i)
        {
            if (_tracks == null || i < 0 || i >= _tracks.Count || !_tracks[i].Unlocked) return;
            if (i != _index || _source.clip == null) SelectTrack(i);
            Toggle();
        }

        private void SelectTrack(int index)
        {
            _source.Stop();
            _index = index;
            _first = index / Rows * Rows;
            _source.clip = Current.Load?.Invoke();
            _state = State.Ready;
            _cue = 0;
            SetArt(Current.Cover?.Invoke());
            Draw();
        }

        private void SetArt(Sprite art)
        {
            foreach (Refs key in new[] { Refs.Jacket, Refs.Radio })
            {
                var image = View.Image(key);
                var slot = Current?.RadioCrop == true ? Refs.Radio : Refs.Jacket;
                image.sprite = key == slot ? art : null;
                image.gameObject.SetActive(image.sprite != null);
            }
        }

        private void Toggle()
        {
            if (Current == null || _source.clip == null) return;
            if (_state == State.Playing)
            {
                _source.Pause();
                _state = State.Paused;
            }
            else
            {
                if (_state == State.Paused) _source.UnPause();
                else
                {
                    _source.timeSamples = SampleAt(_cue);
                    _source.Play();
                }
                _state = State.Playing;
                if (Current.Fresh && Current.Listen?.Invoke() == true) Current.Fresh = false;
            }
            Draw();
        }

        private int SampleAt(float fraction) =>
            Mathf.Clamp(Mathf.RoundToInt(_source.clip.samples * fraction), 0, _source.clip.samples - 1);

        // 재생 전 탐색은 예약 위치만 바꾼다. 일시 정지 중에는 정지 상태를 유지한다.
        private void Cue(float fraction)
        {
            if (_source.clip == null) return;
            _cue = fraction;
            if (_state != State.Ready) _source.timeSamples = SampleAt(fraction);
            RefreshPosition();
        }

        private void StopPlayback()
        {
            _source.Stop();
            _cue = 0;
            _state = State.Ready;
            Draw();
        }

        public void StopListening()
        {
            if (_source != null && _tracks != null)
            {
                _source.Stop();
                _source.clip = null; // 공유 작품 캐시가 클립을 소유한다.
                SetArt(null);
            }
            _tracks = null;
            if (_title != null) _title.ResumeFromMusicRoom();
            _title = null;
        }

        private void OnDisable() => StopListening();

        private void Update()
        {
            if (_tracks == null) return;
            var ring = View.Rect(Refs.SeekFocus).gameObject;
            bool focus = _seek.interactable && KedUIUtil.CurrentFocus() == _seek.gameObject;
            if (ring.activeSelf != focus) ring.SetActive(focus);
            if (_state != State.Playing) return;
            if (!_source.isPlaying) StopPlayback();
            else RefreshPosition();
        }

        private void RefreshPosition()
        {
            var clip = _source.clip;
            if (clip == null)
            {
                _seek.SetValueWithoutNotify(0);
                Put(Refs.Position, "--:--   /   --:--");
                return;
            }
            float fraction = _state == State.Ready ? _cue : (float)_source.timeSamples / clip.samples;
            _seek.SetValueWithoutNotify(fraction);
            int now = Mathf.FloorToInt(fraction * clip.length);
            if (_lastSecond == now) return;
            _lastSecond = now;
            int end = Mathf.CeilToInt(clip.length);
            Put(Refs.Position, $"{now / 60:00}:{now % 60:00}   /   {end / 60:00}:{end % 60:00}");
        }

        private void Draw()
        {
            if (_tracks == null) return;
            bool playing = _state == State.Playing;
            bool loaded = _source.clip != null;
            Put(Refs.Side, _index < 0 ? "FM" : _index < 26 ? "SIDE   " + (char)('A' + _index) : $"NO.  {_index + 1:00}");
            Put(Refs.Genre, Current?.Genre ?? "");
            Put(Refs.MusicTitle, Current?.Title ?? T("아직 열린 곡이 없습니다", "No tracks unlocked"));
            Put(Refs.PlayerState, !loaded ? "" : playing ? T("재생 중", "Playing") :
                _state == State.Paused ? T("일시 정지", "Paused") : T("재생 대기", "Ready"));
            Put(Refs.MusicHint, Current == null ? T("본편에서 곡을 들으면 열립니다.", "Listen in the story to unlock music.") :
                !loaded ? T("음원을 읽지 못했습니다. 곡을 다시 선택하세요.", "Unable to read audio. Select the track again.") :
                T("곡을 선택하면 재생합니다.", "Select a track to play it."));
            _seek.interactable = loaded;
            _lastSecond = -1;
            RefreshPosition();
            Look(Refs.PlayPause).SetLabel(playing ? T("일시 정지", "Pause") : T("재생", "Play"));
            Look(Refs.PlayPause).SetInteractable(loaded);
            Look(Refs.StopMusic).SetInteractable(loaded);
            Look(Refs.RepeatOne).SetLabel(_source.loop ? T("한 곡 반복   켬", "Repeat one   On") : T("한 곡 반복   끔", "Repeat one   Off"));
            Look(Refs.RepeatOne).SetSelectedLook(_source.loop);
            Look(Refs.RepeatOne).SetInteractable(loaded);
            View.Rect(Refs.Pager).gameObject.SetActive(_tracks.Count > Rows);
            Look(Refs.PageBack).SetInteractable(_first > 0);
            Look(Refs.PageForward).SetInteractable(_first + Rows < _tracks.Count);
            Put(Refs.PageIndex, $"{_first / Rows + 1:00}   /   {(_tracks.Count + Rows - 1) / Rows:00}");
            for (int n = 0; n < Rows; n++)
            {
                int i = n + _first;
                var row = Look(Refs.Song0 + n);
                row.SetVisible(i < _tracks.Count);
                if (i >= _tracks.Count) continue;
                var track = _tracks[i];
                row.SetLabel(track.Unlocked ? track.Title : T("아직 열리지 않았습니다", "Locked"));
                row.SetInteractable(track.Unlocked);
                row.SetSelectedLook(i == _index);
                Put(Refs.Number0 + n, $"{i + 1:00}");
                Put(Refs.Type0 + n, track.Genre);
                Color tint = i == _index ? Color.white : (Color)new Color32(12, 80, 140, 255);
                View.Text(Refs.Type0 + n).color = tint;
                View.Rect(Refs.Fresh0 + n).gameObject.SetActive(track.Unlocked && track.Fresh);
                var action = View.Image(Refs.Action0 + n);
                action.sprite = !track.Unlocked ? lockIcon : i == _index && playing ? pauseIcon : playIcon;
                action.color = tint;
            }
        }
    }
}
