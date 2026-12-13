using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MeowAndDough
{
    /// <summary>Anything with a Collider2D that should react to a click / tap implements this.</summary>
    public interface ITappable
    {
        void OnTap();
    }

    /// <summary>
    /// ONE place that reads the pointer (mouse OR touch) so the rest of the game never touches
    /// Input directly. Works with the new Input System (1.1+) and the old Input Manager.
    /// Other scripts subscribe to PointerDown / PointerUp (world-space positions) or implement ITappable.
    /// </summary>
    public class InputRouter : MonoBehaviour
    {
        public static InputRouter Instance { get; private set; }

        [SerializeField] private Camera worldCamera;

        public Vector2 PointerScreen { get; private set; }
        public Vector2 PointerWorld { get; private set; }
        public bool IsPressed { get; private set; }
        public bool IsTouchDevice => Application.isMobilePlatform;
        public bool WorldInputLocked { get; set; }

        public event Action<Vector2> PointerDown;
        public event Action<Vector2> PointerUp;

        private void Awake()
        {
            Instance = this;
            if (worldCamera == null) worldCamera = Camera.main;
        }

        private void Update()
        {
            bool down = false, up = false, hasPointer = false;
            Vector2 screen = PointerScreen;

#if ENABLE_INPUT_SYSTEM
            var p = UnityEngine.InputSystem.Pointer.current;   // last used mouse / touch / pen
            if (p != null)
            {
                hasPointer = true;
                screen = p.position.ReadValue();
                down = p.press.wasPressedThisFrame;
                up = p.press.wasReleasedThisFrame;
                IsPressed = p.press.isPressed;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                hasPointer = true;
                screen = t.position;
                down = t.phase == TouchPhase.Began;
                up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                IsPressed = !up;
            }
            else
            {
                hasPointer = true;
                screen = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
                up = Input.GetMouseButtonUp(0);
                IsPressed = Input.GetMouseButton(0);
            }
#endif
            if (!hasPointer) return;

            PointerScreen = screen;
            PointerWorld = worldCamera.ScreenToWorldPoint(screen);

            if (WorldInputLocked) return;

            if (down)
            {
                // A press that lands on UI (Continue button, dough drag item, panels...) belongs to the
                // EventSystem only. It must not also start a world drag or tap the collider underneath.
                PressStartedOverUI = IsOverUI(screen);
                if (!PressStartedOverUI)
                {
                    PointerDown?.Invoke(PointerWorld);
                    DispatchTap(PointerWorld);
                }
            }
            if (up) PointerUp?.Invoke(PointerWorld);   // always sent, so world drags can always end
        }

        /// <summary>True when the current press began on a UI raycast target.</summary>
        public bool PressStartedOverUI { get; private set; }

        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();

        private static bool IsOverUI(Vector2 screen)
        {
            if (EventSystem.current == null) return false;
            PointerEventData data = new PointerEventData(EventSystem.current) { position = screen };
            UiHits.Clear();
            EventSystem.current.RaycastAll(data, UiHits);
            return UiHits.Count > 0;
        }

        /// <summary>Finds the first ITappable under the pointer and calls OnTap().</summary>
        private static void DispatchTap(Vector2 world)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(world);
            foreach (Collider2D h in hits)
            {
                ITappable tappable = h.GetComponentInParent<ITappable>();
                if (tappable != null) { tappable.OnTap(); return; }
            }
        }
    }
}
