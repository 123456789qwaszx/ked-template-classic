# ExportedTuning — 연출 기준값 덤프 스키마

`Assets/Ked.Presentation/Editor/PresentationTuningExporter.cs`가 내보낸다.
**이 JSON들의 스키마가 곧 `Ked.Presentation.Core`의 Tuning 타입 모양이 된다** —
코어는 게임별 값을 코드로 갖지 않고 여기서 읽는다(코어 계약 2).

재생성: 메뉴 `Ked / U12 / Export Presentation Tuning Dump`
(또는 `-batchmode -executeMethod PresentationTuningExporter.ExportAll`).

## 0. 읽는 쪽이 먼저 알아야 할 것

**역직렬화는 호스트가 한다.** 코어는 외부 의존성이 0이라 JSON 파서를 갖지 않는다.
- 유니티: `JsonUtility.FromJson<T>(text)`
- VnTool 등 순수 .NET: `System.Text.Json` — **`IncludeFields = true` 필수**
  (DTO가 프로퍼티가 아니라 필드다)

**`JsonUtility`의 "없는 필드 = 0" 함정.** 구덤프를 새 DTO로 읽으면 없는 필드가 예외가
아니라 기본값(0/false/null)으로 채워진다. 그래서 나중에 필드를 더할 때는
"값이 0인 것"과 "필드가 없는 것"을 구분할 수단(bool 게이트 등)을 같이 넣어야 한다.

**좌표 규약.** 픽셀 단위, 기준 해상도(1920×1080) 공간, **y는 위가 양수**.
코어의 좌표 규약 전문은 `Assets/Ked.Presentation/Core/Documentation~/transform-math-and-epsilon.md`.

---

## 1. `base-resolution.json`

프레젠테이션 `CanvasScaler` 실측값. 코어의 **루트 공간 크기**이자 **1u 환산의 유일한 입력**이다.

| 필드 | 뜻 |
|---|---|
| `canvasName` | 실측한 Canvas 오브젝트 이름 (추적용) |
| `uiScaleMode` | `ScaleWithScreenSize`가 아니면 익스포터가 경고한다 — 좌표 전제가 흔들린다 |
| `referenceResolution` | 기준 해상도. 코어 `RectSpace`의 `Size`, `ReferenceStageWidth`의 원천 |
| `matchWidthOrHeight` | 0=폭 기준, 1=높이 기준, 0.5=절충 |

현재 값: `[UIManager]` · `ScaleWithScreenSize` · `1920×1080` · `0.5`.

---

## 2. `rig-schemas.json`

리그 4종(character · screenEffect · emoji · camera)의 **노드 트리 초기 상태**. 빌더 로직을 전사한 것이 아니라,
실제 프리팹·실제 빌더로 리그를 세운 뒤 **실물 `RectTransform`에서 읽은 값**이다
(`BindRefsFromRoot`의 그래프 검증·복구까지 지난 뒤의 상태 — 런타임과 같은 경로).

```
{
  "capturedUnderParentSize": { "x": 1920, "y": 1080 },
  "rigs": [ { "rigKind", "sourcePrefab", "nodes": [ ... ] }, ... ]
}
```

### `capturedUnderParentSize` — 재현의 전제

익스포터는 **가운데 pivot(0.5, 0.5)**, 이 크기의 임시 부모 밑에서 캡처했다.
코어에서 이 덤프를 되세울 때는 같은 공간을 써야 한다:

```csharp
new RectSpace(capturedUnderParentSize, Vec2.Half)
```

스트레치 앵커 노드의 rect 크기가 부모 크기에서 파생되므로, 이게 어긋나면
트리 전체 좌표가 어긋난다.

### `rigs[]`

| 필드 | 뜻 |
|---|---|
| `rigKind` | `character` · `screenEffect` · `emoji` · `camera`. 배경은 캐스팅하지 않은 `character` 슬롯이라 따로 없다(2026-10-29까지는 `background`가 있었다). 노드 수는 스키마를 따라 변하므로 여기 적지 않는다 |
| `sourcePrefab` | 세울 때 쓴 프리팹 에셋 경로. **빈 문자열이면 프리팹 없이 스키마 베이크로 세웠다는 뜻** |
| `nodes` | 부모가 항상 자식보다 먼저 온다 — 순서대로 넣으면 트리가 세워진다 |

> **`emoji`는 틀의 견본이다**(2026-11-11). 이모지 리그는 스프라이트 하나의 뼈대이고 이모지마다 리그의 수가 다르다 —
> 덤프에는 로케이터(`__root`) · 오프셋 · **리그 하나**가 실린다. 리그마다 되풀이되는 노드는 `repeatsPerRig`가 참이다.
> 이모지에 리그가 몇 개 서고 이름이 무엇인가는 이모지의 구성(모션 툴)이 정한다. 재생 저장소 `docs/emoji-rig.md`.
> `sourcePrefab`은 비어 있다(프리팹이 없다).

> **`camera`는 카메라 리그의 견본이다**(2026-11-17). 카메라 리그는 무대마다 하나씩 서고(노드 이름 `{무대 키}_{id}`),
> 덤프에는 무대 키 없이 세운 것 하나가 든다. 루트(`__root`)는 `Camera_Root`다. 노드마다 샷의 축 하나를 맡는다
> (`Camera_Pan` · `Camera_Zoom` · `Camera_Roll` · `Camera_Dolly` · `Camera_Track`) — 값은 샷 식의 해라 키를 주지 않는다.
> 모션 클립이 키를 줄 수 있는 노드는 `Camera_Shake` 하나다(화면 흔들림). 재생 저장소 `docs/PLAN_camera-rig.md`.
>
> `screenEffect`의 `sourcePrefab`이 비어 있는 것은 정상이다. 프리팹 필드 자체가 없어
> **부트스트랩도 `null`을 넘긴다** — 스키마 베이크가 곧 런타임 경로다.

### `nodes[]` — 코어 `RectNodeState`와 1:1

| 필드 | 단위/뜻 |
|---|---|
| `id` | 논리 노드 키. 스키마 enum 이름 그대로. 리그 루트는 **`__root`** |
| `parent` | 부모의 `id`. **빈 문자열이면 리그 루트(`__root`) 직속** |
| `anchoredPosition` | px. 앵커 기준점에서 pivot까지의 오프셋 |
| `anchorMin` / `anchorMax` | 0~1 비율. 같으면 고정 앵커, 다르면 스트레치 |
| `pivot` | 0~1 비율. 기본 (0.5, 0.5). 바닥 pivot 노드는 (0.5, 0) |
| `sizeDelta` | px. **스트레치 앵커면 "앵커 간격 대비 증감", 고정 앵커면 "크기 그 자체"** |
| `localScale` | 무단위 배율 (x, y, z) |
| `localEulerAngles` | 도(°). 적용 순서는 Unity `Quaternion.Euler`와 같은 **Z → X → Y** |
| `measuredRectSize` | ⚠ **재현 입력이 아니다.** 캡처 시점의 파생 rect 크기 — 검산용으로만 쓴다 |
| `repeatsPerRig` | `emoji`에서만 참. 이모지 안의 리그마다 되풀이되는 노드(`EmojiRig_Place` · `EmojiRig_Image`). 없는 덤프는 거짓으로 읽힌다 |

`localPosition.z`와 `offsetMin`/`offsetMax`는 담지 않는다
(전자는 리그가 안 쓰고, 후자는 `anchoredPosition` + `sizeDelta`의 다른 표현이라 중복).

### 검산 포인트

`character` 리그에서 `pivot`이 `(0.5, 0)`인 노드의 목록이
**`CharacterRigSchema`의 `NeedsBottomPivot` 노드와 정확히 일치**해야 한다.

개수를 여기 적지 않는 이유: 스키마가 바뀌면 문서가 거짓이 된다. 실제로 한 번 그랬다 —
이모지 서브시스템(리그 노드 39개)을 지운 뒤 덤프를 재생성하지 않아,
문서의 "11개"와 코드의 5개가 하루 넘게 어긋나 있었다.

어긋나면 값이 실측이 아니거나 **덤프가 낡은 것이다.** 후자가 훨씬 흔하다 —
스키마를 바꿨으면 `Ked / U12 / Export Presentation Tuning Dump`를 다시 돌려야 한다.
`RigSchemaTreeUnityParityTests`가 이 덤프를 라이브 리그와 대조하므로,
재생성을 빠뜨리면 **테스트가 코드가 아니라 낡은 덤프를 신고한다.**

---

## 3. `presets/*.json`

유니티 `EditorJsonUtility.ToJson` 출력 **그대로**다. 필드를 골라 재조립하지 않는다 —
전사 실수가 들어올 자리를 없애기 위해서다.

따라서 모든 파일이 이 껍데기를 쓴다:

```json
{ "MonoBehaviour": { "m_Enabled": ..., "m_Name": ..., "m_EditorClassIdentifier": ..., <실제 필드들> } }
```

`m_*`는 유니티 메타 필드다. **코어 DTO는 `MonoBehaviour` 래퍼와 실제 필드만 담고
`m_*`는 무시한다.**

에셋 참조 필드가 있으면 `{"instanceID": ...}`로 직렬화되어 이 덤프만으로는 해석할 수 없다.
익스포터가 그런 파일을 만나면 경고한다. **현재 10개 파일 모두 `instanceID` 없음.**

### `depth.json` — `CharacterDepthTuningSO`

깊이 → 크기 · Y. `depth`가 이 값을 놓는다 — 초점을 재서 보정하지 않는다. 놓는 노드는 초상의 깊이(`CharacterPortrait_DepthOffset` · `_DepthScale`)다.

```
MonoBehaviour
└─ anchors : [ { depth, scale, y } … ]      깊이(level 눈금) · 배율(무단위) · Y(px — 위가 +)
```

현재 값(2026-12-12 — 눈금 다섯에 앵커 하나씩, **mid(14)가 항등**):

| 깊이 | 이름(코드 상수) | `scale` | `y` |
|---|---|---|---|
| 0 | far | 0.50351 | 784 |
| 10 | back | 0.80796 | 224 |
| 14 | mid | 1 | 0 |
| 16 | front | 1.09602 | −112 |
| 20 | close | 1.28806 | −336 |

슬롯은 처음 깊이의 크기로 선다(docs/PLAN_slot-depth.md C5) — 깊이를 적지 않은 인물(처음 깊이 mid)이 스키마 크기 그대로 서도록 기준을 mid에 둔다.
2026-12-02의 값(mid 1.708 · −664)을 배율은 1.708로 나누고 Y는 +664 옮겼다 — 깊이 사이의 배율 비와 Y의 차는 그대로다.

> 깊이의 진실은 **앵커의 목록 하나**다(설계 구간 [0,20]). 앵커 사이는 코어 `AnchorCurve`가 앵커의 값만으로 잇는다 —
> 단조 3차 에르미트(PCHIP)라 앵커를 정확히 지나고 사이에서 튀지 않는다. 접선은 저장하지 않는다(유니티 `AnimationCurve`가 아니다).
> 양 끝 밖은 끝 앵커의 기울기로 곧게 이어 간다. 차례는 상관없다(깊이 순으로 읽는다 — 같은 깊이는 뒤의 것).
> 대본은 깊이를 숫자로만 적는다(2026-12-12 — 라벨을 걷었다). far · back · mid · front · close는 코어 `DepthLevelLabels`의 상수 이름으로만 남는다(0 · 10 · 14 · 16 · 20).
> 2026-12-02 전에는 프리셋 표(`presets` — 읽지 않던 것)와 `level`의 곡선 둘(`yCurve` · `scaleCurve` — `AnimationCurve`)이었다.
> 앵커는 유니티의 깊이 리그 도구(Ked/깊이 리그)로 잡는다.

### `focus-tuning.json` — `CharacterFocusTuningDBSO`

focus 지점의 로컬 오프셋. 초점을 화면 지점에 놓는 보조 계산(`NodeTargets.TrySolveFocusPlacement` · `ShotIntents.FocusTo`)과 초상 촬영소 · 진단 뷰가 쓴다 — 이 값을 읽는 커맨드는 없다(2026-11-21).

```
MonoBehaviour
├─ baseOffsets : { feet, body, bust, face, faceAura, handLeft, handRight }  (px, Vec2)
└─ entries[]   : { key(캐릭터), defaultOffset(px), offsets(baseOffsets와 같은 모양) }
```

해석 규약(런타임 `ResolveOffset`과 같은 합):

```
offset = baseOffsets[preset]
       + entries[character].defaultOffset
       + entries[character].offsets[preset]
       + 커맨드 오프셋
```

현재 `baseOffsets`: feet (0, 480) · body (0, 680) · bust (0, 820) · face (0, 950) ·
faceAura (0, 950) · handLeft (−80, 0) · handRight (80, 0). 엔트리 6건.

**focus 프리셋의 정수 ↔ 이름 대응** (`CharacterFocusPreset`):

| 값 | 이름 |
|---|---|
| 0 | Feet |
| 10 | Body |
| 20 | Bust |
| 30 | Face |
| 31 | FaceAura |
| 40 | HandLeft |
| 41 | HandRight |

### `role-anchor.json` — `RoleAnchorTuningDBSO`

`cast`가 캐릭터를 역할 기본 자리에 세울 때 쓰는 값(런타임 파서가 `cast`를 SetAnchor까지 팬아웃한다).
키는 캐릭터 키 하나다 — 대소문자를 가리지 않고, 같은 키가 둘이면 나중 것이 이긴다. 변형은 키에 들어가지 않는다.

초상은 원본 픽셀 크기 그대로 그리므로(§4) `visualScale`이 곧 **캔버스 px ÷ 그림 px**다. `offset`은
`CharacterPortrait_VisualOffset`(아래 가운데 피벗, 배율도 거기서 걸린다)의 위치라, 슬롯 좌표(가운데 0)로
**그림 가운데 y = −540 + 540 × visualScale + offset.y**다. 예제 인물 11건은 높이 맞춤 시절 모습 그대로가 되도록
`visualScale = 1080 / 그림 높이`, `offset.y = 540 × (1 − visualScale)`이다.

```
MonoBehaviour.entries[] : { key(캐릭터), offset(px, Vec2), visualScale(무단위) }
```

`visualScale`은 적용 시 하한 `0.0001`로 클램프한다(런타임 규약).

> ⚠ **엔트리가 전부 기본값(0,0 / 1)이 아니다.** 예제 인물 11건은 위 식의 값이고, 그 밖에 2건이 다르다:
> `tyrant` = offset (−30, −800), scale 5.0 / `Amber` = offset (330, 0), scale 10.0.
> 폴드에서 `Default(0/1)`로 가정하면 이 두 캐릭터가 나오는 장면이 어긋난다 —
> **이 파일을 tuning으로 배선해야 한다.**

### `emoji-locator.json` — `EmojiLocatorTuningDBSO`

이모지 로케이터(`Emoji_Locator`)의 자리 — 캐릭터 + 포즈(변형)별 표다(재생 저장소 `docs/emoji-rig.md` §3 · `docs/PLAN_emoji-placement.md` §2).
이모지는 `role-anchor`의 그림 보정을 받지 않는다(로케이터가 그 자리 · 배율을 되돌린다 — 2026-12-03) — 머리가 어디인가는 이 표가 따로 든다.

```
MonoBehaviour.entries[] : { character(캐릭터), variant(포즈 — 비면 그 캐릭터의 모든 포즈), position(px, Vec2) }
```

- `position`은 인물의 발(`CharacterPortrait_DepthScale`의 아래 가운데)에서 잰 px, y 위. 깊이 밑이라 인물의 크기를 따라간다. 로케이터는 연기 노드의 끝(`CharacterPortrait_Shake`) 밑에 서서 몸짓도 따라간다(2026-12-03) — 값의 뜻은 그대로다.
- 찾는 순서: `character` + `variant` → `character`(`variant`가 빈 항목) → 없다(호스트의 기본값 — 예제는 (0, 800)).
- 키는 초상과 같은 정규화(앞뒤 공백을 떼고 소문자)를 거친다. 같은 키가 둘이면 나중 것이 이긴다.
- 아직 코어가 소비하지 않는다 — 접힌 상태는 이모지의 이름만 들고, 자리는 무대에서 푼다. 툴도 읽지 않는다(이모지는 캐릭터 없이 만든다).

### `visual-focus.json` · `mask-motion.json` · `screen-flash/noise/vignette.json` · `surface-layout.json`

전부 `MonoBehaviour.entries[]` 배열이고 각 엔트리의 첫 필드가 `key`(프리셋 이름)다.
아직 코어가 소비하지 않는다 — 해당 커맨드가 코어로 이관될 때 DTO를 만든다.

| 파일 | 엔트리 | 성격 |
|---|---|---|
| `visual-focus` | 8 | 캐릭터 dim/rim 강조 (색·세기) |
| `mask-motion` | 20 | 화면 전환 마스크 모션 (px·초·ease) |
| `screen-flash` | 5 | 플래시 (색·세기·attack/hold/release 초) |
| `screen-noise` | 7 | 노이즈 (세기·스케일·속도·대비) |
| `screen-vignette` | 9 | 비네트 (세기·반경·softness·aspect) |
| `surface-layout` | 5 | 대사창 레이아웃 (앵커·pivot·px·폰트) |

---

## 4. `portrait-dimensions.json`

`sample-project/assets/portraits/<인물>/<옷>/<표정>.png` → (캐릭터 · 변형 · 표정) → 초상 그림 픽셀 치수.

초상은 프로젝트의 그림 폴더에서 읽는다(재생 저장소 `docs/PLAN_player.md` P4). 익스포터는 견본 프로젝트의 PNG 머리에서 크기만 읽는다.

| 필드 | 뜻 |
|---|---|
| `sourceAsset` | 읽은 폴더 (재현 정보) |
| `entries[].character` · `.variant` · `.emotion` | **정규화하지 않은 원본 키** |
| `entries[].width` · `.height` | PNG의 픽셀 크기 = 그림 노드의 크기(캔버스 기준 px, 역할 앵커 배율 전). 플레이어는 그림을 줄이지 않고 읽는다 |

### 키를 정규화하지 않고 내는 이유

정규화 규칙(캐릭터 소문자화 · 변형은 **문자열 전체** · 표정 2자리)은 런타임
`PortraitResolver.MakeKey`가 갖고 있다. 덤프에서 미리 접으면 같은 규칙이 두 곳에 살게 되고,
한쪽만 바뀌는 순간 폴드가 다른 스프라이트를 고른다. 조회 시점에 코어
`PortraitKeyNormalizer`가 같은 규칙을 적용한다.

초상 에셋이 `<뿌리>/<캐릭터>/<변형>/<표정>.png` 폴더 규약을 쓰면서 `variant`는
폴더 이름 그 자체(`a`·`b`·`school`…)로 나오고, 조회도 그 문자열 전체로 한다.
종전에는 파일 이름에 캐릭터가 눌어붙어 `yoonsaea_a`로 들어왔기에 **마지막 글자만** 봤는데,
그 규칙은 `school`과 `casual`을 조용히 같은 키(`l`)로 뭉갠다. 그래서 폐기했다 —
접두사가 붙은 옛 덤프는 더 이상 같은 키로 접히지 않으니, 규약을 바꿀 때 덤프도 함께 다시 낸다.

### 코어가 쓰는 값은 픽셀 크기

초상 사이징은 **원본 픽셀 크기 그대로**(`SourcePixels`, 2026-11-09 — 재생 저장소 `docs/PLAN_portrait-source-pixels.md`) —
`sizeDelta = 그림 크기 − 부모 크기 × (anchorMax − anchorMin)`(`NodeTargets.SourcePixelsSizing`, 배경과 같은 식).
화면에 서는 크기와 자리는 역할 앵커(`visualScale` · `offset`)가 정한다.

**크기는 캐릭터당 하나가 아니다.** 실측 덤프에서 `yoonsaea/a/01`은 378×658이고
`yoonsaea/b/01`은 425×746이다 — 변형·표정마다 다르다. 캐릭터 단위로 균일하다고 가정하면
`pose` 이후 구간이 통째로 어긋난다.

없는 조합은 `(캐릭터, 'a', "01")`로 한 번 물러선다(런타임 폴백과 같다). 그것도 없으면
사이징이 `Unhandled`로 남는다 — 짐작으로 잇지 않는다.

---

## 4b. `background-dimensions.json`

`sample-project/assets/backgrounds/**` → 배경 그림 키 → 픽셀 치수.

**배경은 캐스팅하지 않은 캐릭터 슬롯이다** (재생 저장소 `docs/PLAN_background-as-slot.md`). 리그 스키마는
`character` 것을 그대로 쓰고, 사이징도 초상과 같은 **원본 픽셀 크기 그대로**다(`SourcePixels`, 2026-11-09 —
재생 저장소 `docs/PLAN_background-source-pixels.md`). 캔버스 기준 1px = 원본 1px이고, 화면보다 큰 배경은 화면 밖까지 걸친다.

다른 것은 크기의 **출처** 하나다 — 초상은 (캐릭터·변형·표정)으로 초상 폴더를 찾지만, 배경은 `bg_sprite`의 키 하나로
프로젝트의 `assets/backgrounds/{키}.png`를 연다(`ProjectPictures`). 익스포터는 견본 프로젝트의 그 폴더에서 PNG의 머리만 읽는다.

| 필드 | 뜻 |
|---|---|
| `sourceFolder` | 읽은 폴더 (재현 정보) |
| `entries[].key` | `assets/backgrounds/` 아래 **상대 경로, 확장자 없이** — 대본의 `bg_sprite`가 쓰는 그 문자열. 하위 폴더도 그대로(`ep1/hall`). 조회는 **대소문자를 가리지 않는다** — 대소문자만 다른 두 파일은 익스포터가 경고하고 첫 것만 낸다 |
| `entries[].width` · `.height` | PNG의 픽셀 크기 = 화면에 그려지는 크기(캔버스 기준 px). 플레이어는 그림을 줄이지 않고 읽는다 |

없는 키는 사이징만 `Unhandled`로 남는다(슬롯 스폰·가시성은 접힌다 — "슬롯을 못 세웠다"는 거짓말을 하지 않는다).

> 첫 덤프(2026-10-29)는 Unity를 열 수 없는 자리에서 PNG 헤더와 임포터 상한으로 재현해 손으로 냈다.
> `rig-schemas.json`의 `background` 항목도 같은 날 손으로 걷었다(나머지 두 리그는 바이트 그대로).
> 다음 `Export Presentation Tuning Dump`가 덮어쓰면 그것이 진실이다 — 차이가 나면 `export-report.json`과 함께 본다.

---

## 5. `export-report.json`

| 필드 | 뜻 |
|---|---|
| `exportedAtUtc` · `unityVersion` · `scenePath` | 재현 정보 |
| `warnings` | **비어 있어야 정상이다.** 한 건이라도 있으면 덤프를 믿지 말 것 |
| `knownButNotExported` | 존재를 알지만 이번 범위에 없어 내보내지 않은 에셋 — 조용히 빠뜨린 것과 구분한다 |

---

## 6. 덤프가 낡으면

빌더나 프리팹을 고치고 재내보내기를 잊으면 코어 계산이 조용히 어긋난다.
그걸 막는 장치는 **코어 쪽 유니티 대조 테스트**다 — 이 덤프로 세운 트리와
실제 리그를 비교해서 어긋나면 실패한다. 값을 손으로 고치지 말고 익스포터를 다시 돌릴 것.
