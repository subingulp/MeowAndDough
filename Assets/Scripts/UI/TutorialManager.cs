using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// Bridges the world-space kitchen and the UI drag layer:
    ///  - keeps the dough ball (drag source) and the cutting-board drop zone glued to their world anchors,
    ///    for any Canvas render mode (Overlay / Screen Space Camera / World Space) and any screen size;
    ///  - places the dough on the board (shows the uncooked dough layer);
    ///  - lays out the manager's dialogue card in the bottom-right corner and makes sure the
    ///    tutorial overlays never swallow clicks meant for the kitchen.
    /// </summary>
    public sealed class TutorialManager : MonoBehaviour
    {
        [Header("World anchors")]
        [SerializeField] private Camera worldCamera;
        [Tooltip("Where the dough ball sits in the topping tray.")]
        [SerializeField] private Transform doughSourceAnchor;
        [Tooltip("Centre of the cutting board (PizzaMakeHolder).")]
        [SerializeField] private Transform pizzaHolderAnchor;
        [SerializeField] private ToppingsStation toppingsStation;

        [Header("UI controls")]
        [SerializeField] private Canvas interactionCanvas;
        [SerializeField] private RectTransform doughItemRect;
        [SerializeField] private DoughItemUI doughItem;
        [SerializeField] private RectTransform pizzaHolderRect;
        [SerializeField] private PizzaPlateUI pizzaPlate;
        [Tooltip("Only used when the toppings station has no world dough layer.")]
        [SerializeField] private Sprite doughCircleSprite;
        [SerializeField, Min(16f)] private float doughCircleSize = 96f;

        [Header("Sizes in WORLD units (converted to canvas pixels automatically)")]
        [Tooltip("Size of the drop zone over the cutting board.")]
        [SerializeField] private Vector2 holderWorldSize = new Vector2(1.95f, 1.75f);
        [Tooltip("Extra grab area around the dough ball (world units). Keep it small so it never reaches the neighbouring tray slots.")]
        [SerializeField, Min(0f)] private float doughGrabPaddingWorld = 0.12f;

        [Header("Tutorial dialogue layout")]
        [SerializeField] private bool applyDialogueLayout = true;
        [Tooltip("The manager's dialogue card (ManagerDialogue/DialogueCard).")]
        [SerializeField] private RectTransform dialoguePanel;
        [SerializeField] private Vector2 dialogueAnchorMin = new Vector2(0.70f, 0.15f);
        [SerializeField] private Vector2 dialogueAnchorMax = new Vector2(0.95f, 0.35f);
        [Tooltip("Static tutorial background masks. Their raycastTarget is switched off so clicks reach the kitchen. " +
                 "Do NOT add TutorialInputBlocker here: it is meant to block while the manager talks.")]
        [SerializeField] private Graphic[] tutorialOverlayMask;

        private Image doughCircleInstance;
        private readonly List<Image> toppingIconInstances = new List<Image>();
        private bool tutorialGateActive;
        private bool placementAllowed = true;      // players can use the dough immediately on Day 1

        public bool HasDoughOnHolder { get; private set; }
        public bool CanDragDough => placementAllowed && !HasDoughOnHolder
            && GameManager.Instance != null && GameManager.Instance.CanCook;

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (interactionCanvas == null) interactionCanvas = GetComponentInParent<Canvas>();
            ApplyTutorialLayout();
        }

        private void OnEnable()
        {
            GameEvents.DoughConsumed += ResetDough;
            GameEvents.DayStarted += HandleDayStarted;
        }

        private void OnDisable()
        {
            GameEvents.DoughConsumed -= ResetDough;
            GameEvents.DayStarted -= HandleDayStarted;
        }

        private void Start()
        {
            tutorialGateActive = SaveSystem.TutorialPending && GameManager.Instance != null
                && GameManager.Instance.CurrentDay == 1;
            placementAllowed = true;               // Day 1 starts with dough usable; the manager may lock it during dialogue
            if (doughItem != null) doughItem.RestoreAtSource();
            UpdateDropZone();
            SyncLayout();
        }

        private void LateUpdate() => SyncLayout();

        // ------------------------------------------------------------ public API

        public void SetDoughPlacementAllowed(bool allowed)
        {
            placementAllowed = allowed && !HasDoughOnHolder;
            UpdateDropZone();
        }

        /// <summary>Called by DoughItemUI: the board drop zone only accepts raycasts while the dough is carried.</summary>
        public void SetDoughDragActive(bool active)
        {
            if (pizzaPlate != null) pizzaPlate.SetDoughDragActive(active);
        }

        /// <summary>
        /// Arms the tutorial from the very beginning: the saved "tutorial pending" flag is set and the dough gate
        /// is reset. The manager cat runs the steps when Day 1 starts (GameManager.NewGame does that next).
        /// </summary>
        public void StartTutorial()
        {
            SaveSystem.TutorialPending = true;
            tutorialGateActive = true;
            HasDoughOnHolder = false;
            ClearToppingsOnHolder();
            if (doughItem != null) doughItem.RestoreAtSource();
            SetDoughPlacementAllowed(true);
        }

        public void CompleteTutorial()
        {
            tutorialGateActive = false;
            SetDoughPlacementAllowed(true);
        }

        public bool TryPlaceDough(DoughItemUI draggedItem)
        {
            if (draggedItem == null || toppingsStation == null || !CanDragDough) return false;
            ClearToppingsOnHolder();
            if (!toppingsStation.PrepareDough()) return false;      // shows the uncooked dough layer on the board

            HasDoughOnHolder = true;
            if (doughItem != null) doughItem.MarkPlaced();
            if (!toppingsStation.HasBoardLayers) CreateDoughCircle();   // fallback UI circle
            SetDoughPlacementAllowed(false);
            GameEvents.RaiseDoughPlaced();
            return true;
        }

        public void ShowToppingOnHolder(IngredientData ingredient, int index)
        {
            if (ingredient == null || ingredient.icon == null || !HasDoughOnHolder || pizzaHolderRect == null) return;

            GameObject iconObject = new GameObject("Placed Topping " + ingredient.name, typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(pizzaHolderRect, false);
            RectTransform iconRect = (RectTransform)iconObject.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            float radius = Mathf.Min(pizzaHolderRect.rect.width, pizzaHolderRect.rect.height) * 0.22f;
            float angle = index * 2.39996323f;
            float distance = radius * Mathf.Sqrt((index + 1f) / 6f);
            iconRect.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Min(radius, distance);
            float size = Mathf.Clamp(54f / Mathf.Sqrt(index + 1f), 20f, 54f);
            iconRect.sizeDelta = new Vector2(size, size);

            Image icon = iconObject.GetComponent<Image>();
            icon.sprite = ingredient.icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            toppingIconInstances.Add(icon);
        }

        public void ClearToppingsOnHolder()
        {
            for (int i = 0; i < toppingIconInstances.Count; i++)
                if (toppingIconInstances[i] != null) Destroy(toppingIconInstances[i].gameObject);
            toppingIconInstances.Clear();
        }

        public void SnapDoughToSource()
        {
            if (HasDoughOnHolder || doughItemRect == null || doughSourceAnchor == null) return;
            FollowWorldAnchor(doughItemRect, doughSourceAnchor, true);
        }

        /// <summary>
        /// Converts a screen point into the anchoredPosition of "rect" inside its parent, for every canvas mode.
        /// </summary>
        public static bool TryScreenToAnchored(RectTransform rect, Vector2 screen, Camera eventCamera, Canvas canvas, out Vector2 anchored)
        {
            anchored = Vector2.zero;
            if (rect == null) return false;
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null) return false;

            Camera cam = eventCamera;
            if (cam == null && canvas != null)
            {
                Canvas root = canvas.rootCanvas;
                cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, cam, out Vector2 local)) return false;

            Vector2 anchorCenter = (rect.anchorMin + rect.anchorMax) * 0.5f;
            Vector2 anchorRef = parent.rect.min + Vector2.Scale(parent.rect.size, anchorCenter);
            anchored = local - anchorRef;
            return true;
        }

        // ------------------------------------------------------------ events

        private void HandleDayStarted(int day)
        {
            ResetDough();
            tutorialGateActive = day == 1 && SaveSystem.TutorialPending;
            SetDoughPlacementAllowed(true);        // the manager may lock it again while he talks
        }

        private void ResetDough()
        {
            HasDoughOnHolder = false;
            ClearToppingsOnHolder();
            if (doughCircleInstance != null) Destroy(doughCircleInstance.gameObject);
            doughCircleInstance = null;
            if (doughItem != null) doughItem.RestoreAtSource();
            if (!tutorialGateActive) SetDoughPlacementAllowed(true);
            else UpdateDropZone();
            SnapDoughToSource();
        }

        // ------------------------------------------------------------ dough visuals

        private void CreateDoughCircle()
        {
            if (pizzaHolderRect == null || doughCircleSprite == null) return;
            if (doughCircleInstance != null) Destroy(doughCircleInstance.gameObject);

            GameObject circle = new GameObject("Dough Circle UI", typeof(RectTransform), typeof(Image));
            circle.transform.SetParent(pizzaHolderRect, false);
            RectTransform rect = (RectTransform)circle.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            // Size from the sprite's world size (same scale as the kitchen art) so it matches the holder at any aspect ratio.
            float unitsPerWorld = CanvasUnitsPerWorldUnit();
            Vector2 size = unitsPerWorld > 0f ? (Vector2)doughCircleSprite.bounds.size * unitsPerWorld
                                              : new Vector2(doughCircleSize, doughCircleSize);
            rect.sizeDelta = size;
            doughCircleInstance = circle.GetComponent<Image>();
            doughCircleInstance.sprite = doughCircleSprite;
            doughCircleInstance.preserveAspect = true;
            doughCircleInstance.raycastTarget = false;
        }

        private void UpdateDropZone()
        {
            if (pizzaPlate != null) pizzaPlate.SetDropEnabled(placementAllowed && !HasDoughOnHolder);
        }

        // ------------------------------------------------------------ layout sync (world -> canvas)

        private void SyncLayout()
        {
            float unitsPerWorld = CanvasUnitsPerWorldUnit();

            if (doughItemRect != null && doughItem != null)
            {
                Image img = doughItemRect.GetComponent<Image>();
                if (img != null && img.sprite != null && unitsPerWorld > 0f)
                {
                    Vector2 worldSize = img.sprite.bounds.size;                   // native size in world units
                    doughItemRect.sizeDelta = worldSize * unitsPerWorld;
#if UNITY_2020_1_OR_NEWER
                    float pad = -doughGrabPaddingWorld * unitsPerWorld;            // negative padding = bigger hit area
                    img.raycastPadding = new Vector4(pad, pad, pad, pad);
#endif
                }
            }

            if (pizzaHolderRect != null && unitsPerWorld > 0f)
                pizzaHolderRect.sizeDelta = holderWorldSize * unitsPerWorld;

            FollowWorldAnchor(doughItemRect, doughSourceAnchor, false);
            FollowWorldAnchor(pizzaHolderRect, pizzaHolderAnchor, false);
        }

        private Camera UiCamera()
        {
            if (interactionCanvas == null) return null;
            Canvas root = interactionCanvas.rootCanvas;
            if (root.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return root.worldCamera != null ? root.worldCamera : worldCamera;
        }

        private void FollowWorldAnchor(RectTransform rect, Transform worldAnchor, bool force)
        {
            if (rect == null || worldAnchor == null || worldCamera == null || interactionCanvas == null) return;
            if (!force && rect == doughItemRect && doughItem != null && doughItem.IsDragging) return;

            Vector2 screen = RectTransformUtility.WorldToScreenPoint(worldCamera, worldAnchor.position);
            if (TryScreenToAnchored(rect, screen, UiCamera(), interactionCanvas, out Vector2 anchored))
                rect.anchoredPosition = anchored;
        }

        /// <summary>How many canvas units one world unit covers on screen (works for any canvas mode / resolution).</summary>
        private float CanvasUnitsPerWorldUnit()
        {
            if (worldCamera == null || interactionCanvas == null) return 0f;
            RectTransform canvasRect = interactionCanvas.transform as RectTransform;
            if (canvasRect == null) return 0f;

            Vector3 origin = pizzaHolderAnchor != null ? pizzaHolderAnchor.position : Vector3.zero;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(worldCamera, origin);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(worldCamera, origin + worldCamera.transform.right);
            Camera cam = UiCamera();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, a, cam, out Vector2 la)) return 0f;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, b, cam, out Vector2 lb)) return 0f;
            return Vector2.Distance(la, lb);
        }

        // ------------------------------------------------------------ dialogue layout

        private void ApplyTutorialLayout()
        {
            if (dialoguePanel == null)
            {
                Transform found = transform.Find("ManagerDialogue/DialogueCard");
                if (found != null) dialoguePanel = found as RectTransform;
            }

            if (tutorialOverlayMask != null)
                foreach (Graphic g in tutorialOverlayMask)
                    if (g != null) g.raycastTarget = false;

            if (dialoguePanel == null) return;

            // The full-screen dialogue root must never swallow clicks.
            Graphic rootGraphic = dialoguePanel.parent != null ? dialoguePanel.parent.GetComponent<Graphic>() : null;
            if (rootGraphic != null) rootGraphic.raycastTarget = false;

            if (applyDialogueLayout)
            {
                dialoguePanel.anchorMin = dialogueAnchorMin;
                dialoguePanel.anchorMax = dialogueAnchorMax;
                dialoguePanel.pivot = new Vector2(0.5f, 0.5f);
                dialoguePanel.offsetMin = Vector2.zero;
                dialoguePanel.offsetMax = Vector2.zero;
                dialoguePanel.anchoredPosition = Vector2.zero;
                LayoutDialogueChildren();
            }

            // Everything on the card except the CONTINUE button lets clicks through to the kitchen.
            // includeInactive: true is required - the dialogue is still hidden when this runs, and the plain
            // GetComponentInParent<Button>() skips inactive objects, which used to switch off the button's own Image.
            foreach (Graphic g in dialoguePanel.GetComponentsInChildren<Graphic>(true))
                if (g.GetComponentInParent<Button>(true) == null) g.raycastTarget = false;
        }

        private void LayoutDialogueChildren()
        {
            Transform text = dialoguePanel.Find("DialogueText");
            if (text != null)
            {
                RectTransform r = (RectTransform)text;
                r.anchorMin = new Vector2(0.05f, 0.36f);
                r.anchorMax = new Vector2(0.95f, 0.94f);
                r.offsetMin = Vector2.zero;
                r.offsetMax = Vector2.zero;
                TMP_Text t = text.GetComponent<TMP_Text>();
                if (t != null)
                {
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 14f;
                    t.fontSizeMax = 30f;
                    t.alignment = TextAlignmentOptions.Center;
                }
            }

            Transform button = dialoguePanel.Find("ContinueButton");
            if (button != null)
            {
                RectTransform r = (RectTransform)button;
                r.anchorMin = new Vector2(0.2f, 0.06f);
                r.anchorMax = new Vector2(0.8f, 0.32f);
                r.offsetMin = Vector2.zero;
                r.offsetMax = Vector2.zero;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    RectTransform lr = label.rectTransform;
                    lr.anchorMin = Vector2.zero;
                    lr.anchorMax = Vector2.one;
                    lr.offsetMin = Vector2.zero;
                    lr.offsetMax = Vector2.zero;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 12f;
                    label.fontSizeMax = 28f;
                }
            }
        }

        // ------------------------------------------------------------ builder wiring

        public void Configure(Canvas canvas, Camera camera, Transform sourceAnchor, Transform holderAnchor,
            ToppingsStation toppings, RectTransform sourceRect, DoughItemUI sourceItem,
            RectTransform holderRect, PizzaPlateUI holderDrop, Sprite doughSprite)
        {
            interactionCanvas = canvas;
            worldCamera = camera;
            doughSourceAnchor = sourceAnchor;
            pizzaHolderAnchor = holderAnchor;
            toppingsStation = toppings;
            doughItemRect = sourceRect;
            doughItem = sourceItem;
            pizzaHolderRect = holderRect;
            pizzaPlate = holderDrop;
            doughCircleSprite = doughSprite;
            if (doughItem != null && canvas != null) doughItem.Configure(this, (RectTransform)canvas.transform);
            if (pizzaPlate != null) pizzaPlate.Configure(this);
        }

        /// <summary>Optional extra wiring from the scene builder (dialogue card + overlay masks).</summary>
        public void ConfigureDialogue(RectTransform card, params Graphic[] overlayMasks)
        {
            dialoguePanel = card;
            tutorialOverlayMask = overlayMasks;
            ApplyTutorialLayout();
        }
    }
}
