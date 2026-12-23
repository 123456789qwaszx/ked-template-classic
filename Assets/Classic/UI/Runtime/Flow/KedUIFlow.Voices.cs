using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private sealed class SpeakerRow
        {
            public string Id;
            public string Name;
            public string Sample;
        }

        private List<SpeakerRow> _speakers;
        private string _musicSample, _effectSample, _voiceSample;
        private int _speakerRevision;
        private bool _hasVoice;

        private bool HasVoiceAudio
        {
            get { Voices(); return _hasVoice; }
        }

        // 프로젝트에 실제로 있는 파일만 대상으로 삼고, 미리 듣기를 누르기 전에는 WAV를 읽지 않는다.
        private List<SpeakerRow> Voices()
        {
            int revision = Library?.ReadingRevision ?? -1;
            if (_speakers != null && _speakerRevision == revision) return _speakers;
            _speakerRevision = revision;
            _hasVoice = false;
            _musicSample = _effectSample = _voiceSample = null;
            var found = new Dictionary<string, SpeakerRow>(StringComparer.Ordinal);
            var sounds = new HashSet<string>(ProjectSounds.Files, StringComparer.OrdinalIgnoreCase);
            bool Available(string key) => !string.IsNullOrEmpty(key) &&
                sounds.Contains(key.Replace('\\', '/') + ProjectSounds.SoundExtension);
            if (Library != null)
            {
                foreach (string id in Library.Scripts.LineIds)
                {
                    if (!Library.Scripts.TryFindLine(id, out var line) || line.Anchors == null) continue;
                    if (_musicSample == null || _effectSample == null)
                    {
                        foreach (var anchor in line.Anchors)
                        foreach (var at in anchor.Commands)
                        {
                            if (at.Command.Name != "bgm" && at.Command.Name != "sfx") continue;
                            string key = at.Command.Arg(0);
                            if (!Available(key)) continue;
                            if (at.Command.Name == "bgm") _musicSample ??= key;
                            else _effectSample ??= key;
                        }
                    }
                    string clip = LineVoiceController.FindLineVoiceKey(line.Anchors);
                    if (!Available(clip)) continue;
                    // 채널은 작품에 음성이 있으면 표시한다. 화자명과 시험 청취는 이미 읽은 대사에 한정한다.
                    _hasVoice = true;
                    if (!Library.HasRead(line)) continue;
                    _voiceSample ??= clip;
                    string speaker = ClassicLibrary.Speaker(line);
                    if (speaker.Length == 0 || string.IsNullOrWhiteSpace(line.Speaker) || found.ContainsKey(speaker))
                        continue;
                    found.Add(speaker, new SpeakerRow { Id = speaker, Name = line.Speaker, Sample = clip });
                }
            }
            _speakers = found.Values.OrderBy(v => v.Name, StringComparer.Ordinal).ToList();
            return _speakers;
        }

        private float VoiceGain(string id)
        {
            if (string.IsNullOrEmpty(id) || !SettingsValues.CharacterVoices.TryGetValue(id, out var row)) return 1;
            return row.On ? row.Volume : 0;
        }

        private void VoiceOptions(AudioSettingsPage page)
        {
            var preview = page.GetComponent<SettingsAudioPreview>();
            preview.Stop();
            var speakers = Voices();
            page.ShowChannels(English, _hasVoice, speakers.Count > 0);

            void Listen(Button button, AudioSettingsPage.Channel channel, string key, string speaker = null)
            {
                if (string.IsNullOrEmpty(key))
                {
                    button.gameObject.SetActive(false);
                    return;
                }
                float gain = VoiceGain(speaker);
                string label = gain <= 0 ? T("음성 꺼짐", "Voice off") : T("미리 듣기", "Listen");
                Bind(button, label, () =>
                    preview.Toggle(button, ProjectSounds.Resolve(key), channel, gain, T("정지", "Stop")));
                button.interactable = gain > 0;
            }

            Listen(page.MusicSample, AudioSettingsPage.Channel.Bgm, _musicSample);
            Listen(page.EffectSample, AudioSettingsPage.Channel.Sfx, _effectSample);
            var sample = speakers.FirstOrDefault(s => VoiceGain(s.Id) > 0) ?? speakers.FirstOrDefault();
            Listen(page.VoiceSample, AudioSettingsPage.Channel.Voice, sample?.Sample ?? _voiceSample, sample?.Id);
            if (speakers.Count == 0) return;
            Bind(page.VoiceOptions, T("화자별 음량", "Speakers"), () =>
            {
                preview.Stop();
                OpenVoices(0);
            });
        }

        private void OpenVoices(int first)
        {
            var rows = Voices();
            void Dismiss()
            {
                CloseDialog();
                if (_ui.TopPanel is SettingsPanel && _settings.Tab == SettingsPanel.Tab.Audio)
                    RefreshAudioPage(_ui.GetUI<AudioSettingsPage>());
            }
            var view = Dialog<VoiceDialog>(T("화자별 음량", "Speaker levels"), Dismiss);
            view.Present(first, rows.Count, OpenVoices, Dismiss,
                Volume?.VoiceVolume ?? DefaultChannelVolume, SettingsValues.Muted,
                value => HandleVolumeChanged(AudioSettingsPage.Channel.Voice, value), HandleMuteChanged);

            for (int i = first; i < Math.Min(rows.Count, first + view.PageSize); i++)
            {
                var speaker = rows[i];
                SettingsValues.CharacterVoices.TryGetValue(speaker.Id, out var row);
                void Refresh()
                {
                    SettingsValues.Store();
                    _audio?.Voice?.RefreshVolume();
                }
                view.SetRow(i - first, speaker.Name, row?.Volume ?? 1f, row?.On ?? true,
                    value => { _settings.SetCharacterVolume(speaker.Id, value); Refresh(); },
                    on => { _settings.SetCharacterVoiceOn(speaker.Id, on); Refresh(); },
                    () => ProjectSounds.Resolve(speaker.Sample));
            }
        }
    }
}
