using System.Collections.Generic;

namespace MeowAndDough
{
    /// <summary>One item in an order (e.g. "Shrimp pizza") and whether it has been delivered.</summary>
    public class OrderLine
    {
        public RecipeData Recipe { get; }
        public bool Fulfilled { get; set; }
        public OrderLine(RecipeData recipe) { Recipe = recipe; }
    }

    /// <summary>What one customer wants. Plain C# class (no MonoBehaviour).</summary>
    public class Order
    {
        public List<OrderLine> Lines { get; } = new List<OrderLine>();

        public bool IsComplete
        {
            get
            {
                foreach (OrderLine l in Lines) if (!l.Fulfilled) return false;
                return Lines.Count > 0;
            }
        }

        public int BaseValueCents
        {
            get
            {
                int sum = 0;
                foreach (OrderLine l in Lines) sum += l.Recipe.sellPriceCents;
                return sum;
            }
        }

        /// <summary>Ticks off the first unfulfilled line with this recipe. Returns false if nothing matched.</summary>
        public bool TryFulfill(RecipeData recipe)
        {
            foreach (OrderLine l in Lines)
            {
                if (!l.Fulfilled && l.Recipe == recipe) { l.Fulfilled = true; return true; }
            }
            return false;
        }
    }
}
