using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// A pizza drawn as stacked art layers (your Procreate layers: Uncooked Dough, Tomato Sauce,
    /// Cheese On Pizza, toppings, Cooked Dough, Cooked Cheese ...). Every layer is a full-size
    /// strip sprite, so they line up with the kitchen art automatically.
    /// Used twice: once on the cutting board (raw) and once on the oven mat (cooked).
    /// </summary>
    public sealed class PizzaLayerView : MonoBehaviour
    {
        [Serializable]
        public sealed class ToppingLayer
        {
            [Tooltip("Ingredient this layer belongs to (matched by asset or by name).")]
            public IngredientData ingredient;
            [Tooltip("Layer drawn while the pizza is raw (e.g. Cheese On Pizza).")]
            public SpriteRenderer raw;
            [Tooltip("Optional extra layer drawn once baked (e.g. Cooked Cheese).")]
            public SpriteRenderer cooked;
            [Tooltip("Tick if the cooked layer REPLACES the raw one (e.g. Cooked Shrimp).")]
            public bool cookedReplacesRaw;
        }

        [Header("Dough")]
        [SerializeField] private SpriteRenderer uncookedDough;
        [SerializeField] private SpriteRenderer cookedDough;

        [Header("Toppings (sauce, cheese, shrimp, olives, basil)")]
        [SerializeField] private ToppingLayer[] toppings = new ToppingLayer[0];

        private bool visible = true;
        private bool hasDough;
        private bool cooked;
        private readonly List<string> shown = new List<string>();

        public bool HasDough => hasDough;
        public bool IsCooked => cooked;
        public bool HasLayerRenderers => uncookedDough != null;

        private void Awake() => Refresh();

        /// <summary>Wiring helper used by the scene builder (Meow &amp; Dough &gt; Build Scene).</summary>
        public void Configure(SpriteRenderer uncooked, SpriteRenderer cookedRing, ToppingLayer[] layers)
        {
            uncookedDough = uncooked;
            cookedDough = cookedRing;
            toppings = layers ?? new ToppingLayer[0];
            Refresh();
        }

        // ------------------------------------------------------------ public API

        public void ShowDough()
        {
            hasDough = true;
            cooked = false;
            Refresh();
        }

        /// <summary>Adds the layer of this ingredient (no effect for unknown / duplicate ingredients).</summary>
        public bool AddTopping(IngredientData ingredient)
        {
            if (ingredient == null || IsShown(ingredient)) return false;
            shown.Add(ingredient.name);
            Refresh();
            return true;
        }

        public bool IsShown(IngredientData ingredient)
        {
            if (ingredient == null) return false;
            return shown.Exists(n => n == ingredient.name);
        }

        public void SetCooked(bool value)
        {
            cooked = value;
            Refresh();
        }

        public void SetVisible(bool value)
        {
            visible = value;
            Refresh();
        }

        public void ClearToppings()
        {
            shown.Clear();
            Refresh();
        }

        public void ClearAll()
        {
            shown.Clear();
            hasDough = false;
            cooked = false;
            Refresh();
        }

        /// <summary>Copies the layers (not the visibility) of another pizza view.</summary>
        public void CopyFrom(PizzaLayerView other)
        {
            if (other == null) return;
            hasDough = other.hasDough;
            shown.Clear();
            shown.AddRange(other.shown);
            cooked = false;
            Refresh();
        }

        // ------------------------------------------------------------ drawing

        private void Refresh()
        {
            if (uncookedDough != null) uncookedDough.enabled = visible && hasDough;
            if (cookedDough != null) cookedDough.enabled = visible && hasDough && cooked;

            if (toppings == null) return;
            foreach (ToppingLayer layer in toppings)
            {
                if (layer == null) continue;
                bool on = visible && hasDough && layer.ingredient != null && shown.Contains(layer.ingredient.name);
                if (layer.raw != null) layer.raw.enabled = on && !(cooked && layer.cookedReplacesRaw && layer.cooked != null);
                if (layer.cooked != null) layer.cooked.enabled = on && cooked;
            }
        }
    }
}
