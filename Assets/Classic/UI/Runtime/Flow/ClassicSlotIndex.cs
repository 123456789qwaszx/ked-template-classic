using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ked.Samples.UI
{
    // 저장소가 writer.lock을 보유한 동안만 사용한다. 공통 목록과 본문은 읽기만 한다.
    public sealed class ClassicSlotIndex : IClassicSlotIndex
    {
        [JsonObject(ItemRequired = Required.Always)]
        private sealed class Index
        {
            public int Version;
            public string Work;
            public int LastNumber;
            public List<Row> Slots;
            // 예약이 없을 때는 기존 형식 그대로다. Slots가 예약 직전의 ID·본문 키 집합이다.
            [JsonProperty(Required = Required.Default, DefaultValueHandling = DefaultValueHandling.Ignore)]
            public int Pending;
        }

        [JsonObject(ItemRequired = Required.Always)]
        private sealed class Row
        {
            public string Id;
            public string DataKey;
            public int Number;
            public bool Locked;
        }

        private readonly string _root, _file, _source, _backup;
        private Dictionary<string, Row> _rows = new();
        private string _confirmed, _primary;

        public ClassicSlotIndex(string saveRoot)
        {
            if (string.IsNullOrWhiteSpace(saveRoot)) return;
            _root = saveRoot;
            _file = Path.Combine(_root, "classic", "slots.json");
            _backup = Path.Combine(_root, "classic", "before-slots");
            _source = Path.Combine(_root, "save-slots.json");
        }

        public int Number(string id) => id != null && _rows.TryGetValue(id, out var row) ? row.Number : 0;
        public bool Locked(string id) => id != null && _rows.TryGetValue(id, out var row) && row.Locked;

        public bool Reserve(int number)
        {
            if (_confirmed == null || number <= 0) return false;
            try
            {
                var index = Parse(_confirmed);
                if (index.Slots.Any(s => s.Number == number)) return false;
                index.Pending = number;
                return Publish(index, _primary, _confirmed);
            }
            catch (Exception e) when (StorageError(e)) { return false; }
        }

        // 새 저장·복제 결과의 ID를 확인한 호출부만 직접 고른 빈 번호를 넘긴다.
        public bool Sync(IReadOnlyList<SaveSlotEntry> entries, string assignId = null, int assignNumber = 0)
        {
            _confirmed = null;
            if (_root == null || entries == null || (assignId == null ? assignNumber != 0 : assignNumber < 1))
                return false;

            try
            {
                string primary = ReadPrimary(entries);
                string original = AtomicFile.ReadAllTextOrNull(_file);
                Index index;
                if (original == null)
                {
                    // 이미 전환했던 폴더에서 번호표가 사라졌다면 잠금을 추측하지 않는다.
                    if (Directory.Exists(_file) || Directory.Exists(_backup) || _rows.Count != 0) return false;
                    index = new Index { Version = 1, Work = Guid.NewGuid().ToString("N"), Slots = new() };
                }
                else
                {
                    index = Parse(original);
                    if (primary == null && index.LastNumber > 0) return false;
                    if (index.Work != File.ReadAllText(Path.Combine(_backup, "work.id"))) return false;
                }

                var old = index.Slots.ToDictionary(s => s.Id);
                if (index.Pending != 0)
                {
                    // 공통 목록 교체 전 중단이면 예약만 취소한다. 교체 후에는 기존 연결이
                    // 모두 그대로이고 새 ID가 한 건뿐일 때만 그 번호를 확정한다.
                    string added = null;
                    foreach (var entry in entries)
                    {
                        if (old.TryGetValue(entry.Id, out var row))
                        {
                            if (row.DataKey != entry.DataKey) return false;
                        }
                        else if (added != null) return false;
                        else added = entry.Id;
                    }
                    if (entries.Count != old.Count + (added == null ? 0 : 1)) return false;
                    if (assignId != null && (assignId != added || assignNumber != index.Pending)) return false;
                    assignId = added;
                    assignNumber = added == null ? 0 : index.Pending;
                    index.Pending = 0;
                }
                if (assignId != null && (old.ContainsKey(assignId) || !entries.Any(e => e.Id == assignId)
                    || index.Slots.Any(s => s.Number == assignNumber))) return false;

                // 삭제한 마지막 칸도 자동 배정에 쓰지 않도록 최댓값은 내리지 않는다.
                var next = new List<Row>();
                index.LastNumber = Math.Max(index.LastNumber, assignNumber);
                foreach (var entry in entries.OrderByDescending(e => Utc(e.SavedAtUtc))
                    .ThenBy(e => e.Id, StringComparer.Ordinal))
                {
                    if (!old.TryGetValue(entry.Id, out var row))
                    {
                        int number = entry.Id == assignId ? assignNumber : checked(++index.LastNumber);
                        row = new Row { Id = entry.Id, Number = number };
                    }
                    row.DataKey = entry.DataKey;
                    next.Add(row);
                }
                index.Slots = next.OrderBy(s => s.Number).ToList();
                return Publish(index, primary, original);
            }
            catch (Exception e) when (StorageError(e)) { return false; }
        }

        public bool SetLocked(string id, bool locked)
        {
            if (_confirmed == null || Number(id) == 0) return false;
            try
            {
                Index index = Parse(_confirmed);
                index.Slots.Single(s => s.Id == id).Locked = locked;
                return Publish(index, _primary, _confirmed);
            }
            catch (Exception e) when (StorageError(e)) { return false; }
        }

        private static bool StorageError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is InvalidDataException ||
            e is System.Security.SecurityException ||
            e is JsonException || e is NotSupportedException || e is ArgumentException || e is OverflowException;

        private static bool Token(string value) => !string.IsNullOrEmpty(value)
            && value.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_');

        private static DateTime Utc(string value) =>
            DateTime.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)
                    ? time : throw new InvalidDataException();

        // 공통 서비스가 .bak에서 읽은 경우도 원본 전환은 보류한다.
        private string ReadPrimary(IReadOnlyList<SaveSlotEntry> entries)
        {
            string text = AtomicFile.ReadAllTextOrNull(_source);
            if (text == null)
            {
                string bodies = Path.Combine(_root, "save-slot-data");
                if (entries.Count != 0 || File.Exists(_source + ".bak") || Directory.Exists(_source)
                    || (Directory.Exists(bodies) && Directory.EnumerateFiles(bodies, "*.json").Any()))
                    throw new InvalidDataException();
                return null;
            }

            var json = ObjectFrom(text);
            var source = json.ToObject<SaveSlotIndexFile>();
            if (source.FormatVersion != SaveFormat.SaveSlotVersion || source.Slots == null ||
                json.GetValue("slots", StringComparison.OrdinalIgnoreCase) is not JArray ||
                source.Slots.Count != entries.Count) throw new InvalidDataException();

            var expected = new Dictionary<string, SaveSlotEntry>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in source.Slots)
            {
                if (slot == null || !Token(slot.Id) || !Token(slot.DataKey) || !keys.Add(slot.DataKey)
                    || string.IsNullOrWhiteSpace(slot.ChapterId) || slot.PlaySeconds < 0)
                    throw new InvalidDataException();
                expected.Add(slot.Id, slot);
            }
            foreach (var slot in entries)
            {
                if (slot == null || !expected.TryGetValue(slot.Id, out var value)
                    || value.DataKey != slot.DataKey || Utc(value.SavedAtUtc) != Utc(slot.SavedAtUtc))
                    throw new InvalidDataException();
                expected.Remove(slot.Id);
            }
            return text;
        }

        private static JObject ObjectFrom(string text)
        {
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            var obj = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new InvalidDataException();
            return obj;
        }

        private static Index Parse(string text)
        {
            var json = ObjectFrom(text);
            var index = json.ToObject<Index>();
            if (!JToken.DeepEquals(json, JObject.FromObject(index)) || index.Version != 1 ||
                !Guid.TryParseExact(index.Work, "N", out _) ||
                index.LastNumber < 0 || index.Slots == null) throw new InvalidDataException();
            var ids = new HashSet<string>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var numbers = new HashSet<int>();
            foreach (var row in index.Slots)
            {
                if (row == null || !Token(row.Id) || !Token(row.DataKey) || !ids.Add(row.Id)
                    || !keys.Add(row.DataKey) || row.Number <= 0 || row.Number > index.LastNumber
                    || !numbers.Add(row.Number)) throw new InvalidDataException();
            }
            if (index.Pending < 0 || numbers.Contains(index.Pending)) throw new InvalidDataException();
            return index;
        }

        private bool Publish(Index index, string primary, string original)
        {
            string text = JsonConvert.SerializeObject(index);
            string temp = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (text != original)
                {
                    AtomicFile.WriteAllText(temp, text);
                    if (JsonConvert.SerializeObject(Parse(File.ReadAllText(temp))) != text) return false;
                }
                if (original == null) Backup(index);
                if (AtomicFile.ReadAllTextOrNull(_source) != primary ||
                    AtomicFile.ReadAllTextOrNull(_file) != original ||
                    File.ReadAllText(Path.Combine(_backup, "work.id")) != index.Work) return false;
                if (original == null) File.Move(temp, _file);
                else if (text != original) File.Replace(temp, _file, null);

                _rows = index.Slots.ToDictionary(s => s.Id);
                _confirmed = index.Pending == 0 ? text : null;
                _primary = primary;
                return true;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        // 전환 당시의 원본만 보존한다. 본문이 없더라도 목록에 남은 ID는 번호를 갖는다.
        private void Backup(Index index)
        {
            string stage = _backup + "." + index.Work + ".tmp";
            Directory.CreateDirectory(stage);
            void Copy(string relative)
            {
                string file = Path.Combine(_root, relative);
                if (!File.Exists(file)) return;
                string dest = Path.Combine(stage, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(file, dest);
                if (!File.ReadAllBytes(dest).SequenceEqual(File.ReadAllBytes(file))) throw new InvalidDataException();
            }

            Copy(Path.GetFileName(_source));
            foreach (var row in index.Slots)
                Copy(Path.Combine("save-slot-data", row.DataKey + ".json"));
            Copy("reading.json");
            foreach (var file in Directory.EnumerateFiles(_root, "reading.recovered-*.json"))
                Copy(Path.GetFileName(file));
            Copy(Path.Combine("classic", "quick.json"));
            foreach (string folder in new[] { "reading", "thumbs" })
            {
                string dir = Path.Combine(_root, "classic", folder);
                if (Directory.Exists(dir))
                    foreach (var file in Directory.EnumerateFiles(dir))
                        Copy(Path.Combine("classic", folder, Path.GetFileName(file)));
            }
            AtomicFile.WriteAllText(Path.Combine(stage, "work.id"), index.Work);
            Directory.Move(stage, _backup);
        }
    }
}
