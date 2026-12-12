using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows palace item details beside its marker and submits upgrades through GachaService.</summary>
public sealed class ItemUpgradePanel : MonoBehaviour
{
    [Header("Item Sections")]
    [SerializeField] private GameObject unlockedItems;
    [SerializeField] private GameObject lockedItems;

    [Header("Locked Item Details")]
    [SerializeField] private TMP_Text lockedNameLabel, itemAvailabilityStatus;
    [SerializeField] private UnityEngine.UI.Image lockedItemImage, lockedCardsIcon;
    [SerializeField] private UnityEngine.UI.Button chestBuyViaStoreButton;

    [Header("Unlocked Item Details")]
    [SerializeField] private TMP_Text nameLabel, currentLevelLabel, cardsLabel;
    [SerializeField] private UnityEngine.UI.Image currentImage, cardsIcon;
    [SerializeField] private PalaceCardArt cardArt;
    [SerializeField] private Slider cardsSlider;
    [SerializeField] private UnityEngine.UI.Button upgradeButton;
    [SerializeField] private TMP_Text upgradeLabel, costLabel;

    [Header("Upgrade Button Appearance")]
    [Tooltip("If empty, keeps the button's original sprite when enabled.")]
    [SerializeField] private Sprite upgradeButtonEnabledSprite;
    [SerializeField] private Sprite upgradeButtonDisabledSprite;
    [SerializeField] private TMP_Text[] upgradeButtonTexts;

    [Header("Chest Store Button Appearance")]
    [Tooltip("If empty, keeps the button's original sprite when enabled.")]
    [SerializeField] private Sprite chestBuyViaStoreButtonEnabledSprite;
    [SerializeField] private Sprite chestBuyViaStoreButtonDisabledSprite;
    [SerializeField] private TMP_Text[] chestBuyViaStoreButtonTexts;

    [Header("Button Text Colors")]
    [SerializeField] private Color enabledButtonTextColor = Color.white;
    [SerializeField] private Color disabledButtonTextColor = new Color(.25f, .25f, .25f, 1f);

    [Header("Panel Placement")]
    [Tooltip("Panel boundary. If empty, uses the selected item's parent (PalaceItems).")]
    [SerializeField] private RectTransform placementBounds;
    [Tooltip("Inset from all PalaceItems borders, in that RectTransform's local UI units.")]
    [SerializeField, Min(0f)] private float borderMargin = 20f;

    [Header("Badge Connector")]
    [SerializeField] private bool showBadgeConnector = true;
    [Tooltip("UI Image prefab used for the line. Its sprite, material and color are preserved.")]
    [SerializeField] private UnityEngine.UI.Image connectorPrefab;
    [SerializeField, Min(0f)] private float connectorWidth = 3f;
    [Tooltip("Empty space between the line and each rectangle, in parent canvas units.")]
    [SerializeField, Min(0f)] private float connectorEndGap = 8f;
    [Tooltip("Preferred visible line length, excluding the empty space at both ends. Bounds and item visibility take priority when space is limited.")]
    [SerializeField, Min(0f)] private float connectorMinLength = 64f;

    private const int MinimumCoinReserve = 500;

    /// <summary>itemId, fromLevel, toLevel, cardsSpent. Raised after the server committed the upgrade.</summary>
    public event Action<int, int, int, int> Upgraded;
    public event Action<int> UpgradeRequested;
    public event Action<int> UpgradeFailed;
    /// <summary>Raised after the panel is hidden, including external deactivation.</summary>
    public event Action Closed;

    private PalaceUpgradeItem item;
    private JObject quote;
    private int quoteGeneration;
    private int upgradeRequestItemId;
    private bool busy, closing;
    private RectTransform panelRect;
    private RectTransform anchor;
    private UnityEngine.UI.Button outsideButton;
    private Sprite defaultCardArt, defaultLockedCardArt;
    private Sprite defaultUpgradeButtonSprite, defaultChestBuyViaStoreButtonSprite;
    private Color defaultCostColor;
    private bool costColorInitialized;
    private Color defaultConnectorColor;
    private UnityEngine.UI.Image badgeConnector;
    private CanvasGroup panelCanvasGroup;

    internal RectTransform TutorialUpgradeTarget(int itemId) =>
        !closing && !busy && item && item.itemId == itemId && upgradeButton && upgradeButton.IsActive() &&
        upgradeButton.interactable &&
        (GachaService.HasPendingItemUpgrade(itemId) ||
            ((int?)quote?["CoinCost"] is int cost && CanAffordUpgrade(CurrencyManager.Coin, cost)))
            ? upgradeButton.transform as RectTransform
            : null;

    private void Init()
    {
        if (outsideButton) return;

        panelRect = (RectTransform)transform;
        // Keep the scene's authored anchors and dimensions; only move the panel.
        panelCanvasGroup = GetComponent<CanvasGroup>();
        defaultCardArt = cardsIcon.sprite;
        defaultLockedCardArt = lockedCardsIcon ? lockedCardsIcon.sprite : defaultCardArt;
        defaultUpgradeButtonSprite = upgradeButton.image ? upgradeButton.image.sprite : null;
        defaultChestBuyViaStoreButtonSprite = chestBuyViaStoreButton && chestBuyViaStoreButton.image
            ? chestBuyViaStoreButton.image.sprite : null;
        CacheDefaultCostColor();
        GachaText.DetachLocalization(nameLabel, currentLevelLabel, cardsLabel, upgradeLabel, costLabel,
            lockedNameLabel, itemAvailabilityStatus);
        cardsSlider.interactable = false;
        upgradeButton.onClick.AddListener(Upgrade);
        if (chestBuyViaStoreButton) chestBuyViaStoreButton.onClick.AddListener(GoToChestStore);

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

        if (connectorPrefab)
        {
            badgeConnector = Instantiate(connectorPrefab, transform.parent, false);
            badgeConnector.name = "ItemInfoBadgeConnector";
            badgeConnector.gameObject.layer = gameObject.layer;
            badgeConnector.raycastTarget = false;
            badgeConnector.preserveAspect = false;
            badgeConnector.type = UnityEngine.UI.Image.Type.Simple;
            badgeConnector.useSpriteMesh = false;
            // Decorative line dimensions must not be driven by square-prefab layout settings.
            var aspect = badgeConnector.GetComponent<AspectRatioFitter>();
            if (aspect) aspect.enabled = false;
            var content = badgeConnector.GetComponent<ContentSizeFitter>();
            if (content) content.enabled = false;
            var layout = badgeConnector.GetComponent<LayoutElement>() ?? badgeConnector.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            defaultConnectorColor = badgeConnector.color;
            var lineRect = badgeConnector.rectTransform;
            lineRect.anchorMin = lineRect.anchorMax = new Vector2(.5f, .5f);
            lineRect.pivot = new Vector2(.5f, .5f);
            lineRect.localScale = Vector3.one;
            badgeConnector.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        CacheDefaultCostColor();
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
        if (badgeConnector) badgeConnector.gameObject.SetActive(false);
        Closed?.Invoke();
    }

    private void OnDestroy()
    {
        if (outsideButton) Destroy(outsideButton.gameObject);
        if (badgeConnector) Destroy(badgeConnector.gameObject);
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
        else if (badgeConnector) badgeConnector.gameObject.SetActive(false);
    }

    internal bool CanShow(PalaceUpgradeItem target)
    {
        if (busy || !target || !target.isActiveAndEnabled || target.itemId == PalaceInventoryView.RoomViewId) return false;
        var snapshot = GachaService.StateSnapshot;
        return snapshot?["Items"]?[target.itemId.ToString()] != null;
    }

    public void Show(PalaceUpgradeItem target)
    {
        if (!CanShow(target)) return;

        Init();
        item = target;
        closing = false;
        UpdateItemSection();
        outsideButton.transform.SetAsLastSibling();
        outsideButton.gameObject.SetActive(true);
        if (badgeConnector) badgeConnector.transform.SetAsLastSibling();
        AutoPanelAnimator.OpenPopup(gameObject);
        RefreshQuote();
        Canvas.ForceUpdateCanvases();
        PositionBesideMarker();
    }

    public void Close()
    {
        if (!gameObject.activeSelf || closing) return;
        closing = true;
        quoteGeneration++;
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private void PositionBesideMarker()
    {
        var parent = (RectTransform)transform.parent;
        var space = placementBounds ? placementBounds : (item ? item.transform.parent as RectTransform : parent);
        if (!space) space = parent;
        Rect bounds = space.rect;
        if (bounds.width <= 0f || bounds.height <= 0f) return;
        Rect marker = BoundsInParent(anchor, space);
        Rect selectedImage = item && item.itemImage ? BoundsInParent(item.itemImage.rectTransform, space) : marker;
        Rect panel = BoundsInParent(panelRect, space);
        float unit = Mathf.Min(bounds.width, bounds.height);
        float margin = ItemInfoPlacement.SafeMargin(bounds, borderMargin);
        float fit = ItemInfoPlacement.FitScale(bounds, panel.size, margin);
        if (fit < 1f)
        {
            // Keep the authored dimensions; only shrink visually if they cannot fit inside the boundary.
            panelRect.localScale *= fit;
            panel = BoundsInParent(panelRect, space);
        }
        // Connector settings use the popup parent's units; placement uses the PalaceItems space.
        float connectorScale = Mathf.Max(
            space.InverseTransformVector(parent.TransformVector(Vector3.right)).magnitude,
            space.InverseTransformVector(parent.TransformVector(Vector3.up)).magnitude);
        float padding = (connectorEndGap + connectorWidth * .5f) * connectorScale;
        float gap = Mathf.Max(unit * .03f, padding * 2f + 12f * connectorScale);
        float preferredLength = showBadgeConnector && badgeConnector ? connectorMinLength * connectorScale : 0f;
        Vector2 center = ItemInfoPlacement.CenterBeside(bounds, marker, selectedImage, panel.size, margin, gap,
            preferredLength, padding);
        panelRect.position += space.TransformVector((Vector3)(center - panel.center));
        UpdateBadgeConnector(parent, BoundsInParent(anchor, parent));
    }

    private static Rect BoundsInParent(RectTransform target, RectTransform parent)
    {
        Rect local = target.rect;
        Vector2 center = parent.InverseTransformPoint(target.TransformPoint(local.center));
        // Transform edge vectors so the measured size does not depend on the panel's position.
        // Subtracting world-space corners introduces rounding that can change the chosen placement each frame.
        Vector3 width = parent.InverseTransformVector(target.TransformVector(Vector3.right * local.width));
        Vector3 height = parent.InverseTransformVector(target.TransformVector(Vector3.up * local.height));
        Vector2 size = new Vector2(Mathf.Abs(width.x) + Mathf.Abs(height.x),
            Mathf.Abs(width.y) + Mathf.Abs(height.y));
        return new Rect(center - size * .5f, size);
    }

    private void UpdateBadgeConnector(RectTransform parent, Rect marker)
    {
        if (!badgeConnector) return;
        Rect panel = BoundsInParent(panelRect, parent);
        if (!showBadgeConnector || connectorWidth <= 0f ||
            !ItemInfoPlacement.TryGetConnector(marker, panel, connectorEndGap + connectorWidth * .5f,
                out Vector2 start, out Vector2 end))
        {
            badgeConnector.gameObject.SetActive(false);
            return;
        }
        Vector2 delta = end - start;
        // Avoid rendering a tiny square or dot when there is no readable connector space.
        if (delta.magnitude < Mathf.Max(connectorWidth * 2f, Mathf.Min(connectorMinLength * .25f, 16f)))
        {
            badgeConnector.gameObject.SetActive(false);
            return;
        }
        badgeConnector.gameObject.SetActive(true);
        var lineRect = badgeConnector.rectTransform;
        lineRect.localPosition = (start + end) * .5f;
        lineRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, delta.magnitude);
        lineRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, connectorWidth);
        lineRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        var color = defaultConnectorColor;
        color.a *= panelCanvasGroup ? panelCanvasGroup.alpha : 1f;
        badgeConnector.color = color;
    }

    private static JObject Catalog(int id) =>
        (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id);

    public static Sprite Appearance(PalaceUpgradeItem view, int level)
    {
        int start = (int?)Catalog(view.itemId)?["StartLevel"] ?? 1;
        return view.GetAppearance(level, start);
    }

    public static Sprite Icon(PalaceUpgradeItem view, int level) => view.icon ? view.icon : Appearance(view, level);

    private void RefreshQuote(bool showCoinShortage = false)
    {
        var snapshot = GachaService.StateSnapshot;
        int id = item.itemId;
        var state = snapshot?["Items"]?[id.ToString()];
        int level = (int?)state?["Level"] ?? 0;
        int generation = ++quoteGeneration;
        quote = null;
        UpdateItemSection();
        if ((bool?)state?["Owned"] != true)
        {
            RenderLockedItem(Catalog(id), snapshot);
            return;
        }
        SetAction(true, "در حال بررسی…");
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

    private void UpdateItemSection()
    {
        bool owned = (bool?)GachaService.StateSnapshot?["Items"]?[item.itemId.ToString()]?["Owned"] == true;
        if (unlockedItems) unlockedItems.SetActive(owned);
        if (lockedItems) lockedItems.SetActive(!owned);
        upgradeButton.gameObject.SetActive(owned);
        // A locked item's upgrade marker is hidden; connect to its visible lock instead.
        anchor = !owned && item.LockedOverlay ? item.LockedOverlay.rectTransform :
            (RectTransform)(item.upgradeBadge ? item.upgradeBadge.transform : item.transform);
    }

    private void RenderLockedItem(JObject catalog, JObject snapshot)
    {
        if (lockedNameLabel) lockedNameLabel.text = GachaText.ItemTitle(catalog?["Title"]);
        if (lockedItemImage)
        {
            lockedItemImage.sprite = Icon(item, (int?)catalog?["StartLevel"] ?? 1);
            lockedItemImage.preserveAspect = true;
        }
        var rarityCard = cardArt ? cardArt.ForRarity((string)catalog?["Rarity"]) : null;
        if (lockedCardsIcon) lockedCardsIcon.sprite = rarityCard ? rarityCard : defaultLockedCardArt;
        int? requiredLevel = (int?)catalog?["UnlockRoomLevel"];
        bool eligible = requiredLevel.HasValue && ((int?)snapshot?["RoomStage"] ?? 0) >= requiredLevel.Value;
        if (itemAvailabilityStatus)
            itemAvailabilityStatus.text = !requiredLevel.HasValue ? "در حال دریافت اطلاعات…" :
                eligible ? "کارت هنوز از صندوق پیدا نشده" : $"در سطح {requiredLevel.Value} قصر باز می شود";
        SetButtonState(chestBuyViaStoreButton, eligible, chestBuyViaStoreButtonEnabledSprite,
            chestBuyViaStoreButtonDisabledSprite, defaultChestBuyViaStoreButtonSprite, chestBuyViaStoreButtonTexts);
    }

    private void GoToChestStore()
    {
        if (busy || closing || !item || !FooterMenu.Instance ||
            (bool?)GachaService.StateSnapshot?["Items"]?[item.itemId.ToString()]?["Owned"] == true) return;
        int? requiredLevel = (int?)Catalog(item.itemId)?["UnlockRoomLevel"];
        if (!requiredLevel.HasValue || ((int?)GachaService.StateSnapshot?["RoomStage"] ?? 0) < requiredLevel.Value) return;
        var footer = FooterMenu.Instance;
        var shop = footer.shopPanel ? footer.shopPanel.GetComponentInChildren<GachaShopPanel>(true) : null;
        Close();
        footer.OnShopClicked();
        if (shop) shop.ShowChestSection();
    }

    private void ShowMaxLevel(int cards)
    {
        SetAction(false, "بالاترین سطح");
        SetProgress(1f, cards + " · بالاترین سطح");
    }

    private void SetProgress(float fraction, string label)
    {
        cardsSlider.normalizedValue = Mathf.Clamp01(fraction);
        cardsLabel.text = label;
    }

    private void SetAction(bool interactable, string label = "", int? cost = null)
    {
        upgradeLabel.text = label;
        costLabel.text = cost?.ToString("N0") ?? string.Empty;
        upgradeButton.gameObject.SetActive(true);
        SetUpgradeButtonState(interactable && !busy);
    }

    private void SetUpgradeButtonState(bool interactable)
    {
        SetButtonState(upgradeButton, interactable, upgradeButtonEnabledSprite,
            upgradeButtonDisabledSprite, defaultUpgradeButtonSprite, upgradeButtonTexts);
        UpdateCostColor(CurrencyManager.Coin);
    }

    private void SetButtonState(UnityEngine.UI.Button button, bool interactable, Sprite enabledSprite,
        Sprite disabledSprite, Sprite defaultSprite, TMP_Text[] texts)
    {
        if (!button) return;
        button.interactable = interactable;
        var sprite = interactable ? enabledSprite : disabledSprite;
        if (button.image) button.image.sprite = sprite ? sprite : defaultSprite;
        if (texts == null) return;
        foreach (var text in texts)
            if (text) text.color = interactable ? enabledButtonTextColor : disabledButtonTextColor;
    }

    private void CacheDefaultCostColor()
    {
        if (costColorInitialized || !costLabel) return;
        // Coin events can arrive before Show/Init when the scene starts with this panel active.
        defaultCostColor = costLabel.color;
        costColorInitialized = true;
    }

    private void UpdateCostColor(int coins)
    {
        CacheDefaultCostColor();
        if (!costLabel) return;
        bool usesButtonTextColor = upgradeButtonTexts != null && upgradeButtonTexts.Contains(costLabel);
        if (usesButtonTextColor && upgradeButton && !upgradeButton.interactable)
        {
            costLabel.color = disabledButtonTextColor;
            return;
        }
        costLabel.color = (int?)quote?["CoinCost"] is int cost && !CanAffordUpgrade(coins, cost)
            ? new Color(1f, .32f, .32f, defaultCostColor.a)
            : usesButtonTextColor ? enabledButtonTextColor : defaultCostColor;
    }

    private static bool CanAffordUpgrade(int coins, int cost) =>
        (long)coins - cost >= MinimumCoinReserve;

    private void Upgrade()
    {
        if (busy || closing || GachaService.IsBusy || !item) return;
        int id = item.itemId;
        if (GachaService.HasPendingItemUpgrade(id))
        {
            BeginUpgradeRequest(id);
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

        BeginUpgradeRequest(id);
        GachaService.UpgradeItem(id, (int)quote["FromLevel"], Success, Error);
    }

    private void BeginUpgradeRequest(int itemId)
    {
        busy = true;
        upgradeRequestItemId = itemId;
        SetUpgradeButtonState(false);
        // Hold the old palace appearance before the service refreshes the committed state.
        UpgradeRequested?.Invoke(itemId);
    }

    private void ShowCoinShortage(int cost)
    {
        int requiredCoins = cost + MinimumCoinReserve;
        if (NotEnoughCurrencyManager.Instance)
            NotEnoughCurrencyManager.Instance.HandleCoinShortage(requiredCoins,
                cash => CurrencyManager.ExchangeCashForCoin(cash, null,
                    error => GameLog.LogWarning("[Gacha] Coin exchange failed: " + error)),
                Close);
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
        UpgradeFailed?.Invoke(upgradeRequestItemId);
        if (!isActiveAndEnabled || closing) return;
        if (GachaService.HasPendingItemUpgrade(item.itemId))
            SetAction(true, "بررسی درخواست");
        else if (code == "StaleLevel" || code == "StaleRevision" || code == "InsufficientCards")
            RefreshState();
        else if (code == "InsufficientCoin" || code == "PalaceCoinReserve")
        {
            SetAction(quote != null, "ارتقا", (int?)quote?["CoinCost"]);
            int generation = quoteGeneration;
            CurrencyManager.Refresh(() =>
            {
                if (!this || generation != quoteGeneration) return;
                if (quote == null) RefreshQuote(showCoinShortage: true);
                else ShowCoinShortage((int)quote["CoinCost"]);
            });
        }
        else
            SetAction(quote != null, "دوباره تلاش کن", (int?)quote?["CoinCost"]);
    }

    private static void RefreshState() =>
        GachaService.Refresh(null, code => GameLog.LogWarning("[Gacha] Upgrade refresh: " + code));
}
