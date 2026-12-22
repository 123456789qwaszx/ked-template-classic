using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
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
            void Back() { _audio.Voice.Stop(); CloseDialog(); }
            var view = Controls.voices;
            Dialog(view, T("인물별 음성", "Character voices"), Back);
            foreach (var line in view.rows) line.root.SetActive(false);
            var rows = Voices();
            for (int i = first; i < Math.Min(rows.Count, first + view.rows.Length); i++)
            {
                var speaker = rows[i];
                var line = view.rows[i - first];
                line.root.SetActive(true);
                line.speaker.text = speaker.Name;
                if (!SettingsValues.CharacterVoices.TryGetValue(speaker.Id, out var row))
                    SettingsValues.CharacterVoices[speaker.Id] = row = new KedSettings.CharacterVoice();
                string Caption() => row.On ? T("소리 켜짐", "On") : T("음소거", "Muted");
                var amount = line.volume;
                var toggle = line.toggle;
                void Refresh()
                {
                    amount.text = Mathf.RoundToInt(row.Volume * 100) + "%";
                    toggle.GetComponentInChildren<TMP_Text>().text = Caption();
                    _audio.Voice.RefreshVolume();
                }
                void Step(float increment)
                {
                    _settings.SetCharacterVolume(speaker.Id, row.Volume + increment);
                    SettingsValues.Store();
                    Refresh();
                }
                Bind(line.minus, "−", () => Step(-.1f));
                Bind(line.plus, "+", () => Step(.1f));
                Bind(line.toggle, Caption(), () =>
                {
                    _settings.SetCharacterVoiceOn(speaker.Id, !row.On);
                    SettingsValues.Store();
                    Refresh();
                });
                Bind(line.listen, T("미리 듣기", "Listen"), () =>
                {
                    var clip = ProjectSounds.Resolve(speaker.Sample);
                    if (clip == null) return;
                    _audio.Voice.SpeakerId = speaker.Id;
                    _audio.Voice.Play(clip);
                });
                Refresh();
            }
            PageButtons(view.prev, view.next, first, view.rows.Length, rows.Count, start =>
            {
                Back();
                OpenVoices(start);
            });
            Bind(view.close, T("닫기", "Close"), Back).Select();
        }
    }
}
