using UnityEngine;

namespace MeowAndDough
{
    /// <summary>Central references to the supplied Art_MnD sprites for Inspector reuse.</summary>
    [CreateAssetMenu(menuName = "MeowAndDough/Art MND Catalog", fileName = "Art_MnD_Catalog")]
    public class ArtMnDCatalog : ScriptableObject
    {
        public string[] labels;
        public Sprite[] sprites;

        public Sprite Find(string label)
        {
            if (labels == null || sprites == null) return null;
            for (int i = 0; i < Mathf.Min(labels.Length, sprites.Length); i++)
                if (labels[i] == label) return sprites[i];
            return null;
        }
    }
}
