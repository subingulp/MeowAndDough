using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// The bin on screen (view + input only; counting lives in TrashManager).
    /// - Shakes slightly ONLY while the bin is full.
    /// - Tap with an empty hand: empties the bin.
    /// - Tap while carrying anything (dish, burnt food): throws it away (+1 trash). This is the ONLY way burnt
    ///   food leaves the kitchen.
    /// - Pizzas can also be dragged here from the board, the oven or the landing mat (see the stations).
    /// </summary>
    public class TrashBin : MonoBehaviour, ITappable
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float shakeAngleDegrees = 3f;
        [SerializeField] private float shakeSpeed = 30f;

        private bool isFull;
        private Quaternion baseRotation;

        private void Awake()
        {
            if (visual == null) visual = transform;
            baseRotation = visual.localRotation;
        }

        private void OnEnable()
        {
            GameEvents.TrashFullChanged += HandleFullChanged;
            GameEvents.TrashChanged += HandleTrashChanged;
            GameEvents.TrashRejected += HandleRejected;
        }

        private void OnDisable()
        {
            GameEvents.TrashFullChanged -= HandleFullChanged;
            GameEvents.TrashChanged -= HandleTrashChanged;
            GameEvents.TrashRejected -= HandleRejected;
        }

        private void Update()
        {
            if (!isFull) return;
            float angle = Mathf.Sin(Time.time * shakeSpeed) * shakeAngleDegrees;
            visual.localRotation = baseRotation * Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>True if the world position is over a trash bin (drag-to-trash drops use this).</summary>
        public static bool IsOver(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
                if (h.GetComponentInParent<TrashBin>() != null) return true;
            return false;
        }

        public void OnTap()
        {
            TrashManager trash = TrashManager.Instance;
            HandSlot hand = HandSlot.Instance;

            // Carrying something (a dish, a burnt item...): this click throws it away. The bin never refuses,
            // so nothing can get stuck in the hand. Empty hand: the click empties the bin.
            if (!hand.IsEmpty)
            {
                RecipeData thrown = hand.Held;
                if (trash.TryAddTrash(1)) { hand.Clear(); GameEvents.RaiseFoodDiscarded(thrown); }
            }
            else trash.EmptyBin();
        }

        private void HandleFullChanged(bool full)
        {
            isFull = full;
            if (!full) visual.localRotation = baseRotation;
        }

        private void HandleTrashChanged(int count, int capacity)
        {
            if (count == 0) StartCoroutine(Juice.Pop(visual, 1.12f, 0.18f));   // emptied
        }

        private void HandleRejected() => StartCoroutine(Juice.Pop(visual, 1.08f, 0.12f));
    }
}
