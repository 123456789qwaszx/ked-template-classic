using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private readonly List<DialogueLogEntry> _backlogEntries = new();

        // 다시 듣는 줄의 순번. 없으면 -1. 패널을 다시 열어도 같은 줄을 켜 두기 위함
        private int _backlogVoiceSequence = -1;

        private void OpenBacklog()
        {
            _ui.PushPanel<BacklogPanel>(Presentation<BacklogPanel>(), panel =>
            {
                BindView(panel, ApplyBindings);
                RefreshBacklog(panel);
            });
        }

        private void ApplyBindings(BacklogPanel panel)
        {
            AddBinding(panel,
                p => p.CloseClicked += ClosePanel,
                p => p.CloseClicked -= ClosePanel);

            AddBinding(panel,
                p => p.JumpClicked += HandleBacklogJump,
                p => p.JumpClicked -= HandleBacklogJump);

            AddBinding(panel,
                p => p.VoiceClicked += HandleBacklogVoice,
                p => p.VoiceClicked -= HandleBacklogVoice);
        }

        // 백로그 줄의 화자 이름. 본체의 백로그 기록(DialogueLogEntry)에는 화자가 없다(본문만 — 이름을 뺀 글자).
        // 저장 포맷을 바꾸지 않으려고 기록에 칸을 더하지 않고, 줄 ID로 구운 대본에서 줄을 찾아 그 화자를 읽는다.
        // 불러온 회차의 옛 줄도 같은 길로 이름이 나온다. 찾지 못하면 빈 이름(지문·내레이션과 같게 보인다).
        private string SpeakerOf(string lineId)
        {
            if (_scriptLines == null || !_scriptLines.TryFindLine(lineId, out Ked.Presentation.Core.EpisodeLine line))
                return string.Empty;

            return line.Speaker ?? string.Empty;
        }

        #region Handlers

        private async void HandleBacklogJump(int index)
        {
            try
            {
                if (index < 0 || index >= _backlogEntries.Count || !IsRunning)
                    return;

                DialogueLogEntry entry = _backlogEntries[index];

                // 같은 장면: 확정 전이라 되감기.
                if (Features.CanJumpTo(entry))
                {
                    if (!Features.RequestBacklogJump(entry))
                        return;

                    CloseAllPanels();
                    await _runtime.Host.RequestReplayAsync();
                    return;
                }

                // 과거 장면: 새 회차가 생긴다 — 확인한 뒤에만.
                if (!_saves.CanForkFrom(entry))
                    return;

                OpenConfirm(ConfirmPanel.Question.Fork, () => ForkFromBacklog(entry));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void HandleBacklogVoice(int index)
        {
            if (index < 0 || index >= _backlogEntries.Count || !IsRunning)
                return;

            DialogueLogEntry entry = _backlogEntries[index];

            if (entry.lineSequence == _backlogVoiceSequence && Features.IsVoiceReplaying)
            {
                Features.StopVoiceReplay();
                _backlogVoiceSequence = -1;
            }
            else
            {
                int curSequence = Features.ReplayVoice(entry)
                    ? entry.lineSequence 
                    : -1;

                _backlogVoiceSequence = curSequence;
            }

            _ui.GetUI<BacklogPanel>().ShowVoicePlaying(_backlogVoiceSequence >= 0 
                ? index 
                : -1);
        }

        private async void ForkFromBacklog(DialogueLogEntry entry)
        {
            try
            {
                await _saves.ForkFromBacklogAsync(entry, () =>
                {
                    StopFastForward();
                    CloseAllPanels();
                });
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                OpenNotice(NoticePanel.Message.ForkFailed);
            }
        }

        #endregion

        #region Refresh

        private void RefreshBacklog(BacklogPanel panel)
        {
            _backlogEntries.Clear();

            IReadOnlyList<DialogueLogEntry> entries = Features.Backlogs;

            for (int i = 0; i < entries.Count; i++)
                _backlogEntries.Add(entries[i]);

            List<BacklogRow.Model> rows = new(_backlogEntries.Count);

            for (int i = 0; i < _backlogEntries.Count; i++)
            {
                DialogueLogEntry entry = _backlogEntries[i];

                rows.Add(new BacklogRow.Model
                {
                    Speaker = SpeakerOf(entry.lineId),
                    Text = entry.rawText,
                    CanJump = Features.CanJumpTo(entry) || _saves.CanForkFrom(entry),
                    HasVoice = Features.CanReplayVoice(entry),
                    VoicePlaying = Features.IsVoiceReplaying && entry.lineSequence == _backlogVoiceSequence,
                    IsCurrent = i == _backlogEntries.Count - 1,
                    ShowDivider = i < _backlogEntries.Count - 1,
                });
            }

            panel.Present(rows);
        }

        // 다시 듣던 보이스가 저절로 끝났거나(다음 줄 · 롤백 포함) 다른 보이스가 덮었으면 그림을 끈다.
        // 보이스가 끝났다는 이벤트가 없어 매 프레임 본다.
        private void RefreshBacklogVoice()
        {
            if (_backlogVoiceSequence < 0)
                return;

            if (IsRunning && Features.IsVoiceReplaying)
                return;

            _backlogVoiceSequence = -1;
            _ui.GetUI<BacklogPanel>().ShowVoicePlaying(-1);
        }
        
        #endregion
    }
}
