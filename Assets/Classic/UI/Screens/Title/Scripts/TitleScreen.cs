using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Ked.TitleScreen")]
    public sealed class TitleScreen : UIRoot<TitleScreen.Refs>, ILocalizedView
    {
        public enum Refs
        {
            SafeAreaRoot, Background, Overhang, Frame, Cover, Logo, TitleFallback, Brand,
            MenuColumn, Continue, ContinueLabel, Recovery, RecoveryLabel, NewGame, NewGameLabel,
            Load, LoadLabel, OpenExtra, OpenExtraLabel, OpenSettings, OpenSettingsLabel, Quit, QuitLabel,
            StatusBand, Status, TitleMusicButton, TitleMusicLabel
        }

        public event Action StartClicked;
        public event Action ContinueClicked;
        public event Action LoadClicked;
        public event Action ExtraClicked;
        public event Action SettingsClicked;
        public event Action QuitClicked;

        private TitleMusic _music;
        private Sprite _softCover;
        private TitleMenuItem[] _items;
        private Model _model;
        private Localizer _texts;

        public sealed class Model
        {
            public string WorkTitle, Status;
            public Func<AudioClip> LoadMusic;
            public Sprite Cover, Logo;
            public bool CanContinue, ShowLoad, ShowExtra, PreferLoad, PreferExtra;
            public Action Recover;

            public Refs FirstChoice => Recover != null ? Refs.Recovery :
                CanContinue ? Refs.Continue : PreferExtra && ShowExtra ? Refs.OpenExtra :
                PreferLoad && ShowLoad ? Refs.Load : Refs.NewGame;
        }

        protected override void OnInitialize()
        {
            _items = GetComponentsInChildren<TitleMenuItem>(true);
            _music = GetComponent<TitleMusic>();
            _music.Changed += UpdateMusic;
            KedUIUtil.OnClick(View.Button(Refs.TitleMusicButton), _music.Toggle);
            Bind(Refs.NewGame, () => StartClicked?.Invoke());
            Bind(Refs.Continue, () => ContinueClicked?.Invoke());
            Bind(Refs.Recovery, () => _model?.Recover?.Invoke());
            Bind(Refs.Load, () => LoadClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.OpenExtra), () => ExtraClicked?.Invoke());
            Bind(Refs.OpenSettings, () => SettingsClicked?.Invoke());
            KedUIUtil.OnClick(View.Button(Refs.Quit), () => QuitClicked?.Invoke());
        }

        private void Bind(Refs key, Action action)
        {
            KedUIUtil.OnClick(View.Button(key), () =>
            {
                _music.Stop();
                action();
            });
        }

        public void Present(Model model)
        {
            _model = model;
            SetAssets(model.Cover, model.Logo, model.LoadMusic);
            KedUIUtil.SetText(View.Text(Refs.Brand), model.WorkTitle);
            KedUIUtil.SetText(View.Text(Refs.Status), model.Status);
            KedUIUtil.SetActive(View.Rect(Refs.StatusBand), !string.IsNullOrEmpty(model.Status));
            KedUIUtil.SetButton(View.Button(Refs.Continue), model.CanContinue && model.Recover == null, true);
            KedUIUtil.SetButton(View.Button(Refs.Recovery), model.Recover != null, true);
            KedUIUtil.SetButton(View.Button(Refs.Load), model.ShowLoad, true);
            KedUIUtil.SetButton(View.Button(Refs.OpenExtra), model.ShowExtra, true);
            UpdateLanguage();
            KedUIUtil.Focus(View.Button(model.FirstChoice));
        }

        // 16:9 안쪽의 표지와 메뉴는 고정하고, 바깥 여백만 같은 그림으로 채운다.
        public void SetAssets(Sprite cover, Sprite logo, Func<AudioClip> music)
        {
            if (_model == null) return;
            _music.Configure(music);
            KedUIUtil.SetActive(View.Rect(Refs.TitleFallback), logo == null);
            Image extension = View.Image(Refs.Overhang);
            if (cover != null)
                extension.GetComponent<AspectRatioFitter>().aspectRatio = cover.rect.width / cover.rect.height;
            if (View.Image(Refs.Cover).sprite != cover || cover == null)
            {
                ReleaseSoftCover();
                if (cover != null) _softCover = SoftCover(cover.texture);
                SetArt(extension, _softCover != null ? _softCover : cover);
            }
            SetArt(View.Image(Refs.Cover), cover);
            SetArt(View.Image(Refs.Logo), logo);
        }

        // 이미 만들어진 작은 밉 레벨을 한 번 복사한다. 원본 필터와 본편 텍스처는 건드리지 않는다.
        private static Sprite SoftCover(Texture2D source)
        {
            if (!Application.isPlaying || source == null || source.mipmapCount < 2 ||
                (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0)
                return null;
            int level = 0;
            while (level + 1 < source.mipmapCount && (source.width >> level) > 36) level++;
            if (level == 0) return null;
            var texture = new Texture2D(Mathf.Max(1, source.width >> level), Mathf.Max(1, source.height >> level),
                source.format, false, !source.isDataSRGB)
            {
                name = "Title edges", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.Apply(false, true);
            Graphics.CopyTexture(source, 0, level, texture, 0, 0);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }

        private void ReleaseSoftCover()
        {
            if (_softCover == null) return;
            Destroy(_softCover.texture);
            Destroy(_softCover);
            _softCover = null;
        }

        private static void SetArt(Image image, Sprite art)
        {
            image.sprite = art;
            KedUIUtil.SetActive(image, art != null);
        }

        public void Relocalize(Localizer localizer)
        {
            _texts = localizer;
            if (_items != null) UpdateLanguage();
        }

        private void UpdateLanguage()
        {
            bool korean = _texts == null || _texts.Locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
            foreach (var item in _items) item.ShowCaption(korean);
            UpdateMusic();
        }

        protected override void OnDestroy()
        {
            if (_music != null) _music.Changed -= UpdateMusic;
            ReleaseSoftCover();
            base.OnDestroy();
        }

        private void UpdateMusic()
        {
            var button = View.Button(Refs.TitleMusicButton);
            bool lostFocus = !_music.Available && KedUIUtil.CurrentFocus() == button.gameObject;
            KedUIUtil.SetButton(button, _music.Available, _music.Available);
            string key = _music.Playing ? "title.musicOff" : "title.musicOn";
            KedUIUtil.SetText(View.Text(Refs.TitleMusicLabel), _texts?.Get(key) ??
                (_music.Playing ? "음악 끄기" : "타이틀 음악"));
            if (lostFocus && _model != null) KedUIUtil.Focus(View.Button(_model.FirstChoice));
        }
    }
}
