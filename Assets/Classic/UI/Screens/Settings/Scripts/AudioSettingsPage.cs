using System;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 값은 백분율로 보이고 재생 쪽에는 0–1로 전달한다. 음성이 없는 작품은 세 줄로 재배치한다.
    [UIViewKey("Ked.AudioSettingsPage")]
    public sealed class AudioSettingsPage : UIPage<AudioSettingsPage.Refs>
    {
        public enum Channel { Master, Bgm, Sfx, Voice }

        public enum Refs
        {
            AudioHeading,
            AudioDescription,
            AudioLabel_0, AudioSlider_0, AudioValue_0,
            AudioLabel_1, AudioSlider_1, AudioValue_1,
            AudioLabel_2, AudioSlider_2, AudioValue_2,
            AudioLabel_3, AudioSlider_3, AudioValue_3,
            MusicSample, EffectSample, VoiceSample,
            VoiceRow, EffectDivider, VoiceOptions, CharactersToggleLabel,
            MuteLabel, MuteToggle, MuteState,
        }

        public sealed class Model
        {
            public float Master;
            public float Bgm;
            public float Sfx;
            public float Voice;
            public bool Muted;
        }

        public event Action<Channel, float> VolumeChanged;
        public event Action<bool> MuteChanged;

        private readonly KedSliderField[] _fields = new KedSliderField[4];
        private KedToggleSwitch _mute;
        private bool _english;
        private bool _hasVoice;

        public Selectable FirstSelectable => _fields[0]?.Slider;
        public Button MusicSample => View.Button(Refs.MusicSample);
        public Button EffectSample => View.Button(Refs.EffectSample);
        public Button VoiceSample => View.Button(Refs.VoiceSample);
        public Button VoiceOptions => View.Button(Refs.VoiceOptions);

        protected override void OnInitialize()
        {
            Refs[] sliders = { Refs.AudioSlider_0, Refs.AudioSlider_1, Refs.AudioSlider_2, Refs.AudioSlider_3 };
            Refs[] values = { Refs.AudioValue_0, Refs.AudioValue_1, Refs.AudioValue_2, Refs.AudioValue_3 };

            for (int i = 0; i < sliders.Length; i++)
            {
                Channel channel = (Channel)i;
                var slider = View.Component<Slider>(sliders[i]);
                _fields[i] = new KedSliderField(slider, View.Text(values[i]),
                    0f, 100f, wholeNumbers: true,
                    format: v => v.ToString("0") + "%",
                    changed: v =>
                    {
                        VolumeChanged?.Invoke(channel, v / 100f);
                        RefreshStatus();
                    });
                SettingsPanel.StepSlider(slider, 5f);
            }

            _mute = View.Component<KedToggleSwitch>(Refs.MuteToggle);
            _mute.Toggle.onValueChanged.AddListener(on =>
            {
                MuteChanged?.Invoke(on);
                RefreshStatus();
            });
        }

        public void Present(Model model)
        {
            _fields[(int)Channel.Master].Set(model.Master * 100f);
            _fields[(int)Channel.Bgm].Set(model.Bgm * 100f);
            _fields[(int)Channel.Sfx].Set(model.Sfx * 100f);
            _fields[(int)Channel.Voice].Set(model.Voice * 100f);
            _mute.SetWithoutNotify(model.Muted);
            RefreshStatus();
        }

        public void ShowChannels(bool english, bool hasVoice, bool hasSpeakers)
        {
            _english = english;
            _hasVoice = hasVoice;
            KedUIUtil.SetActive(View.Rect(Refs.VoiceRow), hasVoice);
            KedUIUtil.SetActive(View.Rect(Refs.EffectDivider), hasVoice);
            KedUIUtil.SetActive(VoiceOptions, hasSpeakers);
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            string T(string ko, string en) => _english ? en : ko;
            bool muted = _mute.Toggle.isOn;
            KedUIUtil.SetText(View.Text(Refs.MuteState), muted ? T("켬", "On") : T("끔", "Off"));
            string message = string.Empty;
            if (muted) message = T("전체 음소거 중입니다.", "All sound is muted.");
            else if (_fields[0].Slider.value <= 0)
                message = T("전체 음량을 높이면 들을 수 있습니다.", "Raise the master volume to hear the preview.");
            else if (_fields[1].Slider.value <= 0 || _fields[2].Slider.value <= 0 ||
                     (_hasVoice && _fields[3].Slider.value <= 0))
                message = T("0%인 채널의 음량을 높이면 들을 수 있습니다.", "Channels set to 0% are silent.");
            KedUIUtil.SetText(View.Text(Refs.AudioDescription), message);
        }
    }
}
