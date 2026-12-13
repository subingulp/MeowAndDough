using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Top-level game states.</summary>
    public enum GameState { Title, Playing, FlyEvent, Paused, DayEnd, Results }

    /// <summary>Summary of one finished day (shown on the results screen).</summary>
    public struct DayResult
    {
        public int day;
        public int earnedCents;
        public int customersServed;
        public int customersLost;
        public float satisfactionPercent;
        public bool badWork;
        public bool fired;
        public int negativePoints;          // mistakes made this day (see PerformanceTracker)
        public int bonusCents;
        public int penaltyCents;
        public int burntFood;
        public int trashOverloads;
        public int flyEvents;
    }

    /// <summary>
    /// Owns the game state machine, the in-game clock, coins and satisfaction.
    /// State flow: Title -> Playing <-> FlyEvent -> DayEnd -> Results -> (next day) Playing
    /// Playing/FlyEvent <-> Paused
    /// Other scripts read State / CanCook / IsServiceRunning and listen to GameEvents.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Days")]
        [Tooltip("One LevelData per day. The last one repeats for later days.")]
        [SerializeField] private LevelData[] levels;
        [SerializeField] private float dayEndDelaySeconds = 2.5f;

        [Header("In-game clock (display only)")]
        [SerializeField] private int openHour = 9;
        [SerializeField] private int closeHour = 18;
        [Tooltip("In-game clock seconds that pass per second of real, unpaused gameplay. " +
                 "60 = every real second advances the clock by 1 in-game minute (9:00 -> 9:01 -> 9:02 ...). This is the ONLY place the clock rate is set. " +
                 "The day ends when all of its customers are done; cooking timers use normal game time.")]
        [SerializeField, Min(0f)] private float inGameSecondsPerRealSecond = 60f;
        [Tooltip("Logs the clock to the Console every in-game minute.")]
        [SerializeField] private bool logClock = true;

        public GameState State { get; private set; } = GameState.Title;
        public int CurrentDay { get; private set; } = 1;
        public int Coins { get; private set; }                         // in cents

        public LevelData CurrentLevel => levels[Mathf.Clamp(CurrentDay - 1, 0, levels.Length - 1)];
        [SerializeField] private PerformanceTracker performanceTracker;

        /// <summary>Stations / toppings only work in the normal Playing state (locked during flies).</summary>
        public bool CanCook => State == GameState.Playing;
        /// <summary>Customers keep losing patience, serving & spawning continue (also during flies).</summary>
        public bool IsServiceRunning => State == GameState.Playing || State == GameState.FlyEvent;
        public float SatisfactionPercent => satisfactionCount == 0 ? 100f : satisfactionSum / satisfactionCount * 100f;

        private GameState stateBeforePause;
        private float dayElapsed;
        private double clockSecondsSinceOpen;   // in-game seconds since opening time
        private int lastClockMinute = -1;
        private int earnedToday, servedToday, lostToday, satisfactionCount;
        private float satisfactionSum;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Time.timeScale = 1f;
            // Always boot into the title screen with a fresh, unloaded game. A save is only loaded by Continue.
            Coins = 0;
            CurrentDay = 1;
            if (levels == null || levels.Length == 0)
                Debug.LogError("GameManager: assign at least one LevelData in the Inspector!");
        }

        private void OnEnable()
        {
            GameEvents.CustomerServed += HandleCustomerServed;
            GameEvents.CustomerGaveUp += HandleCustomerGaveUp;
            GameEvents.FlyEventStarted += HandleFlyEventStarted;
            GameEvents.FlyEventCleared += HandleFlyEventCleared;
        }

        private void OnDisable()
        {
            GameEvents.CustomerServed -= HandleCustomerServed;
            GameEvents.CustomerGaveUp -= HandleCustomerGaveUp;
            GameEvents.FlyEventStarted -= HandleFlyEventStarted;
            GameEvents.FlyEventCleared -= HandleFlyEventCleared;
        }

        private void Update()
        {
            if (!IsServiceRunning) return;

            // Time.deltaTime is 0 while paused (timeScale 0) and this Update returns early outside service,
            // so only real, unpaused gameplay advances the clock.
            dayElapsed += Time.deltaTime;
            clockSecondsSinceOpen += Time.deltaTime * (double)Mathf.Max(0f, inGameSecondsPerRealSecond);
            int totalMinutes = Mathf.Min(closeHour * 60, openHour * 60 + (int)(clockSecondsSinceOpen / 60.0));
            if (totalMinutes != lastClockMinute)
            {
                lastClockMinute = totalMinutes;
                GameEvents.RaiseClockChanged(totalMinutes / 60, totalMinutes % 60);
                if (logClock)
                {
                    string currentTime = string.Format("{0:00}:{1:00}", totalMinutes / 60, totalMinutes % 60);
                    bool isPaused = State == GameState.Paused;
                    Debug.Log($"[TimeManager] Current Time: {currentTime}, timeScale: {Time.timeScale}, isPaused: {isPaused}");
                }
            }
            // The day is over once every customer of the day has been served or has left.
            // (Without a CustomerManager in the scene, fall back to the level's day length.)
            CustomerManager customers = CustomerManager.Instance;
            bool dayOver = customers != null ? customers.AllCustomersDone : dayElapsed >= CurrentLevel.dayLengthSeconds;
            if (dayOver) EndDay();
        }

        /// <summary>Called by PerformanceTracker on the mistake that gets the player fired: the day ends right now.</summary>
        public void FireNow()
        {
            if (State == GameState.Paused) { Time.timeScale = 1f; State = stateBeforePause; }
            if (IsServiceRunning) EndDay();
        }

        // ------------------------------------------------------------ flow

        /// <summary>Called by the Title screen's Start button.</summary>
        public void StartGame() => StartDay();

        public void StartDay()
        {
            Time.timeScale = 1f;
            dayElapsed = 0f;
            clockSecondsSinceOpen = 0.0;
            lastClockMinute = -1;
            earnedToday = servedToday = lostToday = satisfactionCount = 0;
            satisfactionSum = 0f;

            GameEvents.RaiseDayStarted(CurrentDay);   // other managers reset themselves here
            GameEvents.RaiseCoinsChanged(Coins);
            GameEvents.RaiseSatisfactionChanged(SatisfactionPercent);
            GameEvents.RaiseClockChanged(openHour, 0);
            SetState(GameState.Playing);
        }

        private void EndDay()
        {
            if (State == GameState.DayEnd || State == GameState.Results) return;
            SetState(GameState.DayEnd);

            DayResult result = new DayResult
            {
                day = CurrentDay,
                earnedCents = earnedToday,
                customersServed = servedToday,
                customersLost = lostToday,
                satisfactionPercent = SatisfactionPercent
            };
            if (performanceTracker == null) performanceTracker = PerformanceTracker.Instance;
            if (performanceTracker != null) result = performanceTracker.Evaluate(result);

            if (result.fired)
            {
                // Fired = game over. Progress goes back to Day 1 now, so even quitting here restarts fresh.
                ResetSavedProgress();
            }
            else
            {
                if (result.bonusCents > 0) AddCoins(result.bonusCents);   // perfect-day bonus
                SaveSystem.SaveProgress(CurrentDay + 1, Coins);
            }
            GameEvents.RaiseDayEnded(result);         // customers walk out, flies are cleared, ...
            if (ManagerCatController.Instance == null) Invoke(nameof(ShowResults), dayEndDelaySeconds);
        }

        private void ShowResults() => SetState(GameState.Results);

        public void CompleteManagerEvaluation()
        {
            if (State == GameState.DayEnd) Invoke(nameof(ShowResults), dayEndDelaySeconds);
        }

        public void CompleteManagerTutorialIntro()
        {
            if (State != GameState.Title) SetState(GameState.Playing);
        }

        /// <summary>
        /// Title "New Game": wipes all saved data (including the "tutorial done" flag left by earlier
        /// playthroughs) and starts Day 1 with the full tutorial.
        /// </summary>
        public void NewGame()
        {
            CancelInvoke();
            SaveSystem.ClearSaveData();
            if (performanceTracker == null) performanceTracker = PerformanceTracker.Instance;
            if (performanceTracker != null) performanceTracker.ResetProgress();
            Coins = 0;
            CurrentDay = 1;
            TutorialManager tutorial = FindObjectOfType<TutorialManager>(true);
            if (tutorial != null) tutorial.StartTutorial();
            else SaveSystem.TutorialPending = true;
            GameEvents.RaiseCoinsChanged(Coins);
            Time.timeScale = 1f;
            SetState(GameState.Title);
            StartDay();
        }

        /// <summary>
        /// Title "Continue": loads the saved day and coins (upgrades are read from the save directly) and starts
        /// that day. Returns false, changing nothing, when there is no saved game.
        /// </summary>
        public bool ContinueGame()
        {
            if (!SaveSystem.HasSaveData()) return false;
            CancelInvoke();
            if (performanceTracker == null) performanceTracker = PerformanceTracker.Instance;
            if (performanceTracker != null) performanceTracker.ResetProgress();
            Coins = SaveSystem.LoadCoins();
            CurrentDay = SaveSystem.LoadDay();
            GameEvents.RaiseCoinsChanged(Coins);
            Time.timeScale = 1f;
            SetState(GameState.Title);
            StartDay();
            return true;
        }

        /// <summary>Game Over "Start again": same as New Game.</summary>
        public void HardResetAndStartTutorial() => NewGame();

        /// <summary>Back to a Day 1 save: no coins, no upgrades, mistakes cleared.</summary>
        private void ResetSavedProgress()
        {
            if (performanceTracker == null) performanceTracker = PerformanceTracker.Instance;
            if (performanceTracker != null) performanceTracker.ResetProgress();
            if (ShopManager.Instance != null) ShopManager.Instance.ResetAllProgress();
            SaveSystem.ResetAllProgress();
        }

        /// <summary>
        /// Pause menu "Save Progress": writes the current day and coins and marks the save as existing
        /// (upgrades are saved the moment they are bought). Continue restarts this day from its beginning.
        /// </summary>
        public void SaveProgressNow()
        {
            SaveSystem.SaveProgress(CurrentDay, Coins);
        }

        /// <summary>Title / pause menu "Quit". Stops play mode in the Editor.</summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Called by the Results screen's "Next day" button.</summary>
        public void NextDay()
        {
            CurrentDay++;
            StartDay();
        }

        public void TogglePause()
        {
            if (State == GameState.Paused)
            {
                Time.timeScale = 1f;
                SetState(stateBeforePause);
            }
            else if (State == GameState.Playing || State == GameState.FlyEvent)
            {
                stateBeforePause = State;
                Time.timeScale = 0f;
                SetState(GameState.Paused);
            }
        }

        public void SetState(GameState next)
        {
            if (next == State) return;
            GameState prev = State;
            State = next;
            GameEvents.RaiseStateChanged(prev, next);
        }

        // ------------------------------------------------------------ money

        public void AddCoins(int cents)
        {
            Coins += cents;
            SaveSystem.SaveCoins(Coins);
            GameEvents.RaiseCoinsChanged(Coins);
        }

        public bool TrySpend(int cents)
        {
            if (Coins < cents) return false;
            Coins -= cents;
            SaveSystem.SaveCoins(Coins);
            GameEvents.RaiseCoinsChanged(Coins);
            return true;
        }

        // ------------------------------------------------------------ event handlers

        private void HandleCustomerServed(Customer c, int payout)
        {
            AddCoins(payout);
            earnedToday += payout;
            servedToday++;
            // Served late still counts for something, but never less than 30%.
            AddSatisfaction(Mathf.Max(0.3f, c.Patience01));
        }

        private void HandleCustomerGaveUp(Customer c)
        {
            lostToday++;
            AddSatisfaction(0f);
        }

        private void AddSatisfaction(float value01)
        {
            satisfactionSum += value01;
            satisfactionCount++;
            GameEvents.RaiseSatisfactionChanged(SatisfactionPercent);
        }

        private void HandleFlyEventStarted(int _) { if (State == GameState.Playing) SetState(GameState.FlyEvent); }
        private void HandleFlyEventCleared() { if (State == GameState.FlyEvent) SetState(GameState.Playing); }

        [ContextMenu("Reset Save Data")]
        private void ResetSave()
        {
            if (ShopManager.Instance != null) ShopManager.Instance.ResetAllProgress();
            SaveSystem.ResetAllProgress();
            if (performanceTracker == null) performanceTracker = PerformanceTracker.Instance;
            if (performanceTracker != null) performanceTracker.ResetProgress();
            Coins = 0;
            CurrentDay = 1;
            GameEvents.RaiseCoinsChanged(Coins);
        }
    }
}