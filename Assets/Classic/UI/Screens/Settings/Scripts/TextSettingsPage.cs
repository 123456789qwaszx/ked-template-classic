using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 미리보기의 한 벌을 축소 칸과 실제 크기 칸 사이에서 옮긴다. 크기와 위치는 프리팹의 각 칸이 정한다.
    [UIViewKey("Ked.TextSettingsPage")]
    public sealed class TextSettingsPage : UIPage<TextSettingsPage.Refs>, ILocalizedView
    {
        public enum Refs
        {
            TextHeading, TextLabel_0, TextSlider_0, TextValue_0, TextLabel_1, TextSlider_1,
            TextValue_1, TextLabel_2, TextSlider_2, TextValue_2,
            InstantToggle, InstantLabel, InstantValue, OutlineToggle, OutlineLabel, OutlineValue,
            TextPreviewCaption, TextPreviewSurface, TextPreviewText, PreviewSpeaker, PreviewArt, PreviewNext,
            Night, NightEdge, PreviewWave, PreviewPlate, PreviewDialogue, PreviewNarration, PriorLine, CurrentLine, LineAccent,
            DialogueMode, NarrationMode, DialogueModeLabel, NarrationModeLabel, PreviewReplay, PreviewReplayLabel,
            TextBody, FullPreview, AdjustmentBar, ActualSize, ClosePreview, ClosePreviewLabel, EscapeHint,
            Enlarge, EnlargeLabel, PreviewStage, MiniSlot, FullSlot, TextModes, InlineModes, LargeModes,
            InlineReplay, LargeReplay, TextField0, TextField1, TextField2, InlineField0, InlineField1, InlineField2,
            LargeField0, LargeField1, LargeField2, InstantGroup, OutlineGroup, InlineInstant, InlineOutline,
            LargeInstant, LargeOutline
        }

        public sealed class Model
        {
            public float TextScale, TypeSpeed, BoxOpacity, NarrationShade;
            public bool Instant, Outline;
        }

        public event Action<float> TextScaleChanged;
        public event Action<float> TypeSpeedChanged;
        public event Action<float> BoxOpacityChanged;
        public event Action<float> ShadeChanged;
        public event Action<bool> InstantChanged;
        public event Action<bool> OutlineChanged;
        public event Action<bool> ExpandedChanged;

        public bool Expanded { get; private set; }
        public Selectable FirstSelectable => _scale.Slider;

        private Localizer _texts;
        private KedSliderField _scale, _speed, _opacity;
        private bool _narration, _instant;
        private float _elapsed, _boxOpacity, _shade;
        private TMP_Text _body;
        private int _count;
        private float _bodySize, _nameSize, _stackSize;
        private bool English => _texts?.Locale?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true;

        protected override void OnInitialize()
        {
            _bodySize = View.Text(Refs.TextPreviewText).fontSize;
            _nameSize = View.Text(Refs.PreviewSpeaker).fontSize;
            _stackSize = View.Text(Refs.CurrentLine).fontSize;
            _scale = Field(Refs.TextSlider_0, Refs.TextValue_0, KedSettingRanges.MinTextScale * 100,
                KedSettingRanges.MaxTextScale * 100, v => v.ToString("0") + "%", v =>
                {
                    Resize(v / 100f);
                    TextScaleChanged?.Invoke(v / 100f);
                });
            _speed = Field(Refs.TextSlider_1, Refs.TextValue_1, KedSettingRanges.MinTypeSpeed,
                KedSettingRanges.MaxTypeSpeed, v => v.ToString("0") + (English ? " cps" : "자/초"), v =>
                {
                    TypeSpeedChanged?.Invoke(v);
                    Replay();
                });
            _opacity = Field(Refs.TextSlider_2, Refs.TextValue_2, KedSettingRanges.MinBoxOpacity * 100,
                100f, v => v.ToString("0") + "%", v =>
                {
                    if (_narration)
                    {
                        _shade = v / 100f;
                        ShadeChanged?.Invoke(_shade);
                    }
                    else
                    {
                        _boxOpacity = v / 100f;
                        BoxOpacityChanged?.Invoke(_boxOpacity);
                    }
                    Opacity();
                });

            View.Component<Toggle>(Refs.InstantToggle).onValueChanged.AddListener(on =>
            {
                SetInstant(on);
                InstantChanged?.Invoke(on);
                Replay();
            });
            View.Component<Toggle>(Refs.OutlineToggle).onValueChanged.AddListener(on =>
            {
                SetOutline(on);
                OutlineChanged?.Invoke(on);
            });
            KedUIUtil.OnClick(View.Button(Refs.DialogueMode), () => Mode(false));
            KedUIUtil.OnClick(View.Button(Refs.NarrationMode), () => Mode(true));
            KedUIUtil.OnClick(View.Button(Refs.PreviewReplay), Replay);
            KedUIUtil.OnClick(View.Button(Refs.Enlarge), () => Expand(true));
            KedUIUtil.OnClick(View.Button(Refs.ClosePreview), () => Expand(false));
        }

        private KedSliderField Field(Refs slider, Refs value, float min, float max,
            Func<float, string> format, Action<float> changed)
        {
            var input = View.Component<Slider>(slider);
            SettingsPanel.StepSlider(input, 1f);
            return new KedSliderField(input, View.Text(value), min, max, true, format, changed);
        }

        public void Relocalize(Localizer localizer)
        {
            _texts = localizer;
            if (_scale == null) return;
            _speed.Redraw();
            ShowState(Refs.InstantValue, _instant);
            ShowState(Refs.OutlineValue, View.Component<Toggle>(Refs.OutlineToggle).isOn);
            if (_body != null) Mode(_narration);
        }

        public void Present(Model model, Sprite art)
        {
            var picture = View.Image(Refs.PreviewArt);
            picture.sprite = art;
            picture.color = art != null ? Color.white : new Color32(206, 235, 248, 255);
            _scale.Set(model.TextScale * 100f);
            _speed.Set(model.TypeSpeed);
            _boxOpacity = model.BoxOpacity;
            _shade = model.NarrationShade;
            SetInstant(model.Instant);
            SetOutline(model.Outline);
            Resize(model.TextScale);
            Opacity();
            Mode(_narration);
        }

        private void SetInstant(bool on)
        {
            _instant = on;
            View.Component<KedToggleSwitch>(Refs.InstantToggle).SetWithoutNotify(on);
            ShowState(Refs.InstantValue, on);
            _speed.Slider.interactable = !on;
            var row = _speed.Slider.transform.parent;
            foreach (Button step in row.GetComponentsInChildren<Button>(true)) step.interactable = !on;
        }

        private void SetOutline(bool on)
        {
            View.Component<KedToggleSwitch>(Refs.OutlineToggle).SetWithoutNotify(on);
            ShowState(Refs.OutlineValue, on);
            PlayScreen.SetOutline(View.Text(Refs.TextPreviewText), on);
            PlayScreen.SetOutline(View.Text(Refs.PriorLine), on);
            PlayScreen.SetOutline(View.Text(Refs.CurrentLine), on);
        }

        private void ShowState(Refs label, bool on) =>
            View.Text(label).text = English ? (on ? "On" : "Off") : (on ? "켬" : "끔");

        private void Resize(float scale)
        {
            View.Text(Refs.TextPreviewText).fontSize = _bodySize * scale;
            View.Text(Refs.PreviewSpeaker).fontSize = _nameSize * scale;
            TMP_Text previous = View.Text(Refs.PriorLine);
            TMP_Text current = View.Text(Refs.CurrentLine);
            previous.fontSize = current.fontSize = _stackSize * scale;
            float height = previous.GetPreferredValues(previous.text, previous.rectTransform.rect.width,
                float.PositiveInfinity).y;
            var pos = previous.rectTransform.anchoredPosition;
            current.rectTransform.anchoredPosition = new Vector2(pos.x, pos.y - height - previous.fontSize * .55f);
            View.Rect(Refs.LineAccent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, current.fontSize);
        }

        private void Opacity()
        {
            View.Image(Refs.Night).canvasRenderer.SetAlpha(_shade);
            View.Image(Refs.NightEdge).canvasRenderer.SetAlpha(_shade);
            foreach (var key in new[] { Refs.TextPreviewSurface, Refs.PreviewPlate, Refs.PreviewWave })
            {
                var image = View.Image(key);
                var tint = image.color;
                tint.a = _boxOpacity;
                image.color = tint;
            }
        }

        private void Mode(bool narration)
        {
            _narration = narration;
            _opacity.Set(100 * (narration ? _shade : _boxOpacity));
            View.Text(Refs.TextLabel_2).text = narration
                ? (English ? "Background shade" : "배경 어둡기") : (English ? "Box opacity" : "대사창 불투명도");
            View.Component<KedButton>(Refs.DialogueMode).SetSelectedLook(!narration);
            View.Component<KedButton>(Refs.NarrationMode).SetSelectedLook(narration);
            View.Rect(Refs.PreviewDialogue).gameObject.SetActive(!narration);
            View.Rect(Refs.PreviewNarration).gameObject.SetActive(narration);
            View.Rect(Refs.AdjustmentBar).anchoredPosition = new Vector2(52, narration ? -628 : -22);
            _body = View.Text(narration ? Refs.CurrentLine : Refs.TextPreviewText);
            Replay();
        }

        public void Expand(bool on)
        {
            if (Expanded == on) return;
            Expanded = on;
            void Move(Refs item, Refs small, Refs large)
            {
                var rect = View.Rect(item);
                rect.SetParent(View.Rect(on ? large : small), false);
                rect.anchoredPosition = Vector2.zero;
            }
            View.Rect(on ? Refs.FullPreview : Refs.TextBody).gameObject.SetActive(true);
            Move(Refs.PreviewStage, Refs.MiniSlot, Refs.FullSlot);
            Move(Refs.TextField0, Refs.InlineField0, Refs.LargeField0);
            Move(Refs.TextField1, Refs.InlineField1, Refs.LargeField1);
            Move(Refs.TextField2, Refs.InlineField2, Refs.LargeField2);
            Move(Refs.InstantGroup, Refs.InlineInstant, Refs.LargeInstant);
            Move(Refs.OutlineGroup, Refs.InlineOutline, Refs.LargeOutline);
            Move(Refs.TextModes, Refs.InlineModes, Refs.LargeModes);
            Move(Refs.PreviewReplay, Refs.InlineReplay, Refs.LargeReplay);
            View.Rect(on ? Refs.TextBody : Refs.FullPreview).gameObject.SetActive(false);
            ExpandedChanged?.Invoke(on);
            KedUIUtil.Focus(on ? FirstSelectable : View.Button(Refs.Enlarge));
        }

        public void CyclePreview(bool reverse)
        {
            var current = KedUIUtil.CurrentFocus();
            if (current != null && current.transform.IsChildOf(View.Rect(Refs.TextModes)))
                KedUIUtil.Focus(reverse ? View.Button(Refs.ClosePreview) : FirstSelectable);
            else if (current == View.Button(Refs.ClosePreview).gameObject)
                KedUIUtil.Focus(reverse ? FirstSelectable : View.Button(Refs.DialogueMode));
            else
                KedUIUtil.Focus(View.Button(reverse ? Refs.DialogueMode : Refs.ClosePreview));
        }

        private void Replay()
        {
            if (_body == null) return;
            _elapsed = 0f;
            _count = _body.text.Length;
            _body.maxVisibleCharacters = _instant ? _count : 0;
            View.Rect(Refs.PreviewNext).gameObject.SetActive(_instant);
        }

        private void Update()
        {
            if (_body == null || _instant || _body.maxVisibleCharacters >= _count) return;
            _elapsed += Time.unscaledDeltaTime;
            _body.maxVisibleCharacters = Mathf.Min(_count, Mathf.FloorToInt(_elapsed * _speed.Slider.value));
            if (_body.maxVisibleCharacters >= _count) View.Rect(Refs.PreviewNext).gameObject.SetActive(true);
        }
    }
}
