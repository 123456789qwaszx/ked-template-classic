using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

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

        private List<SpeakerRow> Voices()
        {
            if (_speakers != null) return _speakers;
            var found = new Dictionary<string, SpeakerRow>(StringComparer.Ordinal);
            var sounds = new HashSet<string>(ProjectSounds.Files, StringComparer.OrdinalIgnoreCase);
            if (Library != null)
            {
                foreach (string id in Library.Scripts.LineIds)
                {
                    if (!Library.Scripts.TryFindLine(id, out var line)) continue;
                    string speaker = ClassicLibrary.Speaker(line);
                    string clip = LineVoiceController.FindLineVoiceKey(line.Anchors);
                    if (speaker.Length == 0 || found.ContainsKey(speaker) || string.IsNullOrEmpty(clip) ||
                        !sounds.Contains(clip.Replace('\\', '/') + ".wav")) continue;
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
            page.VoiceOptions.gameObject.SetActive(false);
            if (Library == null || page.CharacterIds.Count > 0) return;
            bool available = Voices().Count > 0;
            foreach (string name in new[] { "AudioLabel_3", "AudioSlider_3", "AudioValue_3" })
                KedUIUtil.FindChild<Transform>(page, name)?.gameObject.SetActive(available);
            if (!available) return;
            Bind(page.VoiceOptions,
                T("인물별 음성 설정", "Voice by character"), () => OpenVoices(0));
        }

        private void OpenVoices(int first)
        {
            var rows = Voices();
            var view = Dialog<VoiceDialog>(T("인물별 음성", "Character voices"), CloseDialog);
            view.Present(first, rows.Count, OpenVoices, CloseDialog, () => _audio.Voice.Stop());
            for (int i = first; i < Math.Min(rows.Count, first + view.PageSize); i++)
            {
                var speaker = rows[i];
                int index = i - first;
                if (!SettingsValues.CharacterVoices.TryGetValue(speaker.Id, out var row))
                    SettingsValues.CharacterVoices[speaker.Id] = row = new KedSettings.CharacterVoice();
                void Refresh()
                {
                    view.SetVolume(index, row.Volume, row.On);
                    _audio.Voice.RefreshVolume();
                }
                void Step(float increment)
                {
                    _settings.SetCharacterVolume(speaker.Id, row.Volume + increment);
                    SettingsValues.Store();
                    Refresh();
                }
                view.SetRow(index, speaker.Name, Step, () =>
                {
                    _settings.SetCharacterVoiceOn(speaker.Id, !row.On);
                    SettingsValues.Store();
                    Refresh();
                }, () =>
                {
                    var clip = ProjectSounds.Resolve(speaker.Sample);
                    if (clip == null) return;
                    _audio.Voice.SpeakerId = speaker.Id;
                    _audio.Voice.Play(clip);
                });
                Refresh();
            }
        }
    }
}
