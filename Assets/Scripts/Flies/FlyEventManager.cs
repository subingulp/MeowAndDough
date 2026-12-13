using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Runs the fly mini-event. Listens for TrashOverflow, spawns flies inside the cooking area,
    /// tells them when a swing starts (so some can dodge), and ends the event when all are squashed.
    /// GameManager switches to the FlyEvent state when FlyEventStarted fires and back when it clears.
    /// </summary>
    public class FlyEventManager : MonoBehaviour
    {
        public static FlyEventManager Instance { get; private set; }
        [SerializeField] private Fly flyPrefab;
        [SerializeField] private FlyData flyData;
        [Tooltip("A BoxCollider2D (set as Trigger) covering the cooking area. Flies stay inside it.")]
        [SerializeField] private BoxCollider2D flyArea;

        private readonly List<Fly> flies = new List<Fly>();
        private bool eventActive;

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            GameEvents.TrashOverflow += StartEvent;
            GameEvents.DayStarted += HandleDayChanged;
            GameEvents.DayEnded += HandleDayEnded;
        }

        private void OnDisable()
        {
            GameEvents.TrashOverflow -= StartEvent;
            GameEvents.DayStarted -= HandleDayChanged;
            GameEvents.DayEnded -= HandleDayEnded;
            if (Instance == this) Instance = null;
        }

        /// <summary>Starts the scripted Day 1 hygiene drill using the normal fly event flow.</summary>
        public void StartTutorialEvent() => StartEvent();

        /// <summary>Flies currently buzzing around (the spatula can only be picked up while this is above 0).</summary>
        public int AliveFlies => flies.Count;

        private void StartEvent()
        {
            if (eventActive || GameManager.Instance.State != GameState.Playing) return;
            if (flyPrefab == null || flyData == null || flyArea == null)
            {
                Debug.LogError("FlyEventManager requires a fly prefab, FlyData, and a fly area.", this);
                return;
            }

            int count = Random.Range(flyData.minFlies, flyData.maxFlies + 1);
            Bounds area = flyArea.bounds;

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = new Vector3(
                    Random.Range(area.min.x, area.max.x),
                    Random.Range(area.min.y, area.max.y),
                    flyArea.transform.position.z);
                Fly fly = Instantiate(flyPrefab, pos, Quaternion.identity);
                fly.Init(this, flyData, area);
                flies.Add(fly);
            }

            eventActive = true;
            GameEvents.RaiseFlyEventStarted(count);
        }

        /// <summary>Called by FlySwatController the moment a swing begins (flies may react).</summary>
        public void NotifySwing(Vector2 position)
        {
            foreach (Fly f in flies) f.OnSwingStarted(position);
        }

        /// <summary>Called by a Fly when it gets squashed.</summary>
        public void OnFlySquashed(Fly fly)
        {
            flies.Remove(fly);
            GameEvents.RaiseFlySquashed(flies.Count);
            if (flies.Count == 0 && eventActive)
            {
                eventActive = false;
                GameEvents.RaiseFlyEventCleared();
            }
        }

        private void HandleDayChanged(int day) => ClearAllSilently();
        private void HandleDayEnded(DayResult r) => ClearAllSilently();

        /// <summary>Removes flies without raising FlyEventCleared (used when the day starts/ends).</summary>
        private void ClearAllSilently()
        {
            foreach (Fly f in flies) if (f != null) Destroy(f.gameObject);
            flies.Clear();
            eventActive = false;
        }
    }
}
