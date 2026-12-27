using Ked.AssetKeys;
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 크레딧 원고는 작품에서 제공한다. 없는 작품은 기존 장 종료 정보를 그대로 표시한다.
    public sealed class EndingCredits
    {
        public sealed class Entry
        {
            public string Role { get; set; }
            public string Name { get; set; }
        }

        public int Version { get; set; }
        public string Picture { get; set; }
        public string Music { get; set; }
        public Entry[] Credits { get; set; } = Array.Empty<Entry>();
        public string Message { get; set; }

        public const int Rows = 3;
        public int PageCount => (Credits.Length + Rows - 1) / Rows;

        private static string OptionalKey(AssetKind kind, string key)
        {
            if (key == null) return null;
            try { return AssetKey.Parse(kind, key).Value; }
            catch (FormatException) { return null; }
        }

        public static EndingCredits Load(string gameFolder)
        {
            if (string.IsNullOrWhiteSpace(gameFolder)) return null;
            try
            {
                var file = new FileInfo(Path.Combine(gameFolder, "ending.json"));
                if (!file.Exists) return null;
                if (file.Length > 256 * 1024) throw new InvalidDataException();
                var script = JsonConvert.DeserializeObject<EndingCredits>(File.ReadAllText(file.FullName));
                if (script?.Version != 1) throw new InvalidDataException();
                script.Credits = (script.Credits ?? Array.Empty<Entry>()).Where(e =>
                    !string.IsNullOrWhiteSpace(e?.Role) && !string.IsNullOrWhiteSpace(e.Name)).ToArray();
                if (script.Credits.Length == 0 && string.IsNullOrWhiteSpace(script.Message))
                    throw new InvalidDataException();
                script.Picture = OptionalKey(AssetKind.Background, script.Picture);
                script.Music = OptionalKey(AssetKind.Audio, script.Music);
                return script;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                                      e is JsonException || e is InvalidDataException)
            {
                Debug.LogWarning("[엔딩] game/ending.json을 읽지 못해 장 종료 화면을 사용합니다.");
                return null;
            }
        }
    }

    // 편집자가 넣은 한 곡의 길이에 맞춘다. 음원이 짧거나 없어도 페이지를 읽을 시간을 보장한다.
    public sealed class CreditTimeline
    {
        public const float Fade = .56f;
        public const float Intro = 1.2f;
        private readonly int _pages;
        private readonly float _seconds;
        public float Duration { get; }
        public float Elapsed { get; private set; }
        public bool Paused { get; private set; }
        public bool Finished => Elapsed >= Duration;
        public float Progress => Elapsed / Duration;
        // -1은 원화, 0부터는 제작진, 마지막 번호는 끝인사.
        public int Page => Elapsed < Intro ? -1 : Math.Min(_pages - 1, (int)((Elapsed - Intro) / _seconds));
        public float Opacity => Page < 0 ? 0 : Math.Clamp((Elapsed - Intro - Page * _seconds) / Fade, 0f, 1f);
        public float Volume => Math.Min(1f, (Duration - Elapsed) / 1.4f);

        public CreditTimeline(int creditPages, float clipSeconds)
        {
            _pages = Math.Max(0, creditPages) + 1;
            Duration = Math.Max(Intro + 4f * _pages, clipSeconds > 0f ? clipSeconds : Intro + 6f * _pages);
            _seconds = (Duration - Intro) / _pages;
        }

        public void Pause(bool paused) => Paused = paused;

        public void Advance(float seconds)
        {
            if (!Paused && !Finished && seconds > 0f)
                Elapsed = Math.Min(Duration, Elapsed + seconds);
        }
    }
}
