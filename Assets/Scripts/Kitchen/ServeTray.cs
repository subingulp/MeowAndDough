using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// The Serve station: holds up to "capacity" finished dishes. Tap it while carrying a dish
    /// to put the dish on the tray. DraggablePlate (same object) lets you drag the tray to a customer.
    /// </summary>
    public class ServeTray : MonoBehaviour, ITappable
    {
        [Tooltip("How many dishes fit on the serving plate (one).")]
        [SerializeField, Min(1)] private int capacity = 1;
        [Tooltip("Sprites on the plate that show each dish (fill in order).")]
        [SerializeField] private SpriteRenderer[] itemSlots;
        [SerializeField] private SpriteRenderer plateRenderer;

        private readonly List<RecipeData> items = new List<RecipeData>();
        private bool plateReady;

        public int Count => items.Count;
        /// <summary>A plate is already out on the serving area.</summary>
        public bool PlateReady => plateReady;
        public RecipeData Get(int index) => items[index];

        public bool PreparePlate()
        {
            if (GameManager.Instance == null || !GameManager.Instance.CanCook || plateReady || items.Count > 0) return false;
            plateReady = true;
            if (plateRenderer != null) plateRenderer.enabled = true;
            GameEvents.RaisePlatePrepared();
            return true;
        }

        /// <summary>Places a baked pizza on the service mat without routing it through the hand slot.</summary>
        public bool TryReceiveFromOven(RecipeData recipe)
        {
            if (recipe == null || GameManager.Instance == null || !GameManager.Instance.CanCook
                || items.Count >= capacity) return false;

            if (!plateReady)
            {
                if (items.Count > 0) return false;
                plateReady = true;
                if (plateRenderer != null) plateRenderer.enabled = true;
                GameEvents.RaisePlatePrepared();
            }

            items.Add(recipe);
            GameEvents.RaiseDishPlacedOnTray(recipe);
            Refresh();
            return true;
        }

        public void RemoveAt(int index)
        {
            items.RemoveAt(index);
            if (items.Count == 0)
            {
                plateReady = false;
                if (plateRenderer != null) plateRenderer.enabled = false;
            }
            Refresh();
        }

        private void OnEnable() => GameEvents.DayStarted += HandleDayStarted;
        private void OnDisable() => GameEvents.DayStarted -= HandleDayStarted;

        private void Start()
        {
            if (plateRenderer != null) plateRenderer.enabled = false;
            Refresh();
        }

        public void OnTap()
        {
            if (!GameManager.Instance.CanCook) return;

            HandSlot hand = HandSlot.Instance;
            if (hand.IsEmpty) return;
            if (hand.IsBurnt)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.08f));   // burnt food goes in the bin, not on a plate
                return;
            }

            if (!plateReady)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.08f));
                return;
            }

            if (items.Count >= capacity)
            {
                StartCoroutine(Juice.Shake(transform, 0.2f, 0.08f));   // tray is full
                return;
            }
            RecipeData placed = hand.Held;
            items.Add(placed);
            hand.Clear();
            GameEvents.RaiseDishPlacedOnTray(placed);
            Refresh();
            StartCoroutine(Juice.Pop(transform, 1.06f, 0.12f));
        }

        private void HandleDayStarted(int day)
        {
            items.Clear();
            plateReady = false;
            if (plateRenderer != null) plateRenderer.enabled = false;
            Refresh();
        }

        private void Refresh()
        {
            if (itemSlots == null) return;
            for (int i = 0; i < itemSlots.Length; i++)
            {
                bool used = i < items.Count;
                itemSlots[i].enabled = used;
                if (used) itemSlots[i].sprite = items[i].icon;
            }
        }
    }
}
