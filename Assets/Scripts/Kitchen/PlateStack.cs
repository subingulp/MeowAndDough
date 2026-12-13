using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Tap the visible plate stack to place one plate on the serving area.</summary>
    public class PlateStack : MonoBehaviour, ITappable
    {
        [SerializeField] private ServeTray servingArea;

        public void OnTap()
        {
            if (servingArea != null) servingArea.PreparePlate();
        }
    }
}
