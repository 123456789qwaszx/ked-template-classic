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

        private static readonly Type[] RequiredOverlays =
        {
            typeof(ConfirmDialog), typeof(RetryDialog), typeof(ResolutionDialog), typeof(ArtworkDialog),
            typeof(EpilogueDialog), typeof(SaveManagerDialog), typeof(RenameDialog), typeof(VoiceDialog),
            typeof(AutoSaveWarning)
        };

        private UIManager _ui;
        private Localizer _localizer;
        private ViewTexts _viewTexts;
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

            var problems = new List<string>();
            var views = CheckScreens(problems, _presentationByType);
            if (problems.Count > 0)
                throw new InvalidOperationException("[Classic] KedUICanvas\n" + string.Join("\n", problems));

            var overlays = new Dictionary<Type, ClassicOverlay>();
            foreach (var view in overlayLayer.GetComponentsInChildren<ClassicOverlay>(true))
            {
                view.Prepare(localeId == "en-US");
                overlays.Add(view.GetType(), view);
            }
            optionItemTemplate.gameObject.SetActive(false);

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

            RegisterViews(views);

            PlayScreen play = _ui.GetUI<PlayScreen>();
            if (play == null)
                throw new InvalidOperationException("[Classic] KedUICanvas/RootLayer의 PlayScreen을 확인하세요.");

            Adapters = new PlayScreenAdapters(play, optionItemTemplate);

            _localizer = new Localizer(texts != null ? texts.text : string.Empty, localeId);
            _viewTexts = new ViewTexts(views, _localizer);

            Flow = new KedUIFlow(_ui, _localizer, PresentationOf)
            {
                Overlays = overlays,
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

        public IReadOnlyList<UIPresentationSpec> Presentations => presentations;

        // 에디터 검사와 실제 등록에서 동일한 화면 및 연결을 사용한다.
        public List<UIBase> CheckScreens(List<string> problems) => CheckScreens(problems, null);

        private List<UIBase> CheckScreens(List<string> problems, Dictionary<Type, UIPresentationSpec> bindings)
        {
            bindings?.Clear();
            var layers = new HashSet<RectTransform>();
            void CheckLayer(RectTransform layer, string field)
            {
                if (layer == null || layer == transform || !layer.IsChildOf(transform) || !layers.Add(layer))
                    problems.Add($"{field}에 서로 다른 캔버스 하위 레이어를 연결하세요.");
            }
            CheckLayer(rootLayer, nameof(rootLayer));
            CheckLayer(panelLayer, nameof(panelLayer));
            CheckLayer(overlayLayer, nameof(overlayLayer));
            if (optionItemTemplate == null || !optionItemTemplate.transform.IsChildOf(transform))
                problems.Add("KedUICanvas 아래의 선택지 원본을 연결하세요.");

            var registered = new HashSet<Type>();
            foreach (var overlay in GetComponentsInChildren<ClassicOverlay>(true))
            {
                if (overlay.transform.parent != overlayLayer || !overlay.enabled)
                    problems.Add($"{overlay.name}을 OverlayLayer 바로 아래에 연결하고 컴포넌트를 켜세요.");
                if (!registered.Add(overlay.GetType())) problems.Add($"중복 보조 화면 {overlay.GetType().Name}");
                if (!overlay.HasItems) problems.Add($"{overlay.name} 목록을 연결하세요.");
            }
            foreach (var required in RequiredOverlays)
                if (!registered.Contains(required)) problems.Add($"보조 화면 누락 {required.Name}");

            var specs = new Dictionary<string, UIPresentationSpec>(StringComparer.Ordinal);
            for (int i = 0; i < presentations.Length; i++)
            {
                var spec = presentations[i];
                if (spec == null || string.IsNullOrWhiteSpace(spec.presentationId))
                    problems.Add($"presentations[{i}]에 ID가 있는 Presentation을 연결하세요.");
                else if (!specs.TryAdd(spec.presentationId, spec))
                    problems.Add($"중복된 Presentation {spec.presentationId}");
            }

            var views = new List<UIBase>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var view in GetComponentsInChildren<UIBase>(true))
            {
                if (view is not (IUIRoot or IUIPanel or IUIPage or IUIOverlay)) continue;
                views.Add(view);
                if (view is AlbumPage album && !album.HasCards())
                    problems.Add("앨범·장면·자료의 카드와 자식 연결을 확인하세요.");
                if (view is CGPage && !view.TryGetComponent<AudioSource>(out _))
                    problems.Add("감상 음악 페이지의 오디오 출력을 연결하세요.");
                string key = UIViewKey.Of(view);
                if (!keys.Add(key)) problems.Add($"중복된 화면 {key}");
                if (!specs.TryGetValue(key, out var spec)) problems.Add($"Presentation 연결 누락 {key}");
                else if (bindings != null) bindings[view.GetType()] = spec;
            }
            foreach (string key in specs.Keys)
                if (!keys.Contains(key)) problems.Add($"연결된 화면 없음 {key}");
            foreach (var required in new[] { typeof(TitleScreen), typeof(PlayScreen) })
                if (!views.Exists(v => v.GetType() == required)) problems.Add($"필수 화면 누락 {required.Name}");
            return views;
        }

        private void RegisterViews(List<UIBase> views)
        {
            foreach (var view in views)
            {
                // 편집할 때 펼쳐 둔 화면만 부모의 앵커 기준점으로 되돌린다.
                if (view.transform is RectTransform rect)
                    rect.anchoredPosition = Vector2.zero;

                _ui.Register(view);

                if (view.gameObject.activeSelf)
                    view.gameObject.SetActive(false);
            }
        }

        private UIPresentationSpec PresentationOf(Type viewType)
        {
            if (_presentationByType.TryGetValue(viewType, out var spec) && spec != null) return spec;
            throw new InvalidOperationException($"[Classic] 등록되지 않은 화면 {UIViewKey.Of(viewType)}");
        }
    }
}
