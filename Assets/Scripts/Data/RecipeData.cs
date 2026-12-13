using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>The six stations from the UI mockup's bottom bar.</summary>
    public enum StationType { JuiceBar, Fry, Toppings, Bake, Serve, Trash }

    /// <summary>
    /// One sellable dish. We use 5 of these: 3 pizzas (built from toppings, baked),
    /// 1 fried dish and 1 drink. Create via: Assets > Create > MeowAndDough > Recipe
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Recipe", fileName = "Recipe_")]
    public class RecipeData : ScriptableObject
    {
        public string displayName;
        [Tooltip("Stable key used to persist recipe unlocks. Leave empty to use displayName.")]
        public string unlockId;
        [Tooltip("Whether this recipe is available on a fresh save.")]
        public bool unlockedByDefault = true;
        [Tooltip("Shown in order bubbles, on the oven/stations and on the serve tray.")]
        public Sprite icon;
        [Tooltip("Finished (baked) look of the whole dish, shown on the oven's landing mat. " +
                 "Leave empty to build the baked pizza from its topping layers instead.")]
        public Sprite bakedSprite;

        [Header("Preparation")]
        [Tooltip("Where this dish is cooked (Bake, Fry or JuiceBar).")]
        public StationType cookStation = StationType.Bake;
        [Tooltip("Toppings that make this dish. Only used for pizzas (Toppings -> Bake).")]
        public List<IngredientData> ingredients = new List<IngredientData>();
        [Min(0.5f)] public float cookTime = 8f;
        [Tooltip("Seconds the finished dish can sit before it burns. 0 = never burns (e.g. juice).")]
        [Min(0f)] public float burnTime = 10f;

        [Header("Economy")]
        [Tooltip("Price in cents (500 = 5.00).")]
        public int sellPriceCents = 500;

        /// <summary>
        /// True if the selected toppings are exactly this recipe's toppings as an unordered set: order does not
        /// matter, every recipe topping must be present and nothing extra may be on the pizza. The dough base is
        /// not a list entry; ToppingsStation only lets a pizza reach the oven once dough is on the board.
        /// </summary>
        public bool Matches(List<IngredientData> selected)
        {
            if (selected == null || selected.Count != ingredients.Count) return false;
            for (int i = 0; i < ingredients.Count; i++)
                if (!selected.Contains(ingredients[i])) return false;
            return true;
        }
    }
}
