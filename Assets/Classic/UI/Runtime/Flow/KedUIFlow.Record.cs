using UnityEngine;

namespace Ked.Samples.UI
{
    // 기록 — 저장 · 불러오기 · 팁 · 캐릭터. 화면 연결과 동작(저장 · 덮어쓰기 · 불러오기 · 음성 켜기/끄기)만.
    // 여는 길은 OpenRecord(탭) 하나 — 메뉴의 저장 · 불러오기, 타이틀의 불러오기, 차후 알림(팁 · 새 인물)이 탭을 골라 연다.
    // 탭은 UIPF Page — RecordPanel(Page Owner)의 PageRoot 아래 Page 넷을 SwitchPage로 바꿔 낀다.
    // 슬롯의 쪽 · 선택 · 카드는 SaveSlotControls가, 글자와 형식은 각 Page가 정한다.
    // 자동 저장 탭은 만들지 않는다(서비스에 없다). 이어하기 기록은 타이틀의 이어하기가 쓴다.
    public sealed partial class KedUIFlow
    {
        private SaveSlotControls _slotControls;
        private RecordPanel.Tab _recordTab;
        private int _recordTip;

        private void ConfigureSlots()
        {
            if (_saves == null)
                return;

            _slotControls = new SaveSlotControls(_saves, _modals, () =>
            {
                StopFastForward();
                CloseAllPanels();
            });
        }

        private void OpenSave() => OpenRecord(RecordPanel.Tab.Save);
        private void OpenLoad() => OpenRecord(RecordPanel.Tab.Load);

        private void OpenRecord(RecordPanel.Tab tab)
        {
            PushPanel<RecordPanel>(panel =>
            {
                BindView(panel, ApplyBindings);

                panel.SetTabAvailable(RecordPanel.Tab.Save, CanUseRecordTab(RecordPanel.Tab.Save));
                panel.SetTabAvailable(RecordPanel.Tab.Load, CanUseRecordTab(RecordPanel.Tab.Load));
                bool voices = Library == null || Voices().Count > 0;
                var characterTab = KedUIUtil.FindChild<Transform>(panel, "RecordTab_3");
                if (characterTab != null) characterTab.gameObject.SetActive(voices);
                SelectRecordTab(CanUseRecordTab(tab) ? tab : RecordPanel.Tab.Tips);
            });
        }

        // 지금 탭의 Page를 열고 그린다. 이미 열린 Page면 다시 그리기만 한다.
        private void ShowRecordPage()
        {
            RecordPanel owner = _ui.GetUI<RecordPanel>();

            switch (_recordTab)
            {
                case RecordPanel.Tab.Save:
                    _ui.SwitchPage<SavePage>(
                        owner,
                        Presentation<SavePage>(),
                        afterPresented: page => PresentSlots(page, save: true),
                        afterClosed: _ => _slotControls.Unbind());
                    break;
                case RecordPanel.Tab.Load:
                    _ui.SwitchPage<LoadPage>(
                        owner,
                        Presentation<LoadPage>(),
                        afterPresented: page => PresentSlots(page, save: false),
                        afterClosed: _ => _slotControls.Unbind());
                    break;
                case RecordPanel.Tab.Tips:
                    _ui.SwitchPage<TipsPage>(
                        owner,
                        Presentation<TipsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshTips(page);
                        },
                        afterClosed: Unbind);
                    break;
                case RecordPanel.Tab.Characters:
                    _ui.SwitchPage<CharactersPage>(
                        owner,
                        Presentation<CharactersPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshCharacters(page);
                        },
                        afterClosed: Unbind);
                    break;
            }
        }

        private void ApplyBindings(RecordPanel panel)
        {
            AddBinding(panel,
                p => p.BackClicked += ClosePanel,
                p => p.BackClicked -= ClosePanel);

            AddBinding(panel,
                p => p.TabClicked += SelectRecordTab,
                p => p.TabClicked -= SelectRecordTab);
        }

        private void ApplyBindings(TipsPage page)
        {
            AddBinding(page,
                p => p.TipClicked += SelectTip,
                p => p.TipClicked -= SelectTip);
        }

        private void ApplyBindings(CharactersPage page)
        {
            AddBinding(page,
                p => p.VoiceToggled += HandleRecordVoiceToggled,
                p => p.VoiceToggled -= HandleRecordVoiceToggled);
        }

        #region Handlers

        private void SelectRecordTab(RecordPanel.Tab tab)
        {
            if (!CanUseRecordTab(tab))
                return;

            RecordPanel panel = _ui.GetUI<RecordPanel>();

            _recordTab = tab;
            panel.SetSelectedTab(tab);
            ShowRecordPage();

            // 슬롯 탭은 카드에 포커스를 둔다.
            if (tab == RecordPanel.Tab.Tips || tab == RecordPanel.Tab.Characters)
                panel.FocusTab(tab);
        }

        private void SelectTip(int index)
        {
            _recordTip = index;
            RefreshTips(_ui.GetUI<TipsPage>());
        }

        // 설정 › 음량의 캐릭터별 음성과 같은 값.
        private void HandleRecordVoiceToggled(string characterId, bool on)
        {
            _settings.SetCharacterVoiceOn(characterId, on);
            _audio?.Voice?.RefreshVolume();
            SettingsValues.Store();
        }

        #endregion

        #region Refresh

        // 저장은 재생 중에만, 저장 · 불러오기는 저장 슬롯이 있는 예제에서만. 팁 · 캐릭터는 늘.
        private bool CanUseRecordTab(RecordPanel.Tab tab) => tab switch
        {
            RecordPanel.Tab.Save => _saves != null && IsRunning,
            RecordPanel.Tab.Load => _saves != null,
            RecordPanel.Tab.Characters => Library == null || Voices().Count > 0,
            _ => true,
        };

        private void RefreshTips(TipsPage page)
        {
            page.Present(new TipsPage.Model { Selected = _recordTip });
        }

        private void RefreshCharacters(CharactersPage page)
        {
            page.Present(_settings.CharactersModel(page.CharacterIds));
            if (Library == null || page.CharacterIds.Count > 0) return;
            Clear(page.transform, "Voices");
            var button = ActionButton(page.transform, new Rect(428, 286, 614, 78),
                T("인물별 음성 설정", "Character voices") + "   ·   " + Voices().Count,
                () => OpenVoices(0));
            button.name = "Voices";
        }

        #endregion
    }
}
