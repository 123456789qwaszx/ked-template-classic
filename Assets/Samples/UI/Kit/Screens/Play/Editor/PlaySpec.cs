using TMPro;
using UnityEngine;
using UnityEngine.UI;
using R = Ked.Samples.UI.PlayScreen.Refs;

namespace Ked.Samples.UI.Editor
{
    /// <summary>
    /// 02 대화 · 03 선택지 — Design/02_dialogue.png · 03_choices.png. 배경 그림(시안 샘플)은 넣지 않는다 —
    /// 이 화면은 투명하고, 무대는 기존 연출 무대가 그린다.
    ///
    /// 화면비: 꼬리표는 왼쪽 위, 퀵메뉴는 오른쪽 위, 대사창은 아래 가운데에 붙는다(Expand 캔버스에서 남는 폭·높이는 가장자리로).
    /// 21:9 이상은 Presentation의 Variant가 꼬리표와 퀵메뉴를 가운데 판의 양 끝으로 옮긴다(EnsureVariants).
    /// </summary>
    public static class PlaySpec
    {
        public const string UltraWideVariant = "UltraWide_HudInBoard";

        // 접고 펴는 판의 버튼(자동 ~ 숨기기). 배속은 빨리 넘기기 자리 — 누를 때마다 2 · 4 · 8배 · 끔(이름은 화면이 쓴다).
        private static readonly (string key, string icon, string label)[] Quick =
        {
            ("auto", "auto", "자동"),
            ("speed", "fast_forward", "배속"),
            ("rollback", "rollback", "되감기"),
            ("backlog", "backlog", "기록"),
            ("hide_ui", "hide_ui", "숨기기"),
        };

        public static GameObject Build(KedUIKit kit)
        {
            UINode view = kit.NewView<PlayScreen>(nameof(PlayScreen));

            // 화면 아무 데나 누르면 다음 대사. 키보드 포커스는 받지 않는다(Space는 재생 입력이 따로 읽는다).
            UINode advance = kit.Fill(view, nameof(R.AdvanceArea));
            Image advanceHit = kit.Clear(advance);
            Button advanceButton = advance.Go.AddComponent<Button>();
            advanceButton.transition = Selectable.Transition.None;
            advanceButton.targetGraphic = advanceHit;
            advanceButton.navigation = new Navigation { mode = Navigation.Mode.None };

            UINode safe = kit.Fill(view, nameof(R.SafeAreaRoot));
            UINode hud = kit.Fill(safe, nameof(R.HudRoot));
            hud.Go.AddComponent<CanvasGroup>();

            // 쌓이는 글 · 메신저는 화면 크기의 층이다 — 맨 아래에 두어 꼬리표 · 퀵메뉴를 덮지 않게 한다.
            BuildStack(kit, hud);
            BuildMessenger(kit, hud);

            BuildTopBar(kit, hud);
            BuildDialogue(kit, hud);
            BuildOptions(kit, hud);
            BuildRestore(kit, view);

            return view.Go;
        }

        /// <summary>
        /// 재생 화면 Presentation의 화면비 Variant — 처음 한 번 만드는 데이터(UIPF UIPresentationAssets.EnsureLayoutVariant).
        /// 앱 빌드가 Presentation을 만든 뒤 부른다. 이미 있으면 건드리지 않는다(에셋에서 고친 값이 남는다).
        ///
        /// UltraWide(21:9 이상): 꼬리표와 퀵메뉴를 화면 끝이 아니라 가운데 1600 판의 양 끝에 둔다 — 대사창(1400, 가운데)과
        /// 같은 판에 서게. 기본(화면 끝)은 21:9에서 퀵메뉴가 대사창 오른쪽 끝보다 250 넘게 밖으로 나간다.
        /// </summary>
        public static bool EnsureVariants(UIPresentationSpec spec)
        {
            float half = KedUIKit.Screen.width * 0.5f;

            return UIPresentationAssets.EnsureLayoutVariant(
                spec,
                UltraWideVariant,
                priority: 10,
                new VariantCondition { useLayoutClass = true, layoutClass = DisplayLayoutClass.UltraWide },
                patch =>
                {
                    // 꼬리표: 화면 왼쪽 끝에서 64 → 판 왼쪽 끝에서 64(기준점은 왼쪽 위 그대로).
                    patch.widgets.Add(UIPresentationAssets.MoveWidget(
                        nameof(R.ChapterTag),
                        anchorMin: UIAnchor.TopCenter,
                        anchoredPosition: new Vector2(-half + 64f, -40f)));

                    // 퀵메뉴: 화면 오른쪽 끝에서 52 → 판 오른쪽 끝에서 52(기준점은 오른쪽 위 그대로).
                    patch.widgets.Add(UIPresentationAssets.MoveWidget(
                        nameof(R.QuickMenu),
                        anchorMin: UIAnchor.TopCenter,
                        anchoredPosition: new Vector2(half - 52f, -26f)));
                });
        }

        private static void BuildTopBar(KedUIKit kit, UINode hud)
        {
            UINode gradient = kit.StretchX(hud, nameof(R.TopGradient), new Rect(0, 0, 1600, 130), 1f);
            kit.Solid(gradient, Color.white);
            KedGradient look = gradient.Go.AddComponent<KedGradient>();
            look.SetColors(KedColors.TopGradient, KedColors.WithAlpha(KedColors.TopGradient, 0f));

            // 꼬리표: 글자 길이만큼 늘어나는 남색 알약.
            UINode tag = kit.Node(hud, nameof(R.ChapterTag), 64, 40, 300, 42, UIAnchor.TopLeft);
            kit.Surface(tag, KedColors.Navy, radius: 21f);
            HorizontalLayoutGroup tagLayout = tag.Go.AddComponent<HorizontalLayoutGroup>();
            tagLayout.padding = new RectOffset(18, 18, 6, 6);
            tagLayout.childAlignment = TextAnchor.MiddleLeft;
            tagLayout.childControlWidth = true;
            tagLayout.childControlHeight = true;
            tagLayout.childForceExpandWidth = false;
            tagLayout.childForceExpandHeight = true;
            ContentSizeFitter tagFitter = tag.Go.AddComponent<ContentSizeFitter>();
            tagFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            UINode tagText = kit.Node(tag, nameof(R.ChapterTagText), 82, 46, 264, 30);
            kit.Text(tagText, "—", 16, KedColors.White, TextAlignmentOptions.Left);

            // 퀵메뉴: 접고 펴는 상아색 판(자동 ~ 숨기기) + 오른쪽의 원 둘(접기 · 메뉴). 판의 오른쪽 끝은 접기 원 밑으로 들어간다.
            // 접으면 원 둘만 남는다. 묶음(QuickMenu)의 오른쪽 위가 기준점이라 초광폭 Variant는 이것만 옮긴다.
            UINode quick = kit.Node(hud, nameof(R.QuickMenu), 920, 26, 628, 100, UIAnchor.TopRight);

            UINode bar = kit.Node(quick, nameof(R.QuickBar), 920, 30, 520, 92);
            kit.Surface(bar, KedColors.QuickSurface, radius: 18f, raycast: true);

            for (int i = 0; i < Quick.Length; i++)
            {
                (string key, string icon, string label) = Quick[i];

                kit.IconButton(bar, "Quick_" + key, icon, new Rect(941 + i * 86, 36, 52, 52), padding: 13f);
                kit.Label(bar, "QuickLabel_" + key, label, 927 + i * 86, 90, 80, 24, 13, KedColors.Navy,
                    TextAlignmentOptions.Center);
            }

            Circle(kit, quick, nameof(R.QuickFold), "next", new Rect(1396, 40, 72, 72));
            Circle(kit, quick, nameof(R.Quick_menu), "menu", new Rect(1476, 40, 72, 72));
        }

        // 남색 테두리의 원 버튼(시안 예시의 원). 테두리는 바깥 원, 누르는 칸은 안쪽 원.
        private static void Circle(KedUIKit kit, UINode parent, string name, string icon, Rect d)
        {
            const float ring = 3f;
            kit.Surface(kit.Node(parent, name + "Ring", d), KedColors.Navy, radius: d.width * 0.5f);
            kit.IconButton(parent, name, icon,
                new Rect(d.x + ring, d.y + ring, d.width - ring * 2, d.height - ring * 2),
                padding: 19f, radius: d.width * 0.5f - ring);
        }

        // 초상의 창 — 대사창 그림(dialogue_box 1608×242를 1400×210에)의 테두리 안쪽. 그림에서 잰 값: 테두리 안쪽이 그림 px로 왼 · 오른 11,
        // 아래 16(→ 9.6 · 13.9), 안쪽 귀의 반지름 약 34(→ 30). 위는 화면 밖(−1200)까지 — 초상이 대사창 위로 솟는다.
        private static readonly Rect PortraitMaskRect = new(109.6f, -1200f, 1380.8f, 2040.1f);
        private const float PortraitMaskRadius = 30f;

        private static void BuildDialogue(KedUIKit kit, UINode hud)
        {
            // 대사창 판(1600×900, 아래 가운데). 본체 프리셋의 줄·이름 자리는 이 판에 대한 비율이다.
            UINode frame = kit.Node(hud, nameof(R.DialogueFrame), KedUIKit.Screen, UIAnchor.BottomCenter);
            CanvasGroup group = frame.Go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // 판 없는 대사의 그늘 — 글이 그림에 묻히지 않게 화면 아래쪽을 누른다. 위에서 짙어지다가 아래는 고르다.
            // 판(1600)보다 넓게 깐다 — 화면이 넓어도 양옆이 비지 않게. 그 배치(틀 Rule)의 줄에서만 켠다.
            UINode shade = kit.Node(frame, nameof(R.DialogueShade), new Rect(-800, 500, 3200, 400), UIAnchor.BottomCenter);
            Color shadeColor = KedColors.WithAlpha(Color.black, 0.45f);
            UINode shadeFade = kit.Node(shade, "DialogueShadeFade", new Rect(-800, 500, 3200, 210), UIAnchor.BottomCenter);
            kit.Solid(shadeFade, Color.white);
            shadeFade.Go.AddComponent<KedGradient>().SetColors(KedColors.WithAlpha(Color.black, 0f), shadeColor);
            kit.Solid(kit.Node(shade, "DialogueShadeFlat", new Rect(-800, 710, 3200, 190), UIAnchor.BottomCenter), shadeColor);
            shade.Go.SetActive(false);

            UINode box = kit.Node(frame, nameof(R.DialogueBox), 100, 644, 1400, 210);
            kit.Image(box, "dialogue_box");

            // 초상의 창 — 대사창 그림의 안쪽(테두리 안) 모양으로 아래 · 옆을 자르고, 위로는 화면 밖까지 연다(초상의 머리는 대사창 위로 솟는다).
            // 초상 칸은 처음 쓰일 때 이 창의 자식으로 선다(PlayDialogueBox). 창의 그림은 보이지 않는다 — UI Mask의 모양만 쓴다.
            UINode portraitMask = kit.Node(frame, nameof(R.PortraitMask), PortraitMaskRect);
            kit.Surface(portraitMask, Color.white, radius: PortraitMaskRadius);
            portraitMask.Go.AddComponent<Mask>().showMaskGraphic = false;

            // 판 없는 대사의 가는 선 — 이름과 글 사이.
            UINode rule = kit.Node(frame, nameof(R.DialogueRule), 99, 684, 1382, 2);
            kit.Solid(rule, KedColors.WithAlpha(KedColors.White, 0.4f));
            rule.Go.SetActive(false);

            // 이름표 — 9분할(양 끝의 기운 변 · 오른쪽 무늬는 그대로, 가운데만 늘어난다). 그림의 높이를 판 높이에 맞춘 배율로 그려
            // 양 끝이 세로와 같은 비율로 선다 — 긴 이름이면 대사창(PlayDialogueBox)이 판을 오른쪽으로 늘린다.
            UINode plate = kit.Node(frame, nameof(R.SpeakerPlate), 130, 605, 332, 58);
            int plateSourceHeight = kit.SourceHeight("speaker_nameplate");
            kit.Image(plate, "speaker_nameplate", ppuMultiplier: plateSourceHeight > 0 ? plateSourceHeight / 58f : 1f);

            UINode speaker = kit.Node(frame, nameof(R.Speaker), 156, 610, 250, 40);
            kit.Text(speaker, "", 26, KedColors.Navy, TextAlignmentOptions.Center, bold: true);

            // 줄의 창 — 줄 글자의 부모. 줄을 칸에 맞추는 배치(fitLineToBox)에서는 재생 중에 배치의 칸이 되어 넘친 글을 자르고(RectMask2D),
            // 아니면 판을 꽉 채우고 자르지 않는다(줄 글자의 자리는 판에서 잰 것과 같다). 스크롤 표시 둘도 여기에 선다 — PlayLineScroll이 자리를 잡는다.
            UINode lineViewport = kit.Fill(frame, nameof(R.DialogueTextViewport));
            lineViewport.Go.AddComponent<RectMask2D>().enabled = false;

            UINode line = kit.Node(lineViewport, nameof(R.DialogueText), 156, 693, 1230, 106);
            kit.Text(line, "", 27, KedColors.Navy, TextAlignmentOptions.TopLeft, wrap: true, lineSpacing: 18f);

            // 가는 막대 — 넘쳐 스크롤할 때만. 글의 오른쪽에 비워 둔 폭에 선다.
            UINode thumb = kit.Node(lineViewport, nameof(R.DialogueScrollThumb), 1382, 693, 4, 40);
            kit.Surface(thumb, KedColors.WithAlpha(KedColors.Navy, 0.4f), radius: 2f);
            thumb.Go.SetActive(false);

            // 아래 더 있음 — 열린 글이 창 아래로 이어질 때. 막대 아래의 작은 꺾쇠(v).
            UINode more = kit.Node(lineViewport, nameof(R.DialogueMoreMarker), 1380, 790, 14, 9);
            MoreChevronBar(kit, more, "MoreLeft", new Rect(1379.5f, 793.25f, 9f, 2.5f), -40f);
            MoreChevronBar(kit, more, "MoreRight", new Rect(1385.5f, 793.25f, 9f, 2.5f), 40f);
            more.Go.SetActive(false);

            UINode marker = kit.Node(frame, nameof(R.NextMarker), 1415, 795, 26, 26);
            kit.Image(marker, "next_marker", preserveAspect: true);
            marker.Go.SetActive(false);

            // 진행 키 안내. 장면 그림이 밝아도 읽히게 어두운 알약 위에 흰 글자.
            UINode hintPlate = kit.Node(frame, "AdvanceHintPlate", 1406, 860, 144, 30);
            kit.Surface(hintPlate, KedColors.Dim, radius: 15f);
            UINode hint = kit.Node(hintPlate, nameof(R.AdvanceHint), 1406, 860, 144, 30);
            kit.Text(hint, "Space  다음", 15, KedColors.White, TextAlignmentOptions.Center);

            // 줄의 창에서 입력을 받는 막 — 넘쳐 스크롤할 때만 켜진다(휠 · 끌기. 끌지 않은 클릭은 진행으로 넘긴다 — PlayLineScroll).
            // 대사창 판은 입력을 받지 않으므로(CanvasGroup.blocksRaycasts 끔) 이 막만 그 설정을 따르지 않는다. 보이지 않는다.
            // 자리는 재생 중에 줄의 창에 맞춘다. 맨 뒤 형제라 판의 다른 것보다 먼저 눌린다.
            UINode lineInput = kit.Fill(frame, nameof(R.DialogueTextInput));
            kit.Clear(lineInput, raycast: true);
            lineInput.Go.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            lineInput.Go.SetActive(false);
        }

        // 꺾쇠의 한 획 — 가운데 고정, 기울기는 도(+ 반시계).
        private static void MoreChevronBar(KedUIKit kit, UINode parent, string name, Rect design, float degrees)
        {
            UINode bar = kit.Node(parent, name, design, UIAnchor.Center);
            kit.Solid(bar, KedColors.Navy);
            bar.Rect.localEulerAngles = new Vector3(0f, 0f, degrees);
        }

        // 쌓이는 글이 서는 칸 — 화면 폭 · 높이의 비. 위에서부터 아래로 찬다.
        private const float StackLeft = 0.16f;
        private const float StackRight = 0.84f;
        private const float StackTop = 0.83f;

        // 쌓이는 글의 앞 줄들 — 지금 줄(흰색)보다 흐리다.
        private const float StackPreviousAlpha = 0.6f;

        // 쌓이는 글 — 대사창 없이 왼쪽 위에 한 줄씩 쌓인다. 글자 크기 · 줄 사이는 화면 높이의 비라 화면(PlayStackPanel)이 잰다.
        private static void BuildStack(KedUIKit kit, UINode hud)
        {
            UINode root = kit.Fill(hud, nameof(R.StackRoot));
            Hide(root.Go.AddComponent<CanvasGroup>());

            StackText(kit, root, nameof(R.StackPrevious), KedColors.WithAlpha(KedColors.White, StackPreviousAlpha));
            StackText(kit, root, nameof(R.StackLine), KedColors.White);
        }

        private static void StackText(KedUIKit kit, UINode root, string name, Color color)
        {
            UINode node = kit.Fill(root, name);
            node.Rect.anchorMin = new Vector2(StackLeft, 0f);
            node.Rect.anchorMax = new Vector2(StackRight, StackTop);
            node.Rect.offsetMin = Vector2.zero;
            node.Rect.offsetMax = Vector2.zero;

            kit.Text(node, "", 34, color, TextAlignmentOptions.TopLeft, wrap: true);
        }

        // 메신저의 틀 — 1920×886 px. 화면 가운데에 두고, 화면(PlayMessengerPanel)이 화면 높이에 맞춰 통째로 늘인다.
        // 틀 안의 숫자는 모두 이 틀의 px다(왼쪽 위가 원점, 아래로 +).
        private static readonly Rect MessengerFrame = new(0f, 0f, 1920f, 886f);

        // 메신저 — 바탕 막 · 머리글(초상 · 방 이름 · 상태 글) · 구분선 · 목록 창. 말풍선 줄과 초상은 본을 두고 화면이 복제해 쓴다.
        private static void BuildMessenger(KedUIKit kit, UINode hud)
        {
            UINode root = kit.Fill(hud, nameof(R.MessengerRoot));
            Hide(root.Go.AddComponent<CanvasGroup>());

            // 무대를 누르는 막. 짙기는 화면이 머리글의 바탕(dim · black · keep)에 맞춰 정한다.
            kit.Solid(kit.Fill(root, nameof(R.MessengerDim)), Color.black);

            Rect placed = new(
                (KedUIKit.Screen.width - MessengerFrame.width) * 0.5f,
                (KedUIKit.Screen.height - MessengerFrame.height) * 0.5f,
                MessengerFrame.width,
                MessengerFrame.height);
            UINode frame = new(kit.Node(root, nameof(R.MessengerFrame), placed, UIAnchor.Center).Rect, MessengerFrame);

            MessengerAvatar(kit, frame, nameof(R.MessengerHeaderAvatar), new Rect(608, 114, 98, 98), circle: 90f, inner: 82f);

            kit.Label(frame, nameof(R.MessengerTitle), "", 715, 115, 720, 60, 37, KedColors.White);
            kit.Label(frame, nameof(R.MessengerStatus), "", 715, 167, 720, 40, 22, KedColors.Divider);

            UINode divider = kit.Node(frame, "MessengerDivider", 587, 223, 860, 4);
            kit.Solid(divider, KedColors.WithAlpha(KedColors.Divider, 0.3f));

            // 말풍선이 보이는 창. 넘친 위쪽을 자른다.
            UINode viewport = kit.Node(frame, nameof(R.MessengerViewport), 587, 232, 860, 536);
            viewport.Go.AddComponent<RectMask2D>();

            MessengerRow(kit, viewport);
            MessengerAvatar(kit, viewport, nameof(R.MessengerAvatarTemplate), new Rect(587, 232, 89, 89), circle: 81f, inner: 75f);
        }

        // 한 줄의 본 — 말풍선 판 · 그림 · 글 · 입력 표시(점 셋). 자리와 크기는 화면이 줄마다 정한다(여기 숫자는 입력 표시의 크기).
        private static void MessengerRow(KedUIKit kit, UINode viewport)
        {
            Rect d = new(715, 232, 92, 67);
            UINode row = kit.Node(viewport, nameof(R.MessengerRowTemplate), d);
            CanvasGroup group = row.Go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            Image balloon = kit.Surface(kit.Fill(row, "Balloon"), KedColors.Ivory, radius: 13f);

            Image picture = kit.Fill(row, "Picture").Go.AddComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.enabled = false;

            // 글 상자는 줄의 왼쪽 위에 붙는다 — 폭과 높이는 화면이 글에 맞춰 정한다.
            TextMeshProUGUI text = kit.Text(kit.Node(row, "Text", d), "", 26, KedColors.Navy, TextAlignmentOptions.Left,
                wrap: true, lineSpacing: -29f, characterSpacing: 6f);
            text.richText = false;

            const float dot = 10f;
            const float dotStep = 19f;
            Vector2 center = d.center;
            UINode dots = kit.Node(row, "Dots", Around(center, dot), UIAnchor.Center);

            for (int i = 0; i < 3; i++)
            {
                Vector2 at = new(center.x + (i - 1) * dotStep, center.y);
                kit.Surface(kit.Node(dots, "Dot" + i, Around(at, dot), UIAnchor.Center), KedColors.Muted, radius: dot * 0.5f);
            }

            PlayMessengerRow view = row.Go.AddComponent<PlayMessengerRow>();
            UISerialized.SetObject(view, "_group", group);
            UISerialized.SetObject(view, "_balloon", balloon);
            UISerialized.SetObject(view, "_text", text);
            UISerialized.SetObject(view, "_picture", picture);
            UISerialized.SetObject(view, "_dots", dots.Rect);
        }

        // 초상 — 흰 원(테두리) 위에 조금 작은 원(마스크)을 얹고, 그 안에 얼굴 그림이나 이름의 첫 글자.
        private static void MessengerAvatar(KedUIKit kit, UINode parent, string name, Rect d, float circle, float inner)
        {
            UINode root = kit.Node(parent, name, d);
            Vector2 center = d.center;

            kit.Surface(kit.Node(root, "Ring", Around(center, circle), UIAnchor.Center), KedColors.White, radius: circle * 0.5f);

            UINode disc = kit.Node(root, "Disc", Around(center, inner), UIAnchor.Center);
            kit.Surface(disc, KedColors.CurrentRow, radius: inner * 0.5f);
            disc.Go.AddComponent<Mask>().showMaskGraphic = true;

            Image portrait = kit.Fill(disc, "Portrait").Go.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.enabled = false;

            TextMeshProUGUI letter = kit.Text(kit.Fill(disc, "Letter"), "?", Mathf.Round(inner * 0.5f), KedColors.Navy,
                TextAlignmentOptions.Center, bold: true);
            letter.richText = false;

            PlayMessengerAvatar avatar = root.Go.AddComponent<PlayMessengerAvatar>();
            UISerialized.SetObject(avatar, "_portrait", portrait);
            UISerialized.SetObject(avatar, "_letter", letter);
        }

        // 가운데가 center인 정사각형(시안 좌표).
        private static Rect Around(Vector2 center, float size)
            => new(center.x - size * 0.5f, center.y - size * 0.5f, size, size);

        // 처음에는 감춰 둔다 — 앱(재생 쪽)이 보인다. 입력은 받지 않는다.
        private static void Hide(CanvasGroup group)
        {
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static void BuildOptions(KedUIKit kit, UINode hud)
        {
            UINode root = kit.Fill(hud, nameof(R.OptionsRoot));
            CanvasGroup group = root.Go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            UINode dim = kit.StretchX(root, nameof(R.ChoiceDim), new Rect(0, 126, 1600, 470), 0.5f);
            kit.Solid(dim, KedColors.ChoiceDim, raycast: true);

            // 항목은 재생 쪽이 만든다(KedOptionItem 프리팹, 760×74). 가운데를 기준으로 위아래로 쌓인다.
            UINode container = kit.Node(root, nameof(R.OptionsContainer), new Rect(420, 310, 760, 254), UIAnchor.Center);
            VerticalLayoutGroup layout = container.Go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = container.Go.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            container.Go.AddComponent<KedChildWatcher>();
        }

        private static void BuildRestore(KedUIKit kit, UINode view)
        {
            UINode restore = kit.Fill(view, nameof(R.RestoreArea));
            Image hit = kit.Clear(restore);
            Button button = restore.Go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            UINode plate = kit.Node(restore, "RestoreHintPlate", 560, 836, 480, 36, UIAnchor.BottomCenter);
            kit.Surface(plate, KedColors.Dim, radius: 18f);
            UINode hint = kit.Node(plate, nameof(R.RestoreHint), 560, 836, 480, 36);
            kit.Text(hint, "누르거나 Space · Esc로 다시 보입니다", 16, KedColors.White, TextAlignmentOptions.Center);

            restore.Go.SetActive(false);
        }
    }
}
