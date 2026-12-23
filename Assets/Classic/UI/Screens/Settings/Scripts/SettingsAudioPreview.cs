using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    // 설정 전용 출력. 작품의 믹서와 전체 음량을 따르되 본편 보이스의 재생 위치나 자동 진행에 관여하지 않는다.
    [RequireComponent(typeof(AudioSource))]
    public sealed class SettingsAudioPreview : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup music;
        [SerializeField] private AudioMixerGroup effects;
        [SerializeField] private AudioMixerGroup voice;

        private AudioSource _source;
        private KedButton _playing;
        private string _caption;
        private float _until;

        public void Toggle(Button button, AudioClip sample, AudioSettingsPage.Channel channel,
            float gain, string stopLabel)
        {
            var look = button.GetComponent<KedButton>();
            bool same = _playing == look;
            Stop();
            if (same || sample == null || gain <= 0) return;

            _playing = look;
            _caption = look.Label.text;
            look.SetSelectedLook(true);
            look.SetLabel(stopLabel);
            _source = GetComponent<AudioSource>();
            _source.outputAudioMixerGroup = channel switch
            {
                AudioSettingsPage.Channel.Bgm => music,
                AudioSettingsPage.Channel.Sfx => effects,
                _ => voice
            };
            _source.clip = sample;
            _source.volume = gain;
            _until = Time.unscaledTime + 8f;
            _source.Play();
        }

        public void SetGain(Button button, float gain)
        {
            if (_playing == null || _playing.Button != button) return;
            if (gain <= 0) Stop();
            else _source.volume = gain;
        }

        public void Stop()
        {
            if (_source != null)
            {
                _source.Stop();
                _source.clip = null;
            }
            if (_playing == null) return;
            _playing.SetSelectedLook(false);
            _playing.SetLabel(_caption);
            _playing = null;
        }

        private void Update()
        {
            if (_playing != null && (!_source.isPlaying || Time.unscaledTime >= _until)) Stop();
        }

        private void OnDisable() => Stop();
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Stop();
        }
    }
}
