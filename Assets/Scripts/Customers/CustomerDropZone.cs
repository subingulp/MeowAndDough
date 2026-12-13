using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Put on the customer prefab (with a Collider2D around the head + bubble).
    /// It is the target the serve tray is dropped on, and it shows a soft highlight + bounce
    /// while a tray is dragged over it.
    /// </summary>
    public class CustomerDropZone : MonoBehaviour
    {
        [SerializeField] private Customer customer;
        [Tooltip("Soft outline / glow sprite that turns on while hovering.")]
        [SerializeField] private SpriteRenderer highlight;
        [SerializeField] private Transform bounceTarget;

        public Customer Customer => customer;
        public bool Accepts => customer != null && customer.CanAcceptFood;

        private bool hovering;

        private void Awake()
        {
            if (customer == null) customer = GetComponentInParent<Customer>();
            if (bounceTarget == null) bounceTarget = transform;
            if (highlight != null) highlight.enabled = false;
        }

        public void SetHover(bool on)
        {
            if (on == hovering) return;
            hovering = on;
            if (highlight != null) highlight.enabled = on;
            if (on) StartCoroutine(Juice.Pop(bounceTarget, 1.06f, 0.15f));
        }

        /// <summary>Finds the drop zone under a world position (or null).</summary>
        public static CustomerDropZone FindAt(Vector2 world)
        {
            foreach (Collider2D h in Physics2D.OverlapPointAll(world))
            {
                CustomerDropZone z = h.GetComponentInParent<CustomerDropZone>();
                if (z != null) return z;
            }
            return null;
        }
    }
}
