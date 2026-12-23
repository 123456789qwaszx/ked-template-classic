using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 진행 예제의 선택지 항목 — ChapterOptionsView가 묶고(Bind), 상자(IChapterOptionsBoxView)의 ItemContainer 아래 선다.
public sealed class CustomOptionItem : Selectable, ISubmitHandler, IPointerClickHandler
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI _label;
    [SerializeField] private TextMeshProUGUI _effectText;
    [SerializeField] private TextMeshProUGUI _number;

    [Header("Visual State")]
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private GameObject _selectionIndicator;
    [SerializeField] private Image _accent;
    [SerializeField] private Image _divider;
    [SerializeField] private Image _arrow;
    [SerializeField] private Sprite _lockedIcon;
    [SerializeField] private Color _selectedText = Color.white;
    [SerializeField] private Color _selectedNumber = Color.cyan;
    [SerializeField] private Color _selectedAccent = Color.cyan;
    [SerializeField] private Color _selectedDivider = Color.cyan;

    private Color _textColor, _effectColor, _numberColor, _accentColor, _dividerColor;
    private Sprite _arrowIcon;

    [Header("Appearance")]
    [SerializeField] private float _disabledAlpha = 0.35f;
    [SerializeField] private float _normalAlpha = 0.75f;
    [SerializeField] private float _hoveredAlpha = 1.0f;

    // 진행 층의 에피소드 선택지(ChapterOptionsView)가 묶는 값 — 문구와 고를 수 있는지.
    private bool _isBound;
    private bool _isAvailable;
    private bool _hasSubmitted;

    private float _revealAlpha;
    private float _stateAlpha;

    public event Action<CustomOptionItem> Submitted;

    public bool IsBound => _isBound;

    protected override void Awake()
    {
        base.Awake();
        if (_label != null) _textColor = _label.color;
        if (_effectText != null) _effectColor = _effectText.color;
        if (_number != null) _numberColor = _number.color;
        if (_accent != null) _accentColor = _accent.color;
        if (_divider != null) _dividerColor = _divider.color;
        if (_arrow != null) _arrowIcon = _arrow.sprite;
        // Selectable은 편집 중에도 깨어난다. 씬에서 원본을 켜면 견본 문구가 보이게 둔다.
        if (Application.isPlaying) ResetView();
    }

    // 진행 층의 에피소드 선택지(ChapterOptionsView)가 묶는다.
    public void Bind(string label, bool isAvailable, string effectText = null, int number = 1)
    {
        _isBound = true;
        _isAvailable = isAvailable;
        _hasSubmitted = false;

        SetText(_number, number.ToString("D2"));
        SetText(_label, label);
        SetText(_effectText, effectText);
        // VerticalLayoutGroup이 실제 폭으로 줄을 나누고, 효과가 있을 때만 그 행의 높이를 더한다.
        if (_effectText != null)
            _effectText.gameObject.SetActive(!string.IsNullOrEmpty(effectText));

        interactable = isAvailable;

        _revealAlpha = 1f;
        SetHighlighted(false);
    }

    public void ResetView()
    {
        _isBound = false;
        _isAvailable = false;
        _hasSubmitted = false;

        interactable = false;

        SetText(_label, string.Empty);
        SetText(_effectText, string.Empty);
        SetText(_number, string.Empty);

        _revealAlpha = 0f;
        _stateAlpha = 0f;

        SetSelectionIndicator(false);
        ApplyAlpha();
    }

    public void SetRevealAlpha(float alpha)
    {
        _revealAlpha = Mathf.Clamp01(alpha);
        ApplyAlpha();
    }

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);

        if (!CanInteract())
            return;

        GetComponentInParent<Ked.Samples.UI.PlayScreen>()?.RememberOption(this);
        SetHighlighted(true);
        if (eventData is not PointerEventData)
            ScrollIntoView();
    }

    public override void OnDeselect(BaseEventData eventData)
    {
        base.OnDeselect(eventData);
        SetHighlighted(false);
    }

    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);

        if (CanInteract() && !eventData.dragging && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject, eventData);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        // Space는 읽기 전용이다. EventSystem Submit에도 매핑돼 있어도 선택하지 않는다.
        if (Input.GetKey(KeyCode.Space) || Input.GetKeyDown(KeyCode.Space))
            return;
        TrySubmit();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging || eventData.button != PointerEventData.InputButton.Left)
            return;

        TrySubmit();
    }

    private void TrySubmit()
    {
        if (!CanInteract())
            return;

        if (_hasSubmitted)
            return;

        _hasSubmitted = true;
        Submitted?.Invoke(this);
    }

    private bool CanInteract()
    {
        return _isBound &&
               _isAvailable &&
               IsInteractable();
    }

    public void RefreshStyle()
    {
        bool focused = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        SetHighlighted(focused);
        if (focused) ScrollIntoView();
    }

    // 마우스가 목록을 지날 때에는 움직이지 않는다. 키보드로 옮긴 항목은 테두리까지 보인다.
    private void ScrollIntoView()
    {
        var scroll = GetComponentInParent<ScrollRect>();
        if (scroll == null || scroll.viewport == null || scroll.content == null) return;
        Rect view = scroll.viewport.rect;
        if (scroll.content.rect.height <= view.height) return;

        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, transform);
        float top = view.yMax - bounds.max.y;
        float bottom = view.yMin - bounds.min.y;
        float move = top < 0 || bounds.size.y > view.height ? top : Mathf.Max(0, bottom);
        scroll.StopMovement();
        scroll.content.anchoredPosition += Vector2.up * move;
    }

    private void SetHighlighted(bool highlighted)
    {
        bool selected = highlighted && _isBound && _isAvailable;

        SetSelectionIndicator(selected);
        if (image != null)
            image.overrideSprite = selected ? spriteState.selectedSprite : _isAvailable ? null : spriteState.disabledSprite;
        if (_label != null) _label.color = selected ? _selectedText : _textColor;
        if (_effectText != null) _effectText.color = selected ? _selectedText : _effectColor;
        if (_number != null) _number.color = selected ? _selectedNumber : _numberColor;
        if (_accent != null) _accent.color = selected ? _selectedAccent : _accentColor;
        if (_divider != null) _divider.color = selected ? _selectedDivider : _dividerColor;
        if (_arrow != null)
        {
            _arrow.sprite = _isAvailable ? _arrowIcon : _lockedIcon;
            _arrow.color = selected ? _selectedAccent : _numberColor;
        }

        _stateAlpha = selected
            ? _hoveredAlpha
            : GetRestingStateAlpha();

        ApplyAlpha();
    }

    private float GetRestingStateAlpha()
    {
        if (!_isBound)
            return 0f;

        return _isAvailable
            ? _normalAlpha
            : _disabledAlpha;
    }

    private void ApplyAlpha()
    {
        if (_canvasGroup != null)
            _canvasGroup.alpha = _revealAlpha * _stateAlpha;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
            text.text = value ?? string.Empty;
    }

    private void SetSelectionIndicator(bool active)
    {
        if (_selectionIndicator != null)
            _selectionIndicator.SetActive(active);
    }
}
