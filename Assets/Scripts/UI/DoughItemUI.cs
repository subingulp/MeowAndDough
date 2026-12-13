using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// EventSystem drag source for the raw dough ball (Dough_Topping) that sits in the topping tray.
    /// Drag it onto the cutting board (PizzaPlateUI). On a successful drop the ball is hidden and the
    /// uncooked dough circle appears on the board.
    ///
    /// Order of events matters: Unity sends OnDrop to the target BEFORE OnEndDrag to the source.
    /// To make this independent of that order we
    ///   1. turn off blocksRaycasts with a CanvasGroup on drag start, so the drop target can receive OnDrop;
    ///   2. never decide "was it placed?" inside OnEndDrag directly: we wait one frame, then look at
    ///      TutorialManager.HasDoughOnHolder / the MarkPlaced() flag.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class DoughItemUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private TutorialManager tutorialManager;
        [SerializeField] private RectTransform canvasRect;
        [Tooltip("The ball grows a little while it is carried.")]
        [SerializeField, Min(1f)] private float dragScale = 1.5f;

        private Image image;
        private CanvasGroup group;
        private RectTransform rect;
        private Vector3 baseScale = Vector3.one;
        private bool placedDuringDrag;
        private Coroutine finishRoutine;

        public bool IsDragging { get; private set; }

        private void Awake()
        {
            image = GetComponent<Image>();
            rect = (RectTransform)transform;
            baseScale = rect.localScale;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true;
            group.interactable = true;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData == null || tutorialManager == null || !tutorialManager.CanDragDough) return;

            IsDragging = true;
            placedDuringDrag = false;
            if (finishRoutine != null) { StopCoroutine(finishRoutine); finishRoutine = null; }

            group.blocksRaycasts = false;          // lets PizzaPlateUI receive OnDrop under the pointer
            tutorialManager.SetDoughDragActive(true);
            rect.SetAsLastSibling();
            rect.localScale = baseScale * dragScale;
            MoveTo(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            MoveTo(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;

            // Do NOT read "was it placed" right here: OnDrop may not have finished yet.
            if (isActiveAndEnabled) finishRoutine = StartCoroutine(FinishDragNextFrame());
            else FinishDrag();
        }

        private IEnumerator FinishDragNextFrame()
        {
            yield return null;
            finishRoutine = null;
            FinishDrag();
        }

        private void FinishDrag()
        {
            bool placed = placedDuringDrag || (tutorialManager != null && tutorialManager.HasDoughOnHolder);
            IsDragging = false;
            if (tutorialManager != null) tutorialManager.SetDoughDragActive(false);
            placedDuringDrag = false;
            rect.localScale = baseScale;

            if (placed)
            {
                HideAfterPlacement();
                return;
            }

            ShowAtSource();
            if (tutorialManager != null) tutorialManager.SnapDoughToSource();
        }

        /// <summary>Called by TutorialManager when the dough landed on the board.</summary>
        public void MarkPlaced()
        {
            if (!IsDragging) return;
            placedDuringDrag = true;
            HideAfterPlacement();
        }

        /// <summary>Puts the dough ball back in the tray (new pizza / new day).</summary>
        public void RestoreAtSource()
        {
            if (finishRoutine != null) { StopCoroutine(finishRoutine); finishRoutine = null; }
            IsDragging = false;
            placedDuringDrag = false;
            if (tutorialManager != null) tutorialManager.SetDoughDragActive(false);
            if (rect != null) rect.localScale = baseScale;
            ShowAtSource();
        }

        public void Configure(TutorialManager manager, RectTransform canvas)
        {
            tutorialManager = manager;
            canvasRect = canvas;
        }

        private void HideAfterPlacement()
        {
            if (image == null) image = GetComponent<Image>();
            if (group == null) group = GetComponent<CanvasGroup>();
            image.enabled = false;
            if (group != null) group.blocksRaycasts = false;
        }

        private void ShowAtSource()
        {
            if (image == null) image = GetComponent<Image>();
            if (group == null) group = GetComponent<CanvasGroup>();
            image.enabled = true;
            if (group != null) group.blocksRaycasts = true;
        }

        private void MoveTo(PointerEventData eventData)
        {
            if (TutorialManager.TryScreenToAnchored(rect, eventData.position, eventData.pressEventCamera,
                    canvasRect != null ? canvasRect.GetComponentInParent<Canvas>() : null, out Vector2 anchored))
                rect.anchoredPosition = anchored;
        }
    }
}
