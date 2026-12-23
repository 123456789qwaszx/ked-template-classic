using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class VoiceDialog : ClassicDialog
    {
        [Serializable]
        private sealed class Row
        {
            public GameObject root;
            public TMP_Text speaker;
            public TMP_Text volume;
            public Slider slider;
            public KedToggleSwitch toggle;
            public TMP_Text state;
            public Button listen;
        }

        [SerializeField] private Row[] rows;
        [SerializeField] private Button prev;
        [SerializeField] private Button next;
        [SerializeField] private Button close;
        [SerializeField] private TMP_Text channelLabel;
        [SerializeField] private Slider channel;
        [SerializeField] private TMP_Text channelValue;
        [SerializeField] private TMP_Text muteLabel;
        [SerializeField] private KedToggleSwitch mute;
        [SerializeField] private TMP_Text muteState;
        [SerializeField] private TMP_Text note;

        internal override bool HasItems => rows is { Length: > 0 };
        internal int PageSize => rows.Length;

        private void Awake()
        {
            SettingsPanel.StepSlider(channel, 5f);
            foreach (var row in rows) SettingsPanel.StepSlider(row.slider, 10f);
        }

        internal void Present(int offset, int count, Action<int> turn, Action dismiss,
            float volume, bool muted, Action<float> setVolume, Action<bool> setMuted)
        {
            foreach (var line in rows) line.root.SetActive(false);
            BindPages(prev, next, offset, PageSize, count, turn);
            BindClose(close, dismiss);
            channelLabel.text = T("음성 채널", "Voice channel");
            muteLabel.text = T("전체 음소거", "Mute all");

            void Refresh()
            {
                channelValue.text = channel.value.ToString("0") + "%";
                muteState.text = mute.Toggle.isOn ? T("켬", "On") : T("끔", "Off");
                note.text = mute.Toggle.isOn
                    ? T("전체 음소거 중입니다.", "All sound is muted.")
                    : T("화자별 음량은 음성 채널에 비례합니다.", "Speaker levels scale with the voice channel.");
            }

            void ChangeVolume(float value) { setVolume(value / 100f); Refresh(); }
            void ChangeMute(bool on) { setMuted(on); Refresh(); }
            channel.SetValueWithoutNotify(volume * 100f);
            mute.SetWithoutNotify(muted);
            Refresh();
            channel.onValueChanged.AddListener(ChangeVolume);
            mute.Toggle.onValueChanged.AddListener(ChangeMute);
            OnClose(() =>
            {
                channel.onValueChanged.RemoveListener(ChangeVolume);
                mute.Toggle.onValueChanged.RemoveListener(ChangeMute);
            });
        }

        internal void SetRow(int index, string speaker, float volume, bool on,
            Action<float> setVolume, Action<bool> toggle, Func<AudioClip> resolve)
        {
            var row = rows[index];
            var preview = GetComponent<SettingsAudioPreview>();
            row.root.SetActive(true);
            row.speaker.text = speaker;
            row.slider.SetValueWithoutNotify(volume * 100f);
            row.toggle.SetWithoutNotify(on);

            void Refresh()
            {
                float gain = row.toggle.Toggle.isOn ? row.slider.value / 100f : 0f;
                row.state.text = row.toggle.Toggle.isOn ? T("켬", "On") : T("끔", "Off");
                row.volume.text = row.slider.value.ToString("0") + "%";
                row.listen.interactable = gain > 0;
                preview.SetGain(row.listen, gain);
            }

            void ChangeVolume(float value) { setVolume(value / 100f); Refresh(); }
            void ChangeVoice(bool enabledVoice) { toggle(enabledVoice); Refresh(); }
            row.slider.onValueChanged.AddListener(ChangeVolume);
            row.toggle.Toggle.onValueChanged.AddListener(ChangeVoice);
            OnClose(() =>
            {
                row.slider.onValueChanged.RemoveListener(ChangeVolume);
                row.toggle.Toggle.onValueChanged.RemoveListener(ChangeVoice);
            });
            Bind(row.listen, T("미리 듣기", "Listen"), () => preview.Toggle(
                row.listen, resolve(), AudioSettingsPage.Channel.Voice, row.slider.value / 100f, T("정지", "Stop")));
            Refresh();
        }
    }
}
