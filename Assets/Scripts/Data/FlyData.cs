using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// All the tunable numbers for the fly mini-event, so the "feel" can be tweaked
    /// in the Inspector without touching code. Create via: Assets > Create > MeowAndDough > Fly Settings
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Fly Settings", fileName = "FlySettings")]
    public class FlyData : ScriptableObject
    {
        [Header("Event size")]
        [Min(1)] public int minFlies = 4;
        [Min(1)] public int maxFlies = 6;

        [Header("Movement")]
        public float speed = 2.5f;
        public float wanderIntervalMin = 0.5f;
        public float wanderIntervalMax = 1.3f;
        [Tooltip("Chance each wander step that the fly lands and sits still (easy target).")]
        [Range(0f, 1f)] public float landChance = 0.2f;
        public float landSecondsMin = 1f;
        public float landSecondsMax = 2.2f;

        [Header("Dodging (intentionally dumb)")]
        [Tooltip("Chance a nearby fly notices a swing and tries to dodge.")]
        [Range(0f, 1f)] public float dodgeChance = 0.35f;
        [Tooltip("Only swings starting within this distance can trigger a dodge.")]
        public float dodgeTriggerRadius = 1.8f;
        public float dodgeReactionMin = 0.05f;
        public float dodgeReactionMax = 0.25f;
        [Tooltip("Hops in a RANDOM direction (might even hop into the swat).")]
        public float dodgeHopDistance = 1.2f;
        public float dodgeHopSpeed = 7f;
        public float dodgeCooldown = 1f;
    }
}
