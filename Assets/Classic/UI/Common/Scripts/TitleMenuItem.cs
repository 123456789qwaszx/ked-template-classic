using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ked.Samples.UI
{
    // 메뉴 행의 클릭 영역은 일정하다. 포인터를 실제로 움직였을 때만 키보드 초점을 옮긴다.
    [RequireComponent(typeof(KedButton))]
    public sealed class TitleMenuItem : MonoBehaviour, IPointerMoveHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private KedButton look;
        [SerializeField] private GameObject rest;
        [SerializeField] private GameObject focus;
        [SerializeField] private TMP_Text restCaption;
        [SerializeField] private TMP_Text focusCaption;

        public void ShowCaption(bool visible)
        {
            KedUIUtil.SetActive(restCaption, visible);
            KedUIUtil.SetActive(focusCaption, visible);
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && e.delta != Vector2.zero &&
                look.Button.IsInteractable() && e.selectedObject != gameObject)
                e.selectedObject = gameObject;
        }

        public void OnSelect(BaseEventData e) => Highlight(true);
        public void OnDeselect(BaseEventData e) => Highlight(false);
        private void OnDisable() => Highlight(false);

        private void Highlight(bool selected)
        {
            look.SetSelectedLook(selected);
            KedUIUtil.SetActive(rest, !selected);
            KedUIUtil.SetActive(focus, selected);
        }
    }
}
