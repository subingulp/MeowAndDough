using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeowAndDough
{
    /// <summary>
    /// One row in the shop (e.g. "Bigger Trash Bin"). Shows name, level and price and buys the next
    /// level on click. Greys out when you can't afford it or when it's maxed.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ShopItemButton : MonoBehaviour
    {
        [SerializeField] private string upgradeId = "trash_capacity";
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private TMP_Text priceLabel;

        private Button button;

        public string UpgradeId => upgradeId;

        /// <summary>Points a (cloned) row at another upgrade.</summary>
        public void Configure(string id)
        {
            upgradeId = id;
            Refresh();
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Buy);
            // Korean names are longer than the old English ones: let every label shrink to fit its box.
            foreach (TMP_Text label in new[] { nameLabel, levelLabel, priceLabel })
            {
                if (label == null || label.enableAutoSizing) continue;
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = 16f;
                label.enableWordWrapping = false;
                label.enableAutoSizing = true;
            }
        }

        private void OnEnable()
        {
            GameEvents.UpgradePurchased += HandlePurchased;
            GameEvents.CoinsChanged += HandleCoinsChanged;
            Refresh();
        }

        private void Start() => Refresh();

        private void OnDisable()
        {
            GameEvents.UpgradePurchased -= HandlePurchased;
            GameEvents.CoinsChanged -= HandleCoinsChanged;
        }

        private void Buy()
        {
            if (ShopManager.Instance != null) ShopManager.Instance.TryBuyNext(upgradeId);
        }

        private void HandlePurchased(UpgradeData u, int level) => Refresh();
        private void HandleCoinsChanged(int cents) => Refresh();

        private void Refresh()
        {
            ShopManager shop = ShopManager.Instance;
            GameManager gm = GameManager.Instance;
            if (shop == null || gm == null || button == null) return;

            UpgradeData u = shop.Find(upgradeId);
            if (u == null) return;

            if (nameLabel != null) nameLabel.text = u.displayName;
            if (levelLabel != null) levelLabel.text = "레벨 " + shop.GetLevel(upgradeId) + " / " + shop.MaxLevel(upgradeId);

            if (shop.HasNext(upgradeId))
            {
                int price = shop.NextPriceCents(upgradeId);
                if (priceLabel != null) priceLabel.text = Money.Format(price);
                button.interactable = gm.Coins >= price;
            }
            else
            {
                if (priceLabel != null) priceLabel.text = "최대";
                button.interactable = false;
            }
        }
    }
}
