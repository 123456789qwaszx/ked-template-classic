using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ked.Progression.Save;

namespace Ked.Samples.UI
{
    // 작품의 파일 형식은 Classic에서 소유하고 화면은 번호와 잠금만 조회한다.
    public interface IClassicSlotIndex
    {
        bool Reserve(int number);
        bool Sync(IReadOnlyList<SaveSlotEntry> entries, string assignId = null, int assignNumber = 0);
        int Number(string id);
        bool Locked(string id);
    }

    internal sealed class SaveSlotsState
    {
        private const int Size = SaveSlotsPage.SlotsPerPage;
        private readonly Dictionary<int, SaveSlotEntry> _entries = new();
        private readonly Dictionary<string, bool> _loadable = new(StringComparer.Ordinal);
        private readonly IClassicSlotIndex _index;
        private readonly Func<string, bool> _canLoad;
        private int _last, _latest;
        private bool _readable;
        public bool ReadOnly { get; private set; }
        public bool SaveMode { get; private set; }
        public int Number { get; private set; }
        public int Page { get; private set; }
        public int Free { get; private set; }
        public SaveSlotEntry At(int number) => _entries.TryGetValue(number, out var row) ? row : null;
        private int Pages => (Math.Max(1, Math.Max(_last, SaveMode ? Free : 0)) - 1) / Size + 1;
        private int First => Page * Size + 1;

        public SaveSlotsState(IClassicSlotIndex index, Func<string, bool> canLoad)
        {
            _index = index;
            _canLoad = canLoad;
        }

        public void Open(bool save, IReadOnlyList<SaveSlotEntry> rows, bool readable, int prefer, bool readOnly = false)
        {
            SaveMode = save;
            _readable = readable;
            ReadOnly = readOnly;
            _entries.Clear();
            _loadable.Clear();
            _latest = _last = 0;
            Free = 1;
            if (readable)
            {
                // 손상된 번호표를 추측해 쓰지 않는다. 원본을 열 수 있으면 번호 없는 최신순으로 읽기만 한다.
                IEnumerable<SaveSlotEntry> source = readOnly
                    ? rows.OrderByDescending(Time).ThenBy(e => e.Id, StringComparer.Ordinal) : rows;
                foreach (var entry in source)
                {
                    int n = readOnly ? _entries.Count + 1 : _index.Number(entry.Id);
                    _entries.Add(n, entry);
                    _last = Math.Max(_last, n);
                }
                while (_entries.ContainsKey(Free)) Free++;
            }
            // 이전 쪽의 마지막 기록을 지운 경우도 번호 순서대로 다음, 이전 기록을 찾는다.
            var ordered = _entries.OrderByDescending(p => Time(p.Value)).ThenBy(p => p.Key);
            _latest = ordered.Select(p => p.Key).FirstOrDefault();
            bool inRange = prefer > 0 && (prefer - 1) / Size < Pages;
            if (inRange && Available(prefer)) Number = prefer;
            else if (!readable) Number = 0;
            else if (save) Number = Free;
            else if (prefer > 0) Number = _entries.Keys.OrderBy(n => n < prefer).ThenBy(n => Math.Abs(n - prefer))
                .FirstOrDefault(Available);
            else Number = ordered.Select(p => p.Key).FirstOrDefault(Available);
            Page = Math.Max(0, Number - 1) / Size;
        }

        private bool Available(int n)
        {
            if (!_readable) return false;
            var entry = At(n);
            if (entry == null) return SaveMode;
            if (!_loadable.TryGetValue(entry.Id, out bool ok))
                _loadable[entry.Id] = ok = _canLoad(entry.Id);
            return ok;
        }

        public void ForgetLoadable(string id) => _loadable.Remove(id);

        public bool Select(int cell)
        {
            if (cell < 0 || cell >= Size || !Available(First + cell)) return false;
            Number = First + cell;
            return true;
        }

        public bool TurnPage(int delta)
        {
            int next = Math.Clamp(Page + delta, 0, Pages - 1);
            if (next == Page) return false;
            int preferred = Math.Max(0, Number - First);
            Page = next;
            Number = Enumerable.Range(First, Size).OrderBy(n => Math.Abs(n - First - preferred))
                .FirstOrDefault(Available);
            return true;
        }

        private static DateTime Time(SaveSlotEntry row) =>
            DateTime.TryParse(row.SavedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)
                ? time : DateTime.MinValue;

        public SaveSlotsPage.Model ToModel(bool focus)
        {
            var cards = new SaveSlotCard.Model[Size];
            for (int i = 0; i < Size; i++)
            {
                int n = First + i;
                var row = At(n);
                cards[i] = new SaveSlotCard.Model
                {
                    Number = n, Filled = row != null, Selected = n == Number, Latest = n == _latest,
                    IsNewSlot = row == null && SaveMode && _readable, Selectable = Available(n),
                    ReadOnly = this.ReadOnly, Locked = !ReadOnly && row != null && _index.Locked(row.Id),
                    Title = string.IsNullOrEmpty(row?.Label) ? row?.Preview : row.Label,
                    SavedAtUtc = row == null ? DateTime.MinValue : Time(row),
                    Chapter = row?.ChapterId, PlaySeconds = row?.PlaySeconds ?? 0, Line = row?.Preview
                };
            }
            return new SaveSlotsPage.Model
            {
                Hint = !_readable ? SaveSlotsPage.Hint.Unreadable
                    : !SaveMode && _entries.Count == 0 ? SaveSlotsPage.Hint.NoSaves : SaveSlotsPage.Hint.Ready,
                Page = Page, PageCount = Pages, Cards = cards,
                CanPrevious = Page > 0, CanNext = Page + 1 < Pages,
                FocusCard = focus && Number > 0 ? Number - First : -1
            };
        }
    }
}
