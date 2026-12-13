using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// Transparent EventSystem drop zone aligned with the cutting board (PizzaMakeHolder) in world space.
    /// It only accepts the raw dough ball; the TutorialManager then shows the uncooked dough on the board.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class PizzaPlateUI : MonoBehaviour, IDropHandler
    {
        [SerializeField] private TutorialManager tutorialManager;

        private Image hitImage;
        private bool dropEnabled = true;
        private bool doughDragActive;

        private void Awake()
        {
            hitImage = GetComponent<Image>();
            hitImage.color = new Color(1f, 1f, 1f, 0f);   // invisible; raycastable only while the dough is carried
            ApplyRaycast();
        }

        /// <summary>The drop zone only catches the pointer while the dough ball is being dragged,
        /// so it never steals taps or topping drags from the kitchen underneath.</summary>
        public void SetDoughDragActive(bool active)
        {
            doughDragActive = active;
            ApplyRaycast();
        }

        private void ApplyRaycast()
        {
            if (hitImage == null) hitImage = GetComponent<Image>();
            if (hitImage != null) hitImage.raycastTarget = dropEnabled && doughDragActive;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (tutorialManager == null || !dropEnabled || eventData == null || eventData.pointerDrag == null) return;

            DoughItemUI dough = eventData.pointerDrag.GetComponent<DoughItemUI>();
            if (dough == null) dough = eventData.pointerDrag.GetComponentInParent<DoughItemUI>();
            if (dough != null && dough.IsDragging) tutorialManager.TryPlaceDough(dough);
        }

        public void SetDropEnabled(bool enabled)
        {
            dropEnabled = enabled;
            ApplyRaycast();
        }

        public void Configure(TutorialManager manager) => tutorialManager = manager;
    }
}
