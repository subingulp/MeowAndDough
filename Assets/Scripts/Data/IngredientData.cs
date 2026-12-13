using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// One topping / ingredient (tomato, shrimp, basil ...).
    /// Create via: Assets > Create > MeowAndDough > Ingredient
    /// </summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Ingredient", fileName = "Ingredient_")]
    public class IngredientData : ScriptableObject
    {
        public string displayName;
        public Sprite icon;
    }
}
