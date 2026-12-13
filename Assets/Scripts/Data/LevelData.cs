using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Difficulty settings for one day. GameManager uses levels[day-1] (the last one repeats).
    /// Create via: Assets > Create > MeowAndDough > Level
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Level", fileName = "Level_")]
    public class LevelData : ScriptableObject
    {
        [Min(30f)] public float dayLengthSeconds = 240f;
        public float spawnIntervalMin = 8f;
        public float spawnIntervalMax = 14f;
        [Tooltip("1 = normal. Lower = customers are less patient on harder days.")]
        public float patienceMultiplier = 1f;
        [Tooltip("Seconds between the bin becoming full and the flies arriving.")]
        public float overflowGraceSeconds = 20f;

        public List<RecipeData> menu = new List<RecipeData>();
        public List<CustomerData> customerTypes = new List<CustomerData>();
    }
}
