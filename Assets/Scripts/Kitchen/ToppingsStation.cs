using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// The toppings tray + prep holder (cutting board below the tray).
    ///  1. Drag the raw dough ball onto the prep holder (DoughItemUI -> TutorialManager -> PrepareDough).
    ///  2. Drag toppings from the tray slots onto the dough base (ToppingBowl -> AddIngredient). Each topping TYPE
    ///     can be added once; any number of different types is allowed. Each type has its own layer/spot on the pizza.
    ///  3. Drag the prepared pizza itself and drop it on the oven. The oven keeps the recipe + topping snapshot.
    ///     If the oven is busy, the pizza is not a known recipe, or the drop misses, the pizza stays on the board.
    /// Tapping the preview pill throws the chosen toppings away (+1 trash). Dragging the pizza (or bare dough)
    /// onto the trash bin throws the whole thing away (+1 trash).
    /// </summary>
    public class ToppingsStation : MonoBehaviour, ITappable
    {
        [SerializeField] private List<RecipeData> pizzaRecipes = new List<RecipeData>();
        [Tooltip("Small sprites that preview the toppings chosen so far (fill left to right).")]
        [SerializeField] private SpriteRenderer[] previewSlots;

        [Header("Pizza art (layer view on the prep holder)")]
        [Tooltip("Layers drawn on the prep holder: uncooked dough, sauce, cheese, toppings. Its transform is moved while the pizza is dragged.")]
        [SerializeField] private PizzaLayerView boardPizza;
        [Tooltip("Optional Collider2D where dragged toppings are accepted (should match the dough base).")]
        [SerializeField] private Collider2D boardDropArea;
        [Tooltip("Centre of the dough base on the prep holder.")]
        [SerializeField] private Transform boardCenter;
        [Tooltip("Size (world units) of the dough base: toppings and pizza drags only count inside this box.")]
        [SerializeField] private Vector2 boardWorldSize = new Vector2(1.55f, 1.5f);
        [Tooltip("Oven collider the prepared pizza must be dropped on.")]
        [SerializeField] private Collider2D ovenDropArea;
        [Tooltip("Extra world units below the oven collider that still count as 'in the oven' (the knob panel). " +
                 "Keep it smaller than the gap to the landing mat under the oven.")]
        [SerializeField, Min(0f)] private float ovenDropExtraBelow = 0.6f;
        [SerializeField] private float fallbackDropRadius = 0.75f;
        [Tooltip("How far (world units) the pizza must be dragged before a release counts as a drop.")]
        [SerializeField, Min(0f)] private float minDragDistance = 0.25f;

        private readonly List<IngredientData> selected = new List<IngredientData>();
        private bool doughReady;
        private bool draggingPizza;
        private Vector2 dragStartPointer;
        private Vector3 boardPizzaHome;
        private bool listeningForPointer;

        public bool DoughReady => doughReady;
        public bool HasBoardLayers => boardPizza != null && boardPizza.HasLayerRenderers;
        public int SelectedCount => selected.Count;
        public bool IsDraggingPizza => draggingPizza;

        private static bool CanCookNow => GameManager.Instance != null && GameManager.Instance.CanCook;

        private void Awake()
        {
            if (boardPizza != null) boardPizzaHome = boardPizza.transform.localPosition;
        }

        private void OnEnable() => GameEvents.DayStarted += HandleDayStarted;

        private void Start()
        {
            ApplyDoughVisual();
            SubscribePointer();
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            UnsubscribePointer();
            CancelPizzaDrag();
        }

        private void Update()
        {
            if (!listeningForPointer) SubscribePointer();

            if (draggingPizza)
            {
                if (!CanCookNow || InputRouter.Instance == null) { CancelPizzaDrag(); return; }
                MovePizzaWithPointer(InputRouter.Instance.PointerWorld);
            }
        }

        private void SubscribePointer()
        {
            if (listeningForPointer || InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown += HandlePointerDown;
            InputRouter.Instance.PointerUp += HandlePointerUp;
            listeningForPointer = true;
        }

        private void UnsubscribePointer()
        {
            if (!listeningForPointer) return;
            if (InputRouter.Instance != null)
            {
                InputRouter.Instance.PointerDown -= HandlePointerDown;
                InputRouter.Instance.PointerUp -= HandlePointerUp;
            }
            listeningForPointer = false;
        }

        // ------------------------------------------------------------ dough

        /// <summary>Called when raw dough is dropped on the board. Shows the uncooked dough layer.</summary>
        public bool PrepareDough()
        {
            if (!CanCookNow || doughReady) return false;
            doughReady = true;
            ApplyDoughVisual();
            return true;
        }

        /// <summary>Explicit hook: show / hide the dough base on the cutting board.</summary>
        public void SetDoughBaseVisible(bool visible)
        {
            if (boardPizza == null) return;
            if (visible) boardPizza.ShowDough();
            else boardPizza.ClearAll();
        }

        private void ApplyDoughVisual()
        {
            if (boardPizza == null) return;
            if (doughReady) boardPizza.ShowDough();
            else boardPizza.ClearAll();
        }

        // ------------------------------------------------------------ toppings

        /// <summary>True if the world position is over the dough base on the prep holder.</summary>
        public bool IsOverBoard(Vector2 world)
        {
            if (boardDropArea != null) return boardDropArea.OverlapPoint(world);
            if (boardCenter != null)
            {
                Vector2 local = (Vector2)boardCenter.position - world;
                return Mathf.Abs(local.x) <= boardWorldSize.x * 0.5f
                    && Mathf.Abs(local.y) <= boardWorldSize.y * 0.5f;
            }
            if (boardPizza != null)
            {
                Vector2 center = boardPizza.transform.position;
                return Vector2.Distance(center, world) <= fallbackDropRadius;
            }
            return false;
        }

        public bool AddIngredient(IngredientData ingredient)
        {
            if (ingredient == null || !CanCookNow || draggingPizza) return false;
            if (!doughReady)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));
                return false;
            }

            // Same TYPE of topping can only be added once. Different toppings have no limit.
            bool duplicate = selected.Exists(item => item != null && (item == ingredient || item.name == ingredient.name));
            if (duplicate)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));
                return false;
            }

            selected.Add(ingredient);
            if (boardPizza != null) boardPizza.AddTopping(ingredient);
            else
            {
                TutorialManager tutorial = FindObjectOfType<TutorialManager>();
                if (tutorial != null) tutorial.ShowToppingOnHolder(ingredient, selected.Count - 1);
            }
            RefreshPreview();
            return true;
        }

        // ------------------------------------------------------------ oven

        /// <summary>
        /// Hands the prepared pizza to the oven. Returns true only after the oven accepted it; in every other case
        /// (nothing prepared, unknown recipe, oven busy) the pizza and its toppings stay on the board untouched.
        /// </summary>
        public bool TrySendToOven(CookingStation oven)
        {
            if (oven == null || !doughReady || selected.Count == 0)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));
                return false;
            }

            RecipeData match = pizzaRecipes.Find(r => r != null && r.Matches(selected));
            if (match == null || !oven.CanAccept(match))
            {
                // Unknown combination or oven busy: keep the pizza so the player can fix it or try again,
                // and say why on the oven's label so the refusal is not silent.
                oven.ShowNotice(match == null ? "없는 레시피예요" : "오븐 사용 중");
                if (match == null) GameEvents.RaiseMistakeMade(MistakeKind.WrongToppings);
                StartCoroutine(Juice.Shake(oven.transform, 0.2f, 0.06f));                return false;
            }

            if (!oven.TryLoad(match, selected)) return false;    // the oven copies the topping snapshot

            ClearBoard();
            GameEvents.RaiseDoughConsumed();
            return true;
        }

        private void HandlePointerDown(Vector2 world)
        {
            if (draggingPizza || !CanCookNow || !doughReady || !IsOverBoard(world)) return;   // dough alone can go to the bin
            draggingPizza = true;
            dragStartPointer = world;
            if (boardPizza != null) boardPizzaHome = boardPizza.transform.localPosition;
        }

        private void HandlePointerUp(Vector2 world)
        {
            if (!draggingPizza) return;
            bool movedEnough = Vector2.Distance(world, dragStartPointer) >= minDragDistance;
            bool overOven = IsOverOven(world);
            CancelPizzaDrag();                                      // pizza snaps back to the board first

            if (CanCookNow && movedEnough && TrashBin.IsOver(world))
            {
                // Dropped on the bin: the dough (and its toppings) is thrown away at any stage.
                if (TrashManager.Instance != null && TrashManager.Instance.TryAddTrash(1))
                {
                    ClearBoard();
                    GameEvents.RaiseDoughConsumed();        // the dough tray hands out a fresh dough
                    GameEvents.RaiseFoodDiscarded(null);
                }
                return;
            }
            if (!CanCookNow || !movedEnough || !overOven || selected.Count == 0) return;   // a tap or a miss never touches the pizza
            CookingStation oven = ovenDropArea.GetComponentInParent<CookingStation>();
            if (oven != null) TrySendToOven(oven);
        }

        /// <summary>The oven collider, plus its knob panel just below it (dropping "on the oven front" also counts).</summary>
        private bool IsOverOven(Vector2 world)
        {
            if (ovenDropArea == null) return false;
            if (ovenDropArea.OverlapPoint(world)) return true;
            Bounds b = ovenDropArea.bounds;
            return world.x >= b.min.x && world.x <= b.max.x
                && world.y <= b.min.y && world.y >= b.min.y - ovenDropExtraBelow;
        }

        private void MovePizzaWithPointer(Vector2 pointer)
        {
            if (boardPizza == null) return;
            Transform t = boardPizza.transform;
            Vector3 home = t.parent != null ? t.parent.TransformPoint(boardPizzaHome) : boardPizzaHome;
            Vector2 delta = pointer - dragStartPointer;
            t.position = new Vector3(home.x + delta.x, home.y + delta.y, home.z);
        }

        private void CancelPizzaDrag()
        {
            draggingPizza = false;
            if (boardPizza != null) boardPizza.transform.localPosition = boardPizzaHome;
        }

        /// <summary>Tapping the preview area clears selected toppings (counts as 1 wasted food).</summary>
        public void OnTap()
        {
            if (!CanCookNow || selected.Count == 0 || draggingPizza) return;
            if (TrashManager.Instance != null && TrashManager.Instance.TryAddTrash(1)) ClearToppings();
        }

        // ------------------------------------------------------------ helpers

        private void ClearToppings()
        {
            selected.Clear();
            if (boardPizza != null) boardPizza.ClearToppings();
            TutorialManager tutorial = FindObjectOfType<TutorialManager>();
            if (tutorial != null) tutorial.ClearToppingsOnHolder();
            RefreshPreview();
        }

        private void ClearBoard()
        {
            selected.Clear();
            doughReady = false;
            if (boardPizza != null) boardPizza.ClearAll();
            TutorialManager tutorial = FindObjectOfType<TutorialManager>();
            if (tutorial != null) tutorial.ClearToppingsOnHolder();
            RefreshPreview();
        }

        private void HandleDayStarted(int day)
        {
            CancelPizzaDrag();
            ClearBoard();
        }

        private void RefreshPreview()
        {
            if (previewSlots == null) return;
            for (int i = 0; i < previewSlots.Length; i++)
            {
                if (previewSlots[i] == null) continue;
                bool used = i < selected.Count;
                previewSlots[i].enabled = used;
                if (used) previewSlots[i].sprite = selected[i].icon;
            }
        }
    }
}
