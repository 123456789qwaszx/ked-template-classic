using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    // StackSurface 소유의 문맥에서 현재 면을 고른다. 타자기는 항상 현재 대사 전체를 받는다.
    public sealed class PlayStackPanel
    {
        private const float RowHeight = 1.55f;
        private readonly RectTransform _root;
        private readonly RectTransform _next;
        private readonly RectTransform _more;
        private readonly RectTransform _accent;
        private readonly float _baseSize;
        private readonly CanvasGroup _group;
        private readonly TMP_Text _previous;
        private readonly TMP_Text _line;
        private readonly List<string> _history = new();
        private float _scale = 1f;
        private Vector2 _measured;
        private string _current;
        private int _priorLimit = int.MaxValue;
        private bool _hideIncoming;
        private string _tail = string.Empty;
        private int _tailPages = 1;
        private int _measuredLines;

        public PlayStackPanel(RectTransform root, CanvasGroup group, TMP_Text previous, TMP_Text line,
            GameObject advance = null)
        {
            _root = root;
            _group = group;
            _previous = previous;
            _line = line;
            _baseSize = line.fontSize;
            _next = root.Find("StackNext") as RectTransform;
            _more = root.Find("StackMore") as RectTransform;
            _accent = line.rectTransform.Find("StackAccent") as RectTransform;
            if (!line.TryGetComponent(out PlayLineScroll pages))
                pages = line.gameObject.AddComponent<PlayLineScroll>();
            Pages = pages;
            Pages.Bind(null, line, null, _more, advance, _next?.gameObject);
        }

        public CanvasGroup Group => _group;
        public TMP_Text Line => _line;
        public PlayLineScroll Pages { get; }
        public bool HiddenByAuthor { get; private set; }

        // LineEntering은 시크 재구성 때 지나가는 줄도 포함한다. 같은 문장을 검색하지 않는다.
        // 실제 누적 구간은 항상 런타임이 준 previous.Count로 제한된다.
        public void ObserveLine(IReadOnlyList<string> tags)
        {
            if (_priorLimit < int.MaxValue) _priorLimit++;
            _hideIncoming = false;
            bool hasTransition = false;
            if (tags == null) return;
            foreach (string tag in tags)
            {
                if (string.Equals(tag, "nvlpage", StringComparison.OrdinalIgnoreCase))
                    _priorLimit = 0;
                if (!hasTransition && DialogueBoxTransitionParser.TryParse(tag, out var transition))
                {
                    hasTransition = true;
                    _hideIncoming = transition == DialogueBoxTransitionKind.Hide;
                }
            }
            // 숨긴 줄은 다음 누적 본문에도 노출하지 않는다.
            if (_hideIncoming) _priorLimit = -1;
        }

        public void Render(IReadOnlyList<string> previous, string current)
        {
            HiddenByAuthor = _hideIncoming;
            if (HiddenByAuthor) SetShown(false);
            int count = previous?.Count ?? 0;
            int start = count - Mathf.Clamp(_priorLimit, 0, count);
            // RunBefore는 다음 줄에서 바뀌므로 현재 구간의 스냅샷만 보관한다.
            int used = 0;
            for (int i = start; i < count; i++)
            {
                if (string.IsNullOrWhiteSpace(previous[i])) continue;
                if (used == _history.Count) _history.Add(previous[i]);
                else if (_history[used] != previous[i])
                {
                    _history[used] = previous[i];
                    _measuredLines = 0;
                }
                used++;
            }
            if (used < _history.Count)
            {
                _history.RemoveRange(used, _history.Count - used);
                _measuredLines = 0;
            }

            _current = current ?? string.Empty;
            Pages.BeginLine();
            _line.maxVisibleCharacters = 0;
            _line.text = _current;
            Layout(0);
        }

        public void SetTextScale(float scale)
        {
            float next = scale > 0f ? scale : 1f;
            if (Mathf.Approximately(_scale, next)) return;
            _scale = next;
            _measuredLines = 0;
            if (_current != null) Layout(Pages.Anchor);
        }

        public void RefreshSize()
        {
            if (_current != null && _group.alpha > 0f && _previous.rectTransform.rect.size != _measured)
                Layout(Pages.Anchor);
        }

        private void Layout(int anchor)
        {
            Vector2 area = _previous.rectTransform.rect.size;
            if (_measured != area) _measuredLines = 0;
            _measured = area;
            float size = _baseSize * _scale;
            if (area.x <= 0 || area.y <= 0 || size <= 0)
            {
                _measured = Vector2.zero;
                Pages.Release();
                return;
            }
            _previous.fontSize = _line.fontSize = size;
            _previous.lineSpacing = _line.lineSpacing = LineSpacing(size);
            _previous.overflowMode = TextOverflowModes.Page;
            if (_measuredLines == 0)
            {
                _tail = string.Empty;
                _tailPages = 1;
            }

            // 앞에서부터 배치해 되감기와 순차 재생이 같은 면을 만든다. 평소에는 새로 확정된 한 줄만 잰다.
            for (; _measuredLines < _history.Count; _measuredLines++)
            {
                string added = _history[_measuredLines];
                string combined = _tail.Length == 0 ? added : _tail + "\n" + added;
                int pages = Measure(combined);
                if (_tail.Length > 0 && pages > _tailPages)
                {
                    combined = added;
                    pages = Measure(added);
                }
                _tail = combined;
                _tailPages = pages;
            }
            _previous.text = _tail;
            _previous.pageToDisplay = _tailPages;
            float down = 0;
            if (_tail.Length > 0)
            {
                _previous.ForceMeshUpdate(true);
                var info = _previous.textInfo;
                var last = info.pageInfo[_tailPages - 1];
                if (_tailPages == 1)
                    down = _previous.GetPreferredValues(_tail + "\n.", area.x, 0f).y
                        - _previous.GetPreferredValues(".", area.x, 0f).y;
                else
                {
                    // 긴 문장의 마지막 면만 남긴다. 원문을 잘라 TMP 서식 태그를 유실하지 않는다.
                    int firstRow = info.characterInfo[last.firstCharacterIndex].lineNumber;
                    int lastRow = info.characterInfo[last.lastCharacterIndex].lineNumber;
                    down = (lastRow - firstRow + 1) * size * RowHeight;
                }
                down += size * .55f;
                float required = _line.GetPreferredValues(_current, area.x, float.PositiveInfinity).y;
                if (down + required > area.y)
                {
                    down = 0;
                    _previous.text = string.Empty;
                }
            }

            _line.rectTransform.offsetMin = Vector2.zero;
            _line.rectTransform.offsetMax = new Vector2(0f, -down);
            Pages.Fit(size, anchor);
            if (down > 0 && Pages.IsOverflowing)
            {
                _previous.text = string.Empty;
                _line.rectTransform.offsetMax = Vector2.zero;
                down = 0;
                Pages.Fit(size, anchor);
            }

            // 현재 문단의 첫 줄과 마지막 줄을 따라간다. 여러 면이면 표시는 본문 아래에 고정한다.
            if (_accent != null)
            {
                _accent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
                _accent.anchoredPosition = new Vector2(_accent.anchoredPosition.x, -size * .72f);
            }
            float bottom = Pages.IsOverflowing ? area.y :
                Mathf.Min(area.y, down + _line.GetPreferredValues(_current, area.x, float.PositiveInfinity).y);
            PlaceMarker(_next, bottom);
            PlaceMarker(_more, bottom);
        }

        private void PlaceMarker(RectTransform marker, float bottom)
        {
            if (marker == null) return;
            marker.anchorMin = marker.anchorMax = _previous.rectTransform.anchorMax;
            marker.anchoredPosition = new Vector2(marker.anchoredPosition.x, -bottom - 32f);
        }

        private int Measure(string text)
        {
            _previous.pageToDisplay = 1;
            _previous.text = text;
            _previous.ForceMeshUpdate(true);
            return Mathf.Max(1, _previous.textInfo.pageCount);
        }

        public void SetVisibleImmediate(bool visible)
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(visible);
        }

        public void PrepareHidden() => SetVisibleImmediate(false);

        public void SetShown(bool visible)
        {
            visible &= !HiddenByAuthor;
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            // 현재 본문만 넘칠 때 raycastTarget을 켠다. 나머지 공간은 AdvanceArea가 받는다.
            _group.blocksRaycasts = visible;
            Pages.SetShown(visible);
        }

        private float LineSpacing(float size)
        {
            TMP_FontAsset asset = _previous.font;
            if (asset == null || size <= 0f || asset.faceInfo.pointSize <= 0f) return 0f;
            float natural = size * asset.faceInfo.lineHeight / asset.faceInfo.pointSize;
            return (size * RowHeight - natural) / (size * 0.01f);
        }
    }
}
