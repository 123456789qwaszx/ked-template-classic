using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Ked.PlaybackSettingsPage")]
    public sealed class PlaybackSettingsPage : UIPage<PlaybackSettingsPage.Refs>, ILocalizedView
    {
        public const int SpeedChoiceCount = 3;
        public enum Refs
        {
            PlaybackHeading, PlaybackDescription, AutoDelayLabel, AutoDelaySlider, AutoDelayValue,
            SpeedLabel, SpeedHint, SpeedChoice_0, SpeedChoiceLabel_0, SpeedChoice_1, SpeedChoiceLabel_1,
            SpeedChoice_2, SpeedChoiceLabel_2, PlaybackHelp, NoVoice,
            WaitVoiceRow, WaitVoiceToggle, WaitVoiceLabel, WaitVoiceValue,
            ResumeAutoToggle, ResumeAutoLabel, ResumeAutoValue,
            ReadOnlyToggle, ReadOnlyLabel, ReadOnlyValue,
            PlaybackPreview, PreviewStart, PreviewStartLabel, PreviewLine, PreviewTime, PreviewTimeline,
            TypingBar, DelayBar, TypingTime, DelayTime, TimelineCursor
        }

        public sealed class Model
        {
            public float AutoDelay, SpeedUpMultiplier, TypeSpeed;
            public IReadOnlyList<float> SpeedChoices;
            public bool WaitForVoice, ResumeAuto, OnlyRead;
        }

        public event Action<float> AutoDelayChanged;
        public event Action<float> SpeedChoiceClicked;
        public event Action<bool> VoiceChanged;
        public event Action<bool> ResumeChanged;
        public event Action<bool> SkipChanged;

        private readonly KedButton[] _choices = new KedButton[SpeedChoiceCount];
        private readonly float[] _choiceValues = new float[SpeedChoiceCount];
        private KedSliderField _autoDelay;
        private Localizer _texts;
        private Model _model;
        private bool _playing;
        private float _typedSeconds, _elapsed;
        private bool English => _texts?.Locale?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true;

        protected override void OnInitialize()
        {
            var delay = View.Component<Slider>(Refs.AutoDelaySlider);
            SettingsPanel.StepSlider(delay, 1f);
            _autoDelay = new KedSliderField(delay, View.Text(Refs.AutoDelayValue),
                KedSettingRanges.MinAutoDelay * 10f, KedSettingRanges.MaxAutoDelay * 10f, true,
                v => KedUIUtil.Format(_texts, "settings.playback.seconds", (v / 10f).ToString("0.0")),
                v =>
                {
                    _model.AutoDelay = v / 10f;
                    Redraw();
                    AutoDelayChanged?.Invoke(_model.AutoDelay);
                });

            View.Component<Toggle>(Refs.WaitVoiceToggle).onValueChanged.AddListener(on =>
            {
                _model.WaitForVoice = on;
                State(Refs.WaitVoiceToggle, Refs.WaitVoiceValue, on);
                VoiceChanged?.Invoke(on);
            });
            View.Component<Toggle>(Refs.ResumeAutoToggle).onValueChanged.AddListener(on =>
            {
                _model.ResumeAuto = on;
                State(Refs.ResumeAutoToggle, Refs.ResumeAutoValue, on);
                ResumeChanged?.Invoke(on);
            });
            View.Component<Toggle>(Refs.ReadOnlyToggle).onValueChanged.AddListener(on =>
            {
                _model.OnlyRead = on;
                ShowSkip();
                SkipChanged?.Invoke(on);
            });
            KedUIUtil.OnClick(View.Button(Refs.PreviewStart), TogglePreview);

            Refs[] choices = { Refs.SpeedChoice_0, Refs.SpeedChoice_1, Refs.SpeedChoice_2 };

            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                Button button = View.Button(choices[i]);
                KedUIUtil.OnClick(button, () => SpeedChoiceClicked?.Invoke(_choiceValues[index]));

                if (button != null)
                    button.TryGetComponent(out _choices[i]);
            }
        }

        public void Relocalize(Localizer localizer)
        {
            _texts = localizer;
            _autoDelay?.Redraw();
            if (_model != null) Redraw();
        }

        public void Present(Model model, bool hasVoice)
        {
            _model = model;
            _autoDelay.Set(model.AutoDelay * 10f);
            View.Rect(Refs.WaitVoiceRow).gameObject.SetActive(hasVoice);
            View.Rect(Refs.NoVoice).gameObject.SetActive(!hasVoice);
            Redraw();

            for (int i = 0; i < _choices.Length; i++)
            {
                bool has = model.SpeedChoices != null && i < model.SpeedChoices.Count;
                KedButton choice = _choices[i];
                if (choice == null)
                    continue;

                choice.SetVisible(has);
                if (!has)
                    continue;

                _choiceValues[i] = model.SpeedChoices[i];
                choice.SetLabel(FormatMultiplier(model.SpeedChoices[i]));
                choice.SetSelectedLook(UnityEngine.Mathf.Approximately(model.SpeedChoices[i], model.SpeedUpMultiplier));
            }
        }

        private void State(Refs control, Refs value, bool on)
        {
            View.Component<KedToggleSwitch>(control).SetWithoutNotify(on);
            View.Text(value).text = English ? (on ? "On" : "Off") : (on ? "켬" : "끔");
        }

        private void ShowSkip()
        {
            State(Refs.ReadOnlyToggle, Refs.ReadOnlyValue, _model.OnlyRead);
            View.Text(Refs.PlaybackHelp).text = _model.OnlyRead
                ? (English ? "Stops at unread lines and choices." : "처음 읽는 대사와 선택지에서 멈춥니다.")
                : (English ? "Skips unread lines too. Stops at choices." : "처음 읽는 대사도 넘기고 선택지에서 멈춥니다.");
        }

        // 음성 없는 예문의 출력 시간과 자동 대기만 재현한다. 본편의 재생 위치나 자동 진행은 건드리지 않는다.
        private void Redraw()
        {
            StopPreview();
            State(Refs.WaitVoiceToggle, Refs.WaitVoiceValue, _model.WaitForVoice);
            State(Refs.ResumeAutoToggle, Refs.ResumeAutoValue, _model.ResumeAuto);
            ShowSkip();
            _typedSeconds = _model.TypeSpeed <= 0 ? 0f : View.Text(Refs.PreviewLine).text.Length / _model.TypeSpeed;
            float total = _typedSeconds + _model.AutoDelay;
            float width = View.Rect(Refs.PreviewTimeline).rect.width;
            float split = width * _typedSeconds / total;
            View.Rect(Refs.TypingBar).sizeDelta = new Vector2(split, 12);
            var delay = View.Rect(Refs.DelayBar);
            delay.anchoredPosition = new Vector2(split, 0);
            delay.sizeDelta = new Vector2(width - split, 12);
            View.Text(Refs.TypingTime).text = English ? $"Text  {_typedSeconds:0.00}s" : $"글자 출력  {_typedSeconds:0.00}초";
            View.Text(Refs.DelayTime).text = English ? $"Delay  {_model.AutoDelay:0.00}s" : $"다음 대사 대기  {_model.AutoDelay:0.00}초";
            View.Text(Refs.PreviewTime).text = English ? $"Next line in {total:0.00}s" : $"{total:0.00}초 후 다음 대사";
        }

        private void TogglePreview()
        {
            if (_playing) { StopPreview(); return; }
            _elapsed = 0;
            _playing = true;
            View.Text(Refs.PreviewStartLabel).text = English ? "Stop" : "정지";
            View.Rect(Refs.TimelineCursor).gameObject.SetActive(true);
            PositionPreview();
        }

        private void Update()
        {
            if (!_playing) return;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _typedSeconds + _model.AutoDelay) StopPreview();
            else PositionPreview();
        }

        private void PositionPreview()
        {
            View.Text(Refs.PreviewLine).maxVisibleCharacters =
                _typedSeconds <= 0 ? int.MaxValue : Mathf.FloorToInt(_elapsed * _model.TypeSpeed);
            float ratio = _elapsed / (_typedSeconds + _model.AutoDelay);
            View.Rect(Refs.TimelineCursor).anchoredPosition =
                new Vector2(ratio * View.Rect(Refs.PreviewTimeline).rect.width, 5);
        }

        public void StopPreview()
        {
            _playing = false;
            View.Rect(Refs.TimelineCursor).gameObject.SetActive(false);
            View.Text(Refs.PreviewLine).maxVisibleCharacters = int.MaxValue;
            View.Text(Refs.PreviewStartLabel).text = English ? "Play line" : "한 줄 재생";
        }

        public Selectable FirstSelectable => _autoDelay?.Slider;

        private static string FormatMultiplier(float value) =>
            (UnityEngine.Mathf.Approximately(value, UnityEngine.Mathf.Round(value))
                ? value.ToString("0")
                : value.ToString("0.0")) + "×";
    }
}
