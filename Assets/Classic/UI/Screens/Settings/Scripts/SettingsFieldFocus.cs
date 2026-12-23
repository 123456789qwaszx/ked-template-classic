using UnityEngine;
using UnityEngine.EventSystems;

namespace Ked.Samples.UI
{
    // Slider와 Toggle은 선택된 위치와 현재 값을 서로 다른 그림으로 표시한다.
    public sealed class SettingsFieldFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private GameObject ring;

        public void OnSelect(BaseEventData eventData) => ring.SetActive(true);
        public void OnDeselect(BaseEventData eventData) => ring.SetActive(false);

        private void OnDisable()
        {
            if (ring != null) ring.SetActive(false);
        }
    }
}
