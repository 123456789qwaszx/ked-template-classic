using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>씬의 KedUICanvas에 배치된 화면을 등록하고 재생 어댑터를 준비한다.</summary>
    [DisallowMultipleComponent]
    public sealed class KedUIHost : MonoBehaviour
    {
        [Header("UIPF 층")]
        [SerializeField] private RectTransform rootLayer;
        [SerializeField] private RectTransform panelLayer;
        [SerializeField] private RectTransform overlayLayer;
        [Tooltip("Panel 스택에서 살아 있는(보이는) 깊이. 맨 위 + 그 아래 하나.")]
        [SerializeField, Min(1)] private int panelKeepAliveDepth = 2;

        [Header("UIPF 테마")]
        [SerializeField] private UIFontSet fontSet;
        [SerializeField] private string themeId = "Light";
        [Tooltip("UI 글자 표의 언어 열(ko-KR · en-US). 긴 영어 글자 확인용으로 바꿔 볼 수 있다.")]
        [SerializeField] private string localeId = "ko-KR";
        [SerializeField] private TextAsset texts;
        [Tooltip("화면별 Presentation. presentationId = 화면 키(UIViewKey — 묶음은 Ked.{타입}). 없는 화면은 빈 Presentation으로 연다.")]
        [SerializeField] private UIPresentationSpec[] presentations = Array.Empty<UIPresentationSpec>();

        [Header("재생 쪽에 넘기는 것")]
        [Tooltip("선택지마다 복제하는 씬의 비활성 KedOptionItem입니다.")]
        [SerializeField] private CustomOptionItem optionItemTemplate;
        [Tooltip("새 대사창에 맞춘 연출 프리셋 DB. 대본의 surface_layout 키는 옛 DB와 같다.")]
        [SerializeField] private DialogueSurfaceLayoutPresetDBSO surfaceLayoutDb;

        private UIManager _ui;
        private Localizer _localizer;
        private ViewTexts _viewTexts;
        private readonly Dictionary<string, UIPresentationSpec> _presentationById = new(StringComparer.Ordinal);
        private readonly Dictionary<Type, UIPresentationSpec> _presentationByType = new();

        public KedUIFlow Flow { get; private set; }

        public PlayScreenAdapters Adapters { get; private set; }

        // 기존 UI를 참조하는 도구도 재생과 같은 어댑터를 쓴다.
        public IPresentationDialogueBoxView DialogueBox => Adapters?.DialogueBox;
        public IChapterOptionsBoxView OptionsBox => Adapters?.OptionsBox;
        public IPresentationStackView Stack => Adapters?.Stack;
        public IPresentationMessengerView Messenger => Adapters?.Messenger;

        public CustomOptionItem OptionItemPrefab => optionItemTemplate;
        public DialogueSurfaceLayoutPresetDBSO SurfaceLayoutDb => surfaceLayoutDb;

        /// <summary>화면을 세운다. 연출 조립(ClassicBootstrap.AssemblePresentation)보다 먼저.</summary>
        public void Prepare()
        {
            if (Flow != null)
                return;

            if (optionItemTemplate == null || !optionItemTemplate.transform.IsChildOf(transform))
                throw new InvalidOperationException("[Classic] KedUICanvas 아래의 선택지 원본을 연결하세요.");
            optionItemTemplate.gameObject.SetActive(false);

            foreach (UIPresentationSpec spec in presentations)
            {
                if (spec != null && !string.IsNullOrWhiteSpace(spec.presentationId))
                    _presentationById[spec.presentationId.Trim()] = spec;
            }

            UIContext context = new(themeId, localeId);
            UIResolver resolver = new(context, new UIThemeAssets(fontSet, null, null));

            _ui = new UIManager(
                rootLayer,
                panelLayer,
                resolver,
                new UIPresentationApplier(),
                panelKeepAliveDepth,
                coveredPanelAlpha: 1f,
                overlayLayer: overlayLayer);

            List<UIBase> views = RegisterViews();

            PlayScreen play = _ui.GetUI<PlayScreen>();
            if (play == null)
                throw new InvalidOperationException("[Classic] KedUICanvas/RootLayer의 PlayScreen을 확인하세요.");

            Adapters = new PlayScreenAdapters(play, optionItemTemplate);

            _localizer = new Localizer(texts != null ? texts.text : string.Empty, localeId);
            _viewTexts = new ViewTexts(views, _localizer);

            Flow = new KedUIFlow(_ui, _localizer, PresentationOf)
            {
                Overlay = overlayLayer,
                English = localeId == "en-US",
            };

            if (TryGetComponent(out UIDisplayRefreshDriver driver))
                driver.Initialize(_ui);
        }

        // Unity 입력은 여기서 읽고 흐름에는 이벤트로 넘긴다. 무엇을 닫을지는 흐름이 정한다.
        private void Update()
        {
            Flow?.TickClassic();

            // 재생 상태에는 바뀜을 알리는 이벤트가 없어 매 프레임 맞춘다.
            Flow?.SyncPlaybackState();
        }

        private void OnDestroy()
        {
            Flow?.Dispose();
            _viewTexts?.Dispose();
        }

        // 층 아래의 화면(Root · Panel · Page · Overlay)을 모두 등록하고 감춘다. 위젯(카드·줄)은 화면의 일부라 등록하지 않는다.
        private List<UIBase> RegisterViews()
        {
            var views = new List<UIBase>();

            foreach (UIBase view in GetComponentsInChildren<UIBase>(includeInactive: true))
            {
                if (view is not (IUIRoot or IUIPanel or IUIPage or IUIOverlay))
                    continue;

                // 편집할 때 펼쳐 둔 화면만 부모의 앵커 기준점으로 되돌린다.
                if (view.transform is RectTransform rect)
                    rect.anchoredPosition = Vector2.zero;

                _ui.Register(view);
                views.Add(view);

                if (view.gameObject.activeSelf)
                    view.gameObject.SetActive(false);
            }

            return views;
        }

        private UIPresentationSpec PresentationOf(Type viewType)
        {
            if (_presentationByType.TryGetValue(viewType, out UIPresentationSpec spec))
                return spec;

            string key = UIViewKey.Of(viewType);

            if (!_presentationById.TryGetValue(key, out spec) || spec == null)
            {
                // 별도 Presentation이 없으면 씬 배치와 공용 글꼴을 사용한다.
                spec = ScriptableObject.CreateInstance<UIPresentationSpec>();
                spec.name = key;
                spec.presentationId = key;
            }

            _presentationByType[viewType] = spec;
            return spec;
        }
    }
}
