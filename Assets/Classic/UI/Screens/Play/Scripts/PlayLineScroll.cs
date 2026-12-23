using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 한 대사의 원문과 타자기 인덱스는 그대로 둔다. TMP가 실제 폰트와 표시 폭으로 나눈 면만 바꾼다.
    /// 대화창은 별도 입력 막에, Stack은 현재 본문에 붙는다. 이전 문단은 진행을 막지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayLineScroll : MonoBehaviour, IPointerClickHandler, IScrollHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform _viewport, _thumb, _more;
        private TMP_Text _line;
        private GameObject _advance, _next;
        private bool _shown, _enabled, _completed;
        private bool _inputAllowed = true;
        private int _pending = -1;
        private int _page;
        private int _pageCount = 1;
        private Vector2 _measured;

        public bool IsOverflowing => _enabled && _pageCount > 1;
        public bool IsShown => _shown && _enabled;
        // 배율을 연속으로 바꿀 때마다 첫 행의 시작점이 앞으로 밀리지 않게 별도로 기억한다.
        public int Anchor { get; private set; }
        public int Page => _page;
        public int PageCount => _pageCount;
        public int FirstCharacter => !IsOverflowing ? 0 : _line.textInfo.pageInfo[_page].firstCharacterIndex;
        public bool MoreBelow => IsShown && _page + 1 < _pageCount &&
            (_completed || _pending >= NextStart || _line.maxVisibleCharacters > NextStart);

        private int NextStart => _line.textInfo.pageInfo[_page + 1].firstCharacterIndex;

        public void Bind(RectTransform viewport, TMP_Text line, RectTransform thumb, RectTransform more,
            GameObject advance, GameObject next)
        {
            _viewport = viewport;
            _line = line;
            _thumb = thumb;
            _more = more;
            _advance = advance;
            _next = next;
            Release();
        }

        public void BeginLine()
        {
            _pending = -1;
            _completed = false;
            _page = 0;
            Anchor = 0;
            _line.pageToDisplay = 1;
            RefreshMarkers();
        }

        // 호출자가 이전 조판에서 보이던 맨 앞 글자를 넘긴다. 새 대사는 0부터 시작한다.
        public void Fit(float fontSize, int anchor)
        {
            _enabled = true;
            var rect = _line.rectTransform;
            _line.fontSize = fontSize;
            _line.enableAutoSizing = false;
            if (_viewport != null)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                // 최대 배율에서 한 줄도 안 들어가면 TMP Page가 원문을 잘라 버린다.
                // 프리셋의 위쪽 기준선을 유지하고 필요한 만큼 아래 여백을 사용한다.
                float extra = _line.GetPreferredValues("가").y + 1f - _viewport.rect.height;
                if (extra > 0f)
                    rect.offsetMin = new Vector2(0f, -extra);
                var input = (RectTransform)transform;
                input.anchorMin = _viewport.anchorMin;
                input.anchorMax = _viewport.anchorMax;
                input.pivot = _viewport.pivot;
                input.anchoredPosition = _viewport.anchoredPosition;
                input.sizeDelta = _viewport.sizeDelta;
                if (extra > 0f)
                    input.offsetMin = new Vector2(input.offsetMin.x, input.offsetMin.y - extra);
            }

            _measured = _viewport != null ? _viewport.rect.size : rect.rect.size;
            _line.overflowMode = TextOverflowModes.Page;
            _line.pageToDisplay = 1;
            _line.ForceMeshUpdate(true);
            if (_viewport != null && _line.textInfo.pageCount > 1)
            {
                rect.offsetMax = new Vector2(-20f, 0f);
                _line.ForceMeshUpdate(true);
            }
            _pageCount = _line.textInfo.characterCount > 0 ? Mathf.Max(1, _line.textInfo.pageCount) : 1;
            Anchor = anchor;
            SetPage(PageOf(anchor));
            SyncInput();
        }

        public void Release()
        {
            _enabled = false;
            _pageCount = 1;
            BeginLine();
            SyncInput();
        }

        public void SetShown(bool shown)
        {
            _shown = shown;
            SyncInput();
            RefreshMarkers();
        }

        public void AllowInput(bool allowed)
        {
            if (_inputAllowed == allowed) return;
            _inputAllowed = allowed;
            SyncInput();
        }

        private void SyncInput()
        {
            // StackLine 자체는 숨기지 않는다. 일반 대화창의 투명 입력 막만 필요할 때 켠다.
            if (_viewport != null)
                KedUIUtil.SetActive(gameObject, _inputAllowed && _shown && IsOverflowing);
            else
                _line.raycastTarget = _inputAllowed && _shown && IsOverflowing;
        }

        public void SetCompleted(bool completed)
        {
            _completed = completed;
            if (completed) _pending = -1;
            RefreshMarkers();
        }

        public bool WaitBefore(int index)
        {
            if (!IsShown || !IsOverflowing || _page + 1 >= _pageCount || index < NextStart)
                return false;
            if (_pending != index)
            {
                _pending = index;
                RefreshMarkers();
            }
            return true;
        }

        public void ClearWait()
        {
            if (_pending < 0) return;
            _pending = -1;
            RefreshMarkers();
        }

        public bool Turn(int direction)
        {
            if (!IsShown || !IsOverflowing) return false;
            if (direction > 0 && MoreBelow) SetPage(_page + 1);
            else if (direction < 0 && _page > 0) SetPage(_page - 1);
            else return false;
            Anchor = FirstCharacter;
            return true;
        }

        private int PageOf(int index)
        {
            for (int p = 1; p < _pageCount; p++)
                if (_line.textInfo.pageInfo[p].firstCharacterIndex > index) return p - 1;
            return _pageCount - 1;
        }

        private void SetPage(int page)
        {
            _page = page;
            _line.pageToDisplay = page + 1;
            RefreshMarkers();
        }

        private void RefreshMarkers()
        {
            bool more = MoreBelow;
            KedUIUtil.SetActive(_more, more);
            KedUIUtil.SetActive(_next, _shown && _completed && !more);
            if (_thumb == null) return;
            KedUIUtil.SetActive(_thumb, _shown && IsOverflowing);
            if (!IsOverflowing) return;
            float track = Mathf.Max(1f, _viewport.rect.height - 16f);
            float height = Mathf.Min(track, Mathf.Max(8f, track / _pageCount));
            _thumb.anchorMin = _thumb.anchorMax = _thumb.pivot = Vector2.one;
            _thumb.sizeDelta = new Vector2(4f, height);
            _thumb.anchoredPosition = new Vector2(-2f, -(track - height) * _page / (_pageCount - 1));
        }

        public void RefreshSize()
        {
            if (IsShown && _viewport != null && _viewport.rect.size != _measured)
                Fit(_line.fontSize, Anchor);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!_inputAllowed || !IsShown || e.dragging || _advance == null || e.button != PointerEventData.InputButton.Left) return;
            ExecuteEvents.Execute(_advance, e, ExecuteEvents.pointerClickHandler);
        }

        public void OnScroll(PointerEventData e)
        {
            if (_inputAllowed && e.scrollDelta.y != 0) Turn(e.scrollDelta.y < 0 ? 1 : -1);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            e.eligibleForClick = false;
        }

        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            float dy = e.position.y - e.pressPosition.y;
            if (_inputAllowed && e.button == PointerEventData.InputButton.Left && Mathf.Abs(dy) >= 24f)
                Turn(dy > 0 ? 1 : -1);
        }
    }
}
