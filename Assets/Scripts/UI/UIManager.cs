using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// Updates the HUD (day/clock, satisfaction, money, player card) and shows/hides the Title,
    /// Pause and Results panels. It ONLY listens to GameEvents and calls GameManager from buttons;
    /// there is no game logic in here.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("HUD (top bar in the mockup)")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private TMP_Text dayLabel;
        [SerializeField] private TMP_Text clockLabel;
        [SerializeField] private TMP_Text satisfactionLabel;
        [SerializeField] private TMP_Text coinsLabel;

        [Header("Player card (centre of the mockup)")]
        [SerializeField] private TMP_Text playerNameLabel;
        [SerializeField] private TMP_Text playerBioLabel;

        [Header("Panels")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject resultsPanel;
        [SerializeField] private TMP_Text resultsText;

        [Header("Title (main menu) buttons")]
        [Tooltip("New Game. When empty, the first button under the title panel is used (the scene's StartButton).")]
        [SerializeField] private Button newGameButton;
        [Tooltip("Continue. When empty, a copy of the New Game button is made under it.")]
        [SerializeField] private Button continueButton;
        [Tooltip("Quit. When empty, a copy of the New Game button is made under it.")]
        [SerializeField] private Button titleQuitButton;
        [SerializeField] private float menuButtonSpacing = 150f;
        [SerializeField, Min(0.5f)] private float noSaveMessageSeconds = 2f;

        [Header("Pause menu buttons")]
        [Tooltip("Resume. When empty, the first button under the pause panel is used (the scene's ResumeButton).")]
        [SerializeField] private Button resumeButton;
        [Tooltip("Save Progress. When empty, a copy of the Resume button is made under it.")]
        [SerializeField] private Button pauseSaveButton;
        [Tooltip("Quit. When empty, a copy of the Resume button is made under it.")]
        [SerializeField] private Button pauseQuitButton;
        [SerializeField, Min(0.5f)] private float savedMessageSeconds = 1.5f;

        [Header("Results screen")]
        [Tooltip("Mint box behind the end-of-day numbers (Fill colour of the buttons).")]
        [SerializeField] private Color statsBoxColor = new Color(0.8352941f, 0.9019608f, 0.8156863f, 1f);
        [SerializeField] private float resultsButtonGap = 40f;

        private const string NewGameText = "시작하기";
        private const string ContinueText = "이어하기";
        private const string NoSaveText = "저장된 게임이 없습니다";
        private const string QuitText = "종료";
        private const string ResumeText = "재개";
        private const string SaveText = "진행 상황 저장";
        private const string SavedText = "저장되었습니다!";
        private const string ShopText = "[ 상점 ]";
        private const string NextDayText = "[ 다음 날 ]";
        private const string CloseShopText = "[ 닫기 ]";

        private GameObject shopModal;
        private TMP_Text shopCoinsLabel;

        private TMP_Text continueLabel, pauseSaveLabel;
        private Coroutine continueFeedback, saveFeedback;

        private void OnEnable()
        {
            GameEvents.StateChanged += HandleStateChanged;
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.DayEnded += HandleDayEnded;
            GameEvents.ClockChanged += HandleClockChanged;
            GameEvents.CoinsChanged += HandleCoinsChanged;
            GameEvents.SatisfactionChanged += HandleSatisfactionChanged;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= HandleStateChanged;
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.DayEnded -= HandleDayEnded;
            GameEvents.ClockChanged -= HandleClockChanged;
            GameEvents.CoinsChanged -= HandleCoinsChanged;
            GameEvents.SatisfactionChanged -= HandleSatisfactionChanged;
        }

        /// <summary>
        /// Draw order of the HUD canvas (first = bottom). The night overlay darkens the kitchen UI (dough, toppings)
        /// AND the HUD bar; the manager's dialogue / end-of-shift bubble sits above the overlay and the HUD;
        /// menus and result screens are on top of everything.
        /// </summary>
        public static readonly string[] CanvasLayerOrder =
        {
            "KitchenInteractionLayer", "TutorialInputBlocker", "HUD", "NightOverlay", "ManagerDialogue",
            "TitlePanel", "PausePanel", "ResultsPanel", "GameOverPanel",
        };

        /// <summary>Puts the canvas children named in <see cref="CanvasLayerOrder"/> into that order.</summary>
        public static void ApplyCanvasLayerOrder(Transform canvas)
        {
            if (canvas == null) return;
            int index = 0;
            foreach (string name in CanvasLayerOrder)
            {
                Transform child = canvas.Find(name);
                if (child == null) continue;
                child.SetSiblingIndex(index++);
            }
        }

        private void Awake()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            ApplyCanvasLayerOrder(canvas != null ? canvas.rootCanvas.transform : transform);
            EnsureMenuButtons();
            LocalizeStaticTexts();
            BuildResultsLayout();    // before ShopManager.Start clones the shop rows into the shop modal
        }

        private void Start()
        {
            if (playerNameLabel != null) playerNameLabel.text = SaveSystem.PlayerName;
            if (playerBioLabel != null) playerBioLabel.text = SaveSystem.PlayerBio;

            HandleCoinsChanged(GameManager.Instance.Coins);
            HandleSatisfactionChanged(100f);
            HandleDayStarted(GameManager.Instance.CurrentDay);
            ApplyState(GameManager.Instance.State);
        }

        // ---- Button hooks (the scene's StartButton / ResumeButton / PauseButton call these from OnClick) ----

        /// <summary>Title "New Game" (the scene's StartButton): clears every save and starts Day 1 with the tutorial.</summary>
        public void OnStartPressed() => OnNewGamePressed();
        public void OnNewGamePressed() => GameManager.Instance.NewGame();
        public void OnPausePressed() => GameManager.Instance.TogglePause();
        public void OnNextDayPressed() => GameManager.Instance.NextDay();

        /// <summary>Title "Continue": loads the saved day, or says there is no save for a moment.</summary>
        public void OnContinuePressed()
        {
            if (GameManager.Instance.ContinueGame()) return;
            if (continueLabel == null) return;
            if (continueFeedback != null) StopCoroutine(continueFeedback);
            continueFeedback = StartCoroutine(FlashLabel(continueLabel, NoSaveText, ContinueText, noSaveMessageSeconds,
                () => continueFeedback = null));
        }

        /// <summary>Pause "Resume": closes the pause menu and sets Time.timeScale back to 1.</summary>
        public void OnResumePressed()
        {
            if (GameManager.Instance.State == GameState.Paused) GameManager.Instance.TogglePause();
        }

        /// <summary>Pause "Save Progress": day, cash and upgrades are saved; the label confirms it briefly.</summary>
        public void OnSavePressed()
        {
            GameManager.Instance.SaveProgressNow();
            if (pauseSaveLabel == null) return;
            if (saveFeedback != null) StopCoroutine(saveFeedback);
            saveFeedback = StartCoroutine(FlashLabel(pauseSaveLabel, SavedText, SaveText, savedMessageSeconds,
                () => saveFeedback = null));
        }

        public void OnQuitPressed() => GameManager.Instance.QuitGame();

        // Realtime wait: the pause menu runs with Time.timeScale = 0.
        private static IEnumerator FlashLabel(TMP_Text label, string message, string normal, float seconds, System.Action done)
        {
            label.text = message;
            yield return new WaitForSecondsRealtime(seconds);
            label.text = normal;
            done?.Invoke();
        }

        /// <summary>
        /// Title: NEW GAME / CONTINUE / QUIT.  Pause: RESUME / SAVE PROGRESS / QUIT.
        /// Missing buttons are copied from the scene's StartButton / ResumeButton, so nothing has to be built by hand.
        /// </summary>
        private void EnsureMenuButtons()
        {
            // ---- title
            if (newGameButton == null) newGameButton = FirstButton(titlePanel);
            if (newGameButton != null)
            {
                SetLabel(newGameButton, NewGameText);
                if (!HasPersistentCall(newGameButton, nameof(OnStartPressed), nameof(OnNewGamePressed)))
                    newGameButton.onClick.AddListener(OnNewGamePressed);
            }
            if (continueButton == null) continueButton = CloneMenuButton(newGameButton, "ContinueButton", 1, 0.8f);
            if (titleQuitButton == null) titleQuitButton = CloneMenuButton(newGameButton, "QuitButton", 2, 0.8f);
            if (continueButton != null)
            {
                continueButton.onClick.AddListener(OnContinuePressed);
                continueLabel = SetLabel(continueButton, ContinueText);
            }
            if (titleQuitButton != null)
            {
                titleQuitButton.onClick.AddListener(OnQuitPressed);
                SetLabel(titleQuitButton, QuitText);
            }

            // ---- pause
            if (resumeButton == null) resumeButton = FirstButton(pausePanel);
            if (resumeButton == null) return;
            SetLabel(resumeButton, ResumeText);
            if (!HasPersistentCall(resumeButton, nameof(OnPausePressed), nameof(OnResumePressed)))
                resumeButton.onClick.AddListener(OnResumePressed);
            bool madePauseButtons = pauseSaveButton == null || pauseQuitButton == null;
            if (pauseSaveButton == null) pauseSaveButton = CloneMenuButton(resumeButton, "SaveProgressButton", 1, 1f);
            if (pauseQuitButton == null) pauseQuitButton = CloneMenuButton(resumeButton, "QuitButton", 2, 1f);
            pauseSaveButton.onClick.AddListener(OnSavePressed);
            pauseSaveLabel = SetLabel(pauseSaveButton, SaveText);
            pauseQuitButton.onClick.AddListener(OnQuitPressed);
            SetLabel(pauseQuitButton, QuitText);
            if (madePauseButtons) LayoutPauseCard();
        }

        /// <summary>Makes the pause card tall enough for three stacked buttons under its title.</summary>
        private void LayoutPauseCard()
        {
            RectTransform card = resumeButton.transform.parent as RectTransform;
            if (card == null) return;
            RectTransform resume = (RectTransform)resumeButton.transform;
            float step = resume.sizeDelta.y + 35f;
            card.sizeDelta = new Vector2(card.sizeDelta.x, 200f + step * 3f + 40f);
            float top = card.sizeDelta.y * 0.5f;
            Transform title = card.Find("Title");
            if (title is RectTransform titleRect) titleRect.anchoredPosition = new Vector2(0f, top - 100f);
            float first = top - 200f - resume.sizeDelta.y * 0.5f;
            resume.anchoredPosition = new Vector2(0f, first);
            ((RectTransform)pauseSaveButton.transform).anchoredPosition = new Vector2(0f, first - step);
            ((RectTransform)pauseQuitButton.transform).anchoredPosition = new Vector2(0f, first - step * 2f);
        }

        private static Button FirstButton(GameObject panel) =>
            panel != null ? panel.GetComponentInChildren<Button>(true) : null;

        private static bool HasPersistentCall(Button button, params string[] methods)
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (System.Array.IndexOf(methods, button.onClick.GetPersistentMethodName(i)) >= 0) return true;
            return false;
        }

        private static TMP_Text SetLabel(Button button, string text)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return null;
            label.text = text;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = 14f;
                label.enableAutoSizing = true;      // long messages ("저장된 게임이 없습니다") shrink to fit
            }
            return label;
        }

        private Button CloneMenuButton(Button template, string name, int slot, float scale)
        {
            if (template == null) return null;
            Button copy = Instantiate(template, template.transform.parent);
            copy.name = name;
            copy.onClick = new Button.ButtonClickedEvent();   // drop the copied binding (Start / Resume)
            RectTransform t = (RectTransform)template.transform, c = (RectTransform)copy.transform;
            c.sizeDelta = t.sizeDelta * scale;
            c.anchoredPosition = t.anchoredPosition + Vector2.down * (menuButtonSpacing * slot - t.sizeDelta.y * (1f - scale) * 0.5f);
            foreach (TMP_Text label in copy.GetComponentsInChildren<TMP_Text>(true))
            {
                RectTransform lr = label.rectTransform;
                if (lr.anchorMin == lr.anchorMax) lr.sizeDelta = c.sizeDelta - new Vector2(24f, 12f);
            }
            return copy;
        }

        // ---- Event handlers ----
        private void HandleStateChanged(GameState from, GameState to) => ApplyState(to);

        private void ApplyState(GameState state)
        {
            if (titlePanel != null) titlePanel.SetActive(state == GameState.Title);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (resultsPanel != null) resultsPanel.SetActive(state == GameState.Results);
            if (state != GameState.Results) ShowShop(false);
            if (hudRoot != null) hudRoot.SetActive(state != GameState.Title);
        }

        private void HandleDayStarted(int day)
        {
            if (dayLabel != null) dayLabel.text = day + "일차";
        }

        private void HandleDayEnded(DayResult r)
        {
            if (resultsText == null) return;
            resultsText.text =
                "<size=120%>" + r.day + "일차 종료!</size>\n" +
                "수익: " + Money.Format(r.earnedCents) + "\n" +
                "서빙 완료: " + r.customersServed + "\n" +
                "놓친 손님: " + r.customersLost + "\n" +
                "만족도: " + Mathf.RoundToInt(r.satisfactionPercent) + "%\n" +
                "실수: " + r.negativePoints + "\n" +
                (r.badWork ? "아쉽네요"
                           : "참 잘했어요" + (r.bonusCents > 0 ? " \u00b7 완벽 보너스 " + Money.Format(r.bonusCents) : ""));
        }

        private void HandleClockChanged(int hour, int minute)
        {
            if (clockLabel == null) return;
            string prefix = hour >= 12 ? "오후" : "오전";
            int h12 = hour % 12 == 0 ? 12 : hour % 12;
            clockLabel.text = string.Format("{0} {1}:{2:00}", prefix, h12, minute);
        }

        private void HandleCoinsChanged(int cents)
        {
            if (coinsLabel != null) coinsLabel.text = Money.Format(cents);
            if (shopCoinsLabel != null) shopCoinsLabel.text = "보유 금액: " + Money.Format(cents);
        }

        // ------------------------------------------------------------ static scene texts

        /// <summary>Korean for the scene's fixed labels (the scene file keeps them too; this covers older copies).</summary>
        private void LocalizeStaticTexts()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Transform root = canvas != null ? canvas.rootCanvas.transform : transform;
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                switch (t.text.Trim())
                {
                    case "PAUSED": t.text = "일시정지"; break;
                    case "CONTINUE": t.text = "계속"; break;
                    case "NEXT DAY": t.text = NextDayText; break;
                    case "START AGAIN?": case "START AGAIN": t.text = "다시 시작"; break;
                    case "GAME OVER": t.text = "게임 오버"; break;
                    case "FIRED": t.text = "해고"; break;
                    case "a cozy little kitchen": t.text = "아늑한 작은 주방"; break;
                    case "Welcome to my kitchen.": t.text = "어서 와요!"; break;
                    case "Day complete!": t.text = "하루 종료!"; break;
                }
            }
        }

        // ------------------------------------------------------------ results screen + shop modal

        /// <summary>
        /// Results card: the numbers sit in a mint box and always fit it (auto-size + padding); below it two
        /// buttons side by side: [ 상점 ] opens the shop as a pop-up, [ 다음 날 ] starts the next day.
        /// </summary>
        private void BuildResultsLayout()
        {
            if (resultsPanel == null || resultsText == null) return;
            RectTransform card = resultsText.transform.parent as RectTransform;
            if (card == null) return;
            Transform nextDay = card.Find("NextDayButton");
            Button nextDayButton = nextDay != null ? nextDay.GetComponent<Button>() : null;

            // ---- stats in a mint box
            Image fill = card.Find("Fill") != null ? card.Find("Fill").GetComponent<Image>() : null;
            GameObject box = new GameObject("StatsBox", typeof(RectTransform), typeof(Image));
            RectTransform boxRect = (RectTransform)box.transform;
            boxRect.SetParent(card, false);
            boxRect.SetSiblingIndex(resultsText.transform.GetSiblingIndex());
            boxRect.anchorMin = new Vector2(0f, 0.27f);
            boxRect.anchorMax = new Vector2(1f, 1f);
            boxRect.offsetMin = new Vector2(48f, 0f);
            boxRect.offsetMax = new Vector2(-48f, -48f);
            Image boxImage = box.GetComponent<Image>();
            boxImage.color = statsBoxColor;
            boxImage.raycastTarget = false;
            if (fill != null) { boxImage.sprite = fill.sprite; boxImage.type = fill.type; }

            RectTransform textRect = resultsText.rectTransform;
            textRect.SetParent(boxRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.offsetMin = new Vector2(36f, 24f);       // padding inside the mint box
            textRect.offsetMax = new Vector2(-36f, -24f);
            resultsText.enableAutoSizing = true;              // best fit
            resultsText.fontSizeMin = 16f;
            resultsText.fontSizeMax = 46f;
            resultsText.enableWordWrapping = true;
            resultsText.overflowMode = TextOverflowModes.Overflow;
            resultsText.alignment = TextAlignmentOptions.Center;
            resultsText.lineSpacing = 0f;

            // ---- [ 상점 ] and [ 다음 날 ] side by side
            if (nextDayButton == null) return;
            RectTransform next = (RectTransform)nextDayButton.transform;
            Vector2 size = new Vector2((card.sizeDelta.x - 96f - resultsButtonGap) * 0.5f, next.sizeDelta.y);
            float y = -card.sizeDelta.y * 0.5f + 48f + size.y * 0.5f;
            next.sizeDelta = size;
            next.anchoredPosition = new Vector2((size.x + resultsButtonGap) * 0.5f, y);
            FitButtonLabel(nextDayButton, NextDayText);

            Button shopButton = Instantiate(nextDayButton, card);
            shopButton.name = "ShopButton";
            shopButton.onClick = new Button.ButtonClickedEvent();
            shopButton.onClick.AddListener(() => ShowShop(true));
            ((RectTransform)shopButton.transform).anchoredPosition = new Vector2(-(size.x + resultsButtonGap) * 0.5f, y);
            FitButtonLabel(shopButton, ShopText);

            BuildShopModal(card, nextDayButton);
        }

        private static void FitButtonLabel(Button button, string text)
        {
            TMP_Text label = SetLabel(button, text);
            if (label == null) return;
            RectTransform lr = label.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(12f, 6f);
            lr.offsetMax = new Vector2(-12f, -6f);
            label.enableWordWrapping = false;
        }

        /// <summary>Pop-up over the results card with every shop row, the cash line and a close button.</summary>
        private void BuildShopModal(RectTransform resultsCard, Button buttonTemplate)
        {
            shopModal = new GameObject("ShopModal", typeof(RectTransform), typeof(Image));
            RectTransform modal = (RectTransform)shopModal.transform;
            modal.SetParent(resultsPanel.transform, false);
            modal.anchorMin = Vector2.zero;
            modal.anchorMax = Vector2.one;
            modal.offsetMin = new Vector2(-20f, -20f);
            modal.offsetMax = new Vector2(20f, 20f);
            Image dim = shopModal.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.5f);
            dim.raycastTarget = true;                          // clicks never reach the results card behind

            // Same look as the results card: brown frame + cream fill.
            GameObject cardGO = new GameObject("ShopCard", typeof(RectTransform), typeof(Image));
            RectTransform shopCard = (RectTransform)cardGO.transform;
            shopCard.SetParent(modal, false);
            Image frame = cardGO.GetComponent<Image>(), source = resultsCard.GetComponent<Image>();
            if (source != null) { frame.sprite = source.sprite; frame.type = source.type; frame.color = source.color; }
            Transform fillSource = resultsCard.Find("Fill");
            if (fillSource != null) Instantiate(fillSource.gameObject, shopCard).name = "Fill";
            shopCard.anchorMin = shopCard.anchorMax = new Vector2(0.5f, 0.5f);
            shopCard.anchoredPosition = Vector2.zero;
            shopCard.sizeDelta = new Vector2(900f, 680f);
            float top = shopCard.sizeDelta.y * 0.5f;

            TMP_Text title = MakeLabel(shopCard, "Title", "상점", resultsText, 56f, new Vector2(0f, top - 62f), new Vector2(800f, 80f));
            title.fontStyle = FontStyles.Bold;
            shopCoinsLabel = MakeLabel(shopCard, "Coins", "", resultsText, 32f, new Vector2(0f, top - 122f), new Vector2(800f, 44f));
            if (GameManager.Instance != null) shopCoinsLabel.text = "보유 금액: " + Money.Format(GameManager.Instance.Coins);

            // Move the scene's shop row(s) into the pop-up; ShopManager stacks the other upgrades under the first.
            float rowY = top - 210f;
            int n = 0;
            foreach (ShopItemButton row in resultsCard.GetComponentsInChildren<ShopItemButton>(true))
            {
                RectTransform r = (RectTransform)row.transform;
                r.SetParent(shopCard, false);
                r.anchoredPosition = new Vector2(0f, rowY - 98f * n++);
            }

            Button close = Instantiate(buttonTemplate, shopCard);
            close.name = "CloseShopButton";
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(() => ShowShop(false));
            RectTransform closeRect = (RectTransform)close.transform;
            closeRect.sizeDelta = new Vector2(320f, 100f);
            closeRect.anchoredPosition = new Vector2(0f, -top + 48f + 50f);
            FitButtonLabel(close, CloseShopText);

            shopModal.SetActive(false);
        }

        private static TMP_Text MakeLabel(RectTransform parent, string name, string text, TMP_Text style, float size,
                                          Vector2 pos, Vector2 box)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            if (style != null) { t.font = style.font; t.fontSharedMaterial = style.fontSharedMaterial; t.color = style.color; }
            t.text = text;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = 14f;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>[ 상점 ] opens the shop pop-up over the results; [ 닫기 ] closes it.</summary>
        public void ShowShop(bool show)
        {
            if (shopModal == null) return;
            shopModal.SetActive(show);
            if (show)
            {
                shopModal.transform.SetAsLastSibling();
                if (GameManager.Instance != null) HandleCoinsChanged(GameManager.Instance.Coins);
                KoreanFont.Apply(shopModal);
            }
        }

        private void HandleSatisfactionChanged(float percent)
        {
            if (satisfactionLabel != null) satisfactionLabel.text = Mathf.RoundToInt(percent) + "%";
        }
    }
}
