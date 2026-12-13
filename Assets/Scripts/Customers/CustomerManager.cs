using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MeowAndDough
{
    /// <summary>
    /// Spawns customers just outside the LEFT edge of the screen, walks them to a free counter
    /// slot, and sends everyone home (walking off to the RIGHT) when the day ends.
    /// </summary>
    public class CustomerManager : MonoBehaviour
    {
        public static CustomerManager Instance { get; private set; }

        [SerializeField] private Customer customerPrefab;
        [SerializeField] private CustomerSlot[] slots;
        [Tooltip("How far outside the visible screen edge customers appear / disappear.")]
        [SerializeField] private float edgeMargin = 2.5f;
        [SerializeField] private float firstCustomerDelay = 1.5f;

        [Header("Customers per day (Day 1 = 3, Day 2 = 5, Day 3+ = random 5-13)")]
        [SerializeField, Min(1)] private int day1Customers = 3;
        [SerializeField, Min(1)] private int day2Customers = 5;
        [Tooltip("From Day 3 on, each day's total is rolled once at the start of the day, inclusive range.")]
        [SerializeField, Min(1)] private int randomMinCustomers = 5;
        [SerializeField, Min(1)] private int randomMaxCustomers = 13;

        [Header("Patience per day")]
        [Tooltip("Patience shrinks by this fraction every day after Day 1 (0.05 = 5% less per day).")]
        [SerializeField, Range(0f, 0.2f)] private float patienceDropPerDay = 0.05f;
        [Tooltip("Patience never drops below this fraction of the base value.")]
        [SerializeField, Range(0.1f, 1f)] private float minPatienceFactor = 0.6f;

        private readonly List<Customer> active = new List<Customer>();
        private float spawnTimer;
        private bool tutorialHold;
        private int spawnedToday;
        private int rolledDay = -1, rolledCount;

        /// <summary>How many regular customers come on this day.</summary>
        public int CustomersForDay(int day)
        {
            if (day <= 1) return day1Customers;
            if (day == 2) return day2Customers;
            if (rolledDay != day)
            {
                // Rolled once per day and then kept, so the total can't change mid-day.
                int min = Mathf.Min(randomMinCustomers, randomMaxCustomers);
                int max = Mathf.Max(randomMinCustomers, randomMaxCustomers);
                rolledCount = UnityEngine.Random.Range(min, max + 1);    // Random.Range(5, 14): 5..13
                rolledDay = day;
            }
            return rolledCount;
        }
        public int CustomersToday => CustomersForDay(GameManager.Instance != null ? GameManager.Instance.CurrentDay : 1);
        public int SpawnedToday => spawnedToday;

        /// <summary>True once every customer of the day has arrived and gone (served or gave up).</summary>
        public bool AllCustomersDone => !tutorialHold && spawnedToday >= CustomersToday && active.Count == 0;

        /// <summary>Patience multiplier for today: the level's multiplier, a bit lower every day.</summary>
        private float PatienceMultiplierToday(LevelData level)
        {
            int day = GameManager.Instance != null ? GameManager.Instance.CurrentDay : 1;
            float dayFactor = Mathf.Max(minPatienceFactor, 1f - patienceDropPerDay * Mathf.Max(0, day - 1));
            return level.patienceMultiplier * dayFactor;
        }

        private static float PatienceBonusSeconds =>
            ShopManager.Instance != null ? ShopManager.Instance.PatienceBonusSeconds : 0f;

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.DayEnded += HandleDayEnded;
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.DayEnded -= HandleDayEnded;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !gm.IsServiceRunning || tutorialHold) return;

            if (spawnedToday >= CustomersToday) return;          // everyone for today has been sent in

            spawnTimer -= Time.deltaTime;
            if (spawnTimer > 0f) return;

            if (TrySpawn()) ScheduleNextSpawn();
            else spawnTimer = 1f;   // all slots busy -> check again soon
        }

        private bool TrySpawn()
        {
            CustomerSlot slot = FindFreeSlot();
            if (slot == null) return false;

            LevelData level = GameManager.Instance.CurrentLevel;
            CustomerData data = PickCustomerType(level);
            if (data == null || level.menu.Count == 0) return false;

            Order order = OrderManager.Instance.CreateOrder(data, level.menu);

            Rect visible = ScreenFitter.Instance != null
                ? ScreenFitter.Instance.VisibleWorldRect
                : ScreenFitter.GetVisibleWorldRect(Camera.main);

            Vector3 stand = slot.StandPoint.position;
            Vector3 spawnPoint = new Vector3(visible.xMin - edgeMargin, stand.y, stand.z);   // off-screen LEFT
            Vector3 exitPoint = new Vector3(visible.xMax + edgeMargin, stand.y, stand.z);    // off-screen RIGHT

            Customer c = Instantiate(customerPrefab, spawnPoint, Quaternion.identity);
            KoreanFont.Apply(c.gameObject);
            c.Init(data, order, slot, PatienceMultiplierToday(level), exitPoint, PatienceBonusSeconds);
            slot.Occupy(c);
            active.Add(c);
            spawnedToday++;
            return true;
        }

        private CustomerSlot FindFreeSlot()
        {
            // Pick randomly among free slots so customers don't always take slot 1 first.
            List<CustomerSlot> free = new List<CustomerSlot>();
            foreach (CustomerSlot s in slots) if (s.IsFree) free.Add(s);
            return free.Count == 0 ? null : free[Random.Range(0, free.Count)];
        }

        private static CustomerData PickCustomerType(LevelData level)
        {
            float total = 0f;
            foreach (CustomerData d in level.customerTypes) total += d.spawnWeight;
            if (total <= 0f) return null;

            float roll = Random.value * total;
            foreach (CustomerData d in level.customerTypes)
            {
                roll -= d.spawnWeight;
                if (roll <= 0f) return d;
            }
            return level.customerTypes[level.customerTypes.Count - 1];
        }

        private void ScheduleNextSpawn()
        {
            LevelData level = GameManager.Instance.CurrentLevel;
            spawnTimer = Random.Range(level.spawnIntervalMin, level.spawnIntervalMax);
        }

        public void Unregister(Customer c) => active.Remove(c);

        /// <summary>Shared linear walk used by regular customers and the manager NPC.</summary>
        public static IEnumerator WalkAlongPath(Transform actor, Vector3 target, float speed, Action onStep = null)
        {
            while (actor != null && Mathf.Abs(actor.position.x - target.x) > 0.02f)
            {
                actor.position = Vector3.MoveTowards(actor.position, target, speed * Time.deltaTime);
                if (actor != null) onStep?.Invoke();
                yield return null;
            }
            if (actor != null) actor.position = target;
        }

        public void SpawnTutorialCustomer(RecipeData requestedRecipe)
        {
            if (requestedRecipe == null || customerPrefab == null || slots == null || slots.Length == 0) return;
            CustomerSlot slot = FindFreeSlot();
            if (slot == null) return;
            LevelData level = GameManager.Instance.CurrentLevel;
            CustomerData data = level.customerTypes.Count > 0 ? level.customerTypes[0] : null;
            if (data == null) return;
            Order order = new Order();
            order.Lines.Add(new OrderLine(requestedRecipe));
            SpawnCustomer(slot, data, order, level);
        }

        public void ReleaseTutorialHold()
        {
            tutorialHold = false;
            spawnTimer = 1f;
        }

        private void SpawnCustomer(CustomerSlot slot, CustomerData data, Order order, LevelData level)
        {
            Rect visible = ScreenFitter.Instance != null
                ? ScreenFitter.Instance.VisibleWorldRect
                : ScreenFitter.GetVisibleWorldRect(Camera.main);
            Vector3 stand = slot.StandPoint.position;
            Vector3 spawnPoint = new Vector3(visible.xMin - edgeMargin, stand.y, stand.z);
            Vector3 exitPoint = new Vector3(visible.xMax + edgeMargin, stand.y, stand.z);
            Customer c = Instantiate(customerPrefab, spawnPoint, Quaternion.identity);
            KoreanFont.Apply(c.gameObject);
            c.Init(data, order, slot, PatienceMultiplierToday(level), exitPoint, PatienceBonusSeconds);
            slot.Occupy(c);
            active.Add(c);          // the tutorial customer is extra: it does not count toward today's total
        }

        private void HandleDayStarted(int day)
        {
            rolledDay = -1;                 // a replayed day (e.g. after New Game) gets a fresh roll
            CustomersForDay(day);
            foreach (Customer c in new List<Customer>(active))
                if (c != null) Destroy(c.gameObject);
            active.Clear();
            spawnedToday = 0;
            spawnTimer = firstCustomerDelay;
            tutorialHold = SaveSystem.TutorialPending && day == 1;
        }

        private void HandleDayEnded(DayResult result)
        {
            foreach (Customer c in new List<Customer>(active))
                if (c != null) c.LeaveNow();
        }
    }
}
