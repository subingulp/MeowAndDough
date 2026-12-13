using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// One topping bowl in the Toppings tray. DRAG the topping onto the pizza on the cutting board
    /// Toppings are accepted only when the drag is released over the dough on the cutting board.
    /// Uses InputRouter so mouse and touch behave the same.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ToppingBowl : MonoBehaviour, ITappable
    {
        [SerializeField] private IngredientData ingredient;
        [SerializeField] private ToppingsStation station;
        [SerializeField] private float ghostScale = 1.3f;

        private Collider2D hitCollider;
        private SpriteRenderer ghost;
        private bool dragging;

        private void Awake() => hitCollider = GetComponent<Collider2D>();

        private void Start()
        {
            if (InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown += OnPointerDown;
            InputRouter.Instance.PointerUp += OnPointerUp;
        }

        private void OnDestroy()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            if (InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown -= OnPointerDown;
            InputRouter.Instance.PointerUp -= OnPointerUp;
        }

        private void OnDisable() => EndDrag();

        private void Update()
        {
            if (!dragging || ghost == null || InputRouter.Instance == null) return;
            Vector2 p = InputRouter.Instance.PointerWorld;
            ghost.transform.position = new Vector3(p.x, p.y, ghost.transform.position.z);
        }

        /// <summary>The press itself is handled in OnPointerDown (so it can become a drag).</summary>
        public void OnTap() { }

        private void OnPointerDown(Vector2 world)
        {
            if (dragging || station == null || ingredient == null || station.IsDraggingPizza) return;
            if (GameManager.Instance == null || !GameManager.Instance.CanCook) return;
            if (hitCollider == null || !hitCollider.OverlapPoint(world)) return;

            dragging = true;
            StartCoroutine(Juice.Pop(transform, 1.08f, 0.12f));

            if (ghost == null)
            {
                GameObject g = new GameObject("ToppingDragGhost");
                ghost = g.AddComponent<SpriteRenderer>();
                ghost.sortingOrder = 80;
            }
            ghost.sprite = ingredient.icon;
            ghost.transform.localScale = Vector3.one * ghostScale;
            ghost.transform.position = new Vector3(world.x, world.y, 0f);
            ghost.enabled = ingredient.icon != null;
        }

        private void OnPointerUp(Vector2 world)
        {
            if (!dragging) return;
            // Only a real drop on the dough base counts; releasing on the bowl itself (a tap) adds nothing.
            bool onBoard = station != null && !hitCollider.OverlapPoint(world) && station.IsOverBoard(world);
            EndDrag();

            if (station == null || ingredient == null) return;
            if (onBoard) station.AddIngredient(ingredient);
        }

        private void EndDrag()
        {
            dragging = false;
            if (ghost != null) ghost.enabled = false;
        }
    }
}
