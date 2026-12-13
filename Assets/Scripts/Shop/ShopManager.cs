using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Sells upgrades (right now: bigger trash bin). Levels are saved with SaveSystem.
    /// Level 0 is the starting level; buying "next" costs levels[next].priceCents.
    /// Other scripts ask GetValue(id, fallback) instead of hard-coding numbers.
    /// </summary>
    public class ShopManager : MonoBehaviour
    {
        public static ShopManager Instance { get; private set; }

        public const string FasterCookingId = "faster_cooking";
        public const string PatienceBoostId = "patience_boost";
        /// <summary>No upgrade can be bought past this level (level 0 = not upgraded).</summary>
        public const int MaxUpgradeLevel = 5;

        [SerializeField] private UpgradeData[] upgrades;
        [SerializeField] private RecipeData[] recipes;
        [Header("Upgrade effects (per purchased level)")]
        [Tooltip("Cook-time reduction per level of Faster Prep & Baking (0.08 = 8% faster per level).")]
        [SerializeField, Range(0f, 0.15f)] private float cookTimeReductionPerLevel = 0.08f;
        [Tooltip("Extra customer patience per level of Patience Boost.")]
        [SerializeField, Min(0f)] private float patienceSecondsPerLevel = 0.5f;
        [Tooltip("Vertical distance (canvas units) between shop rows created for upgrades that have no row yet.")]
        [SerializeField] private float shopRowSpacing = 98f;

        private void Awake() => Instance = this;

        private void Start() => EnsureShopRows();

        /// <summary>Multiplier for oven / onion fryer cook times (1 = no upgrade).</summary>
        public float CookTimeMultiplier =>
            Mathf.Clamp(1f - cookTimeReductionPerLevel * Mathf.Min(GetLevel(FasterCookingId), MaxUpgradeLevel), 0.2f, 1f);

        /// <summary>Seconds added to every customer's patience.</summary>
        public float PatienceBonusSeconds => patienceSecondsPerLevel * Mathf.Min(GetLevel(PatienceBoostId), MaxUpgradeLevel);

        /// <summary>Highest level this upgrade can reach (its level list, capped at MaxUpgradeLevel).</summary>
        public int MaxLevel(string id)
        {
            UpgradeData u = Find(id);
            return u == null ? 0 : Mathf.Min(MaxUpgradeLevel, u.levels.Length - 1);
        }

        /// <summary>
        /// The results screen ships with one shop row. Every other configured upgrade gets a copy of it,
        /// stacked below, so new upgrades appear without hand-building UI.
        /// </summary>
        private void EnsureShopRows()
        {
            if (upgrades == null) return;
            ShopItemButton[] rows = FindObjectsOfType<ShopItemButton>(true);
            if (rows.Length == 0) return;
            ShopItemButton template = rows[0];
            RectTransform templateRect = (RectTransform)template.transform;
            int index = 0;
            foreach (UpgradeData u in upgrades)
            {
                if (u == null || string.IsNullOrEmpty(u.id)) continue;
                bool exists = false;
                foreach (ShopItemButton r in rows) if (r.UpgradeId == u.id) { exists = true; break; }
                if (exists) continue;
                index++;
                ShopItemButton row = Instantiate(template, templateRect.parent);
                row.name = "ShopRow_" + u.id;
                RectTransform rect = (RectTransform)row.transform;
                rect.anchoredPosition = templateRect.anchoredPosition + Vector2.down * (shopRowSpacing * index);
                row.Configure(u.id);
            }
        }

        public UpgradeData Find(string id)
        {
            foreach (UpgradeData u in upgrades) if (u != null && u.id == id) return u;
            return null;
        }

        public int GetLevel(string id) => SaveSystem.GetUpgradeLevel(id);

        /// <summary>The value of the current level (e.g. current bin capacity), or fallback if unknown.</summary>
        public int GetValue(string id, int fallback)
        {
            UpgradeData u = Find(id);
            if (u == null || u.levels.Length == 0) return fallback;
            return u.levels[Mathf.Clamp(GetLevel(id), 0, u.levels.Length - 1)].value;
        }

        public bool HasNext(string id)
        {
            UpgradeData u = Find(id);
            return u != null && GetLevel(id) < MaxLevel(id);
        }

        public int NextPriceCents(string id)
        {
            UpgradeData u = Find(id);
            return HasNext(id) ? u.levels[GetLevel(id) + 1].priceCents : 0;
        }

        public bool TryBuyNext(string id)
        {
            if (!HasNext(id)) return false;
            if (!GameManager.Instance.TrySpend(NextPriceCents(id))) return false;

            int newLevel = GetLevel(id) + 1;
            SaveSystem.SetUpgradeLevel(id, newLevel);
            GameEvents.RaiseUpgradePurchased(Find(id), newLevel);
            return true;
        }

        /// <summary>Returns every configured upgrade to its level zero state.</summary>
        public void ResetAllProgress()
        {
            if (upgrades != null) foreach (UpgradeData upgrade in upgrades)
            {
                if (upgrade == null || string.IsNullOrEmpty(upgrade.id)) continue;
                SaveSystem.SetUpgradeLevel(upgrade.id, 0);
            }
            if (recipes != null) foreach (RecipeData recipe in recipes)
            {
                if (recipe == null) continue;
                string id = string.IsNullOrEmpty(recipe.unlockId) ? recipe.displayName : recipe.unlockId;
                if (!string.IsNullOrEmpty(id)) SaveSystem.SetRecipeUnlocked(id, recipe.unlockedByDefault);
            }
        }
    }
}
