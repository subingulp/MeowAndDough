using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Lets the player drag fresh dough onto the pizza holder before adding toppings.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class DraggableDough : MonoBehaviour, ITappable
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private ToppingsStation toppingsStation;
        [SerializeField] private Collider2D holderTarget;

        private Vector3 homePosition;
        private Vector2 grabOffset;
        private bool dragging;
        private bool placed;

        private void Awake()
        {
            homePosition = transform.position;
            if (visual == null) visual = GetComponent<SpriteRenderer>();
        }
        private void Start()
        {
            if (InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown += OnPointerDown;
            InputRouter.Instance.PointerUp += OnPointerUp;
        }
        private void OnDestroy()
        {
            if (InputRouter.Instance == null) return;
            InputRouter.Instance.PointerDown -= OnPointerDown;
            InputRouter.Instance.PointerUp -= OnPointerUp;
        }
        private void OnEnable()
        {
            GameEvents.DayStarted += ResetDough;
            GameEvents.DoughConsumed += ResetDough;
        }
        private void OnDisable()
        {
            GameEvents.DayStarted -= ResetDough;
            GameEvents.DoughConsumed -= ResetDough;
        }
        private void Update()
        {
            if (dragging && InputRouter.Instance != null)
            {
                Vector2 p = InputRouter.Instance.PointerWorld + grabOffset;
                transform.position = new Vector3(p.x, p.y, transform.position.z);
            }
        }
        public void OnTap() { }
        private void OnPointerDown(Vector2 world)
        {
            if (placed || dragging || GameManager.Instance == null || !GameManager.Instance.CanCook) return;
            if (!GetComponent<Collider2D>().OverlapPoint(world)) return;
            dragging = true;
            grabOffset = (Vector2)transform.position - world;
            if (visual != null) visual.sortingOrder += 30;
        }
        private void OnPointerUp(Vector2 world)
        {
            if (!dragging) return;
            dragging = false;
            if (holderTarget != null && holderTarget.OverlapPoint(world)
                && toppingsStation != null && toppingsStation.PrepareDough())
            {
                placed = true;
                transform.position = holderTarget.transform.position;
                if (visual != null) visual.sortingOrder = 7;
                GameEvents.RaiseDoughPlaced();
            }
            else
            {
                transform.position = homePosition;
                if (visual != null) visual.sortingOrder -= 30;
            }
        }
        private void ResetDough(int _) => ResetDough();
        private void ResetDough()
        {
            placed = false;
            dragging = false;
            transform.position = homePosition;
            if (visual != null)
            {
                visual.enabled = true;
                visual.sortingOrder = 7;
            }
        }
    }
}
