namespace Ked.Samples.UI
{
    // Classic의 감상은 실제로 읽은 장면의 배경과 완료 후의 후일담이다.
    public sealed partial class KedUIFlow
    {
        private ExtraPanel.Tab _extraTab;

        private void OpenExtra()
        {
            PushPanel<ExtraPanel>(panel =>
            {
                BindView(panel, ApplyBindings);
                if (Library != null)
                {
                    bool pictures = Album().Count > 0;
                    KedUIUtil.FindChild<UnityEngine.Transform>(panel, "ExtraTab_0")?.gameObject.SetActive(pictures);
                    if (!pictures) _extraTab = ExtraPanel.Tab.CG;
                }
                SelectExtraTab(_extraTab);
            });
        }

        private void ShowExtraPage()
        {
            ExtraPanel owner = _ui.GetUI<ExtraPanel>();

            switch (_extraTab)
            {
                case ExtraPanel.Tab.Album:
                    _ui.SwitchPage<AlbumPage>(owner, Presentation<AlbumPage>(), afterPresented: p => Gallery(p, p.Gallery, false));
                    break;
                case ExtraPanel.Tab.CG:
                    _ui.SwitchPage<CGPage>(owner, Presentation<CGPage>(), afterPresented: p => Gallery(p, p.Gallery, true));
                    break;
            }
        }

        private void ApplyBindings(ExtraPanel panel)
        {
            AddBinding(panel,
                p => p.BackClicked += ClosePanel,
                p => p.BackClicked -= ClosePanel);

            AddBinding(panel,
                p => p.TabClicked += SelectExtraTab,
                p => p.TabClicked -= SelectExtraTab);
        }

        #region Handlers

        private void SelectExtraTab(ExtraPanel.Tab tab)
        {
            ExtraPanel panel = _ui.GetUI<ExtraPanel>();

            _extraTab = tab;
            panel.SetSelectedTab(tab);
            ShowExtraPage();
            panel.FocusTab(tab);
        }

        #endregion
    }
}
