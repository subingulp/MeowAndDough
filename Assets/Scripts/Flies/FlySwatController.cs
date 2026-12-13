using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Put on the spatula that rests next to the bin (needs a Collider2D).
    /// DESKTOP: during a fly event click the spatula -> it becomes your cursor; click to swing.
    /// MOBILE : the spatula is equipped automatically when flies arrive; tap anywhere to swing there.
    /// A swing has a short wind-up; the hit is checked when the spatula comes down (a small circle),
    /// and flies are warned at the START of the swing so a few of them can try to dodge.
    /// </summary>
    public class FlySwatController : MonoBehaviour, ITappable
    {
        [SerializeField] private FlyEventManager flyEvents;
        [SerializeField] private Transform spatulaVisual;

        [Header("Swing")]
        [SerializeField] private float hitRadius = 0.6f;
        [SerializeField] private float windupSeconds = 0.12f;
        [SerializeField] private float recoverSeconds = 0.15f;
        [SerializeField] private float raisedAngle = 50f;
        [SerializeField] private float downAngle = -30f;
        [SerializeField] private float idleAngle = 20f;

        [Header("Mobile")]
        [SerializeField] private bool autoEquipOnTouchDevices = true;

        public bool IsEquipped { get; private set; }

        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool swinging;

        private bool FollowsPointer => IsEquipped && !InputRouter.Instance.IsTouchDevice;

        private void Awake()
        {
            restPosition = spatulaVisual.position;
            restRotation = spatulaVisual.rotation;
        }

        private void Start() => InputRouter.Instance.PointerDown += OnPointerDown;

        private void OnDestroy()
        {
            if (InputRouter.Instance != null) InputRouter.Instance.PointerDown -= OnPointerDown;
        }

        private void OnEnable()
        {
            GameEvents.FlyEventStarted += HandleFlyEventStarted;
            GameEvents.FlyEventCleared += HandleFlyEventCleared;
        }

        private void OnDisable()
        {
            GameEvents.FlyEventStarted -= HandleFlyEventStarted;
            GameEvents.FlyEventCleared -= HandleFlyEventCleared;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (IsEquipped && !swinging && !HasFlies) { Unequip(); return; }   // last fly gone: put it back
            if (FollowsPointer && !swinging)
            {
                Vector2 p = InputRouter.Instance.PointerWorld;
                spatulaVisual.position = new Vector3(p.x, p.y, restPosition.z);
            }
        }

        /// <summary>Clicking the resting spatula picks it up (desktop), but only while flies are around.</summary>
        public void OnTap()
        {
            if (!IsEquipped && GameManager.Instance.State == GameState.FlyEvent && HasFlies) Equip();
            else if (!IsEquipped) StartCoroutine(Juice.Shake(spatulaVisual, 0.2f, 0.05f));   // no flies: stays put
        }

        /// <summary>The spatula is only usable while at least one fly is alive.</summary>
        private bool HasFlies
        {
            get
            {
                FlyEventManager f = flyEvents != null ? flyEvents : FlyEventManager.Instance;
                return f != null && f.AliveFlies > 0;
            }
        }

        private void HandleFlyEventStarted(int count)
        {
            if (autoEquipOnTouchDevices && InputRouter.Instance.IsTouchDevice) Equip();
        }

        private void HandleFlyEventCleared() => Unequip();

        private void Equip()
        {
            if (!HasFlies) return;
            IsEquipped = true;
            if (!InputRouter.Instance.IsTouchDevice)
            {
                Cursor.visible = false;   // the spatula IS the cursor
                spatulaVisual.rotation = Quaternion.Euler(0f, 0f, idleAngle);
            }
        }

        private void Unequip()
        {
            StopAllCoroutines();
            swinging = false;
            IsEquipped = false;
            Cursor.visible = true;
            spatulaVisual.position = restPosition;
            spatulaVisual.rotation = restRotation;
        }

        private void OnPointerDown(Vector2 world)
        {
            if (!IsEquipped || swinging) return;
            if (GameManager.Instance.State != GameState.FlyEvent) return;
            if (DraggablePlate.IsPointerOverAnyPlate(world)) return;   // that press is for dragging the tray

            StartCoroutine(Swing(world));
        }

        private IEnumerator Swing(Vector2 position)
        {
            swinging = true;
            flyEvents.NotifySwing(position);   // flies near the swing may react now

            if (!FollowsPointer)   // touch: spatula appears where you tapped
                spatulaVisual.position = new Vector3(position.x, position.y, restPosition.z);

            // Wind-up: raise -> down
            float t = 0f;
            while (t < windupSeconds)
            {
                t += Time.deltaTime;
                spatulaVisual.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(raisedAngle, downAngle, t / windupSeconds));
                yield return null;
            }

            Strike(position);

            // Recover
            t = 0f;
            while (t < recoverSeconds)
            {
                t += Time.deltaTime;
                spatulaVisual.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(downAngle, idleAngle, t / recoverSeconds));
                yield return null;
            }

            if (!FollowsPointer)
            {
                spatulaVisual.position = restPosition;
                spatulaVisual.rotation = restRotation;
            }
            swinging = false;
        }

        /// <summary>The moment the spatula lands: squash every fly inside the hit circle.</summary>
        private void Strike(Vector2 position)
        {
            foreach (Collider2D hit in Physics2D.OverlapCircleAll(position, hitRadius))
            {
                Fly fly = hit.GetComponentInParent<Fly>();
                if (fly != null) fly.Squash();
            }
        }
    }
}
