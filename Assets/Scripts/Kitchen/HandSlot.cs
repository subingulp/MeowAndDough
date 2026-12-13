using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// What the player is carrying (one finished dish). The held dish's icon follows the pointer.
    /// Flow: tap a finished station -> dish is in hand -> tap the Serve tray (or the bin to throw it away).
    /// Drinks can skip the plate: release (after a drag from the juice bar) or click on a customer while
    /// holding a drink and it is served straight to them. The same works for a dish clicked off the serving plate.
    /// </summary>
    public class HandSlot : MonoBehaviour
    {
        public static HandSlot Instance { get; private set; }

        [SerializeField] private SpriteRenderer heldIcon;
        [SerializeField] private Vector2 pointerOffset = new Vector2(0.6f, -0.6f);

        public RecipeData Held { get; private set; }
        public bool IsEmpty => Held == null;
        /// <summary>The held item is burnt: it can't be plated or served, only thrown away by clicking the bin.</summary>
        public bool IsBurnt { get; private set; }

        private CustomerDropZone hovered;
        private bool listening;

        /// <summary>Drinks (juice bar) can be handed to a customer directly, without a plate.</summary>
        public static bool IsDrink(RecipeData dish) => dish != null && dish.cookStation == StationType.JuiceBar;

        /// <summary>The held dish was picked up off the serving plate (it is "plated", so it can be handed over).</summary>
        public bool FromPlate { get; private set; }

        /// <summary>Drinks, and anything taken off the serving plate, can be given to a customer with a click.</summary>
        private bool CanHandOver => Held != null && !IsBurnt && (IsDrink(Held) || FromPlate);

        /// <summary>Picks up a dish from the serving plate.</summary>
        public void SetFromPlate(RecipeData dish)
        {
            Set(dish);
            FromPlate = true;
        }

        private void Awake()
        {
            Instance = this;
            if (heldIcon != null) heldIcon.enabled = false;
        }

        private void Update()
        {
            if (!listening && InputRouter.Instance != null)
            {
                InputRouter.Instance.PointerUp += HandlePointerUp;
                listening = true;
            }
            UpdateHover();
        }

        private void OnDestroy()
        {
            if (listening && InputRouter.Instance != null) InputRouter.Instance.PointerUp -= HandlePointerUp;
        }

        private static bool CanServe => GameManager.Instance != null && GameManager.Instance.IsServiceRunning;

        private void UpdateHover()
        {
            CustomerDropZone zone = null;
            if (CanHandOver && CanServe && InputRouter.Instance != null)
            {
                zone = CustomerDropZone.FindAt(InputRouter.Instance.PointerWorld);
                if (zone != null && !zone.Accepts) zone = null;
            }
            if (zone == hovered) return;
            if (hovered != null) hovered.SetHover(false);
            hovered = zone;
            if (hovered != null) hovered.SetHover(true);
        }

        private void HandlePointerUp(Vector2 world)
        {
            // Anything carried (e.g. picked up from the oven's landing mat with a press) and released on the bin
            // is thrown away: that is the drag-to-trash gesture.
            // (Burnt food is excluded: it is only discarded by an explicit click on the bin.)
            if (Held != null && !IsBurnt && CanServe && TrashBin.IsOver(world) && TrashManager.Instance != null)
            {
                RecipeData thrown = Held;
                if (TrashManager.Instance.TryAddTrash(1)) { Clear(); GameEvents.RaiseFoodDiscarded(thrown); }
                return;
            }

            if (!CanHandOver || !CanServe || OrderManager.Instance == null) return;
            if (InputRouter.Instance != null && InputRouter.Instance.PressStartedOverUI) return;
            CustomerDropZone zone = CustomerDropZone.FindAt(world);
            if (zone == null || !zone.Accepts) return;

            if (OrderManager.Instance.TryServeSingle(zone.Customer, Held)) Clear();
            else
            {
                StartCoroutine(Juice.Shake(zone.transform, 0.25f, 0.1f));   // "I didn't order that"
                GameEvents.RaiseMistakeMade(MistakeKind.WrongOrder);
            }
        }

        public void Set(RecipeData dish)
        {
            Held = dish;
            IsBurnt = false;
            FromPlate = false;
            if (heldIcon == null) return;
            heldIcon.sprite = dish.icon;
            heldIcon.color = Color.white;
            heldIcon.enabled = true;
        }

        /// <summary>Picks up burnt food (shown with the station's burnt sprite, or a charred tint of the dish).</summary>
        public void SetBurnt(RecipeData dish, Sprite burntSprite)
        {
            Held = dish;
            IsBurnt = true;
            FromPlate = false;
            if (heldIcon == null) return;
            heldIcon.sprite = burntSprite != null ? burntSprite : dish.icon;
            heldIcon.color = burntSprite != null ? Color.white : new Color(0.3f, 0.22f, 0.18f);
            heldIcon.enabled = true;
        }

        public void Clear()
        {
            Held = null;
            IsBurnt = false;
            FromPlate = false;
            if (heldIcon != null) heldIcon.enabled = false;
            if (hovered != null) { hovered.SetHover(false); hovered = null; }
        }

        private void LateUpdate()
        {
            if (Held == null || heldIcon == null || InputRouter.Instance == null) return;
            Vector3 p = heldIcon.transform.position;
            Vector2 target = InputRouter.Instance.PointerWorld + pointerOffset;
            heldIcon.transform.position = new Vector3(target.x, target.y, p.z);
        }
    }
}
