using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows palace item details beside its marker and submits upgrades through GachaService.</summary>
public sealed class ItemUpgradePanel : MonoBehaviour
{
    [SerializeField] private TMP_Text nameLabel, currentLevelLabel, cardsLabel;
    [SerializeField] private UnityEngine.UI.Image currentImage, cardsIcon;
    [SerializeField] private PalaceCardArt cardArt;
    [SerializeField] private Slider cardsSlider;
    [SerializeField] private UnityEngine.UI.Button upgradeButton;
    [SerializeField] private TMP_Text upgradeLabel, costLabel;
    [SerializeField] private RectTransform coinShortagePanel;
    [SerializeField] private TMP_Text coinShortageLabel;

    private const int MinimumCoinReserve = 500;

    /// <summary>itemId, fromLevel, toLevel, cardsSpent. Raised after the server committed the upgrade.</summary>
    public event Action<int, int, int, int> Upgraded;

    private PalaceUpgradeItem item;
    private JObject quote;
    private int quoteGeneration;
    private bool busy, closing;
    private RectTransform panelRect;
    private RectTransform anchor;
    private UnityEngine.UI.Button outsideButton;
    private Sprite defaultCardArt;
    private Color defaultCostColor;

    internal RectTransform TutorialUpgradeTarget(int itemId) =>
        !closing && !busy && item && item.itemId == itemId && upgradeButton && upgradeButton.IsActive() &&
        upgradeButton.interactable && (!coinShortagePanel || !coinShortagePanel.gameObject.activeInHierarchy) &&
        (GachaService.HasPendingItemUpgrade(itemId) ||
            ((int?)quote?["CoinCost"] is int cost && CanAffordUpgrade(CurrencyManager.Coin, cost)))
            ? upgradeButton.transform as RectTransform
            : null;

    private void Init()
    {
        if (outsideButton) return;

        panelRect = (RectTransform)transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(.5f, .5f);
        defaultCardArt = cardsIcon.sprite;
        defaultCostColor = costLabel.color;
        GachaText.DetachLocalization(nameLabel, currentLevelLabel, cardsLabel, upgradeLabel, costLabel);
        GachaText.DetachLocalization(coinShortageLabel);
        cardsSlider.interactable = false;
        upgradeButton.onClick.AddListener(Upgrade);

        var backdrop = new GameObject("ItemInfoOutsideClick", typeof(RectTransform),
            typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        backdrop.layer = gameObject.layer;
        var bounds = (RectTransform)backdrop.transform;
        bounds.SetParent(transform.parent, false);
        bounds.anchorMin = Vector2.zero;
        bounds.anchorMax = Vector2.one;
        bounds.offsetMin = bounds.offsetMax = Vector2.zero;
        var graphic = backdrop.GetComponent<UnityEngine.UI.Image>();
        graphic.color = Color.clear;
        graphic.canvasRenderer.cullTransparentMesh = false;
        outsideButton = backdrop.GetComponent<UnityEngine.UI.Button>();
        outsideButton.transition = Selectable.Transition.None;
        outsideButton.navigation = new Navigation { mode = Navigation.Mode.None };
        outsideButton.onClick.AddListener(Close);
        backdrop.SetActive(false);
    }

    private void OnEnable()
    {
        GachaService.StateChanged += Changed;
        GachaService.CatalogChanged += Changed;
        CurrencyManager.OnCoinChanged += UpdateCostColor;
    }

    private void OnDisable()
    {
        GachaService.StateChanged -= Changed;
        GachaService.CatalogChanged -= Changed;
        CurrencyManager.OnCoinChanged -= UpdateCostColor;
        quoteGeneration++;
        if (outsideButton) outsideButton.gameObject.SetActive(false);
        if (coinShortagePanel) coinShortagePanel.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (outsideButton) Destroy(outsideButton.gameObject);
    }

    private void Changed()
    {
        if (item && !busy && !closing) RefreshQuote();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void LateUpdate()
    {
        if (anchor) PositionBesideMarker();
    }

    public void Show(PalaceUpgradeItem target)
    {
        if (busy || !target || !target.isActiveAndEnabled || target.itemId == PalaceInventoryView.RoomViewId) return;
        var snapshot = GachaService.StateSnapshot;
        bool unlocked = (bool?)snapshot?["Items"]?[target.itemId.ToString()]?["Owned"] == true;
        if (!unlocked) return;

        Init();
        item = target;
        closing = false;
        anchor = (RectTransform)(target.upgradeBadge ? target.upgradeBadge.transform : target.transform);
        outsideButton.transform.SetAsLastSibling();
        outsideButton.gameObject.SetActive(true);
        AutoPanelAnimator.OpenPopup(gameObject);
        PositionBesideMarker();
        RefreshQuote();
    }

    public void Close()
    {
        if (coinShortagePanel) AutoPanelAnimator.ClosePopup(coinShortagePanel.gameObject);
        if (!gameObject.activeSelf || closing) return;
        closing = true;
        quoteGeneration++;
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private void PositionBesideMarker()
    {
        var parent = (RectTransform)transform.parent;
        Rect bounds = parent.rect;
        Vector2 marker = parent.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
        float unit = Mathf.Min(bounds.width, bounds.height);
        float margin = unit * .018f;
        float gap = unit * .03f;
        float width = Mathf.Min(bounds.width * .36f, bounds.height * .38f);
        Vector2 size = new Vector2(width, width / 1.18f);
        panelRect.sizeDelta = size;
        Vector2 half = size * .5f;

        float right = bounds.xMax - margin - marker.x;
        float left = marker.x - bounds.xMin - margin;
        Vector2 center = marker;
        if (Mathf.Max(right, left) >= size.x + gap)
            center.x += (right >= left ? 1f : -1f) * (half.x + gap);
        else
            center.y += (bounds.yMax - marker.y >= marker.y - bounds.yMin ? 1f : -1f) * (half.y + gap);

        center.x = Mathf.Clamp(center.x, bounds.xMin + margin + half.x, bounds.xMax - margin - half.x);
        center.y = Mathf.Clamp(center.y, bounds.yMin + margin + half.y, bounds.yMax - margin - half.y);
        panelRect.anchoredPosition = center - bounds.center;

    }

    private static JObject Catalog(int id) =>
        (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id);

    public static Sprite Appearance(PalaceUpgradeItem view, int level)
    {
        if (view.levelSprites == null || view.levelSprites.Length == 0) return view.itemImage ? view.itemImage.sprite : null;
        int start = (int?)Catalog(view.itemId)?["StartLevel"] ?? 1;
        return view.levelSprites[Mathf.Clamp(level - start, 0, view.levelSprites.Length - 1)];
    }

    public static Sprite Icon(PalaceUpgradeItem view, int level) => view.icon ? view.icon : Appearance(view, level);

    private void RefreshQuote(bool showCoinShortage = false)
    {
        var snapshot = GachaService.StateSnapshot;
        int id = item.itemId;
        var state = snapshot?["Items"]?[id.ToString()];
        int level = (int?)state?["Level"] ?? 0;
        if ((bool?)state?["Owned"] != true)
        {
            Close();
            return;
        }

        int generation = ++quoteGeneration;
        quote = null;
        SetAction(false);
        var catalog = Catalog(id);
        nameLabel.text = GachaText.ItemTitle(catalog?["Title"]);
        currentLevelLabel.text = "سطح " + level;
        currentImage.sprite = Icon(item, level);
        currentImage.preserveAspect = true;
        string rarity = (string)catalog?["Rarity"];
        var rarityCard = cardArt ? cardArt.ForRarity(rarity) : null;
        cardsIcon.sprite = rarityCard ? rarityCard : defaultCardArt;

        int cards = (int?)state?["Cards"] ?? 0;
        SetProgress(0f, cards + "/—");
        if (GachaService.HasPendingItemUpgrade(id))
        {
            SetAction(true, "بررسی درخواست");
            return;
        }
        if (level >= ((int?)catalog?["MaxLevel"] ?? int.MaxValue))
        {
            ShowMaxLevel(cards);
            return;
        }

        GachaService.GetUpgradeQuote(id, result =>
        {
            if (!this || generation != quoteGeneration) return;
            if ((int?)result["FromLevel"] != level)
            {
                RefreshState();
                return;
            }
            quote = result;
            int needed = (int)result["CardsCost"];
            SetProgress(needed == 0 ? 1f : (float)cards / needed, cards + "/" + needed);
            int cost = (int)result["CoinCost"];
            SetAction(cards >= needed, "ارتقا", cost);
            if (showCoinShortage) ShowCoinShortage(cost);
        }, code =>
        {
            if (!this || generation != quoteGeneration) return;
            if (code == "MaxLevel") ShowMaxLevel(cards);
            else GameLog.LogWarning("[Gacha] Upgrade quote failed: " + code);
        });
    }

    private void ShowMaxLevel(int cards)
    {
        SetAction(false);
        SetProgress(1f, cards + " · بالاترین سطح");
    }

    private void SetProgress(float fraction, string label)
    {
        cardsSlider.normalizedValue = Mathf.Clamp01(fraction);
        cardsLabel.text = label;
    }

    private void SetAction(bool visible, string label = "", int? cost = null)
    {
        upgradeLabel.text = label;
        costLabel.text = cost?.ToString("N0") ?? string.Empty;
        if (cost.HasValue) UpdateCostColor(CurrencyManager.Coin);
        else costLabel.color = defaultCostColor;
        upgradeButton.interactable = visible && !busy;
        upgradeButton.gameObject.SetActive(visible);
        cardsSlider.gameObject.SetActive(!visible);
        cardsIcon.gameObject.SetActive(!visible);
    }

    private void UpdateCostColor(int coins)
    {
        costLabel.color = (int?)quote?["CoinCost"] is int cost && !CanAffordUpgrade(coins, cost)
            ? new Color(1f, .32f, .32f, defaultCostColor.a)
            : defaultCostColor;
    }

    private static bool CanAffordUpgrade(int coins, int cost) =>
        (long)coins - cost >= MinimumCoinReserve;

    private void Upgrade()
    {
        if (busy || closing || GachaService.IsBusy || !item) return;
        int id = item.itemId;
        if (GachaService.HasPendingItemUpgrade(id))
        {
            busy = true;
            upgradeButton.interactable = false;
            GachaService.RetryPending(Success, Error);
            return;
        }
        if (quote == null || GachaService.HasPendingOperation) return;
        int cost = (int)quote["CoinCost"];
        if (!CanAffordUpgrade(CurrencyManager.Coin, cost))
        {
            ShowCoinShortage(cost);
            return;
        }

        busy = true;
        upgradeButton.interactable = false;
        GachaService.UpgradeItem(id, (int)quote["FromLevel"], Success, Error);
    }

    private void ShowCoinShortage(int cost)
    {
        long required = (long)MinimumCoinReserve + cost;
        if (!coinShortagePanel || !coinShortageLabel)
        {
            upgradeLabel.text = $"حداقل {required:N0} سکه لازم است";
            return;
        }

        coinShortageLabel.text = $"هزینهٔ ارتقا {cost:N0} سکه است. بعد از ارتقا باید حداقل {MinimumCoinReserve:N0} سکه داشته باشی. برای این ارتقا به {required:N0} سکه نیاز داری.";
        AutoPanelAnimator.OpenPopup(coinShortagePanel.gameObject);
    }

    private void Success(JObject receipt)
    {
        if (!this) return;
        busy = false;
        Close();
        Upgraded?.Invoke((int)receipt["ItemId"], (int)receipt["FromLevel"], (int)receipt["ToLevel"], (int)receipt["CardsCost"]);
    }

    private void Error(string code)
    {
        if (!this) return;
        busy = false;
        GameLog.LogWarning("[Gacha] Upgrade failed: " + code);
        if (!isActiveAndEnabled || closing) return;
        if (GachaService.HasPendingItemUpgrade(item.itemId))
            SetAction(true, "بررسی درخواست");
        else if (code == "StaleLevel" || code == "StaleRevision" || code == "InsufficientCards")
            RefreshState();
        else if (code == "InsufficientCoin" || code == "PalaceCoinReserve")
        {
            if (quote == null) RefreshQuote(showCoinShortage: true);
            else
            {
                int cost = (int)quote["CoinCost"];
                SetAction(true, "ارتقا", cost);
                ShowCoinShortage(cost);
            }
            CurrencyManager.Refresh();
        }
        else
            SetAction(quote != null, "دوباره تلاش کن", (int?)quote?["CoinCost"]);
    }

    private static void RefreshState() =>
        GachaService.Refresh(null, code => GameLog.LogWarning("[Gacha] Upgrade refresh: " + code));
}
