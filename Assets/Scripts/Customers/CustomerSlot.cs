using TMPro;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>A spot at the counter ("Order 1", "Order 2") where one customer stands.</summary>
    public class CustomerSlot : MonoBehaviour
    {
        [Tooltip("Where the customer stops. Defaults to this object's position.")]
        [SerializeField] private Transform standPoint;
        [SerializeField] private string label = "Order 1";
        [SerializeField] private TMP_Text labelText;

        public Transform StandPoint => standPoint != null ? standPoint : transform;
        public Customer Occupant { get; private set; }
        public bool IsFree => Occupant == null;

        private void Awake()
        {
            if (labelText != null) labelText.text = label;
        }

        public void Occupy(Customer c) => Occupant = c;
        public void Release(Customer c) { if (Occupant == c) Occupant = null; }
    }
}
