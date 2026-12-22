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
            if (Library == null || page.CharacterIds.Count > 0) return;
            Clear(page.transform, "VoiceOptions");
            bool available = Voices().Count > 0;
            foreach (string name in new[] { "AudioLabel_3", "AudioSlider_3", "AudioValue_3" })
                KedUIUtil.FindChild<Transform>(page, name)?.gameObject.SetActive(available);
            if (!available) return;
            var b = ActionButton(page.transform, new Rect(18, 458, 400, 54),
                T("인물별 음성 설정", "Voice by character"), () => OpenVoices(0));
            b.name = "VoiceOptions";
        }

        private void OpenVoices(int first)
        {
            void Back() { _audio.Voice.Stop(); CloseDialog(); }
            var card = Dialog(T("인물별 음성", "Character voices"), 1050, 630, Back);
            var rows = Voices();
            for (int i = first; i < Math.Min(rows.Count, first + 5); i++)
            {
                var speaker = rows[i];
                int y = 90 + (i - first) * 86;
                Label(card, new Rect(40, y, 215, 56), speaker.Name, 23, Ink);
                if (!SettingsValues.CharacterVoices.TryGetValue(speaker.Id, out var row))
                    SettingsValues.CharacterVoices[speaker.Id] = row = new KedSettings.CharacterVoice();
                string Caption() => row.On ? T("소리 켜짐", "On") : T("음소거", "Muted");
                TMP_Text amount = Label(card, new Rect(372, y, 102, 56), "", 22, Ink, TextAlignmentOptions.Center);
                Button toggle = null;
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
                ActionButton(card, new Rect(280, y, 84, 56), "−", () => Step(-.1f));
                ActionButton(card, new Rect(482, y, 84, 56), "+", () => Step(.1f));
                toggle = ActionButton(card, new Rect(592, y, 176, 56), Caption(), () =>
                {
                    _settings.SetCharacterVoiceOn(speaker.Id, !row.On);
                    SettingsValues.Store();
                    Refresh();
                });
                ActionButton(card, new Rect(784, y, 220, 56), T("미리 듣기", "Listen"), () =>
                {
                    var clip = ProjectSounds.Resolve(speaker.Sample);
                    if (clip == null) return;
                    _audio.Voice.SpeakerId = speaker.Id;
                    _audio.Voice.Play(clip);
                });
                Refresh();
            }
            void Turn(int offset) { Back(); OpenVoices(first + offset); }
            if (first > 0) ActionButton(card, new Rect(36, 540, 166, 54), T("이전", "Previous"), () => Turn(-5));
            if (first + 5 < rows.Count) ActionButton(card, new Rect(220, 540, 166, 54), T("다음", "Next"), () => Turn(5));
            ActionButton(card, new Rect(802, 540, 206, 54), T("닫기", "Close"), Back).Select();
        }
    }
}
