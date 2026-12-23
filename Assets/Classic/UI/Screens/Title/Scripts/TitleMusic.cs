using System;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 타이틀 전용 2D 출력. 프리팹의 BGM 믹서와 AudioListener를 거쳐 본편 음량 설정을 따른다.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class TitleMusic : MonoBehaviour
    {
        private Func<AudioClip> _load;
        private AudioSource _source;

        public bool Available => _load != null;
        public bool Playing { get; private set; }
        public event Action Changed;

        public void Configure(Func<AudioClip> load)
        {
            if (_load == load) return;
            Stop();
            _load = load;
            Changed?.Invoke();
        }

        public void Toggle()
        {
            if (Playing)
            {
                Stop();
                return;
            }
            if (!Available || !isActiveAndEnabled) return;

            // ProjectSounds가 첫 재생 시 동기적으로 읽고 캐시한다. 이 컴포넌트는 클립을 소유하지 않는다.
            var clip = _load();
            if (clip == null)
            {
                _load = null;
                Changed?.Invoke();
                return;
            }
            _source = GetComponent<AudioSource>();
            _source.clip = clip;
            _source.Play();
            Playing = true;
            Changed?.Invoke();
        }

        private bool _suspended;

        // 감상에 들어오기 전에 재생하던 타이틀만 같은 위치에서 이어 간다.
        public bool SuspendForMusicRoom()
        {
            if (_suspended || !Playing || _source == null || !_source.isPlaying) return false;
            _source.Pause();
            _suspended = true;
            return true;
        }

        public void ResumeFromMusicRoom()
        {
            if (!_suspended) return;
            _suspended = false;
            if (Playing && _source != null && _source.clip != null && isActiveAndEnabled)
                _source.UnPause();
        }

        public void Stop()
        {
            _suspended = false;
            if (!Playing) return;
            if (_source != null)
            {
                _source.Stop();
                _source.clip = null;
            }
            Playing = false;
            Changed?.Invoke();
        }

        private void OnDisable() => Stop();

        private void Update()
        {
            if (Playing && !_suspended && (_source == null || _source.clip == null || !_source.isPlaying)) Stop();
        }
    }
}
