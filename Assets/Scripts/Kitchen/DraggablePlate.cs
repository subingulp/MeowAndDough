using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Drag-and-drop serving. Press on the serve tray and drag: the tray visual follows your finger/cursor.
    /// Release over a customer -> OrderManager checks the food. Release over the trash bin -> the food on the plate
    /// is thrown away. A plain click (no drag) with empty hands picks the food up (then click the bin to discard it).
    /// Anything else (or a wrong order) -> the tray glides back home. Uses InputRouter, so mouse and touch behave identically.
    /// Needs a Collider2D on this object and a child "dragVisual" that holds the tray sprites.
    /// </summary>
    [RequireComponent(typeof(ServeTray))]
    public class DraggablePlate : MonoBehaviour
    {
        [Tooltip("The child that actually moves while dragging (the collider stays at home).")]
        [SerializeField] private Transform dragVisual;
        [SerializeField] private float snapBackSeconds = 0.15f;
        [SerializeField] private int sortingBoost = 50;
        [Tooltip("Pointer travel (world units) below which a press + release counts as a click, not a drag.")]
        [SerializeField] private float clickMaxDistance = 0.2f;

        private ServeTray tray;
        private SpriteRenderer[] renderers;
        private bool dragging;
        private Vector3 homeLocalPosition;
        private Vector2 grabOffset;
        private CustomerDropZone hovered;
        private Vector2 pressWorld;

        private void Awake()
        {
            tray = GetComponent<ServeTray>();
            if (dragVisual == null) dragVisual = transform;
            renderers = dragVisual.GetComponentsInChildren<SpriteRenderer>();
            homeLocalPosition = dragVisual.localPosition;
        }

        private void Start()
        {
            InputRouter.Instance.PointerDown += OnPointerDown;
            InputRouter.Instance.PointerUp += OnPointerUp;
        }

        private void OnDestroy()
        {
            if (InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown -= OnPointerDown;
            InputRouter.Instance.PointerUp -= OnPointerUp;
        }

        private static bool CanDrag => GameManager.Instance != null && GameManager.Instance.IsServiceRunning;

        private void OnPointerDown(Vector2 world)
        {
            if (dragging || !CanDrag || tray.Count == 0 || !IsPointerOver(world)) return;

            dragging = true;
            pressWorld = world;
            homeLocalPosition = dragVisual.localPosition;
            grabOffset = (Vector2)dragVisual.position - world;
            foreach (SpriteRenderer r in renderers) r.sortingOrder += sortingBoost;   // draw above everything
        }

        private void Update()
        {
            if (!dragging) return;

            Vector2 pointer = InputRouter.Instance.PointerWorld;
            Vector2 pos = pointer + grabOffset;
            dragVisual.position = new Vector3(pos.x, pos.y, dragVisual.position.z);

            // Highlight the customer under the pointer (only if they can take food).
            CustomerDropZone zone = CustomerDropZone.FindAt(pointer);
            if (zone != null && !zone.Accepts) zone = null;
            if (zone != hovered)
            {
                if (hovered != null) hovered.SetHover(false);
                hovered = zone;
                if (hovered != null) hovered.SetHover(true);
            }
        }

        private void OnPointerUp(Vector2 world)
        {
            if (!dragging) return;
            dragging = false;

            if (hovered != null) { hovered.SetHover(false); hovered = null; }

            bool wasClick = Vector2.Distance(world, pressWorld) < clickMaxDistance;
            CustomerDropZone zone = CustomerDropZone.FindAt(world);
            if (!wasClick && TrashBin.IsOver(world))
            {
                DiscardAll();                                       // dragged onto the bin
            }
            else if (wasClick && HandSlot.Instance != null && HandSlot.Instance.IsEmpty && tray.Count > 0)
            {
                // Clicked the plate: pick the food up (the plate holds one item).
                RecipeData picked = tray.Get(tray.Count - 1);
                tray.RemoveAt(tray.Count - 1);
                tray.PreparePlate();                        // the empty plate stays out, so the dish can go back on it
                HandSlot.Instance.SetFromPlate(picked);     // click a customer to serve it, or the bin to throw it
                GameEvents.RaiseFoodPickedUp(picked);
            }
            else if (zone != null && zone.Accepts)
            {
                bool hadFood = tray != null && tray.Count > 0 && zone.Customer != null && zone.Customer.CanAcceptFood;
                int accepted = OrderManager.Instance.TryServe(zone.Customer, tray);
                if (accepted == 0)
                {
                    StartCoroutine(Juice.Shake(zone.transform, 0.25f, 0.1f));   // "not what I ordered"
                    if (hadFood) GameEvents.RaiseMistakeMade(MistakeKind.WrongOrder);
                }
            }
            StartCoroutine(SnapBack());
        }

        private void DiscardAll()
        {
            TrashManager trash = TrashManager.Instance;
            if (trash == null) return;
            for (int i = tray.Count - 1; i >= 0; i--)
            {
                RecipeData thrown = tray.Get(i);
                if (!trash.TryAddTrash(1)) break;
                tray.RemoveAt(i);
                GameEvents.RaiseFoodDiscarded(thrown);
            }
        }

        private IEnumerator SnapBack()
        {
            Vector3 from = dragVisual.localPosition;
            float t = 0f;
            while (t < snapBackSeconds)
            {
                t += Time.deltaTime;
                dragVisual.localPosition = Vector3.Lerp(from, homeLocalPosition, Mathf.SmoothStep(0f, 1f, t / snapBackSeconds));
                yield return null;
            }
            dragVisual.localPosition = homeLocalPosition;
            foreach (SpriteRenderer r in renderers) r.sortingOrder -= sortingBoost;
        }

        private bool IsPointerOver(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
                if (h.GetComponentInParent<DraggablePlate>() == this) return true;
            return false;
        }

        /// <summary>True if the position is over any serve tray (the swatter uses this so it doesn't swing at the tray).</summary>
        public static bool IsPointerOverAnyPlate(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
                if (h.GetComponentInParent<DraggablePlate>() != null) return true;
            return false;
        }
    }
}
