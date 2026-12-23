using System.Linq;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 07 · 11 · 12 · 13 설정 — 화면 연결, 값을 엔진 · 본체에 적용, 저장. 바꾸는 즉시 적용하고 저장한다.
    // 기본값 · 값 범위 · 배속 보기 · 탭 · 되돌리기는 SettingsState가, 글자는 각 Page가 정한다. 값은 상태의 Set*으로만 바꾼다.
    // 탭은 UIPF Page — SettingsPanel(Page Owner)의 PageRoot 아래 선택한 Page를 SwitchPage로 바꿔 낀다. Page 이벤트도 그 Page를 열 때 묶는다.
    // Esc는 저장하고 닫는다(HandleCancel → CloseSettings).
    public sealed partial class KedUIFlow
    {
        // 본체 AudioVolumeSettings.DefaultVolume과 같은 값(그쪽은 상수를 내놓지 않는다).
        private const float DefaultChannelVolume = 0.8f;

        private readonly SettingsState _settings = new();

        private KedSettings SettingsValues => _settings.Values;

        // 기본값은 씬 · 본체에 적힌 값(출력 속도 · 자동 대기 · 배속)을 읽어 쓴다. 저장된 값이 있으면 그것을 적용한다.
        private void ConfigureSettings()
        {
            RestoreInterruptedDisplay();
            PlaybackSettings playback = _playbackState?.PlaybackSettings;

            _settings.SetDefaults(
                typeSpeed: _typewriter != null ? _typewriter.unitsPerSecond : 30f,
                autoDelay: playback != null ? playback.autoModeDelaySeconds : 1.5f,
                speedUp: playback != null ? playback.speedupModeMultiplier : 12f,
                minMultiplier: playback != null ? playback.speedupModeMinMultiplier : 2f,
                maxMultiplier: playback != null ? playback.speedupModeMaxMultiplier : 32f);

            _settings.Defaults.Scope = Library?.Scope ?? "";
            _settings.Adopt(KedSettings.Load(_settings.Defaults));
            ApplySettings();
        }

        private void OpenSettings()
        {
            PushPanel<SettingsPanel>(panel =>
            {
                BindView(panel, ApplyBindings);
                panel.Present(SettingsArt(true), Library?.Title, CanWriteSlot, _saves != null);
                if (panel.IsTabVisible(_settings.Tab))
                {
                    SelectTab(_settings.Tab);
                    return;
                }

                // 음량 탭을 쓰지 않는 템플릿에서도 첫 화면을 바로 연다.
                foreach (SettingsPanel.Tab tab in System.Enum.GetValues(typeof(SettingsPanel.Tab)))
                {
                    if (!panel.IsTabVisible(tab))
                        continue;
                    SelectTab(tab);
                    return;
                }
            });
        }

        // 지금 탭의 Page를 열고 그린다. 이미 열린 Page면 다시 그리기만 한다(UIPF는 같은 Page를 닫지 않고, 묶기는 한 벌만 남는다).
        // 탭마다 나뉘는 곳은 여기 하나다(되돌릴 값의 탭 나눔은 SettingsState.ResetTab).
        private void ShowTabPage()
        {
            SettingsPanel owner = _ui.GetUI<SettingsPanel>();

            switch (_settings.Tab)
            {
                case SettingsPanel.Tab.Audio:
                    _ui.SwitchPage<AudioSettingsPage>(
                        owner,
                        Presentation<AudioSettingsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshAudioPage(page);
                        },
                        afterClosed: Unbind);
                    break;
                case SettingsPanel.Tab.Text:
                    _ui.SwitchPage<TextSettingsPage>(
                        owner,
                        Presentation<TextSettingsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshTextPage(page);
                        },
                        afterClosed: Unbind);
                    break;
                case SettingsPanel.Tab.Playback:
                    _ui.SwitchPage<PlaybackSettingsPage>(
                        owner,
                        Presentation<PlaybackSettingsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshPlaybackPage(page);
                        },
                        afterClosed: Unbind);
                    break;
                case SettingsPanel.Tab.Controls:
                case SettingsPanel.Tab.Display:
                    _ui.SwitchPage<DisplaySettingsPage>(
                        owner,
                        Presentation<DisplaySettingsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshDisplayPage(page, Screen.fullScreen);
                            page.SetPreview(SettingsArt(false));
                            DisplayControls(page);
                        },
                        afterClosed: Unbind);
                    break;
            }
        }

        private static Sprite SettingsArt(bool cover)
        {
            var backgrounds = ProjectPictures.Files.Where(path => path.StartsWith("backgrounds/",
                System.StringComparison.OrdinalIgnoreCase));
            string file = backgrounds.OrderBy(path => path.EndsWith("/cover.png",
                System.StringComparison.OrdinalIgnoreCase) == cover ? 0 : 1)
                .ThenBy(path => path, System.StringComparer.Ordinal).FirstOrDefault();
            return file == null ? null : ProjectPictures.ResolveFile(file);
        }

        private void ApplyBindings(SettingsPanel panel)
        {
            AddBinding(panel,
                p => p.CloseClicked += CloseSettings,
                p => p.CloseClicked -= CloseSettings);

            AddBinding(panel,
                p => p.TabClicked += SelectTab,
                p => p.TabClicked -= SelectTab);

            AddBinding(panel,
                p => p.ResetClicked += ConfirmReset,
                p => p.ResetClicked -= ConfirmReset);
            AddBinding(panel, p => p.SaveClicked += SettingsSave, p => p.SaveClicked -= SettingsSave);
            AddBinding(panel, p => p.LoadClicked += SettingsLoad, p => p.LoadClicked -= SettingsLoad);
        }

        private void ApplyBindings(AudioSettingsPage page)
        {
            AddBinding(page,
                p => p.VolumeChanged += HandleVolumeChanged,
                p => p.VolumeChanged -= HandleVolumeChanged);

            AddBinding(page,
                p => p.MuteChanged += HandleMuteChanged,
                p => p.MuteChanged -= HandleMuteChanged);
        }

        private void ApplyBindings(TextSettingsPage page)
        {
            AddBinding(page,
                p => p.TextScaleChanged += HandleTextScaleChanged,
                p => p.TextScaleChanged -= HandleTextScaleChanged);

            AddBinding(page,
                p => p.TypeSpeedChanged += HandleTypeSpeedChanged,
                p => p.TypeSpeedChanged -= HandleTypeSpeedChanged);

            AddBinding(page,
                p => p.BoxOpacityChanged += HandleBoxOpacityChanged,
                p => p.BoxOpacityChanged -= HandleBoxOpacityChanged);

            AddBinding(page, p => p.ShadeChanged += SetNarrationShade, p => p.ShadeChanged -= SetNarrationShade);
            AddBinding(page, p => p.InstantChanged += SetInstant, p => p.InstantChanged -= SetInstant);
            AddBinding(page, p => p.OutlineChanged += SetOutline, p => p.OutlineChanged -= SetOutline);
            var owner = _ui.GetUI<SettingsPanel>();
            AddBinding(page, p => p.ExpandedChanged += owner.SetReadingPreview,
                p => p.ExpandedChanged -= owner.SetReadingPreview);
        }

        private void ApplyBindings(PlaybackSettingsPage page)
        {
            AddBinding(page,
                p => p.AutoDelayChanged += HandleAutoDelayChanged,
                p => p.AutoDelayChanged -= HandleAutoDelayChanged);

            AddBinding(page,
                p => p.SpeedChoiceClicked += HandleSpeedChoiceClicked,
                p => p.SpeedChoiceClicked -= HandleSpeedChoiceClicked);

            AddBinding(page, p => p.SkipChanged += SetReadOnly, p => p.SkipChanged -= SetReadOnly);
            AddBinding(page, p => p.VoiceChanged += SetWaitForVoice, p => p.VoiceChanged -= SetWaitForVoice);
            AddBinding(page, p => p.ResumeChanged += SetResumeAuto, p => p.ResumeChanged -= SetResumeAuto);
        }

        private void ApplyBindings(DisplaySettingsPage page)
        {
            AddBinding(page,
                p => p.DisplayRequested += TryDisplay,
                p => p.DisplayRequested -= TryDisplay);
        }

        #region Handlers

        private void CycleSettings(SettingsPanel panel)
        {
            bool reverse = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (_settings.Tab == SettingsPanel.Tab.Text && _ui.GetUI<TextSettingsPage>().Expanded)
                _ui.GetUI<TextSettingsPage>().CyclePreview(reverse);
            else
                panel.CycleGroup(reverse);
        }

        private void SettingsSave()
        {
            if (!CanWriteSlot) return;
            LeaveSettings();
            OpenSave();
        }

        private void SettingsLoad()
        {
            if (_saves == null) return;
            LeaveSettings();
            OpenLoad();
        }

        private void StopSettingsPreview()
        {
            if (_settings.Tab == SettingsPanel.Tab.Audio)
                _ui.GetUI<AudioSettingsPage>()?.GetComponent<SettingsAudioPreview>()?.Stop();
            if (_settings.Tab == SettingsPanel.Tab.Playback)
                _ui.GetUI<PlaybackSettingsPage>()?.StopPreview();
        }

        private void CloseSettings()
        {
            if (_settings.Tab == SettingsPanel.Tab.Text && _ui.GetUI<TextSettingsPage>().Expanded)
            {
                _ui.GetUI<TextSettingsPage>().Expand(false);
                return;
            }
            _fromRecordSettings = false;
            LeaveSettings();
        }

        private void LeaveSettings()
        {
            StopSettingsPreview();
            SettingsValues.Store();
            PlayerPrefs.Save();
            ClosePanel();
        }

        private void SelectTab(SettingsPanel.Tab tab)
        {
            SettingsPanel panel = _ui.GetUI<SettingsPanel>();

            if (_settings.Tab != tab) StopSettingsPreview();
            _settings.Tab = tab;
            string note = tab switch
            {
                SettingsPanel.Tab.Text => T("실제 크기로 조절하면 본문과 같은 크기로 확인할 수 있습니다.", "Use full size to adjust text at its in-game scale."),
                SettingsPanel.Tab.Playback => T("텍스트 설정에서 글자 속도를 바꾸면 한 줄을 읽는 시간도 달라집니다.", "Text speed changes how long each line takes to play."),
                SettingsPanel.Tab.Audio => T("작품에 사용된 소리로 채널별 음량을 확인할 수 있습니다.", "Preview each channel with sounds from this story."),
                SettingsPanel.Tab.Display => T("변경 후 15초 안에 유지하지 않으면 원래 화면으로 돌아갑니다.", "Confirm within 15 seconds or the previous display will be restored."),
                _ => T("항목을 선택하면 해당 키의 사용법을 확인할 수 있습니다.", "Select a shortcut to see how it works.")
            };
            string scope = tab == SettingsPanel.Tab.Controls ? T("조작 도움말", "Guide") :
                tab == SettingsPanel.Tab.Display ? T("모든 작품에 적용", "All stories") : T("즉시 적용", "Applies now");
            panel.SetSelectedTab(tab, _settings.CanResetTab, note, scope);
            ShowTabPage();
            panel.FocusTab(tab);
        }

        // 값은 상태가 기본값으로 되돌린다. 채널 음량만 본체가 들고 있어 여기서 되돌린다.
        // 바뀐 값은 모두 다시 적용하고(같은 값은 그대로다) 지금 Page를 다시 그린다.
        private void ConfirmReset()
        {
            if (!_settings.CanResetTab) return;
            StopSettingsPreview();
            Ask(T("이 탭 초기화", "Reset tab"), T("현재 탭의 설정을 기본값으로 되돌릴까요?",
                "Restore the defaults for this tab?"), T("초기화", "Reset"), ResetTab);
        }

        private void ResetTab()
        {
            _settings.ResetTab();

            if (_settings.Tab == SettingsPanel.Tab.Audio)
            {
                AudioVolumeSettings volume = Volume;
                if (volume != null)
                {
                    volume.SetBgmVolume(DefaultChannelVolume);
                    volume.SetSfxVolume(DefaultChannelVolume);
                    volume.SetVoiceVolume(DefaultChannelVolume);
                }
            }

            ApplySettings();
            SettingsValues.Store();
            ShowTabPage();
            _ui.GetUI<SettingsPanel>().FocusTab(_settings.Tab);
        }

        private void HandleVolumeChanged(AudioSettingsPage.Channel channel, float value)
        {
            AudioVolumeSettings volume = Volume;

            switch (channel)
            {
                case AudioSettingsPage.Channel.Master:
                    _settings.SetMasterVolume(value);
                    ApplyMasterVolume();
                    SettingsValues.Store();
                    break;
                case AudioSettingsPage.Channel.Bgm:
                    volume?.SetBgmVolume(value);
                    break;
                case AudioSettingsPage.Channel.Sfx:
                    volume?.SetSfxVolume(value);
                    break;
                case AudioSettingsPage.Channel.Voice:
                    volume?.SetVoiceVolume(value);
                    break;
            }
        }

        private void HandleMuteChanged(bool muted)
        {
            _settings.SetMuted(muted);
            ApplyMasterVolume();
            SettingsValues.Store();
        }

        private void SetNarrationShade(float value)
        {
            SettingsValues.NarrationShade = Mathf.Clamp01(value);
            _playScreen.SetNarrationShade(SettingsValues.NarrationShade);
            SettingsValues.Store();
        }

        private void SetInstant(bool value)
        {
            SettingsValues.InstantText = value;
            ApplyTypeSpeed();
            SettingsValues.Store();
        }

        private void SetOutline(bool value)
        {
            SettingsValues.Outline = value;
            ApplyReadingOptions();
            SettingsValues.Store();
        }

        private void SetWaitForVoice(bool value)
        {
            SettingsValues.WaitForVoice = value;
            ApplyReadingOptions();
            SettingsValues.Store();
        }

        private void SetResumeAuto(bool value)
        {
            SettingsValues.ResumeAutoAfterChoice = value;
            SettingsValues.Store();
        }

        private void SetReadOnly(bool value)
        {
            SettingsValues.ReadOnlySkip = value;
            SettingsValues.Store();
        }

        private void HandleTextScaleChanged(float scale)
        {
            _settings.SetTextScale(scale);
            ApplyTextScale();
            SettingsValues.Store();
        }

        private void HandleTypeSpeedChanged(float speed)
        {
            _settings.SetTypeSpeed(speed);
            ApplyTypeSpeed();
            SettingsValues.Store();
        }

        private void HandleBoxOpacityChanged(float opacity)
        {
            _settings.SetBoxOpacity(opacity);
            ApplyBoxOpacity();
            SettingsValues.Store();
        }

        private void HandleAutoDelayChanged(float seconds)
        {
            _settings.SetAutoDelay(seconds);
            ApplyPlaybackSettings();
            SettingsValues.Store();
        }

        private void HandleSpeedChoiceClicked(float multiplier)
        {
            if (!_settings.SetSpeedUp(multiplier))
                return;

            ApplyPlaybackSettings();
            SettingsValues.Store();
            RefreshPlaybackPage(_ui.GetUI<PlaybackSettingsPage>());
        }

        #endregion

        #region Refresh

        private void RefreshAudioPage(AudioSettingsPage page)
        {
            AudioVolumeSettings volume = Volume;

            page.Present(_settings.AudioModel(
                volume != null ? volume.BgmVolume : DefaultChannelVolume,
                volume != null ? volume.SfxVolume : DefaultChannelVolume,
                volume != null ? volume.VoiceVolume : DefaultChannelVolume));
            VoiceOptions(page);
        }

        private void RefreshTextPage(TextSettingsPage page)
        {
            page.Present(_settings.TextModel(), SettingsArt(false));
        }

        private void RefreshPlaybackPage(PlaybackSettingsPage page)
        {
            page.Present(_settings.PlaybackModel(), HasVoiceAudio);
        }

        // 창 모드는 바꾼 그 프레임에 Screen.fullScreen이 아직 옛 값일 수 있어 값을 받아 그린다.
        private static void RefreshDisplayPage(DisplaySettingsPage page, bool fullscreen)
        {
            page.Present(new DisplaySettingsPage.Model { Fullscreen = fullscreen });
        }

        #endregion

        #region 적용 — 엔진 · 본체

        private AudioVolumeSettings Volume => _audio != null ? _audio.Volume : null;

        // 지금 값을 엔진 · 본체에 모두 적용한다. 같은 값을 다시 적용해도 그대로다.
        private void ApplySettings()
        {
            ApplyMasterVolume();
            ApplyTextScale();
            ApplyTypeSpeed();
            ApplyBoxOpacity();
            _playScreen.SetNarrationShade(SettingsValues.NarrationShade);
            ApplyPlaybackSettings();
            ApplyReadingOptions();
        }

        private void ApplyMasterVolume()
        {
            AudioListener.volume = SettingsValues.Muted ? 0f : SettingsValues.MasterVolume;
        }

        // 글자 크기는 UIPF의 사용자 문맥(UIContext.TextScale)이다. 바꾸면 보이는 화면에 바로 다시 적용된다.
        private void ApplyTextScale()
        {
            UIContext context = _ui.Context;
            _ui.SetContext(context.With(context.ThemeId, context.LocaleId, SettingsValues.TextScale));
        }

        private void ApplyTypeSpeed()
        {
            if (_typewriter != null)
                _typewriter.unitsPerSecond = SettingsValues.InstantText ? 0f : SettingsValues.TypeSpeed;
        }

        // 대사창 불투명도는 재생 화면에 그린다.
        private void ApplyBoxOpacity()
        {
            _playScreen.SetDialogueOpacity(SettingsValues.BoxOpacity);
        }

        // 배속은 켜져 있어도 바로 바뀐다(SetSpeedUpMultiplier). 배속은 상태가 본체 범위 안의 보기로만 둔다.
        private void ApplyPlaybackSettings()
        {
            PlaybackSettings playback = _playbackState?.PlaybackSettings;
            if (playback == null)
                return;

            playback.autoModeDelaySeconds = SettingsValues.AutoDelay;

            if (Features != null)
                Features.SetSpeedUpMultiplier(SettingsValues.SpeedUpMultiplier);
            else
                playback.speedupModeMultiplier = SettingsValues.SpeedUpMultiplier;
        }

        #endregion
    }
}
