using System;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// A shop upgrade with several levels, e.g. id "trash_capacity":
    /// level 0 = 10 foods (free), level 1 = 15 foods, level 2 = 20 foods.
    /// Create via: Assets > Create > MeowAndDough > Upgrade
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Upgrade", fileName = "Upgrade_")]
    public class UpgradeData : ScriptableObject
    {
        [Serializable]
        public class Level
        {
            [Tooltip("What the upgrade is worth at this level (e.g. bin capacity).")]
            public int value;
            [Tooltip("Price in cents to BUY this level. Level 0 is the starting level, leave 0.")]
            public int priceCents;
        }

        public string id = "trash_capacity";
        public string displayName = "Bigger Trash Bin";
        public Sprite icon;
        public Level[] levels = new Level[0];
    }
}
