using System;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 마지막 대사까지는 PlayScreen에 맡긴다. 이 패널은 진행 저장이 끝난 뒤에만 열린다.
    [UIViewKey("Ked.EpisodeEndPanel")]
    public sealed class EpisodeEndPanel : UIPanel<EpisodeEndPanel.Refs>
    {
        public enum Refs
        {
            SafeAreaRoot, Frame, EndPicture, Shade, Chapter, EndKicker, EndTitle, EndBody, EndResult,
            NextChapter, EndTitleReturn, EndOnly, Credits, CreditSheet, Logo, WorkTitle, Roster,
            Role0, Role1, Role2, Name0, Name1, Name2, Farewell, Thanks,
            Pause, PauseIcon, ResumeIcon, Skip, Progress
        }

        public sealed class Model
        {
            public string Kicker, Title, Body, Result;
            public string ActionLabel, ReturnLabel;
            public Sprite Picture;
        }

        public event Action TitleClicked;
        public event Action ContinueClicked;
        public event Action SkipClicked;

        private EndingCredits _script;
        private CreditTimeline _clock;
        private AudioSource _source;
        private CanvasGroup _sheet, _shade;
        private int _page, _firstFrame, _lastToggle;
        private bool _pending, _english;
        public bool ShowingCredits => _clock != null;
        public bool Paused => _clock?.Paused == true;

        protected override void OnInitialize()
        {
            _source = GetComponent<AudioSource>();
            _sheet = View.Rect(Refs.CreditSheet).GetComponent<CanvasGroup>();
            _shade = View.Rect(Refs.Shade).GetComponent<CanvasGroup>();
            KedUIUtil.OnClick(View.Button(Refs.EndTitleReturn), Return);
            KedUIUtil.OnClick(View.Button(Refs.EndOnly), Return);
            KedUIUtil.OnClick(View.Button(Refs.NextChapter), () =>
            {
                if (!Ready || ShowingCredits) return;
                _pending = false;
                ContinueClicked?.Invoke();
            });
            KedUIUtil.OnClick(View.Button(Refs.Pause), TogglePause);
            KedUIUtil.OnClick(View.Button(Refs.Skip), RequestSkip);
        }

        private bool Ready => _pending && Time.frameCount > _firstFrame;
        private void Label(Refs id, string text) => View.Button(id).GetComponent<KedButton>().SetLabel(text);
        private void Visible(Refs id, bool show) => View.Rect(id).gameObject.SetActive(show);

        private void Artwork(Refs id, Sprite sprite)
        {
            var image = View.Image(id);
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private void Prepare(Sprite picture, bool credits)
        {
            StopCredits();
            _pending = true;
            _firstFrame = Time.frameCount;
            _lastToggle = -1;
            Artwork(Refs.EndPicture, picture);
            Visible(Refs.Chapter, !credits);
            Visible(Refs.Credits, credits);
            _shade.alpha = credits ? 0 : 1;
        }

        public void Present(Model model)
        {
            Prepare(model.Picture, false);
            View.Text(Refs.EndKicker).text = model.Kicker;
            View.Text(Refs.EndTitle).text = model.Title;
            View.Text(Refs.EndBody).text = model.Body;
            View.Text(Refs.EndResult).text = model.Result ?? "";
            bool two = !string.IsNullOrWhiteSpace(model.ActionLabel);
            Visible(Refs.NextChapter, two);
            Visible(Refs.EndTitleReturn, two);
            Visible(Refs.EndOnly, !two);
            if (two) Label(Refs.NextChapter, model.ActionLabel);
            Label(two ? Refs.EndTitleReturn : Refs.EndOnly, model.ReturnLabel);
            RestoreFocus();
        }

        public void Roll(EndingCredits script, Sprite picture, Sprite logo, string work, AudioClip clip, bool english)
        {
            Prepare(picture, true);
            _script = script;
            _english = english;
            _clock = new CreditTimeline(script.PageCount, clip == null ? 0 : clip.length);
            _page = -2;
            Artwork(Refs.Logo, logo);
            Visible(Refs.WorkTitle, logo == null);
            View.Text(Refs.WorkTitle).text = work;
            View.Text(Refs.Thanks).text = !string.IsNullOrWhiteSpace(script.Message)
                ? script.Message : (english ? "Thank you for reading." : "읽어 주셔서 감사합니다.");
            Label(Refs.Skip, english ? "Skip" : "건너뛰기");
            ShowPause();
            DrawCredits();
            RestoreFocus();

            if (clip != null && Application.isPlaying && _source.isActiveAndEnabled)
            {
                _source.clip = clip;
                _source.Play();
            }
        }

        public void RestoreFocus() => KedUIUtil.Focus(View.Button(ShowingCredits ? Refs.Pause :
            View.Button(Refs.NextChapter).gameObject.activeSelf ? Refs.NextChapter : Refs.EndOnly));

        private void DrawCredits()
        {
            _source.volume = _clock.Volume;
            View.Rect(Refs.Progress).localScale = new Vector3(_clock.Progress, 1, 1);
            _shade.alpha = Mathf.Clamp01((_clock.Elapsed - CreditTimeline.Intro) / CreditTimeline.Fade);
            _sheet.alpha = _clock.Opacity;
            if (_page == _clock.Page) return;
            _page = _clock.Page;
            bool names = _page >= 0 && _page < _script.PageCount;
            Visible(Refs.Roster, names);
            Visible(Refs.Farewell, _page == _script.PageCount);
            if (!names) return;

            for (int i = 0; i < EndingCredits.Rows; i++)
            {
                int row = _page * EndingCredits.Rows + i;
                var entry = row < _script.Credits.Length ? _script.Credits[row] : null;
                View.Text(Refs.Role0 + i).text = entry?.Role ?? "";
                View.Text(Refs.Name0 + i).text = entry?.Name ?? "";
            }
        }

        public void TogglePause()
        {
            // Submit과 Space가 동시에 들어와도 한 번만 바꾼다.
            if (!Ready || !ShowingCredits || _lastToggle == Time.frameCount) return;
            _lastToggle = Time.frameCount;
            SetPaused(!Paused);
        }

        public void SetPaused(bool paused)
        {
            if (!ShowingCredits || paused == Paused) return;
            _clock.Pause(paused);
            if (_source.clip != null)
            {
                if (paused) _source.Pause();
                else _source.UnPause();
            }
            ShowPause();
        }

        private void ShowPause()
        {
            Visible(Refs.PauseIcon, !Paused);
            Visible(Refs.ResumeIcon, Paused);
            Label(Refs.Pause, Paused ? (_english ? "Resume" : "계속") : (_english ? "Pause" : "일시 정지"));
        }

        public void RequestSkip()
        {
            if (Ready && ShowingCredits) SkipClicked?.Invoke();
        }

        private void Return()
        {
            if (!Ready) return;
            _pending = false;
            StopCredits();
            TitleClicked?.Invoke();
        }

        public void TickCredits(float seconds)
        {
            if (!ShowingCredits || !_pending || Paused) return;
            _clock.Advance(seconds);
            DrawCredits();
            if (_clock.Finished) Return();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SetPaused(true);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SetPaused(true);
        }

        private void StopCredits()
        {
            _script = null;
            _clock = null;
            if (_source == null) return;
            if (_source.clip != null)
            {
                _source.Stop();
                _source.clip = null;
            }
            _source.volume = 1f;
        }

        private void OnDisable()
        {
            _pending = false;
            StopCredits();
        }
    }
}
