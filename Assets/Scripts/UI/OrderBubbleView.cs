using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// The speech bubble above a customer (like the mockup): dish icons, a patience bar and,
    /// when patience is low, a complaint line. Pure view: it never decides anything.
    /// Sits on a child World Space canvas of the customer prefab.
    /// </summary>
    public class OrderBubbleView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Image[] itemIcons;
        [Tooltip("Optional check marks, one per icon, shown once that item was delivered.")]
        [SerializeField] private GameObject[] doneMarks;
        [Tooltip("Image with Image Type = Filled (Horizontal).")]
        [SerializeField] private Image patienceFill;
        [SerializeField] private TMP_Text percentLabel;
        [SerializeField] private TMP_Text complaintLabel;
        [Tooltip("Bubble outline (and tail) - changes colour with patience like the bar does.")]
        [SerializeField] private Image[] outlines;

        [Header("Patience colours (green -> orange -> red)")]
        [SerializeField] private Color highColor = new Color(0.55f, 0.72f, 0.60f);
        [SerializeField] private Color midColor = new Color(0.85f, 0.58f, 0.37f);
        [SerializeField] private Color lowColor = new Color(0.85f, 0.38f, 0.35f);

        public void Setup(Order order)
        {
            for (int i = 0; i < itemIcons.Length; i++)
            {
                bool used = i < order.Lines.Count;
                itemIcons[i].gameObject.SetActive(used);
                if (used)
                {
                    itemIcons[i].sprite = order.Lines[i].Recipe.icon;
                    itemIcons[i].color = Color.white;
                    itemIcons[i].preserveAspect = true;     // finished-pizza art is not square
                }
                if (doneMarks != null && i < doneMarks.Length && doneMarks[i] != null)
                    doneMarks[i].SetActive(false);
            }
            if (complaintLabel != null) complaintLabel.gameObject.SetActive(false);
            SetPatience(1f);
        }

        /// <summary>Dim delivered items and show their check marks.</summary>
        public void Refresh(Order order)
        {
            for (int i = 0; i < itemIcons.Length && i < order.Lines.Count; i++)
            {
                bool done = order.Lines[i].Fulfilled;
                itemIcons[i].color = done ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                if (doneMarks != null && i < doneMarks.Length && doneMarks[i] != null)
                    doneMarks[i].SetActive(done);
            }
        }

        public void SetPatience(float value01)
        {
            if (patienceFill != null)
            {
                patienceFill.fillAmount = value01;
                patienceFill.color = value01 > 0.6f ? highColor : (value01 > 0.3f ? midColor : lowColor);
            }
            if (outlines != null)
            {
                Color c = value01 > 0.6f ? highColor : (value01 > 0.3f ? midColor : lowColor);
                foreach (Image o in outlines) if (o != null) o.color = c;
            }
            if (percentLabel != null) percentLabel.text = Mathf.RoundToInt(value01 * 100f) + "%";
        }

        public void SetComplaint(string line)
        {
            if (complaintLabel == null) return;
            if (string.IsNullOrEmpty(line)) { complaintLabel.gameObject.SetActive(false); return; }
            complaintLabel.text = line;
            complaintLabel.gameObject.SetActive(true);
        }

        public void SetVisible(bool visible)
        {
            if (root != null) root.SetActive(visible);
        }
    }
}
