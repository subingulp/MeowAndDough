using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Counts EVERY item thrown in the bin (toppings, raw dough, pizzas mid-bake, finished dishes, burnt food).
    /// The bin is "full" at 3 items (more with the 쓰레기통 확장 upgrade). The moment it becomes full it starts
    /// shaking AND the flies come (TrashOverflow -> FlyEventManager). Items thrown in after that still count.
    /// If the flies are cleared but the bin is still full, they come back after the level's grace time.
    /// </summary>
    public class TrashManager : MonoBehaviour
    {
        public static TrashManager Instance { get; private set; }

        [Tooltip("Items that make the bin full (shake + flies). The upgrade's level values replace it.")]
        [SerializeField, Min(1)] private int fullAt = 3;
        [Tooltip("Id of the UpgradeData that raises the capacity (levels[].value = capacity).")]
        [SerializeField] private string upgradeId = "trash_capacity";
        [Tooltip("Chance a served dish leaves a scrap in the bin (keeps the bin filling naturally). 0 = off.")]
        [SerializeField, Range(0f, 1f)] private float scrapChancePerServe = 0f;

        public int Count { get; private set; }
        public int Capacity => ShopManager.Instance != null ? ShopManager.Instance.GetValue(upgradeId, fullAt) : fullAt;
        public bool IsFull => Count >= Capacity;

        private bool wasFull;
        private bool graceRunning;
        private float graceTimer;

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.CustomerServed += HandleCustomerServed;
            GameEvents.FlyEventCleared += HandleFlyEventCleared;
            GameEvents.UpgradePurchased += HandleUpgradePurchased;
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.CustomerServed -= HandleCustomerServed;
            GameEvents.FlyEventCleared -= HandleFlyEventCleared;
            GameEvents.UpgradePurchased -= HandleUpgradePurchased;
        }

        private void Update()
        {
            if (!graceRunning || GameManager.Instance.State != GameState.Playing) return;

            graceTimer -= Time.deltaTime;
            if (graceTimer <= 0f)
            {
                graceRunning = false;
                GameEvents.RaiseTrashOverflow();   // -> FlyEventManager starts the mini-event
            }
        }

        /// <summary>Adds food waste. Every item counts, even past the full mark (the bin never refuses).</summary>
        public bool TryAddTrash(int amount = 1)
        {
            if (amount <= 0) return false;
            Count += amount;
            GameEvents.RaiseTrashChanged(Count, Capacity);
            UpdateFullState();
            return true;
        }

        public void EmptyBin()
        {
            if (Count == 0) return;
            Count = 0;
            GameEvents.RaiseTrashChanged(Count, Capacity);
            UpdateFullState();
        }

        /// <summary>Fills the bin and starts the hygiene training fly event immediately.</summary>
        public void TriggerTutorialOverload()
        {
            Count = Capacity;
            wasFull = false;
            GameEvents.RaiseTrashChanged(Count, Capacity);
            UpdateFullState();
            graceRunning = false;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            {
                if (FlyEventManager.Instance != null) FlyEventManager.Instance.StartTutorialEvent();
                else GameEvents.RaiseTrashOverflow();
            }
        }

        private void UpdateFullState()
        {
            bool full = IsFull;
            if (full == wasFull) return;

            wasFull = full;
            GameEvents.RaiseTrashFullChanged(full);   // TrashBin starts / stops shaking
            graceRunning = false;
            if (full) SpawnFlies();
        }

        /// <summary>Flies come right away when the bin becomes full (not in the tutorial's own drill).</summary>
        private void SpawnFlies()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing)
            {
                // Paused / flies already out: retry as soon as normal play resumes.
                graceRunning = true;
                graceTimer = 0f;
                return;
            }
            GameEvents.RaiseTrashOverflow();          // -> FlyEventManager.StartEvent
        }

        private void HandleDayStarted(int day)
        {
            Count = 0;
            wasFull = false;
            graceRunning = false;
            GameEvents.RaiseTrashChanged(Count, Capacity);
            GameEvents.RaiseTrashFullChanged(false);
        }

        private void HandleCustomerServed(Customer c, int payout)
        {
            if (Random.value < scrapChancePerServe && !IsFull) TryAddTrash(1);
        }

        // Flies are gone but the bin is still full -> the grace timer starts again.
        private void HandleFlyEventCleared()
        {
            if (IsFull)
            {
                graceRunning = true;
                graceTimer = GameManager.Instance.CurrentLevel.overflowGraceSeconds;
            }
        }

        // A bigger bin may mean it is no longer full.
        private void HandleUpgradePurchased(UpgradeData upgrade, int level)
        {
            GameEvents.RaiseTrashChanged(Count, Capacity);
            UpdateFullState();
        }
    }
}
