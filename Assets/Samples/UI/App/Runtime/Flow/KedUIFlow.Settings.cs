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
                case SettingsPanel.Tab.Display:
                    _ui.SwitchPage<DisplaySettingsPage>(
                        owner,
                        Presentation<DisplaySettingsPage>(),
                        afterPresented: page =>
                        {
                            BindView(page, ApplyBindings);
                            RefreshDisplayPage(page, Screen.fullScreen);
                            DisplayControls(page);
                        },
                        afterClosed: Unbind);
                    break;
            }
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
                p => p.ResetClicked += ResetTab,
                p => p.ResetClicked -= ResetTab);
        }

        private void ApplyBindings(AudioSettingsPage page)
        {
            AddBinding(page,
                p => p.VolumeChanged += HandleVolumeChanged,
                p => p.VolumeChanged -= HandleVolumeChanged);

            AddBinding(page,
                p => p.MuteChanged += HandleMuteChanged,
                p => p.MuteChanged -= HandleMuteChanged);

            AddBinding(page,
                p => p.CharactersToggleClicked += HandleCharactersToggleClicked,
                p => p.CharactersToggleClicked -= HandleCharactersToggleClicked);

            AddBinding(page,
                p => p.CharacterVolumeChanged += HandleCharacterVolumeChanged,
                p => p.CharacterVolumeChanged -= HandleCharacterVolumeChanged);

            AddBinding(page,
                p => p.CharacterVoiceToggled += HandleCharacterVoiceToggled,
                p => p.CharacterVoiceToggled -= HandleCharacterVoiceToggled);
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
        }

        private void ApplyBindings(PlaybackSettingsPage page)
        {
            AddBinding(page,
                p => p.AutoDelayChanged += HandleAutoDelayChanged,
                p => p.AutoDelayChanged -= HandleAutoDelayChanged);

            AddBinding(page,
                p => p.SpeedChoiceClicked += HandleSpeedChoiceClicked,
                p => p.SpeedChoiceClicked -= HandleSpeedChoiceClicked);
        }

        private void ApplyBindings(DisplaySettingsPage page)
        {
            AddBinding(page,
                p => p.WindowModeClicked += HandleWindowModeClicked,
                p => p.WindowModeClicked -= HandleWindowModeClicked);
        }

        #region Handlers

        private void CloseSettings()
        {
            SettingsValues.Store();
            PlayerPrefs.Save();
            ClosePanel();
        }

        private void SelectTab(SettingsPanel.Tab tab)
        {
            SettingsPanel panel = _ui.GetUI<SettingsPanel>();

            _settings.Tab = tab;
            panel.SetSelectedTab(tab);
            panel.SetResetAvailable(_settings.CanResetTab);
            ShowTabPage();
            panel.FocusTab(tab);
        }

        // 값은 상태가 기본값으로 되돌린다. 채널 음량만 본체가 들고 있어 여기서 되돌린다.
        // 바뀐 값은 모두 다시 적용하고(같은 값은 그대로다) 지금 Page를 다시 그린다.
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

        private void HandleCharactersToggleClicked()
        {
            _settings.CharacterVoicesExpanded = !_settings.CharacterVoicesExpanded;
            RefreshAudioPage(_ui.GetUI<AudioSettingsPage>());
        }

        // 설정 및 기록의 캐릭터 음량은 같은 재생 채널에 즉시 적용한다.
        private void HandleCharacterVolumeChanged(string characterId, float volume)
        {
            _settings.SetCharacterVolume(characterId, volume);
            _audio?.Voice?.RefreshVolume();
            SettingsValues.Store();
        }

        private void HandleCharacterVoiceToggled(string characterId, bool on)
        {
            _settings.SetCharacterVoiceOn(characterId, on);
            _audio?.Voice?.RefreshVolume();
            SettingsValues.Store();
            RefreshAudioPage(_ui.GetUI<AudioSettingsPage>());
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

        private void HandleWindowModeClicked(bool fullscreen)
        {
            var desktop = Screen.currentResolution;
            if (fullscreen) TryDisplay(desktop.width, desktop.height, true);
            else
            {
                int height = Mathf.Min(720, desktop.height - 48, desktop.width * 9 / 16);
                TryDisplay(height * 16 / 9, height, false);
            }
        }

        #endregion

        #region Refresh

        private void RefreshAudioPage(AudioSettingsPage page)
        {
            AudioVolumeSettings volume = Volume;

            page.Present(_settings.AudioModel(
                volume != null ? volume.BgmVolume : DefaultChannelVolume,
                volume != null ? volume.SfxVolume : DefaultChannelVolume,
                volume != null ? volume.VoiceVolume : DefaultChannelVolume,
                page.CharacterIds));
            VoiceOptions(page);
        }

        private void RefreshTextPage(TextSettingsPage page)
        {
            page.Present(_settings.TextModel());
            ToggleOption(page, new Rect(626, 405, 360, 48), T("대사 즉시 표시", "Instant text"),
                SettingsValues.InstantText, on => { SettingsValues.InstantText = on; ApplyTypeSpeed(); });
        }

        private void RefreshPlaybackPage(PlaybackSettingsPage page)
        {
            page.Present(_settings.PlaybackModel());
            ToggleOption(page, new Rect(326, 332, 460, 54), T("Ctrl · 읽은 대사만 넘기기", "Ctrl · Skip read lines only"),
                SettingsValues.ReadOnlySkip, on => SettingsValues.ReadOnlySkip = on);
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
            ApplyPlaybackSettings();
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
