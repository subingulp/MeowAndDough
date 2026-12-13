using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// Makes the game fit ANY screen. Put it on the main (orthographic) camera.
    /// - The "core area" (16:9, like the UI mockup) is always fully visible, as large as possible.
    /// - Extra space on wider/taller screens shows the extended background art (no black bars).
    /// - The HUD canvas scales to match, and a root RectTransform is kept inside the device safe area.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ScreenFitter : MonoBehaviour
    {
        public static ScreenFitter Instance { get; private set; }

        [Header("World")]
        [Tooltip("Size in world units of the area that must ALWAYS be visible (kitchen + stations + counter).")]
        [SerializeField] private Vector2 coreAreaSize = new Vector2(19.2f, 10.8f);

        [Header("HUD (optional)")]
        [SerializeField] private CanvasScaler hudScaler;
        [SerializeField] private Vector2 hudReferenceResolution = new Vector2(1920f, 1080f);
        [Tooltip("A stretched RectTransform that holds the HUD; it is shrunk to the safe area (notches).")]
        [SerializeField] private RectTransform safeAreaRoot;

        /// <summary>World-space rectangle currently visible on screen.</summary>
        public Rect VisibleWorldRect { get; private set; }

        private Camera cam;
        private Vector2Int lastScreen;
        private Rect lastSafeArea;

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            Refit();
        }

        private void Update()
        {
            if (Screen.width != lastScreen.x || Screen.height != lastScreen.y || Screen.safeArea != lastSafeArea)
                Refit();
        }

        private void Refit()
        {
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastSafeArea = Screen.safeArea;

            float screenAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float coreAspect = coreAreaSize.x / coreAreaSize.y;

            // Wider than the core area -> height is the limit. Narrower -> width is the limit.
            cam.orthographicSize = screenAspect >= coreAspect
                ? coreAreaSize.y * 0.5f
                : coreAreaSize.x * 0.5f / screenAspect;

            VisibleWorldRect = GetVisibleWorldRect(cam);

            if (hudScaler != null)
            {
                hudScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                hudScaler.referenceResolution = hudReferenceResolution;
                hudScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                hudScaler.matchWidthOrHeight = screenAspect >= coreAspect ? 1f : 0f;
            }

            if (safeAreaRoot != null)
            {
                Rect s = Screen.safeArea;
                Vector2 min = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
                Vector2 max = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
                safeAreaRoot.anchorMin = min;
                safeAreaRoot.anchorMax = max;
                safeAreaRoot.offsetMin = Vector2.zero;
                safeAreaRoot.offsetMax = Vector2.zero;
            }
        }

        /// <summary>Visible world rectangle of any orthographic camera.</summary>
        public static Rect GetVisibleWorldRect(Camera c)
        {
            float h = c.orthographicSize;
            float w = h * c.aspect;
            Vector2 center = c.transform.position;
            return new Rect(center.x - w, center.y - h, w * 2f, h * 2f);
        }
    }
}
