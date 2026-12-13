using UnityEngine;
using UnityEngine.EventSystems;

namespace MeowAndDough
{
    /// <summary>Consumes pointer events on its transparent full-screen Image while tutorial input is locked.</summary>
    public sealed class UIInputBlocker : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public void OnPointerDown(PointerEventData eventData) { }
        public void OnPointerUp(PointerEventData eventData) { }
        public void OnPointerClick(PointerEventData eventData) { }
    }
}
