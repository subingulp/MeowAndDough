using System;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// One cat's drawings for each mood. The customer swaps between them as patience drops:
    /// happy -> neutral -> sad -> annoyed -> mad -> mad (teeth).
    /// </summary>
    [Serializable]
    public class CatLook
    {
        public string name;
        public Sprite happy, neutral, sad, annoyed, mad, madTeeth;

        /// <summary>Sprite for a mood stage (0 = happy ... 5 = mad with teeth). Falls back to the previous mood if one is missing.</summary>
        public Sprite ForStage(int stage)
        {
            Sprite[] all = { happy, neutral, sad, annoyed, mad, madTeeth };
            for (int i = Mathf.Clamp(stage, 0, all.Length - 1); i >= 0; i--)
                if (all[i] != null) return all[i];
            return null;
        }
    }

    /// <summary>
    /// A customer "type" (patience, tipping, which cats can appear). Create via: Assets > Create > MeowAndDough > Customer
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Customer", fileName = "Customer_")]
    public class CustomerData : ScriptableObject
    {
        public string displayName;
        [Tooltip("The cats that can show up as this type. One is picked at random per customer.")]
        public CatLook[] looks;

        [Header("Patience")]
        [Min(1f)] public float maxPatienceSeconds = 45f;
        [Tooltip("Below this patience (0-1) the customer starts complaining in their bubble.")]
        [Range(0f, 1f)] public float complaintThreshold = 0.5f;
        public string[] complaintLines;

        [Header("Order")]
        [Range(1, 3)] public int minItems = 1;
        [Range(1, 3)] public int maxItems = 2;

        [Header("Economy / spawning")]
        [Min(0f)] public float tipMultiplier = 1f;
        [Min(0f)] public float spawnWeight = 1f;

        public CatLook PickLook() =>
            (looks != null && looks.Length > 0) ? looks[UnityEngine.Random.Range(0, looks.Length)] : null;

        public string PickComplaint() =>
            (complaintLines != null && complaintLines.Length > 0) ? complaintLines[UnityEngine.Random.Range(0, complaintLines.Length)] : "";
    }
}
