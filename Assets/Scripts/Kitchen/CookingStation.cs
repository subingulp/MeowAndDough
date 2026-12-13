using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    public enum StationState { Empty, Cooking, Done, Burnt }

    /// <summary>
    /// A timed station: Juice Bar, Fry pan or Oven.
    ///   Juice Bar / Fry : set "autoRecipe". Tap when empty -> starts cooking that recipe.
    ///   Oven            : set "toppingsSource". A prepared pizza is DRAGGED from the board and dropped on the oven
    ///                     (ToppingsStation -> TryLoad). Tapping the oven never loads a pizza.
    /// Cooking -> Done (tap to pick up) -> Burnt if left too long (tap to throw into the bin).
    /// Timers freeze while the game is paused or during the fly event (stations are locked then).
    ///
    /// Finished food always STAYS in its station showing "완성!" until the player clicks it; left there longer than
    /// the recipe's burn time it burns ("탔어요!") and a click puts the burnt food in the hand (only the bin takes it).
    /// Oven landing holder ("outputHolder"): clicking the oven moves the finished pizza onto the landing mat below
    /// (capacity 1); clicking the mat picks it up. Food on the mat never burns. Nothing is ever deleted silently.
    ///
    /// Art: each state can show its own layer from your kitchen art
    ///   Juice : Cup (idle) -> Cup + Orange Drink (mixing) -> Completed Drink (ready)
    ///   Fry   : Plate (idle) -> Plate + Boiling Onion in the pan -> Plate + Cooked Onion
    ///   Oven  : (nothing) -> (hidden inside) -> cooked pizza layers on the landing mat
    /// </summary>
    public class CookingStation : MonoBehaviour, ITappable
    {
        [Header("Setup")]
        [Tooltip("Recipe started by tapping an empty station (Juice Bar, Fry). Leave empty for the oven.")]
        [SerializeField] private RecipeData autoRecipe;
        [Tooltip("Oven only: the toppings tray that supplies the pizza.")]
        [SerializeField] private ToppingsStation toppingsSource;
        [Tooltip("Oven only: landing holder (green mat below the oven). Baked pizzas are placed here, centred. " +
                 "Give it a Collider2D so the player can tap it to pick the pizza up.")]
        [SerializeField] private Transform outputHolder;

        [Header("Visuals")]
        [Tooltip("Main layer of the station (cup, plate ...). For the oven: the dish shown on the landing holder.")]
        [SerializeField] private SpriteRenderer dishRenderer;
        [Tooltip("Shown in the dish renderer while the station is EMPTY (empty cup, empty plate).")]
        [SerializeField] private Sprite emptySprite;
        [Tooltip("Optional: dish renderer sprite while cooking. Empty = keep the idle sprite.")]
        [SerializeField] private Sprite cookingSprite;
        [Tooltip("Optional: dish renderer sprite when done. Empty = the recipe icon.")]
        [SerializeField] private Sprite doneSprite;
        [Tooltip("Optional second layer (boiling onion in the pan, juice in the cup).")]
        [SerializeField] private SpriteRenderer overlayRenderer;
        [SerializeField] private Sprite overlayCookingSprite;
        [SerializeField] private Sprite overlayDoneSprite;
        [Tooltip("Tick to place the overlay at a different spot per state (e.g. onion IN the pan while frying, rings ON the plate when done).")]
        [SerializeField] private bool overrideOverlayPositions;
        [Tooltip("Station-local position of the overlay while cooking.")]
        [SerializeField] private Vector2 overlayCookingPosition;
        [Tooltip("Station-local position of the overlay when done.")]
        [SerializeField] private Vector2 overlayDonePosition;
        [Tooltip("Oven only: cooked pizza layers shown on the landing holder when the bake is done.")]
        [SerializeField] private PizzaLayerView donePizzaView;
        [Tooltip("Shows RecipeData.bakedSprite (the finished pizza art) on the landing mat. Must draw above the mat " +
                 "and the holder peel. When the recipe has no baked sprite the layer view above is used instead.")]
        [SerializeField] private SpriteRenderer bakedPizzaRenderer;
        [Tooltip("Optional: separate renderer for the burnt sprite. Empty = use the dish renderer.")]
        [SerializeField] private SpriteRenderer burntRenderer;
        [SerializeField] private Sprite burntSprite;
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private string timerPrefix = "굽는 중";
        private string noticeText;          // short-lived message shown on timerLabel (see ShowNotice)
        private float noticeUntil;
        [SerializeField] private Image progressFill;
        [Tooltip("World-space bar (sprite with its pivot on the LEFT). Its X scale is set from 0 to Full Width.")]
        [SerializeField] private Transform progressBar;
        [Tooltip("Optional: the empty track behind the world-space bar (only shown while cooking).")]
        [SerializeField] private GameObject progressTrack;
        [SerializeField] private float progressBarFullWidth = 1f;
        [Header("Output mat (pan)")]
        [Tooltip("Pan / fryer: finished food stays IN the pan ('완성!', burns if left too long). Clicking the pan moves it " +
                 "onto the plate on the mat below (the dish renderer, drawn at Overlay Done Position); food on that plate " +
                 "never burns, and clicking the plate picks it up.")]
        [SerializeField] private bool useOutputMat;

        /// <summary>State of the cooking chamber (pan, cup, oven).</summary>
        public StationState State { get; private set; } = StationState.Empty;
        /// <summary>What is cooking / done / burnt in the chamber (null when empty).</summary>
        public RecipeData CurrentRecipe => current;

        private RecipeData current;
        private float timer;
        private float currentCookDuration;      // cook time actually used (after the Faster Prep upgrade)
        private readonly List<IngredientData> currentToppings = new List<IngredientData>();
        public IReadOnlyList<IngredientData> CurrentToppings => currentToppings;

        // ---- landing holder (oven only) ----
        private RecipeData holderRecipe;
        private StationState holderState = StationState.Empty;      // Empty, Done or Burnt
        private float holderTimer;
        private readonly List<IngredientData> holderToppings = new List<IngredientData>();

        // ---- drag a pizza out of the oven chamber onto the bin (oven only) ----
        private bool trashDragging, listeningForPointer;
        private Vector2 trashDragStart;
        private SpriteRenderer trashGhost;
        private const float TrashDragMinDistance = 0.25f;

        private bool HasOutputHolder => outputHolder != null;

        // ---- pan output mat (see useOutputMat) ----
        private RecipeData matRecipe;
        private SpriteRenderer matItemRenderer;
        private bool HasOutputMat => useOutputMat && !HasOutputHolder && dishRenderer != null;
        /// <summary>Finished food is waiting on the pan's plate.</summary>
        public bool OutputMatOccupied => matRecipe != null;
        public bool OutputHolderOccupied => HasOutputHolder && holderState != StationState.Empty;
        public IReadOnlyList<IngredientData> OutputHolderToppings => holderToppings;

        private void Awake()
        {
            EnsureOverlayRenderer();
        }

        private static bool CanCookNow => GameManager.Instance != null && GameManager.Instance.CanCook;

        private void OnEnable() => GameEvents.DayStarted += HandleDayStarted;
        private void OnDisable() => GameEvents.DayStarted -= HandleDayStarted;

        private void Start() => RefreshVisuals();

        private void Update()
        {
            if (!listeningForPointer && HasOutputHolder && InputRouter.Instance != null)
            {
                InputRouter.Instance.PointerDown += HandlePointerDown;
                InputRouter.Instance.PointerUp += HandlePointerUp;
                listeningForPointer = true;
            }
            UpdateTrashDrag();

            if (noticeText != null && Time.time >= noticeUntil)
            {
                noticeText = null;
                RefreshTimer();
            }

            if (!CanCookNow) return;

            if (State == StationState.Cooking && current != null)
            {
                timer -= Time.deltaTime;
                RefreshVisuals();
                if (timer <= 0f) FinishCooking();
            }
            else if (State == StationState.Done && current != null && current.burnTime > 0f && !SaveSystem.TutorialPending)
            {
                // Finished food waits INSIDE the station ("완성!") until the player takes it out. Left there longer
                // than its burn time (cook time + burn time in total) it burns. (Never during the tutorial.)
                timer -= Time.deltaTime;
                if (timer <= 0f) Burn();
            }

        }

        /// <summary>Used by the toppings tray to put a pizza in the oven.</summary>
        public bool TryLoad(RecipeData recipe) => TryLoad(recipe, null);

        /// <summary>
        /// Loads a recipe plus a snapshot of its toppings. Returns false (and changes nothing) when the chamber is busy,
        /// the recipe is missing or cooking is locked, so the caller can keep its pizza.
        /// </summary>
        public bool TryLoad(RecipeData recipe, IReadOnlyList<IngredientData> toppings)
        {
            if (!CanAccept(recipe)) return false;
            currentToppings.Clear();
            if (toppings != null)
                for (int i = 0; i < toppings.Count; i++)
                    if (toppings[i] != null) currentToppings.Add(toppings[i]);
            Begin(recipe);
            return true;
        }

        public bool CanAccept(RecipeData recipe) => recipe != null && State == StationState.Empty && CanCookNow;

        public void OnTap()
        {
            if (!CanCookNow) return;   // locked during flies / pause / title

            if (HasOutputHolder)
            {
                // Oven: a click on the oven itself takes the finished (or burnt) pizza out; a click on the
                // landing mat picks up what is lying there. An empty mat also lets the oven's pizza out.
                bool onChamber = InputRouter.Instance != null && IsOverChamber(InputRouter.Instance.PointerWorld);
                bool chamberReady = current != null && (State == StationState.Done || State == StationState.Burnt);
                if (chamberReady && (onChamber || holderState == StationState.Empty)) TapOvenChamber();
                else TapOutputHolder();
                return;
            }

            if (HasOutputMat && TapPanOrMat()) return;

            switch (State)
            {
                case StationState.Empty:
                    // Juice / fry start on tap. A station fed by the toppings tray only loads by drag & drop.
                    if (autoRecipe != null) Begin(autoRecipe);
                    else StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));
                    break;

                case StationState.Done:
                    if (current == null) { Clear(); break; }
                    if (HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                    {
                        GameEvents.RaiseFoodPickedUp(current);
                        HandSlot.Instance.Set(current);
                        Clear();
                    }
                    else StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));   // hands are full
                    break;

                case StationState.Burnt:
                    // Burnt food never vanishes on a click: it goes into the hand and only the bin takes it.
                    if (HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                    {
                        HandSlot.Instance.SetBurnt(current, burntSprite);
                        Clear();
                    }
                    else StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));   // hands are full
                    break;
            }
        }

        /// <summary>
        /// Pan with an output mat. Returns true when the click was handled here:
        ///   click on the plate with food on it -> food goes to the hand;
        ///   click on the pan when it is done   -> food moves onto the plate (if the plate is free).
        /// Everything else (start cooking, burnt food to the hand) is handled by the normal switch.
        /// </summary>
        private bool TapPanOrMat()
        {
            bool onMat = InputRouter.Instance != null && IsOverMat(InputRouter.Instance.PointerWorld);
            if (matRecipe != null && (onMat || State != StationState.Done))
            {
                if (HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                {
                    RecipeData picked = matRecipe;
                    matRecipe = null;
                    GameEvents.RaiseFoodPickedUp(picked);
                    HandSlot.Instance.Set(picked);
                    RefreshVisuals();
                }
                else StartCoroutine(Juice.Shake(dishRenderer.transform, 0.2f, 0.06f));   // hands are full
                return true;
            }
            if (State == StationState.Done && current != null)
            {
                if (matRecipe != null)
                {
                    ShowNotice("접시를 먼저 비워요");
                    StartCoroutine(Juice.Shake(dishRenderer.transform, 0.2f, 0.06f));
                    return true;
                }
                matRecipe = current;
                Clear();                                    // the pan is free to cook again
                StartCoroutine(Juice.Pop(dishRenderer.transform, 1.08f, 0.16f));
                return true;
            }
            return false;
        }

        private bool IsOverMat(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
                if (h.transform == dishRenderer.transform || h.transform.IsChildOf(dishRenderer.transform)) return true;
            return false;
        }

        /// <summary>Oven chamber click: finished pizza -> landing mat; burnt pizza -> the player's hand.</summary>
        private void TapOvenChamber()
        {
            if (State == StationState.Burnt)
            {
                if (HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                {
                    HandSlot.Instance.SetBurnt(current, burntSprite);
                    Clear();
                }
                else StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));   // hands are full
                return;
            }
            if (holderState != StationState.Empty)
            {
                ShowNotice("매트를 먼저 비워요");                           // the mat holds one pizza
                StartCoroutine(Juice.Shake(outputHolder, 0.2f, 0.06f));
                return;
            }
            MoveCurrentToHolder();
        }

        private void TapOutputHolder()
        {
            Transform feedback = outputHolder != null ? outputHolder : transform;
            switch (holderState)
            {
                case StationState.Done:
                    if (holderRecipe != null && HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                    {
                        RecipeData picked = holderRecipe;
                        GameEvents.RaiseFoodPickedUp(picked);
                        HandSlot.Instance.Set(picked);
                        ClearHolder();
                    }
                    else StartCoroutine(Juice.Shake(feedback, 0.2f, 0.06f));    // hands are full
                    break;

                case StationState.Burnt:
                    if (HandSlot.Instance != null && HandSlot.Instance.IsEmpty)
                    {
                        HandSlot.Instance.SetBurnt(holderRecipe, burntSprite);
                        ClearHolder();
                    }
                    else StartCoroutine(Juice.Shake(feedback, 0.2f, 0.06f));
                    break;

                default:
                    // Nothing to pick up. Pizzas go IN by dragging them from the board, never by tapping.
                    StartCoroutine(Juice.Shake(transform, 0.2f, 0.06f));
                    break;
            }
        }

        private void Begin(RecipeData recipe)
        {
            current = recipe;
            currentCookDuration = recipe.cookTime * CookTimeMultiplier(recipe);
            timer = currentCookDuration;
            State = StationState.Cooking;
            GameEvents.RaiseCookingStarted(recipe);
            RefreshVisuals();
        }

        private void FinishCooking()
        {
            State = StationState.Done;
            timer = current.burnTime;
            GameEvents.RaiseFoodReady(current);

            // The dish stays in the station (oven, juice bar, pan) until the player clicks it out.
            RefreshVisuals();
            StartCoroutine(Juice.Pop(transform, 1.1f, 0.2f));
        }

        /// <summary>Moves the finished pizza (recipe + toppings) from the oven chamber onto the landing holder.</summary>
        private void MoveCurrentToHolder()
        {
            if (current == null) return;
            holderRecipe = current;
            holderToppings.Clear();
            holderToppings.AddRange(currentToppings);
            holderState = StationState.Done;      // food on the mat never burns
            holderTimer = 0f;

            current = null;
            currentToppings.Clear();
            State = StationState.Empty;

            RebuildHolderPizza();
            RefreshVisuals();
            StartCoroutine(Juice.Pop(outputHolder, 1.08f, 0.16f));
        }

        /// <summary>The "Faster Prep & Baking" upgrade shortens the onion fryer and the oven (not the juice bar).</summary>
        private static float CookTimeMultiplier(RecipeData recipe)
        {
            if (recipe == null || (recipe.cookStation != StationType.Bake && recipe.cookStation != StationType.Fry)) return 1f;
            return ShopManager.Instance != null ? ShopManager.Instance.CookTimeMultiplier : 1f;
        }

        private void RebuildHolderPizza()
        {
            // Finished-pizza art (one sprite per recipe) wins over the layered build-up.
            bool useBakedSprite = bakedPizzaRenderer != null && holderState == StationState.Done
                                  && holderRecipe != null && holderRecipe.bakedSprite != null;
            if (bakedPizzaRenderer != null)
            {
                bakedPizzaRenderer.enabled = useBakedSprite;
                if (useBakedSprite) { bakedPizzaRenderer.sprite = holderRecipe.bakedSprite; bakedPizzaRenderer.color = Color.white; }
            }

            if (donePizzaView == null) return;
            donePizzaView.ClearAll();
            if (holderState == StationState.Empty || useBakedSprite) return;
            donePizzaView.ShowDough();
            foreach (IngredientData ingredient in holderToppings) donePizzaView.AddTopping(ingredient);
            donePizzaView.SetCooked(true);
        }

        private void Burn()
        {
            State = StationState.Burnt;
            GameEvents.RaiseFoodBurnt();
            GameEvents.RaiseMistakeMade(MistakeKind.BurntFood);
            RefreshVisuals();
        }

        private void BurnHolder()
        {
            holderState = StationState.Burnt;
            GameEvents.RaiseFoodBurnt();
            GameEvents.RaiseMistakeMade(MistakeKind.BurntFood);
            if (bakedPizzaRenderer != null) bakedPizzaRenderer.enabled = false;   // the burnt sprite replaces it
            RefreshVisuals();
        }

        // ------------------------------------------------------------ drag to trash (oven chamber)

        private void OnDestroy()
        {
            if (!listeningForPointer || InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown -= HandlePointerDown;
            InputRouter.Instance.PointerUp -= HandlePointerUp;
        }

        private bool ChamberHasPizza => current != null && State != StationState.Empty && State != StationState.Burnt;

        /// <summary>True when the press is on the oven itself (not on its landing mat, which has its own tap).</summary>
        private bool IsOverChamber(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
            {
                if (h.GetComponentInParent<CookingStation>() != this) continue;
                if (outputHolder != null && h.transform.IsChildOf(outputHolder)) continue;
                return true;
            }
            return false;
        }

        private void HandlePointerDown(Vector2 world)
        {
            if (trashDragging || !CanCookNow || !ChamberHasPizza || !IsOverChamber(world)) return;
            trashDragging = true;
            trashDragStart = world;
        }

        private void UpdateTrashDrag()
        {
            if (!trashDragging) return;
            if (!CanCookNow || !ChamberHasPizza || InputRouter.Instance == null) { EndTrashDrag(); return; }
            Vector2 p = InputRouter.Instance.PointerWorld;
            bool moved = Vector2.Distance(p, trashDragStart) >= TrashDragMinDistance;
            if (!moved) { if (trashGhost != null) trashGhost.enabled = false; return; }

            if (trashGhost == null)
            {
                GameObject g = new GameObject("TrashDragGhost");
                trashGhost = g.AddComponent<SpriteRenderer>();
                trashGhost.sortingOrder = 60;
            }
            trashGhost.sprite = current.bakedSprite != null ? current.bakedSprite : current.icon;
            trashGhost.color = new Color(1f, 1f, 1f, 0.85f);
            trashGhost.enabled = true;
            trashGhost.transform.position = new Vector3(p.x, p.y, 0f);
        }

        private void HandlePointerUp(Vector2 world)
        {
            if (!trashDragging) return;
            bool moved = Vector2.Distance(world, trashDragStart) >= TrashDragMinDistance;
            EndTrashDrag();
            if (!moved || !CanCookNow || !ChamberHasPizza || !TrashBin.IsOver(world)) return;
            if (TrashManager.Instance != null && TrashManager.Instance.TryAddTrash(1))     // thrown away mid-bake
            {
                RecipeData thrown = current;
                Clear();
                GameEvents.RaiseFoodDiscarded(thrown);
            }
        }

        private void EndTrashDrag()
        {
            trashDragging = false;
            if (trashGhost != null) trashGhost.enabled = false;
        }

        private void Clear()
        {
            State = StationState.Empty;
            current = null;
            currentToppings.Clear();
            RefreshVisuals();
        }

        private void ClearHolder()
        {
            holderRecipe = null;
            holderState = StationState.Empty;
            holderTimer = 0f;
            holderToppings.Clear();
            RebuildHolderPizza();
            RefreshVisuals();
        }

        private void HandleDayStarted(int day)
        {
            matRecipe = null;
            holderRecipe = null;
            holderState = StationState.Empty;
            holderToppings.Clear();
            RebuildHolderPizza();
            Clear();
        }

        // ------------------------------------------------------------ visuals

        private void RefreshVisuals()
        {
            if (HasOutputHolder) RefreshHolderDish();
            else RefreshDish();
            RefreshOverlay();
            RefreshMatItem();
            RefreshOvenPizza();
            RefreshTimer();
            RefreshProgress();
        }

        /// <summary>Oven with a landing holder: the dish renderer sits on the mat and shows what is on it.</summary>
        private void RefreshHolderDish()
        {
            bool separateBurnt = burntRenderer != null && burntRenderer != dishRenderer;
            bool burnt = holderState == StationState.Burnt && burntSprite != null;
            if (separateBurnt)
            {
                burntRenderer.enabled = burnt;
                if (burnt) { burntRenderer.sprite = burntSprite; burntRenderer.color = Color.white; }
            }
            if (dishRenderer == null) return;

            if (burnt && !separateBurnt) Show(dishRenderer, burntSprite, Color.white);
            else if (holderState == StationState.Done && donePizzaView == null && holderRecipe != null && holderRecipe.icon != null)
                Show(dishRenderer, holderRecipe.icon, Color.white);          // fallback when no layer view exists
            else if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
            else dishRenderer.enabled = false;
        }

        private static void Show(SpriteRenderer r, Sprite s, Color c)
        {
            r.enabled = true;
            r.sprite = s;
            r.color = c;
        }

        private void RefreshDish()
        {
            // Burnt food can have its own renderer so the idle layer can keep showing.
            bool separateBurnt = burntRenderer != null && burntRenderer != dishRenderer;
            if (separateBurnt)
            {
                bool showBurnt = State == StationState.Burnt && burntSprite != null;
                burntRenderer.enabled = showBurnt;
                if (showBurnt) { burntRenderer.sprite = burntSprite; burntRenderer.color = Color.white; }
            }

            if (dishRenderer == null) return;

            switch (State)
            {
                case StationState.Empty:
                    // Idle outline (empty cup / empty plate) stays visible instead of vanishing.
                    if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
                    else dishRenderer.enabled = false;
                    break;

                case StationState.Cooking:
                    if (cookingSprite != null) Show(dishRenderer, cookingSprite, Color.white);
                    else if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
                    else if (donePizzaView == null && current != null && current.icon != null)
                        Show(dishRenderer, current.icon, new Color(1f, 1f, 1f, 0.65f));
                    else dishRenderer.enabled = false;
                    break;

                case StationState.Done:
                    if (doneSprite != null) Show(dishRenderer, doneSprite, Color.white);
                    else if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
                    else if (donePizzaView == null && current != null && current.icon != null)
                        Show(dishRenderer, current.icon, Color.white);
                    else dishRenderer.enabled = false;
                    break;

                case StationState.Burnt:
                    if (HasOutputMat)
                    {
                        // burnt food is drawn in the pan (overlay); the plate stays a plain plate
                        if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
                        else dishRenderer.enabled = false;
                    }
                    else if (separateBurnt)
                    {
                        // idle layer keeps showing under the burnt sprite
                        if (emptySprite != null) Show(dishRenderer, emptySprite, Color.white);
                        else dishRenderer.enabled = false;
                    }
                    else if (burntSprite != null) Show(dishRenderer, burntSprite, Color.white);
                    else dishRenderer.enabled = false;
                    break;
            }
        }

        /// <summary>Pan output mat: the finished food lying on the plate (its own renderer, so the pan can cook again).</summary>
        private void RefreshMatItem()
        {
            if (!HasOutputMat) return;
            if (matItemRenderer == null)
            {
                GameObject go = new GameObject("MatItem");
                go.transform.SetParent(dishRenderer.transform, false);
                matItemRenderer = go.AddComponent<SpriteRenderer>();
                matItemRenderer.sortingLayerID = dishRenderer.sortingLayerID;
                matItemRenderer.sortingOrder = dishRenderer.sortingOrder + 1;
            }
            Sprite s = matRecipe == null ? null : (overlayDoneSprite != null ? overlayDoneSprite : matRecipe.icon);
            matItemRenderer.enabled = s != null;
            if (s == null) return;
            matItemRenderer.sprite = s;
            Vector3 world = overrideOverlayPositions ? transform.TransformPoint(overlayDonePosition) : dishRenderer.transform.position;
            matItemRenderer.transform.position = new Vector3(world.x, world.y, matItemRenderer.transform.position.z);
        }

        private void RefreshOverlay()
        {
            if (overlayRenderer == null) return;
            Sprite s = null;
            if (State == StationState.Cooking) s = overlayCookingSprite;
            else if (State == StationState.Done) s = overlayDoneSprite;
            else if (State == StationState.Burnt && HasOutputMat) s = burntSprite;   // burns in the pan, not on the plate
            overlayRenderer.enabled = s != null;
            if (s == null) return;
            overlayRenderer.sprite = s;

            if (overrideOverlayPositions)
            {
                // With an output mat everything in the pan is drawn IN the pan; the plate has its own MatItem.
                Vector2 local = State == StationState.Cooking || HasOutputMat ? overlayCookingPosition : overlayDonePosition;
                Vector3 world = transform.TransformPoint(local);
                Transform t = overlayRenderer.transform;
                t.position = new Vector3(world.x, world.y, t.position.z);
            }
        }

        private void EnsureOverlayRenderer()
        {
            if (overlayRenderer != null || dishRenderer == null
                || (overlayCookingSprite == null && overlayDoneSprite == null)) return;

            GameObject overlay = new GameObject("Station Food Overlay");
            overlay.transform.SetParent(dishRenderer.transform, false);
            overlayRenderer = overlay.AddComponent<SpriteRenderer>();
            overlayRenderer.sortingLayerID = dishRenderer.sortingLayerID;
            overlayRenderer.sortingOrder = dishRenderer.sortingOrder + 1;
        }

        private void RefreshOvenPizza()
        {
            if (donePizzaView == null) return;
            if (HasOutputHolder)
            {
                // The layer view belongs to the landing holder; the chamber never touches its data.
                donePizzaView.SetVisible(holderState == StationState.Done);
                return;
            }
            if (State == StationState.Done)
            {
                donePizzaView.SetCooked(true);
                donePizzaView.SetVisible(true);
            }
            else
            {
                donePizzaView.SetVisible(false);
                if (State == StationState.Empty) donePizzaView.ClearAll();
            }
        }

        /// <summary>
        /// Briefly shows a short message on the station's timer label (e.g. why a pizza was refused),
        /// then the label goes back to its normal 굽는 중 / 완성! / 탔어요! text.
        /// </summary>
        public void ShowNotice(string text, float seconds = 2f)
        {
            if (string.IsNullOrEmpty(text)) return;
            noticeText = text;
            noticeUntil = Time.time + Mathf.Max(0.1f, seconds);
            RefreshTimer();
        }

        private void RefreshTimer()
        {
            if (timerLabel == null) return;

            string text = null;
            if (noticeText != null) text = noticeText;
            else if (State == StationState.Cooking)
            {
                int secs = Mathf.CeilToInt(Mathf.Max(0f, timer));
                text = string.Format("{0} · {1:00}:{2:00}", timerPrefix, secs / 60, secs % 60);
            }
            else if (State == StationState.Done) text = "완성!";
            else if (State == StationState.Burnt) text = "탔어요!";
            else if (holderState == StationState.Done) text = "완성!";
            else if (holderState == StationState.Burnt) text = "탔어요!";

            timerLabel.gameObject.SetActive(text != null);
            if (text != null) timerLabel.text = text;
        }

        private void RefreshProgress()
        {
            bool cooking = State == StationState.Cooking;
            float f = 0f;
            if (cooking && current != null && currentCookDuration > 0f) f = 1f - Mathf.Clamp01(timer / currentCookDuration);

            if (progressTrack != null) progressTrack.SetActive(cooking);

            if (progressBar != null)
            {
                // Only visible while cooking: no stray white bar when the station is idle.
                progressBar.gameObject.SetActive(cooking);
                Vector3 sc = progressBar.localScale;
                progressBar.localScale = new Vector3(progressBarFullWidth * f, sc.y, sc.z);
            }

            if (progressFill != null)
            {
                progressFill.gameObject.SetActive(cooking);
                if (cooking) progressFill.fillAmount = f;
            }
        }
    }
}
