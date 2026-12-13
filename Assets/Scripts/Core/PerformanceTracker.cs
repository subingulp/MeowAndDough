using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Counts the player's mistakes for the current day (wrong order served, burnt food, wrong toppings sent
    /// to the oven) and turns them into the end-of-day evaluation:
    ///   0 mistakes      -> good job + perfect bonus (a % of the day's earnings)
    ///   1-2 mistakes    -> good job
    ///   3-4 mistakes    -> bad job
    ///   5 mistakes      -> fired immediately (GameManager ends the day on the spot)
    /// Mistakes made while the Day 1 tutorial is still running are not counted.
    /// </summary>
    public class PerformanceTracker : MonoBehaviour
    {
        public static PerformanceTracker Instance { get; private set; }

        [Header("Mistake limits")]
        [Tooltip("A day with this many mistakes or more is a bad job.")]
        [SerializeField, Min(1)] private int badJobMistakes = 3;
        [Tooltip("Reaching this many mistakes in one day gets the player fired right away.")]
        [SerializeField, Min(1)] private int firedMistakes = 5;
        [Tooltip("Bonus for a day with zero mistakes, as a fraction of that day's earnings (0.05 = 5%).")]
        [SerializeField, Range(0f, 1f)] private float perfectBonusFraction = 0.05f;

        /// <summary>Mistakes counted today.</summary>
        public int MistakesToday { get; private set; }
        public int FiredMistakes => firedMistakes;
        public bool IsFired => MistakesToday >= firedMistakes;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.MistakeMade += HandleMistake;
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.MistakeMade -= HandleMistake;
        }

        private void HandleDayStarted(int day) => MistakesToday = 0;

        private void HandleMistake(MistakeKind kind)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !gm.IsServiceRunning) return;     // nothing counts outside service
            if (SaveSystem.TutorialPending) return;             // the tutorial is practice
            if (IsFired) return;

            MistakesToday++;
            if (IsFired) gm.FireNow();
        }

        public DayResult Evaluate(DayResult input)
        {
            DayResult output = input;
            output.negativePoints = MistakesToday;
            output.fired = IsFired;
            output.badWork = !output.fired && MistakesToday >= badJobMistakes;
            output.penaltyCents = 0;
            output.bonusCents = (!output.fired && MistakesToday == 0)
                ? Mathf.RoundToInt(Mathf.Max(0, output.earnedCents) * perfectBonusFraction)
                : 0;
            return output;
        }

        /// <summary>Kept for the tutorial's hygiene drill; fly events are not mistakes, so nothing to ignore.</summary>
        public void IgnoreNextTutorialFlyEvent() { }

        public void ResetProgress() => MistakesToday = 0;
    }
}
