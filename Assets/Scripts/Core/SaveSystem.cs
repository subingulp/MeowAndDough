using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Tiny PlayerPrefs wrapper. Keeps coins, day number, upgrade levels and the player card.</summary>
    public static class SaveSystem
    {
        private const string CoinsKey = "mnd_coins";
        private const string DayKey = "mnd_day";
        private const string UpgradePrefix = "mnd_upgrade_";
        private const string NameKey = "mnd_player_name";
        private const string BioKey = "mnd_player_bio";
        private const string TutorialKey = "mnd_tutorial_pending";
        private const string RecipeUnlockPrefix = "mnd_recipe_unlocked_";
        private const string StrikeKey = "mnd_negative_points";
        // Written only by an explicit save (Save Progress / end of a day). Coins are also written while playing,
        // so "a save exists" must not be guessed from the coin or day keys.
        private const string HasSaveKey = "mnd_has_save";

        public static int LoadCoins() => PlayerPrefs.GetInt(CoinsKey, 0);
        public static int LoadDay() => Mathf.Max(1, PlayerPrefs.GetInt(DayKey, 1));
        public static bool TutorialPending
        {
            get => PlayerPrefs.GetInt(TutorialKey, 1) != 0;
            set { PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void SaveCoins(int cents) { PlayerPrefs.SetInt(CoinsKey, cents); PlayerPrefs.Save(); }

        public static void SaveProgress(int nextDay, int coins)
        {
            PlayerPrefs.SetInt(DayKey, nextDay);
            PlayerPrefs.SetInt(CoinsKey, coins);
            PlayerPrefs.SetInt(HasSaveKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>True when the player has a saved game to Continue (made by Save Progress or a finished day).</summary>
        public static bool HasSaveData() => PlayerPrefs.GetInt(HasSaveKey, 0) == 1;

        /// <summary>
        /// Wipes every saved value (progress, upgrades, unlocks, tutorial flag, player card) so the next game is a
        /// true first playthrough: Day 1, no coins, and the tutorial runs from the start.
        /// </summary>
        public static void ClearSaveData()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
        }

        public static int GetUpgradeLevel(string id) => PlayerPrefs.GetInt(UpgradePrefix + id, 0);
        public static void SetUpgradeLevel(string id, int level) { RegisterId(UpgradePrefix, id); PlayerPrefs.SetInt(UpgradePrefix + id, level); PlayerPrefs.Save(); }
        public static bool IsRecipeUnlocked(string id, bool defaultValue = true) => PlayerPrefs.GetInt(RecipeUnlockPrefix + id, defaultValue ? 1 : 0) != 0;
        public static void SetRecipeUnlocked(string id, bool unlocked) { RegisterId(RecipeUnlockPrefix, id); PlayerPrefs.SetInt(RecipeUnlockPrefix + id, unlocked ? 1 : 0); PlayerPrefs.Save(); }

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(NameKey, "요리사");
            set { PlayerPrefs.SetString(NameKey, value); PlayerPrefs.Save(); }
        }

        public static string PlayerBio
        {
            get => PlayerPrefs.GetString(BioKey, "아늑한 고양이 요리사");
            set { PlayerPrefs.SetString(BioKey, value); PlayerPrefs.Save(); }
        }

        public static void ClearAll() { PlayerPrefs.DeleteAll(); PlayerPrefs.Save(); }

        /// <summary>Clears all game progression and returns money/day to the new game baseline.</summary>
        public static void ResetAllProgress()
        {
            PlayerPrefs.DeleteKey(CoinsKey);
            PlayerPrefs.DeleteKey(DayKey);
            PlayerPrefs.DeleteKey(TutorialKey);
            PlayerPrefs.DeleteKey(StrikeKey);
            PlayerPrefs.DeleteKey(HasSaveKey);
            DeletePrefixedKeys(UpgradePrefix);
            DeletePrefixedKeys(RecipeUnlockPrefix);
            PlayerPrefs.SetInt(CoinsKey, 0);
            PlayerPrefs.SetInt(DayKey, 1);
            PlayerPrefs.Save();
        }

        private static void DeletePrefixedKeys(string prefix)
        {
            // PlayerPrefs has no key enumeration API. Known upgrade/recipe ids are cleared by ShopManager
            // and callers; this prefix helper is retained for projects that persist an id manifest.
            string manifest = prefix + "_manifest";
            string[] ids = PlayerPrefs.GetString(manifest, string.Empty).Split('|');
            foreach (string id in ids) if (!string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(prefix + id);
            PlayerPrefs.DeleteKey(manifest);
        }

        private static void RegisterId(string prefix, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            string manifest = prefix + "_manifest";
            string current = PlayerPrefs.GetString(manifest, string.Empty);
            foreach (string existing in current.Split('|')) if (existing == id) return;
            PlayerPrefs.SetString(manifest, string.IsNullOrEmpty(current) ? id : current + "|" + id);
        }
    }
}
