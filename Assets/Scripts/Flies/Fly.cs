using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// One fly. Wanders randomly inside the cooking area, sometimes lands and sits still,
    /// and (rarely, and not very smartly) tries to dodge a swing: after a random reaction delay
    /// it hops in a RANDOM direction. Numbers come from FlyData.
    /// Needs a Collider2D (so the swatter can hit it).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Fly : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer sprite;
        [Tooltip("Optional child that jitters to look like buzzing.")]
        [SerializeField] private Transform visual;

        private FlyEventManager owner;
        private FlyData data;
        private Bounds area;

        private Vector2 target, hopTarget;
        private float wanderTimer, landTimer, dodgeCooldownTimer;
        private bool isHopping, isDead;

        public void Init(FlyEventManager owner, FlyData data, Bounds area)
        {
            this.owner = owner;
            this.data = data;
            this.area = area;
            PickNewTarget();
        }

        private void Update()
        {
            if (isDead) return;

            dodgeCooldownTimer -= Time.deltaTime;
            if (visual != null) visual.localPosition = (Vector3)(Random.insideUnitCircle * 0.04f);   // buzz

            if (isHopping)
            {
                Step(hopTarget, data.dodgeHopSpeed);
                if (Reached(hopTarget)) isHopping = false;
                return;
            }

            if (landTimer > 0f) { landTimer -= Time.deltaTime; return; }   // sitting = easy target

            wanderTimer -= Time.deltaTime;
            if (wanderTimer <= 0f || Reached(target))
            {
                if (Random.value < data.landChance)
                    landTimer = Random.Range(data.landSecondsMin, data.landSecondsMax);
                PickNewTarget();
            }
            Step(target, data.speed);
        }

        /// <summary>Called when the player starts a swing. May (dumbly) trigger a dodge.</summary>
        public void OnSwingStarted(Vector2 swingPosition)
        {
            if (isDead || isHopping || dodgeCooldownTimer > 0f) return;
            if (Vector2.Distance(swingPosition, transform.position) > data.dodgeTriggerRadius) return;
            if (Random.value > data.dodgeChance) return;

            dodgeCooldownTimer = data.dodgeCooldown;
            StartCoroutine(DodgeAfterDelay());
        }

        private IEnumerator DodgeAfterDelay()
        {
            yield return new WaitForSeconds(Random.Range(data.dodgeReactionMin, data.dodgeReactionMax));
            if (isDead) yield break;

            // Dumb on purpose: random direction, not "away from the swatter".
            Vector2 dir = Random.insideUnitCircle.normalized;
            hopTarget = ClampToArea((Vector2)transform.position + dir * data.dodgeHopDistance);
            landTimer = 0f;
            isHopping = true;
        }

        /// <summary>Called by FlySwatController when the swat lands on this fly.</summary>
        public void Squash()
        {
            if (isDead) return;
            isDead = true;
            StopAllCoroutines();
            owner.OnFlySquashed(this);
            StartCoroutine(SquashRoutine());
        }

        private IEnumerator SquashRoutine()
        {
            GetComponent<Collider2D>().enabled = false;
            Transform t = visual != null ? visual : transform;
            Vector3 s = t.localScale;

            const float duration = 0.12f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                t.localScale = new Vector3(s.x * Mathf.Lerp(1f, 1.5f, k), s.y * Mathf.Lerp(1f, 0.2f, k), s.z);
                yield return null;
            }
            if (sprite != null) sprite.color = new Color(0.45f, 0.45f, 0.45f, 1f);
            yield return new WaitForSeconds(0.25f);
            Destroy(gameObject);
        }

        private void PickNewTarget()
        {
            target = new Vector2(Random.Range(area.min.x, area.max.x), Random.Range(area.min.y, area.max.y));
            wanderTimer = Random.Range(data.wanderIntervalMin, data.wanderIntervalMax);
        }

        private void Step(Vector2 to, float speed)
        {
            Vector2 pos = transform.position;
            Vector2 next = Vector2.MoveTowards(pos, to, speed * Time.deltaTime);
            if (sprite != null && Mathf.Abs(next.x - pos.x) > 0.0001f) sprite.flipX = next.x < pos.x;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
        }

        private bool Reached(Vector2 p) => ((Vector2)transform.position - p).sqrMagnitude < 0.01f;

        private Vector2 ClampToArea(Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, area.min.x, area.max.x), Mathf.Clamp(p.y, area.min.y, area.max.y));
    }
}
