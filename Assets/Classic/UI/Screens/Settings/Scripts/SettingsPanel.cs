using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Ked.SettingsPanel")]
    public sealed class SettingsPanel : UIPanel<SettingsPanel.Refs>, IUIPageOwner
    {
        // 기존 번호와 화면 순서를 분리해 이전 프리팹의 Ref를 유지한다.
        public enum Tab { Audio, Text, Playback, Display, Controls }

        public enum Refs
        {
            SafeAreaRoot, Background, Frame, SettingsSurface, Scenery, SettingsTitle,
            SettingsTabs, PageRoot, ApplyNote, ApplyScope, WorkTitle, KeyboardHint,
            SettingsTab_0, SettingsTabText_0, SettingsTab_1, SettingsTabText_1,
            SettingsTab_2, SettingsTabText_2, SettingsTab_3, SettingsTabText_3,
            SettingsTab_4, SettingsTabText_4,
            SettingsSave, SettingsSaveLabel, SettingsLoad, SettingsLoadLabel, SettingsCurrent, SettingsCurrentLabel,
            ResetSettings, ResetSettingsLabel, SettingsClose, SettingsCloseLabel
        }

        public event Action CloseClicked;
        public event Action SaveClicked;
        public event Action LoadClicked;
        public event Action<Tab> TabClicked;
        public event Action ResetClicked;

        private static readonly Refs[] TabRefs = { Refs.SettingsTab_0, Refs.SettingsTab_1, Refs.SettingsTab_2,
            Refs.SettingsTab_3, Refs.SettingsTab_4 };
        private readonly KedButton[] _tabs = new KedButton[TabRefs.Length];
        private Tab _tab;
        public RectTransform PageRoot => View.Rect(Refs.PageRoot);

        protected override void OnInitialize()
        {
            KedUIUtil.OnClick(View.Button(Refs.SettingsClose), () => CloseClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.ResetSettings), () => ResetClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.SettingsSave), () => SaveClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.SettingsLoad), () => LoadClicked?.Invoke());
            for (int i = 0; i < TabRefs.Length; i++)
            {
                var tab = (Tab)i;
                Button button = View.Button(TabRefs[i]);
                KedUIUtil.OnClick(button, () => TabClicked?.Invoke(tab));
                _tabs[i] = button.GetComponent<KedButton>();
            }
        }

        public void Present(Sprite cover, string title, bool canSave, bool canLoad)
        {
            View.Image(Refs.Scenery).sprite = cover;
            View.Image(Refs.Scenery).enabled = cover != null;
            KedUIUtil.SetText(View.Text(Refs.WorkTitle), title);
            KedUIUtil.SetButton(View.Button(Refs.SettingsSave), true, canSave);
            KedUIUtil.SetButton(View.Button(Refs.SettingsLoad), true, canLoad);
        }

        public bool IsTabVisible(Tab tab)
        {
            EnsureInitialized();
            return (uint)tab < TabRefs.Length && View.Button(TabRefs[(int)tab]).gameObject.activeSelf;
        }

        public void SetSelectedTab(Tab tab, bool canReset, string note, string scope)
        {
            _tab = tab;
            for (int i = 0; i < _tabs.Length; i++)
            {
                var item = _tabs[i];
                bool selected = i == (int)tab;
                item.SetSelectedLook(selected);
                item.transform.Find(item.name + "Arrow").gameObject.SetActive(selected);
                item.transform.Find(item.name + "Icon").GetComponent<Image>().color = selected
                    ? new Color32(70, 234, 251, 255) : new Color32(10, 91, 159, 255);
            }
            KedUIUtil.SetButton(View.Button(Refs.ResetSettings), canReset, canReset);
            KedUIUtil.SetText(View.Text(Refs.ApplyNote), note);
            KedUIUtil.SetText(View.Text(Refs.ApplyScope), scope);
        }

        public void SetReadingPreview(bool expanded) =>
            View.Rect(Refs.SettingsSurface).gameObject.SetActive(!expanded);

        public void FocusTab(Tab tab) => KedUIUtil.Focus(_tabs[(int)tab].Button);

        // Tab은 큰 영역을 순환하고 그 안의 이동과 값 조절은 uGUI 내비게이션이 맡는다.
        public void CycleGroup(bool reverse)
        {
            GameObject current = KedUIUtil.CurrentFocus();
            int group = current == null ? 0 : current.transform.IsChildOf(PageRoot) ? 1 :
                current == View.Button(Refs.ResetSettings).gameObject ? 2 :
                current.transform.IsChildOf(View.Rect(Refs.SettingsTabs)) ? 0 : 3;
            for (int i = 0; i < 4; i++)
            {
                group = (group + (reverse ? 3 : 1)) % 4;
                Selectable next = group switch
                {
                    0 => _tabs[(int)_tab].Button,
                    1 => Array.Find(PageRoot.GetComponentsInChildren<Selectable>(),
                        item => item.IsInteractable() && item.navigation.mode != Navigation.Mode.None),
                    2 => View.Button(Refs.ResetSettings),
                    _ => View.Button(Refs.SettingsClose)
                };
                if (next == null || !next.isActiveAndEnabled || !next.IsInteractable()) continue;
                KedUIUtil.Focus(next);
                return;
            }
        }

        // 모든 조절 형태가 같은 Slider의 범위와 값 변경 이벤트를 사용한다.
        public static void StepSlider(Slider slider, float step)
        {
            void Bind(string suffix, float amount)
            {
                var button = slider.transform.parent.Find(slider.name + suffix)?.GetComponent<Button>();
                if (button == null) return;
                KedUIUtil.OnClick(button, () =>
                {
                    if (!slider.IsInteractable()) return;
                    slider.value += amount;
                    KedUIUtil.Focus(slider);
                });
            }
            Bind("Minus", -step);
            Bind("Plus", step);
        }
    }
}
