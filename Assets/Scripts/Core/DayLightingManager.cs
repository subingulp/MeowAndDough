using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Fades a dark overlay over the kitchen as the shop closes.</summary>
    public class DayLightingManager : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] backgroundRenderers;
        [SerializeField] private CanvasGroup nightOverlay;
        [SerializeField, Range(0f, 1f)] private float nightAlpha = 0.42f;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 2f;
        private float targetAlpha;

        private void Awake()
        {
            if (nightOverlay != null)
            {
                nightOverlay.alpha = 0f;
                StretchOverlay();
            }
        }

        /// <summary>
        /// The overlay must cover the WHOLE screen: stretch anchors, zero offsets plus a small overshoot so no
        /// rounding gap shows at the edges, and a plain (sprite-less) fill so no sprite border or padding shows.
        /// </summary>
        private void StretchOverlay()
        {
            RectTransform r = nightOverlay.transform as RectTransform;
            if (r != null)
            {
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
                r.offsetMin = new Vector2(-8f, -8f);
                r.offsetMax = new Vector2(8f, 8f);
                r.localScale = Vector3.one;
            }
            UnityEngine.UI.Image img = nightOverlay.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.sprite = null;
                img.type = UnityEngine.UI.Image.Type.Simple;
                img.preserveAspect = false;
                img.raycastTarget = false;
            }
            nightOverlay.blocksRaycasts = false;
            nightOverlay.interactable = false;
        }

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
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds);
            if (nightOverlay != null)
            {
                nightOverlay.alpha = Mathf.MoveTowards(nightOverlay.alpha, targetAlpha, step);
                nightOverlay.blocksRaycasts = false;
                nightOverlay.interactable = false;
            }
            if (backgroundRenderers == null) return;
            foreach (SpriteRenderer sr in backgroundRenderers)
            {
                if (sr == null) continue;
                Color c = sr.color;
                float wanted = targetAlpha > 0f ? 0.58f : 1f;
                c.r = Mathf.MoveTowards(c.r, wanted, step);
                c.g = Mathf.MoveTowards(c.g, wanted, step);
                c.b = Mathf.MoveTowards(c.b, wanted, step);
                sr.color = c;
            }
        }
        private void HandleDayStarted(int _) => targetAlpha = 0f;
        private void HandleDayEnded(DayResult _) => targetAlpha = nightAlpha;
    }
}
