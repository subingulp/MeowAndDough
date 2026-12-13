using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>Controls the fired screen; wire its restart button to OnStartAgainPressed.</summary>
    public class GameOverUI : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text message;
        [SerializeField] private TMP_Text firedTitle;
        [SerializeField] private Button startAgainButton;
        [SerializeField] private float titleShakePixels = 7f;
        private Vector2 titleHomePosition;
        private Vector3 titleHomeScale;

        private void Awake()
        {
            if (root != null) root.SetActive(false);
            if (firedTitle != null)
            {
                titleHomePosition = firedTitle.rectTransform.anchoredPosition;
                titleHomeScale = firedTitle.rectTransform.localScale;
            }
            if (startAgainButton != null) startAgainButton.onClick.AddListener(OnStartAgainPressed);
        }
        private void Update()
        {
            if (firedTitle == null) return;
            RectTransform title = firedTitle.rectTransform;
            if (root == null || !root.activeInHierarchy)
            {
                title.anchoredPosition = titleHomePosition;
                title.localScale = titleHomeScale;
                return;
            }
            float t = Time.unscaledTime;
            title.anchoredPosition = titleHomePosition + new Vector2(Mathf.Sin(t * 47f), Mathf.Cos(t * 39f)) * titleShakePixels;
            title.localScale = titleHomeScale * (1f + Mathf.Sin(t * 20f) * 0.045f);
        }
        public void Show(string text)
        {
            if (message != null) message.text = text;
            if (root != null) { root.SetActive(true); root.transform.SetAsLastSibling(); }
        }
        public void Hide() { if (root != null) root.SetActive(false); }
        public void OnStartAgainPressed()
        {
            Hide();
            if (GameManager.Instance != null) GameManager.Instance.HardResetAndStartTutorial();
        }
    }
}
