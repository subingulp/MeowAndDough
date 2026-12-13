using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>Manager NPC movement, day review, emotional presentation and Day 1 guidance.</summary>
    public class ManagerCatController : MonoBehaviour
    {
        public static ManagerCatController Instance { get; private set; }
        [Header("Movement")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Transform walkVisual;
        [SerializeField] private Transform centerPoint;
        [SerializeField] private float walkSpeed = 2.4f;
        [SerializeField] private float offscreenMargin = 2f;
        [Header("Dialogue")]
        [SerializeField] private GameObject dialogueRoot;
        [SerializeField] private GameObject tutorialUiBlocker;
        [SerializeField] private TMP_Text dialogueText;
        [SerializeField] private Button continueButton;
        [SerializeField] private GameOverUI gameOverUI;
        [SerializeField] private TutorialManager tutorialManager;
        [SerializeField] private GameObject[] hideWhileManagerOnScreen;
        [Header("Expressions")]
        [SerializeField] private Sprite neutralSprite;
        [SerializeField] private Sprite angrySprite;
        [SerializeField] private Sprite furiousSprite;
        [SerializeField] private float shakeIntensity = 0.12f;
        [Tooltip("Camera shake strength (world units) when the player gets fired.")]
        [SerializeField] private float firedCameraShake = 0.18f;
        [Header("Idle spot (between days and after the tutorial)")]
        [Tooltip("Gap (world units) between the manager and the right edge of the visible kitchen.")]
        [SerializeField] private float cornerInset = 0.3f;
        [Header("Mistake reaction bubble")]
        [SerializeField] private Sprite reactionBubbleSprite;
        [Tooltip("One of these pops up above the manager after every mistake.")]
        [SerializeField] private string[] mistakeLines = { "진짜요?", "정말요?" };
        [SerializeField, Min(0.2f)] private float reactionSeconds = 1.6f;
        [SerializeField] private Vector2 reactionBubbleSize = new Vector2(2.4f, 1f);
        [Tooltip("Drawn above customers and the counter so it is always readable.")]
        [SerializeField] private int reactionSortingOrder = 40;
        [Header("End-of-day speech bubble")]
        [Tooltip("Size (canvas units) of the dialogue card while it is a speech bubble above the manager's head.")]
        [SerializeField] private Vector2 evaluationBubbleSize = new Vector2(560f, 250f);
        [Tooltip("Gap (world units) between the top of the manager's head and the bubble's tail.")]
        [SerializeField] private float evaluationBubbleHeadGap = 0.15f;
        [SerializeField] private float evaluationTailSize = 34f;

        private bool tutorialPending;
        private bool evaluationActive;
        private bool tutorialStepWaiting;
        private int tutorialStage;
        private RecipeData tutorialRecipe;
        private Coroutine flow;
        private Vector3 visualBaseScale;
        private bool instructionShown;          // the current tutorial stage already showed its "how to" line
        private int lastContinueFrame = -1;
        private GameObject reactionRoot;
        private bool evaluationFired;           // the day being evaluated ended with the player fired
        private Coroutine reactionRoutine;
        private TextMeshPro reactionText;

        // dialogue card as a speech bubble above the manager (end-of-day evaluation)
        private RectTransform dialogueCard;
        private RectTransform bubbleTail;
        private bool cardAboveHead;
        private Vector2 cardAnchorMin, cardAnchorMax, cardPivot, cardOffsetMin, cardOffsetMax;

        private void Awake()
        {
            Instance = this;
            if (walkVisual == null) walkVisual = transform;
            visualBaseScale = walkVisual.localScale;
            if (body != null && neutralSprite != null) body.sprite = neutralSprite;
            if (dialogueRoot != null) dialogueRoot.SetActive(false);
            if (dialogueText != null && !dialogueText.enableAutoSizing)
            {
                // Longer instructions shrink to fit the card instead of spilling past it.
                dialogueText.fontSizeMax = dialogueText.fontSize;
                dialogueText.fontSizeMin = Mathf.Min(18f, dialogueText.fontSize);
                dialogueText.enableAutoSizing = true;
            }
            // The scene binds OnClick -> OnContinueButtonClicked in the Inspector. Only add a runtime listener
            // when that persistent binding is missing, so one click never advances the dialogue twice.
            if (continueButton != null && !HasPersistentContinueBinding())
                continueButton.onClick.AddListener(OnContinueButtonClicked);
            BuildReactionBubble();
            if (dialogueRoot != null)
                dialogueCard = dialogueRoot.transform.Find("DialogueCard") as RectTransform;
            if (dialogueCard == null && dialogueText != null) dialogueCard = dialogueText.transform.parent as RectTransform;
        }

        private void LateUpdate()
        {
            if (cardAboveHead && dialogueRoot != null && dialogueRoot.activeInHierarchy) PlaceCardAboveHead();
        }

        // ------------------------------------------------------------ evaluation speech bubble

        /// <summary>Turns the dialogue card into a speech bubble anchored above the manager's head (or back).</summary>
        private void SetCardAboveHead(bool on)
        {
            if (dialogueCard == null || on == cardAboveHead) return;
            cardAboveHead = on;
            if (on)
            {
                cardAnchorMin = dialogueCard.anchorMin; cardAnchorMax = dialogueCard.anchorMax;
                cardPivot = dialogueCard.pivot;
                cardOffsetMin = dialogueCard.offsetMin; cardOffsetMax = dialogueCard.offsetMax;
                dialogueCard.anchorMin = dialogueCard.anchorMax = new Vector2(0.5f, 0.5f);
                dialogueCard.pivot = new Vector2(0.5f, 0f);
                dialogueCard.sizeDelta = evaluationBubbleSize;
                EnsureBubbleTail();
                PlaceCardAboveHead();
            }
            else
            {
                dialogueCard.anchorMin = cardAnchorMin; dialogueCard.anchorMax = cardAnchorMax;
                dialogueCard.pivot = cardPivot;
                dialogueCard.offsetMin = cardOffsetMin; dialogueCard.offsetMax = cardOffsetMax;
            }
            if (bubbleTail != null) bubbleTail.gameObject.SetActive(on);
        }

        private void EnsureBubbleTail()
        {
            if (bubbleTail != null) return;
            Image cardImage = dialogueCard.GetComponent<Image>();
            GameObject tail = new GameObject("SpeechTail", typeof(RectTransform), typeof(Image));
            bubbleTail = (RectTransform)tail.transform;
            bubbleTail.SetParent(dialogueCard, false);
            bubbleTail.SetAsFirstSibling();                       // behind the card's text and button
            bubbleTail.anchorMin = bubbleTail.anchorMax = new Vector2(0.5f, 0f);
            bubbleTail.pivot = new Vector2(0.5f, 0.5f);
            bubbleTail.sizeDelta = new Vector2(evaluationTailSize, evaluationTailSize);
            bubbleTail.localRotation = Quaternion.Euler(0f, 0f, 45f);   // a diamond: its lower half is the tail
            Image img = tail.GetComponent<Image>();
            img.color = cardImage != null ? cardImage.color : new Color(0.35f, 0.27f, 0.21f);
            img.raycastTarget = false;
        }

        private void PlaceCardAboveHead()
        {
            Camera cam = Camera.main;
            RectTransform parent = dialogueCard.parent as RectTransform;
            Canvas canvas = dialogueCard.GetComponentInParent<Canvas>();
            if (cam == null || parent == null || canvas == null) return;

            float headY = body != null ? body.bounds.max.y : transform.position.y + 2f;
            Vector3 head = new Vector3(transform.position.x, headY + evaluationBubbleHeadGap, transform.position.z);
            Vector2 screen = cam.WorldToScreenPoint(head);
            Camera uiCam = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local)) return;

            float tailDrop = evaluationTailSize * 0.5f;
            Vector2 size = dialogueCard.rect.size;
            Rect area = parent.rect;
            Vector2 pos = new Vector2(local.x, local.y + tailDrop);
            pos.x = Mathf.Clamp(pos.x, area.xMin + size.x * 0.5f + 12f, area.xMax - size.x * 0.5f - 12f);
            pos.y = Mathf.Min(pos.y, area.yMax - size.y - 12f);
            dialogueCard.localPosition = new Vector3(pos.x, pos.y, 0f);

            if (bubbleTail != null)   // keep the tail pointing at the head even when the card was clamped
            {
                float tx = Mathf.Clamp(local.x - pos.x, -size.x * 0.5f + evaluationTailSize, size.x * 0.5f - evaluationTailSize);
                bubbleTail.anchoredPosition = new Vector2(tx, 0f);
            }
        }

        private bool HasPersistentContinueBinding()
        {
            for (int i = 0; i < continueButton.onClick.GetPersistentEventCount(); i++)
                if (continueButton.onClick.GetPersistentTarget(i) == this
                    && continueButton.onClick.GetPersistentMethodName(i) == nameof(OnContinueButtonClicked))
                    return true;
            return false;
        }

        /// <summary>Bound to the tutorial dialogue's CONTINUE button (Button.onClick).</summary>
        public void OnContinueButtonClicked()
        {
            if (lastContinueFrame == Time.frameCount) return;    // one advance per click
            lastContinueFrame = Time.frameCount;
            ContinueDialogue();
        }
        private void OnEnable()
        {
            GameEvents.DayStarted += OnDayStarted;
            GameEvents.DayEnded += OnDayEnded;
            GameEvents.CustomerServed += OnCustomerServed;
            GameEvents.CookingStarted += OnCookingStarted;
            GameEvents.FoodReady += OnFoodReady;
            GameEvents.FoodPickedUp += OnFoodPickedUp;
            GameEvents.DishPlacedOnTray += OnDishPlacedOnTray;
            GameEvents.DoughPlaced += OnDoughPlaced;
            GameEvents.PlatePrepared += OnPlatePrepared;
            GameEvents.FoodDiscarded += OnFoodDiscarded;
            GameEvents.FlyEventCleared += OnFlyEventCleared;
            GameEvents.MistakeMade += OnMistakeMade;
        }
        private void OnDisable()
        {
            GameEvents.DayStarted -= OnDayStarted;
            GameEvents.DayEnded -= OnDayEnded;
            GameEvents.CustomerServed -= OnCustomerServed;
            GameEvents.CookingStarted -= OnCookingStarted;
            GameEvents.FoodReady -= OnFoodReady;
            GameEvents.FoodPickedUp -= OnFoodPickedUp;
            GameEvents.DishPlacedOnTray -= OnDishPlacedOnTray;
            GameEvents.DoughPlaced -= OnDoughPlaced;
            GameEvents.PlatePrepared -= OnPlatePrepared;
            GameEvents.FoodDiscarded -= OnFoodDiscarded;
            GameEvents.FlyEventCleared -= OnFlyEventCleared;
            GameEvents.MistakeMade -= OnMistakeMade;
            if (Instance == this) Instance = null;
        }
        private void OnDayStarted(int day)
        {
            if (day == 1 && SaveSystem.TutorialPending)
            {
                if (dialogueRoot != null) dialogueRoot.SetActive(false);
                if (gameOverUI != null) gameOverUI.Hide();
                SetPlayerCardLabelsVisible(false);
                if (body != null) body.color = Color.white;
                evaluationActive = false;
                tutorialStepWaiting = false;
                Rect visible = ScreenFitter.Instance != null
                    ? ScreenFitter.Instance.VisibleWorldRect
                    : ScreenFitter.GetVisibleWorldRect(Camera.main);
                Vector3 resetPosition = transform.position;
                transform.position = new Vector3(visible.xMin - offscreenMargin, resetPosition.y, resetPosition.z);
                tutorialPending = true;
                tutorialStage = 0;
                if (tutorialManager != null) tutorialManager.SetDoughPlacementAllowed(false);
                SetWorldInputLocked(true);
                SetCardAboveHead(false);
                flow = StartCoroutine(EnterAndGreet("어서 와요, 제 주방에 온 걸 환영해요! 요리하고, 서빙하고, 가게를 깨끗하게 지키는 법을 알려 줄게요."));
            }
            else
            {
                // A normal day: the manager waits in the far-right corner, behind the customers.
                if (flow != null) StopCoroutine(flow);
                if (dialogueRoot != null) dialogueRoot.SetActive(false);
                SetCardAboveHead(false);
                if (gameOverUI != null) gameOverUI.Hide();
                evaluationActive = false;
                tutorialStepWaiting = false;
                tutorialPending = false;
                SetExpression(neutralSprite, Color.white);
                SetPlayerCardLabelsVisible(true);
                flow = StartCoroutine(WalkTo(CornerPoint()));
            }
        }
        private void OnDayEnded(DayResult result)
        {
            if (flow != null) StopCoroutine(flow);
            flow = StartCoroutine(EvaluateDay(result));
        }
        private IEnumerator EnterAndGreet(string greeting)
        {
            yield return WalkToCenter();
            ShowDialogue(greeting);
            tutorialStepWaiting = true;
        }
        private IEnumerator EvaluateDay(DayResult result)
        {
            evaluationActive = true;
            evaluationFired = result.fired;
            HideReaction();
            SetPlayerCardLabelsVisible(false);
            SetExpression(neutralSprite, Color.white);
            // Walks from wherever it is (normally the far-right corner) up to the counter.
            yield return WalkToCenter();
            SetCardAboveHead(true);     // the feedback is a speech bubble above the manager's head

            int mistakes = result.negativePoints;
            if (result.fired)
            {
                SetExpression(furiousSprite, new Color(1f, 0.2f, 0.2f));
                StartCoroutine(CameraShake(1.15f, firedCameraShake));
                yield return Shake(1.15f);
                ShowDialogue("해고입니다! 오늘 실수가 " + mistakes + "번이나 나왔어요. 당장 나가 주세요!");
                if (gameOverUI != null) gameOverUI.Show("해고\n게임 오버");
            }
            else if (result.badWork)
            {
                SetExpression(angrySprite, new Color(1f, 0.42f, 0.36f));
                yield return Shake(0.7f);
                ShowDialogue("오늘 실수가 좀 많네요... (실수 " + mistakes + "번) 내일도 이러면 해고예요!");
            }
            else
            {
                SetExpression(neutralSprite, Color.white);
                string pay = "수고했어요! 오늘 " + Money.Format(result.earnedCents) + " 버셨네요.";
                if (result.bonusCents > 0)
                    pay += " 실수 하나 없이 완벽해요! 보너스 " + Money.Format(result.bonusCents) + "도 드릴게요!";
                ShowDialogue(pay);
            }
            tutorialStepWaiting = true;
        }
        private void SetExpression(Sprite sprite, Color tint)
        {
            if (body == null) return;
            if (sprite != null) body.sprite = sprite;
            body.color = tint;
        }

        /// <summary>Far-right corner of the visible kitchen, at the manager's own height.</summary>
        private Vector3 CornerPoint()
        {
            Rect visible = ScreenFitter.Instance != null
                ? ScreenFitter.Instance.VisibleWorldRect
                : ScreenFitter.GetVisibleWorldRect(Camera.main);
            float halfWidth = body != null ? body.bounds.extents.x : 0.8f;
            Vector3 p = transform.position;
            return new Vector3(visible.xMax - halfWidth - cornerInset, p.y, p.z);
        }

        private IEnumerator WalkToCenter() => WalkTo(centerPoint != null ? centerPoint.position : Vector3.zero);

        private IEnumerator WalkTo(Vector3 target)
        {
            target.y = transform.position.y;
            target.z = transform.position.z;
            float bobTimer = 0f;
            yield return CustomerManager.WalkAlongPath(transform, target, walkSpeed, () =>
            {
                bobTimer += Time.deltaTime * 9f;
                float bounce = Mathf.Abs(Mathf.Sin(bobTimer));
                float squash = (bounce - 0.5f) * 0.08f;
                walkVisual.localPosition = Vector3.up * (bounce * 0.09f);
                walkVisual.localScale = new Vector3(visualBaseScale.x * (1f - squash),
                    visualBaseScale.y * (1f + squash), visualBaseScale.z);
            });
            walkVisual.localPosition = Vector3.zero;
            walkVisual.localScale = visualBaseScale;
        }
        private IEnumerator Shake(float seconds)
        {
            Vector3 basePos = walkVisual.localPosition;
            float timer = 0f;
            while (timer < seconds)
            {
                timer += Time.deltaTime;
                walkVisual.localPosition = basePos + (Vector3)Random.insideUnitCircle * shakeIntensity;
                yield return null;
            }
            walkVisual.localPosition = basePos;
        }
        private IEnumerator CameraShake(float seconds, float amplitude)
        {
            Camera cam = Camera.main;
            if (cam == null || amplitude <= 0f) yield break;
            Transform t = cam.transform;
            Vector3 basePos = t.position;
            float timer = 0f;
            while (timer < seconds)
            {
                timer += Time.deltaTime;
                float fade = 1f - Mathf.Clamp01(timer / seconds);
                Vector2 o = Random.insideUnitCircle * amplitude * fade;
                t.position = basePos + new Vector3(o.x, o.y, 0f);
                yield return null;
            }
            t.position = basePos;
        }

        // ------------------------------------------------------------ "진짜요?" reaction

        private void BuildReactionBubble()
        {
            reactionRoot = new GameObject("ReactionBubble");
            reactionRoot.transform.SetParent(transform, false);
            if (reactionBubbleSprite != null)
            {
                SpriteRenderer bubble = reactionRoot.AddComponent<SpriteRenderer>();
                bubble.sprite = reactionBubbleSprite;
                bubble.drawMode = SpriteDrawMode.Sliced;
                bubble.size = reactionBubbleSize;
                bubble.sortingOrder = reactionSortingOrder;
            }
            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(reactionRoot.transform, false);
            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.text = mistakeLines != null && mistakeLines.Length > 0 ? mistakeLines[0] : "진짜요?";
            text.fontSize = 5f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.color = new Color(0.27f, 0.2f, 0.17f);
            text.rectTransform.sizeDelta = reactionBubbleSize;
            text.sortingOrder = reactionSortingOrder + 1;
            reactionText = text;
            reactionRoot.SetActive(false);
        }

        private void OnMistakeMade(MistakeKind kind)
        {
            if (reactionRoot == null || !isActiveAndEnabled || evaluationActive) return;
            float headY = body != null ? body.bounds.max.y : transform.position.y + 2f;
            reactionRoot.transform.position = new Vector3(transform.position.x,
                headY + reactionBubbleSize.y * 0.5f + 0.15f, transform.position.z);
            if (reactionRoutine != null) StopCoroutine(reactionRoutine);
            reactionRoutine = StartCoroutine(ShowReaction());
        }

        private IEnumerator ShowReaction()
        {
            if (reactionText != null && mistakeLines != null && mistakeLines.Length > 0)
                reactionText.text = mistakeLines[Random.Range(0, mistakeLines.Length)];
            reactionRoot.SetActive(true);
            StartCoroutine(Juice.Pop(reactionRoot.transform, 1.15f, 0.15f));
            yield return new WaitForSeconds(reactionSeconds);
            reactionRoot.SetActive(false);
            reactionRoutine = null;
        }

        private void HideReaction()
        {
            if (reactionRoutine != null) { StopCoroutine(reactionRoutine); reactionRoutine = null; }
            if (reactionRoot != null) reactionRoot.SetActive(false);
        }

        private void ShowDialogue(string text)
        {
            if (dialogueText != null) dialogueText.text = text;
            if (dialogueRoot != null) dialogueRoot.SetActive(true);
            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.interactable = true;
                // The button's own Image is what the GraphicRaycaster hits; it must always receive clicks.
                if (continueButton.targetGraphic != null) continueButton.targetGraphic.raycastTarget = true;
            }
            KeepDialogueAboveBlocker();
            tutorialStepWaiting = true;
        }

        /// <summary>The full-screen TutorialInputBlocker must always sit BELOW the dialogue, or it eats the CONTINUE click.</summary>
        private void KeepDialogueAboveBlocker()
        {
            if (dialogueRoot == null || tutorialUiBlocker == null) return;
            Transform d = dialogueRoot.transform, b = tutorialUiBlocker.transform;
            if (d.parent != b.parent) return;
            if (b.GetSiblingIndex() > d.GetSiblingIndex()) b.SetSiblingIndex(d.GetSiblingIndex());
        }
        private void ContinueDialogue()
        {
            if (!tutorialStepWaiting) return;
            tutorialStepWaiting = false;
            if (dialogueRoot != null) dialogueRoot.SetActive(false);
            if (tutorialPending)
            {
                AdvanceTutorialFromDialogue();
            }
            if (evaluationActive)
            {
                evaluationActive = false;
                if (!evaluationFired) SetCardAboveHead(false);
                if (GameManager.Instance != null && !evaluationFired)
                {
                    SetPlayerCardLabelsVisible(true);
                    GameManager.Instance.CompleteManagerEvaluation();
                }
            }
        }
        private void OnCustomerServed(Customer customer, int payout)
        {
            if (!tutorialPending || tutorialStage != 7) return;
            tutorialStage = 8;
            SetWorldInputLocked(false);
            ShowDialogue("서빙 잘했어요! 위생 훈련을 위해 쓰레기통을 가득 채워 놨어요. 쓰레기통을 비우고, 뒤집개로 파리를 전부 잡으세요.");
            if (PerformanceTracker.Instance != null) PerformanceTracker.Instance.IgnoreNextTutorialFlyEvent();
            if (TrashManager.Instance != null) TrashManager.Instance.TriggerTutorialOverload();
        }

        /// <summary>
        /// Each tutorial stage has (a) a message that reacts to what the player just did and (b) one "how to" line.
        /// CONTINUE on (a) shows (b) and unlocks the kitchen; CONTINUE on (b) closes the card so the player can act.
        /// The next game event (dough placed, pizza baked ...) opens the next stage.
        /// </summary>
        private void AdvanceTutorialFromDialogue()
        {
            if (tutorialStage == 0)
            {
                tutorialStage = 1;
                instructionShown = false;
                if (tutorialManager != null) tutorialManager.SetDoughPlacementAllowed(true);
            }

            if (tutorialStage >= 1 && tutorialStage <= 7)
            {
                SetWorldInputLocked(false);
                if (instructionShown) return;                 // second click: just close the card
                instructionShown = true;
                ShowDialogue(InstructionFor(tutorialStage));
                if (tutorialStage == 7 && tutorialRecipe != null && CustomerManager.Instance != null)
                    CustomerManager.Instance.SpawnTutorialCustomer(tutorialRecipe);
                return;
            }

            if (tutorialStage == 9)
            {
                tutorialStage = 10;
                tutorialPending = false;
                SaveSystem.TutorialPending = false;
                if (tutorialManager != null) tutorialManager.CompleteTutorial();
                SetWorldInputLocked(false);
                if (CustomerManager.Instance != null) CustomerManager.Instance.ReleaseTutorialHold();
                SetPlayerCardLabelsVisible(true);
                if (GameManager.Instance != null) GameManager.Instance.CompleteManagerTutorialIntro();
                // Tutorial over: step aside to the far-right corner and idle there.
                if (flow != null) StopCoroutine(flow);
                flow = StartCoroutine(WalkTo(CornerPoint()));
            }
        }

        private static string InstructionFor(int stage)
        {
            switch (stage)
            {
                case 1: return "트레이에 있는 반죽을 아래 피자 도마 위로 끌어다 놓으세요.";
                case 2: return "토마토와 치즈를 반죽 위에 올리고 (원하면 올리브, 새우, 잎도 올려요), 피자를 오븐으로 끌어다 넣으세요.";
                case 3: return "피자가 구워질 때까지 기다려요. 다 되면 알려 줄게요.";
                case 4: return "오븐을 눌러 피자를 아래 매트로 꺼낸 다음, 매트 위의 피자를 눌러 집으세요.";
                case 5: return "접시 더미를 눌러 서빙 공간에 접시를 하나 옮기세요.";
                case 6: return "접시가 준비됐어요. 서빙 공간을 눌러 피자를 접시에 올리세요.";
                case 7: return "딱 그 메뉴를 주문한 손님이 오고 있어요. 접시를 손님에게 끌어다 주세요.";
                default: return string.Empty;
            }
        }

        private void EnterStage(int stage, string reaction)
        {
            tutorialStage = stage;
            instructionShown = false;
            SetWorldInputLocked(true);
            ShowDialogue(reaction);
        }

        private void OnCookingStarted(RecipeData recipe)
        {
            if (!tutorialPending || tutorialStage != 2 || recipe == null || recipe.cookStation != StationType.Bake) return;
            tutorialRecipe = recipe;
            EnterStage(3, "좋은 선택이에요! 구워지는 동안 기다리면 다 됐을 때 알려 줄게요.");
        }
        private void OnFoodReady(RecipeData recipe)
        {
            if (!tutorialPending || tutorialStage != 3 || recipe != tutorialRecipe) return;
            EnterStage(4, "피자가 다 구워졌어요! 오븐 안에서 기다리고 있어요.");
        }
        private void OnFoodPickedUp(RecipeData recipe)
        {
            if (!tutorialPending || tutorialStage != 4 || recipe != tutorialRecipe) return;
            // The player may have put a plate out early (e.g. while the pizza baked): then skip the plate step,
            // otherwise the tutorial would wait for a "plate prepared" event that can no longer happen.
            ServeTray tray = FindObjectOfType<ServeTray>();
            if (tray != null && tray.PlateReady) EnterStage(6, "접시가 벌써 준비돼 있네요!");
            else EnterStage(5, "이제 접시가 필요해요.");
        }
        private void OnDishPlacedOnTray(RecipeData recipe)
        {
            // Stage 5 too: the plate step may already be done before its instruction was shown.
            if (!tutorialPending || (tutorialStage != 5 && tutorialStage != 6) || recipe != tutorialRecipe) return;
            EnterStage(7, "손님이 오고 있어요. 접시를 손님 주문 위로 끌어다 서빙하세요.");
        }
        private void OnPlatePrepared()
        {
            if (!tutorialPending || tutorialStage != 5) return;
            EnterStage(6, "서빙 공간에 접시가 준비됐어요.");
        }
        private void OnFlyEventCleared()
        {
            if (!tutorialPending || tutorialStage != 8) return;
            SetWorldInputLocked(true);
            tutorialStage = 9;
            ShowDialogue("파리가 다 사라졌어요. 요리, 서빙, 위생까지 다 배웠네요. 이제 이 주방은 당신 거예요!");
        }
        /// <summary>
        /// The tutorial's dough or pizza went into the bin before it was served: go back to the dough step so a
        /// fresh dough can be placed (otherwise the tutorial would wait for a pizza that no longer exists).
        /// </summary>
        private void OnFoodDiscarded(RecipeData recipe)
        {
            if (!tutorialPending || tutorialStage < 2 || tutorialStage > 6) return;
            bool tutorialFood = recipe == null || tutorialRecipe == null || recipe == tutorialRecipe;
            if (!tutorialFood) return;
            bool hasAnotherPizza = HasTutorialPizzaSomewhere();
            if (hasAnotherPizza) return;
            if (tutorialManager != null) tutorialManager.SetDoughPlacementAllowed(true);
            EnterStage(1, "괜찮아요, 다시 해 봐요! 새 반죽이 준비됐어요.");
        }

        /// <summary>A pizza still exists in the oven, on its mat, in the hand or on the board.</summary>
        private bool HasTutorialPizzaSomewhere()
        {
            foreach (CookingStation s in FindObjectsOfType<CookingStation>())
                if (s.OutputHolderOccupied || (s.State != StationState.Empty && s.CurrentRecipe != null
                                                && s.CurrentRecipe.cookStation == StationType.Bake)) return true;
            if (HandSlot.Instance != null && !HandSlot.Instance.IsEmpty && !HandSlot.Instance.IsBurnt
                && HandSlot.Instance.Held.cookStation == StationType.Bake) return true;
            ToppingsStation board = FindObjectOfType<ToppingsStation>();
            return board != null && board.DoughReady;
        }

        private void OnDoughPlaced()
        {
            if (!tutorialPending || tutorialStage != 1) return;
            if (tutorialManager != null) tutorialManager.SetDoughPlacementAllowed(false);
            EnterStage(2, "좋아요, 반죽이 준비됐어요.");
        }
        private void SetWorldInputLocked(bool locked)
        {
            if (InputRouter.Instance != null) InputRouter.Instance.WorldInputLocked = locked;
            if (tutorialUiBlocker != null) tutorialUiBlocker.SetActive(locked);
            KeepDialogueAboveBlocker();
        }

        private void SetPlayerCardLabelsVisible(bool visible)
        {
            if (hideWhileManagerOnScreen == null) return;
            foreach (GameObject label in hideWhileManagerOnScreen)
                if (label != null) label.SetActive(visible);
        }
    }
}
