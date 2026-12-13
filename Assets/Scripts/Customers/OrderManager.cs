using System.Collections.Generic;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Creates orders and checks served food against them.
    /// A customer accepts items one at a time; each match is ticked off in their bubble and the
    /// order completes (and pays) when every item is delivered.
    /// </summary>
    public class OrderManager : MonoBehaviour
    {
        public static OrderManager Instance { get; private set; }

        [Tooltip("Max tip as a fraction of the order value, for a customer served with full patience.")]
        [SerializeField] private float maxTipFraction = 0.5f;
        [Tooltip("Patience refilled (fraction of the maximum) for every correct dish delivered.")]
        [SerializeField, Range(0f, 1f)] private float patienceRefillPerItem = 0.03f;

        private void Awake() => Instance = this;

        /// <summary>Random order of minItems..maxItems dishes from the day's menu.</summary>
        public Order CreateOrder(CustomerData data, IList<RecipeData> menu)
        {
            Order order = new Order();
            int count = Mathf.Clamp(Random.Range(data.minItems, data.maxItems + 1), 1, 3);
            for (int i = 0; i < count; i++)
                order.Lines.Add(new OrderLine(menu[Random.Range(0, menu.Count)]));
            return order;
        }

        /// <summary>
        /// Tries to serve every item on the tray to this customer. Matching items are removed from the tray.
        /// Returns how many items were accepted (0 = nothing matched, caller shows a "nope" wobble).
        /// </summary>
        public int TryServe(Customer customer, ServeTray tray)
        {
            if (customer == null || !customer.CanAcceptFood) return 0;

            int accepted = 0;
            for (int i = tray.Count - 1; i >= 0; i--)
            {
                if (customer.Order.TryFulfill(tray.Get(i)))
                {
                    tray.RemoveAt(i);
                    accepted++;
                }
            }
            if (accepted == 0) return 0;
            Complete(customer, accepted);
            return accepted;
        }

        /// <summary>
        /// Serves ONE dish straight from the hand (drinks can skip the plate). True when the customer wanted it.
        /// </summary>
        public bool TryServeSingle(Customer customer, RecipeData dish)
        {
            if (customer == null || dish == null || !customer.CanAcceptFood) return false;
            if (!customer.Order.TryFulfill(dish)) return false;
            Complete(customer, 1);
            return true;
        }

        private void Complete(Customer customer, int accepted)
        {
            customer.AddPatience01(patienceRefillPerItem * accepted);

            if (customer.Order.IsComplete)
            {
                int payout = CalculatePayout(customer);
                GameEvents.RaiseCustomerServed(customer, payout);   // GameManager adds the coins
                customer.FinishServed();
            }
            else
            {
                customer.NotifyOrderChanged();
            }
        }

        private int CalculatePayout(Customer c)
        {
            int baseValue = c.Order.BaseValueCents;
            int tip = Mathf.RoundToInt(baseValue * maxTipFraction * c.Patience01 * c.Data.tipMultiplier);
            return baseValue + tip;
        }
    }
}
