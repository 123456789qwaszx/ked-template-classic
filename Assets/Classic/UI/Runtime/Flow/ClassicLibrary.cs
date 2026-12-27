using Ked.AssetKeys;
using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression.Save;
using Newtonsoft.Json;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 회차를 바꾸거나 되감아도 유지되는 작품별 기록이다. 미리보기에서는 갱신하지 않는다.
    public sealed partial class ClassicLibrary
    {
        private sealed class History
        {
            public Dictionary<string, string> Read = new();
            public HashSet<string> Pictures = new();
            public HashSet<string> Endings = new();
        }

        private History _history = new();
        private readonly string _file;
        private bool _dirty;
        private double _nextWrite;
        private EpisodeLine _current;
        private bool _canRecord;
        public bool WasRead { get; private set; }
        public readonly string Scope;
        public readonly string Title;
        public readonly bool Bazaar;
        public readonly LocalFileSaveStore Store;
        public readonly ScriptCatalog Scripts;
        public readonly string Version;

        public ClassicLibrary(string path, ScriptCatalog scripts, LocalFileSaveStore store,
            string version, string title, bool bazaar)
        {
            Scope = "Classic." + Hash128.Compute(path.ToLowerInvariant()) + ".";
            Scripts = scripts;
            Store = store;
            Title = title;
            Bazaar = bazaar;
            Version = version;
            _file = Path.Combine(path, "reading.json");
            int generation = 0;
            string NextFile() => Path.Combine(path, $"reading.recovered-{++generation}.json");
            while (File.Exists(Path.Combine(path, $"reading.recovered-{generation+1}.json")))
                _file = NextFile();
            try
            {
                if (!File.Exists(_file)) return;
                var value = JsonConvert.DeserializeObject<History>(File.ReadAllText(_file));
                if (value?.Read == null || value.Pictures == null || value.Endings == null)
                    throw new InvalidDataException();
                _history = value;
            }
            catch (Exception e) when (e is JsonException || e is IOException ||
                e is UnauthorizedAccessException || e is InvalidDataException)
            {
                Debug.LogWarning("[기록] 읽음 기록을 보존하고 새 파일을 사용합니다.");
                _file = NextFile();
            }
        }

        public static string Speaker(EpisodeLine line)
        {
            if (line?.Tags != null)
                foreach (var tag in line.Tags)
                    if (tag.StartsWith("speaker-id=", StringComparison.Ordinal) && tag.Length > 11)
                        return Uri.EscapeDataString(tag.Substring(11));
            return string.IsNullOrEmpty(line?.Speaker) ? "" : Uri.EscapeDataString(line.Speaker);
        }

        internal int ReadingRevision { get; private set; }

        internal bool HasRead(EpisodeLine line) =>
            line.HasAuthoredId && _history.Read.TryGetValue(line.Id, out string stamp) &&
            stamp == Hash128.Compute(line.Text ?? "").ToString();

        public void Enter(EpisodeLine line, bool normal)
        {
            _current = line;
            _canRecord = normal;
            WasRead = HasRead(line);
        }

        public void Shown(bool skipping)
        {
            if (_current == null || !_canRecord || skipping) return;
            _canRecord = false;
            if (_current.HasAuthoredId && !WasRead)
            {
                _history.Read[_current.Id] = Hash128.Compute(_current.Text ?? "").ToString();
                ReadingRevision++;
                _dirty = true;
            }
            if (_current.Anchors == null) return;
            foreach (var anchor in _current.Anchors)
                foreach (var at in anchor.Commands)
                    if (at.Command.Name == "bg_spawn" || at.Command.Name == "bg_sprite")
                    {
                        string key = BackgroundKey(at.Command.Arg(1));
                        if (!string.IsNullOrWhiteSpace(key)) _dirty |= _history.Pictures.Add(key);
                    }
        }

        internal static string BackgroundKey(string value)
        {
            if (value == null) return null;
            try { return AssetKey.Parse(AssetKind.Background, value).Value; }
            catch (FormatException) { return null; }
        }

        public bool Seen(string key) => BackgroundKey(key) is string normalized && _history.Pictures.Contains(normalized);
        public bool Ended(string id) => _history.Endings.Contains(id);

        // 완독 여부는 기록 교체에 성공한 뒤에만 공개한다. 실패한 분기는 이후의
        // 읽음 기록 자동 저장에도 들어가지 않도록 별도 집합에서 준비한다.
        public bool TryFinish(string chapterId, string routeId = null)
        {
            if (string.IsNullOrWhiteSpace(chapterId) ||
                (routeId != null && string.IsNullOrWhiteSpace(routeId))) return false;

            if (Ended(chapterId) && (routeId == null || Ended(routeId)))
                return !_dirty || TryWrite(_history);

            var next = new History
            {
                Read = _history.Read,
                Pictures = _history.Pictures,
                Endings = new HashSet<string>(_history.Endings) { chapterId }
            };
            if (routeId != null) next.Endings.Add(routeId);
            if (!TryWrite(next)) return false;
            _history = next;
            ReadingRevision++;
            return true;
        }

        public void Finish(string id)
        {
            if (!TryFinish(id))
                Debug.LogWarning("[기록] 완독 기록을 저장하지 못했습니다.");
        }

        public void Flush(bool force = false)
        {
            if (!_dirty || (!force && Time.realtimeSinceStartupAsDouble < _nextWrite)) return;
            if (!TryWrite(_history))
                Debug.LogWarning("[기록] 읽음 기록 저장을 다시 시도합니다.");
        }

        private bool TryWrite(History value)
        {
            _nextWrite = Time.realtimeSinceStartupAsDouble + 2;
            try
            {
                AtomicFile.WriteAllText(_file, JsonConvert.SerializeObject(value));
                _dirty = false;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
