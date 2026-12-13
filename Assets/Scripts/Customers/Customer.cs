using System;
using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    public enum CustomerState { WalkingIn, Waiting, Leaving }

    /// <summary>
    /// One customer: walks in from the left (with a bouncy doodle bob), waits with a patience timer,
    /// accepts food, then walks off to the right. Patience only drains while the game is running.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Child that holds the sprite; it bobs while walking so the collider stays still.")]
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private OrderBubbleView bubble;

        [Header("Walking")]
        [SerializeField] private float walkSpeed = 2.2f;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobFrequency = 9f;
        [SerializeField] private float squashAmount = 0.08f;

        public CustomerData Data { get; private set; }
        public Order Order { get; private set; }
        public CustomerSlot Slot { get; private set; }
        public CustomerState State { get; private set; }

        /// <summary>1 = just arrived, 0 = about to leave.</summary>
        public float Patience01 => maxPatience > 0f ? Mathf.Clamp01(patience / maxPatience) : 0f;
        public bool CanAcceptFood => State == CustomerState.Waiting;

        // Patience (1 -> 0) crossing these values moves the cat through its moods:
        // happy -> neutral -> sad -> annoyed -> mad -> mad with teeth.
        private static readonly float[] MoodThresholds = { 0.66f, 0.45f, 0.30f, 0.18f, 0.08f };

        // Complaints get ruder as patience drops. Stage 1 starts at the customer type's complaintThreshold.
        private static readonly float[] ComplaintThresholds = { 0f /* = Data.complaintThreshold */, 0.30f, 0.15f };
        private static readonly string[][] ComplaintLines =
        {
            new[] { "음...", "아직인가요?", "배고파요...", "주문한 거 언제 나와요?" },
            new[] { "하...", "언제 나와?..", "빨리 좀요...", "너무 오래 걸리네..." },
            new[] { "여기 한국 아닌가?..", "장난해?!", "나 그냥 간다?!", "빨리빨리!!" },
        };

        private CatLook look;
        private int moodStage;
        private float patience, maxPatience, bobTimer;
        private bool isMoving;
        private int complaintStage;
        private Vector3 exitPoint, visualBasePos, visualBaseScale;
        private Coroutine moveRoutine;

        private void Awake()
        {
            if (visual == null) visual = transform;
            visualBasePos = visual.localPosition;
            visualBaseScale = visual.localScale;
        }

        public void Init(CustomerData data, Order order, CustomerSlot slot, float patienceMultiplier, Vector3 exitPoint,
                         float bonusPatienceSeconds = 0f)
        {
            Data = data;
            Order = order;
            Slot = slot;
            this.exitPoint = exitPoint;

            maxPatience = data.maxPatienceSeconds * patienceMultiplier + Mathf.Max(0f, bonusPatienceSeconds);
            patience = maxPatience;

            look = data.PickLook();
            moodStage = 0;
            if (look != null && bodyRenderer != null) bodyRenderer.sprite = look.ForStage(0);

            bubble.Setup(order);
            bubble.SetVisible(false);   // bubble pops up when the customer reaches the counter

            State = CustomerState.WalkingIn;
            moveRoutine = StartCoroutine(MoveRoutine(slot.StandPoint.position, OnArrived));
        }

        private void Update()
        {
            // Doodle walk: bounce up and down with a little squash & stretch.
            if (isMoving)
            {
                bobTimer += Time.deltaTime * bobFrequency;
                float s = Mathf.Abs(Mathf.Sin(bobTimer));
                float k = (s - 0.5f) * squashAmount;
                visual.localPosition = visualBasePos + Vector3.up * (s * bobHeight);
                visual.localScale = new Vector3(visualBaseScale.x * (1f - k), visualBaseScale.y * (1f + k), visualBaseScale.z);
            }

            // Patience drains while waiting (also during fly events, but not while paused).
            if (State == CustomerState.Waiting && GameManager.Instance != null && GameManager.Instance.IsServiceRunning)
            {
                patience -= Time.deltaTime;
                bubble.SetPatience(Patience01);
                UpdateMood();

                UpdateComplaint();
                if (patience <= 0f) GiveUp();
            }
        }

        private void UpdateComplaint()
        {
            int stage = 0;
            for (int i = 0; i < ComplaintThresholds.Length; i++)
            {
                float t = i == 0 ? Data.complaintThreshold : ComplaintThresholds[i];
                if (Patience01 < t) stage = i + 1;
            }
            if (stage == complaintStage) return;
            complaintStage = stage;
            if (stage == 0) { bubble.SetComplaint(null); return; }
            string[] lines = ComplaintLines[stage - 1];
            bubble.SetComplaint(lines[UnityEngine.Random.Range(0, lines.Length)]);
        }

        /// <summary>Refills patience by a fraction of the maximum (a correct dish was delivered).</summary>
        public void AddPatience01(float fraction)
        {
            if (State != CustomerState.Waiting || maxPatience <= 0f || fraction <= 0f) return;
            patience = Mathf.Min(maxPatience, patience + maxPatience * fraction);
            bubble.SetPatience(Patience01);
            UpdateMood();
            UpdateComplaint();
        }

        private void UpdateMood()
        {
            int stage = 0;
            for (int i = 0; i < MoodThresholds.Length; i++)
                if (Patience01 <= MoodThresholds[i]) stage = i + 1;
            SetMood(stage);
        }

        private void SetMood(int stage)
        {
            if (stage == moodStage || look == null) return;
            moodStage = stage;
            Sprite s = look.ForStage(stage);
            if (s != null && bodyRenderer != null) bodyRenderer.sprite = s;
            if (!isMoving) StartCoroutine(Juice.Pop(visual, 1.04f, 0.15f));
        }

        private void OnArrived()
        {
            State = CustomerState.Waiting;
            bubble.SetVisible(true);
            bubble.SetPatience(1f);
            GameEvents.RaiseCustomerArrived(this);
        }

        /// <summary>Called by OrderManager when part of the order was delivered.</summary>
        public void NotifyOrderChanged()
        {
            bubble.Refresh(Order);
            GameEvents.RaiseCustomerOrderUpdated(this);
        }

        /// <summary>Called by OrderManager when the whole order is complete.</summary>
        public void FinishServed()
        {
            bubble.Refresh(Order);
            SetMood(0);   // leaves happy
            Leave();
        }

        private void GiveUp()
        {
            SetMood(MoodThresholds.Length);   // storms off with a mad face
            GameEvents.RaiseCustomerGaveUp(this);
            Leave();
        }

        /// <summary>Used at the end of the day: everyone walks out right away.</summary>
        public void LeaveNow()
        {
            if (State != CustomerState.Leaving) Leave();
        }

        private void Leave()
        {
            State = CustomerState.Leaving;
            if (Slot != null) Slot.Release(this);   // slot is free for the next customer straight away
            bubble.SetVisible(false);

            if (moveRoutine != null) StopCoroutine(moveRoutine);
            moveRoutine = StartCoroutine(MoveRoutine(exitPoint, () => Destroy(gameObject)));
        }

        private IEnumerator MoveRoutine(Vector3 target, Action onDone)
        {
            isMoving = true;
            yield return CustomerManager.WalkAlongPath(transform, target, walkSpeed);
            isMoving = false;
            visual.localPosition = visualBasePos;
            visual.localScale = visualBaseScale;
            onDone?.Invoke();
        }

        private void OnDestroy()
        {
            if (Slot != null) Slot.Release(this);
            if (CustomerManager.Instance != null) CustomerManager.Instance.Unregister(this);
        }
    }
}
