using System;
using System.Collections.Generic;
using System.Linq;
using Ked.Progression.Save;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed class SaveSlotControls : IDisposable
    {
        // 확인창을 열 때의 번호와 본문을 함께 보존한다. 같은 ID의 덮어쓰기도 식별한다.
        public sealed class Target
        {
            public readonly int Number;
            public readonly SaveSlotEntry Row;
            public readonly bool Locked, ReadOnly;
            internal readonly int Binding;
            internal readonly string Id, Key, Label;

            internal Target(int number, SaveSlotEntry row, bool locked, int binding, bool readOnly)
            {
                Number = number;
                Row = row;
                Id = row?.Id;
                Key = row?.DataKey;
                Label = row?.Label;
                Locked = locked;
                ReadOnly = readOnly;
                Binding = binding;
            }
        }

        private readonly ISaveSlots _slots;
        private readonly ModalControls _modals;
        private readonly Action _onTransition;
        private readonly SaveSlotsState _state;
        private readonly IClassicSlotIndex _index;
        private SaveSlotsPage _page;
        private bool _busy, _disposed;
        private int _binding, _saveNumber, _loadNumber;

        public Action<Target, bool, Action> Confirm;
        public Action<SaveSlotCard.Model, SaveSlotEntry> Decorate;
        public Action<string, string> Saved;
        public Action<Target> Manage;
        public bool Busy => _busy;
        public int Free => _state.Free;
        public Target Current => Snapshot(_state.Number);

        public SaveSlotControls(ISaveSlots slots, ModalControls modals, Action onTransition, IClassicSlotIndex index)
        {
            _slots = slots ?? throw new ArgumentNullException(nameof(slots));
            _modals = modals ?? throw new ArgumentNullException(nameof(modals));
            _onTransition = onTransition ?? throw new ArgumentNullException(nameof(onTransition));
            _index = index ?? throw new ArgumentNullException(nameof(index));
            _state = new SaveSlotsState(_index, _slots.CanLoad);
        }

        private Target Snapshot(int number)
        {
            var row = _state.At(number);
            return new Target(number, row, !_state.ReadOnly && row != null && _index.Locked(row.Id),
                _binding, _state.ReadOnly);
        }

        public void BeginVisit() => _saveNumber = _loadNumber = 0;

        public void Present(SaveSlotsPage page, bool save)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SaveSlotControls));
            Unbind();
            _page = page;
            page.PreviousClicked += Previous;
            page.NextClicked += Next;
            page.CardClicked += Select;
            page.CardFocused += Focus;
            Read(save, save ? _saveNumber : _loadNumber);
        }

        private void Read(bool save, int prefer)
        {
            bool ok = _slots.TryReadSlots(out var rows);
            bool numbered = ok && _index.Sync(rows);
            bool readOnly = !save && ok && !numbered && rows.Count > 0;
            _state.Open(save, rows, numbered || readOnly, readOnly ? 0 : prefer, readOnly);
            Refresh(true);
        }

        public void Reload(int number)
        {
            if (_page != null && !_busy) Read(_state.SaveMode, number);
        }

        private void Previous() => Turn(-1);
        private void Next() => Turn(1);

        private void Turn(int delta)
        {
            if (!_busy && _state.TurnPage(delta)) Refresh(true);
        }

        private void Focus(int index)
        {
            if (!_busy && _state.Number != _state.Page * SaveSlotsPage.SlotsPerPage + index + 1 &&
                _state.Select(index)) Refresh(false);
        }

        private void Refresh(bool focus)
        {
            if (_page == null) return;
            if (_state.SaveMode) _saveNumber = _state.Number;
            else _loadNumber = _state.Number;
            var model = _state.ToModel(focus);
            if (_busy) model.CanNext = model.CanPrevious = false;
            foreach (var card in model.Cards)
            {
                Decorate?.Invoke(card, _state.At(card.Number));
                if (_busy) card.Selectable = false;
            }
            _page.Present(model);
        }

        public void OpenManager(int cell = -1)
        {
            if (_busy || _page == null || _state.ReadOnly || (cell >= 0 && !_state.Select(cell))) return;
            Refresh(false);
            var target = Current;
            if (target.Row != null && _slots.CanLoad(target.Id)) Manage?.Invoke(target);
        }

        private void Select(int index)
        {
            if (_busy || !_state.Select(index)) return;
            Refresh(false);
            bool save = _state.SaveMode;
            var target = Current;
            if (save && target.Locked) { OpenManager(); return; }
            if (save && !_slots.CanSave) { _modals.Notice(NoticePanel.Message.SaveFailed); return; }
            void Accept()
            {
                if (_busy || target.Binding != _binding) return;
                if (!Matches(target, out var rows))
                {
                    Reload(target.Number);
                    _modals.Notice(save ? NoticePanel.Message.SaveFailed : NoticePanel.Message.LoadFailed);
                    return;
                }
                if (save) Save(target, rows);
                else Load(target);
            }
            if (Confirm != null) Confirm(target, save, Accept);
            else _modals.Confirm(!save ? ConfirmPanel.Question.Load :
                target.Id == null ? ConfirmPanel.Question.Save : ConfirmPanel.Question.Overwrite, Accept, target.Number);
        }

        private bool Matches(Target target, out IReadOnlyList<SaveSlotEntry> entries)
        {
            entries = null;
            if (_disposed || _busy || _page == null || target.Binding != _binding || target.Number <= 0 ||
                !_slots.TryReadSlots(out entries)) return false;
            if (target.ReadOnly)
                return !_state.SaveMode && target.Id != null && entries.Any(e =>
                    e.Id == target.Id && e.DataKey == target.Key && e.Label == target.Label);
            if (!_index.Sync(entries)) return false;

            var now = entries.FirstOrDefault(e => _index.Number(e.Id) == target.Number);
            return now?.Id == target.Id && now?.DataKey == target.Key && now?.Label == target.Label &&
                (now != null && _index.Locked(now.Id)) == target.Locked;
        }

        public bool CanManage(Target target, int emptyDestination = 0) =>
            !target.ReadOnly && target.Id != null && Matches(target, out var rows) && _slots.CanLoad(target.Id) &&
            (emptyDestination == 0 || !rows.Any(e => _index.Number(e.Id) == emptyDestination));

        public bool Assign(string id, int number) =>
            _slots.TryReadSlots(out var entries) && _index.Sync(entries, id, number);

        private void Save(Target target, IReadOnlyList<SaveSlotEntry> before)
        {
            bool written = false, saved = false;
            try
            {
                var known = new HashSet<string>(before.Select(e => e.Id), StringComparer.Ordinal);
                if (_slots.CanSave && !target.Locked &&
                    (written = target.Id == null ? _index.Reserve(target.Number) && _slots.TryCreate()
                        : _slots.CanLoad(target.Id) && _slots.TryOverwrite(target.Id)) &&
                    _slots.TryReadSlots(out var rows))
                {
                    var row = target.Id == null ? rows.SingleOrDefault(e => !known.Contains(e.Id))
                        : rows.SingleOrDefault(e => e.Id == target.Id);
                    saved = row != null && _index.Sync(rows, target.Id == null ? row.Id : null,
                        target.Id == null ? target.Number : 0);
                    if (row != null) Saved?.Invoke(target.Key, row.DataKey);
                }
            }
            catch (Exception error) { Debug.LogException(error); }

            Reload(target.Number);
            // 번호표만 실패했을 때 이미 쓴 본문을 다시 생성하지 않는다.
            if (written && !saved && _state.At(target.Number) is { } stored)
                saved = target.Id == null || (stored.Id == target.Id && stored.DataKey != target.Key);
            _modals.Notice(saved ? NoticePanel.Message.Saved :
                written ? NoticePanel.Message.SavedNeedsRefresh : NoticePanel.Message.SaveFailed,
                saved ? target.Number : 0);
        }

        private async void Load(Target target)
        {
            _busy = true;
            Refresh(false);
            bool loaded = false;
            try
            {
                loaded = await _slots.LoadAsync(target.Id, () =>
                {
                    if (!_disposed) _onTransition();
                });
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { _busy = false; }
            if (_page == null) return;
            if (!loaded && target.Binding == _binding)
            {
                _state.ForgetLoadable(target.Id);
                Refresh(true);
                _modals.Notice(NoticePanel.Message.LoadFailed);
            }
            else Refresh(false);
        }

        public void Unbind()
        {
            _binding++;
            if (_page != null)
            {
                _page.PreviousClicked -= Previous;
                _page.NextClicked -= Next;
                _page.CardClicked -= Select;
                _page.CardFocused -= Focus;
            }
            _page = null;
        }

        public void Dispose()
        {
            Unbind();
            _disposed = true;
        }
    }
}
