using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Lives on ItemInfoAndUpgradePanel. Shows one palace item and upgrades it through GachaService.</summary>
public sealed class ItemUpgradePanel : MonoBehaviour
{
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text nameLabel, rarityLabel;
    [SerializeField] private GameObject rarityCommon, rarityRare, rarityEpic;
    [SerializeField] private Image currentImage, nextImage;
    [SerializeField] private TMP_Text currentLevelLabel, nextLevelLabel;
    [SerializeField] private TMP_Text cardsLabel;
    [SerializeField] private Slider cardsSlider;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private TMP_Text upgradeLabel, costLabel;

    /// <summary>itemId, fromLevel, toLevel, cardsSpent. Raised after the server committed the upgrade.</summary>
    public event Action<int, int, int, int> Upgraded;

    private PalaceUpgradeItem item;
    private JObject quote;
    private int quoteGeneration;
    private bool busy, retryUpgrade, initialized;

    private void Init()
    {
        if (initialized) return;
        initialized = true;
        upgradeButton.onClick = new Button.ButtonClickedEvent(); upgradeButton.onClick.AddListener(Upgrade);
        closeButton.onClick = new Button.ButtonClickedEvent(); closeButton.onClick.AddListener(Close);
        GachaText.DetachLocalization(nameLabel, rarityLabel, currentLevelLabel, nextLevelLabel, cardsLabel, costLabel, upgradeLabel);
        cardsSlider.interactable = false;
    }

    private void OnEnable() { GachaService.StateChanged += Changed; GachaService.CatalogChanged += Changed; }
    private void OnDisable() { GachaService.StateChanged -= Changed; GachaService.CatalogChanged -= Changed; quoteGeneration++; }
    private void Changed() { if (initialized && gameObject.activeSelf && !busy) RefreshQuote(); }

    private void Update() { if (Input.GetKeyDown(KeyCode.Escape)) Close(); }

    public void Show(PalaceUpgradeItem target)
    {
        if (busy || !target) return;
        Init();
        item = target;
        AutoPanelAnimator.OpenPopup(gameObject);
        transform.SetAsLastSibling();
        RefreshQuote();
    }

    public void Close()
    {
        if (busy) return;
        quoteGeneration++;
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private static JObject State(int id) { return GachaService.StateSnapshot?["Items"]?[id.ToString()] as JObject; }
    private static JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }

    public static Sprite Appearance(PalaceUpgradeItem view, int level)
    {
        if (view.levelSprites == null || view.levelSprites.Length == 0) return view.itemImage ? view.itemImage.sprite : null;
        int start = (int?)Catalog(view.itemId)?["StartLevel"] ?? 1;
        return view.levelSprites[Mathf.Clamp(level - start, 0, view.levelSprites.Length - 1)];
    }

    /// <summary>Item icon for upgrade UI; falls back to the level sprite when the prefab has no icon.</summary>
    public static Sprite Icon(PalaceUpgradeItem view, int level) { return view.icon ? view.icon : Appearance(view, level); }

    private void RefreshQuote()
    {
        if (!gameObject.activeSelf || !item) return;
        var state = State(item.itemId); var catalog = Catalog(item.itemId);
        if (state == null || !((bool?)state["Owned"] ?? false)) { gameObject.SetActive(false); return; }
        int level = (int)state["Level"];
        nameLabel.text = GachaText.ItemTitle(catalog?["Title"]);
        string rarity = (string)catalog?["Rarity"] ?? "Common";
        rarityLabel.text = GachaText.Rarity(rarity);
        if (rarityCommon) rarityCommon.SetActive(rarity == "Common");
        if (rarityRare) rarityRare.SetActive(rarity == "Rare");
        if (rarityEpic) rarityEpic.SetActive(rarity == "Epic" || rarity == "Legendary");
        currentImage.sprite = Icon(item, level); nextImage.sprite = Icon(item, level + 1);
        currentImage.preserveAspect = nextImage.preserveAspect = true;
        currentLevelLabel.text = "سطح " + level; nextLevelLabel.text = "سطح " + (level + 1);
        quote = null; upgradeButton.interactable = false; closeButton.interactable = !busy;
        costLabel.text = "—"; upgradeLabel.text = "در حال دریافت…";
        int count = (int?)state["Cards"] ?? 0;
        int generation = ++quoteGeneration;
        if (catalog != null && level >= (int)catalog["MaxLevel"]) { MaxLevel(count); return; }
        GachaService.GetUpgradeQuote(item.itemId, result =>
        {
            if (!this || generation != quoteGeneration || !gameObject.activeSelf) return;
            quote = result; int need = (int)quote["CardsCost"];
            cardsLabel.text = count + "/" + need;
            cardsSlider.minValue = 0; cardsSlider.maxValue = Mathf.Max(1, need); cardsSlider.value = Math.Min(count, need);
            costLabel.text = ((int)quote["CoinCost"]).ToString("N0");
            upgradeLabel.text = retryUpgrade ? "بررسی درخواست" : "ارتقا";
            upgradeButton.interactable = !busy && !GachaService.IsBusy && (retryUpgrade || count >= need);
        }, code => { if (this && generation == quoteGeneration) { if (code == "MaxLevel") MaxLevel(count); else Error(code); } });
    }

    private void MaxLevel(int count)
    {
        upgradeButton.interactable = false; upgradeLabel.text = "بالاترین سطح"; costLabel.text = "";
        nextLevelLabel.text = "بالاترین سطح"; nextImage.sprite = currentImage.sprite;
        cardsLabel.text = count.ToString();
        cardsSlider.minValue = 0; cardsSlider.maxValue = 1; cardsSlider.value = 1;
    }

    private void Upgrade()
    {
        if (busy || GachaService.IsBusy || !item) return;
        if (retryUpgrade && GachaService.HasPendingOperation)
        {
            busy = true; upgradeButton.interactable = false;
            int level = quote != null ? (int)quote["FromLevel"] : (int?)State(item.itemId)?["Level"] ?? 0;
            GachaService.RetryPending(r => Success(level), Error);
            return;
        }
        if (quote == null || GachaService.HasPendingOperation) return;
        int cost = (int)quote["CoinCost"];
        if (CurrencyManager.Coin < cost) { CoinShortage(cost); return; }
        busy = true; upgradeButton.interactable = closeButton.interactable = false;
        int from = (int)quote["FromLevel"];
        GachaService.UpgradeItem(item.itemId, from, r => Success(from), Error);
    }

    private void CoinShortage(int cost)
    {
        if (!NotEnoughCurrencyManager.Instance) { upgradeLabel.text = "سکه کافی نداری"; return; }
        var target = item;
        gameObject.SetActive(false);
        NotEnoughCurrencyManager.Instance.HandleCoinShortage(cost, cash =>
        {
            if (!this || busy) return;
            busy = true;
            CurrencyManager.ExchangeCashForCoin(cash, () =>
            {
                if (!this) return;
                busy = false;
                Show(target);
            }, Error);
        }, () => { if (this) gameObject.SetActive(false); });
    }

    private void Success(int fromLevel)
    {
        if (!this) return;
        busy = false; retryUpgrade = false;
        closeButton.interactable = true;
        int id = item.itemId;
        int spent = (int?)quote?["CardsCost"] ?? 0;
        quoteGeneration++;
        gameObject.SetActive(false);
        Upgraded?.Invoke(id, fromLevel, fromLevel + 1, spent);
    }

    private void Error(string code)
    {
        if (!this) return;
        busy = false; closeButton.interactable = true;
        retryUpgrade = GachaService.HasPendingOperation;
        GameLog.LogWarning("[Gacha] Upgrade failed: " + code);
        upgradeLabel.text = retryUpgrade ? "بررسی درخواست" : code == "InsufficientCards" ? "کارت کافی نداری" : "دوباره تلاش کن";
        upgradeButton.interactable = retryUpgrade || quote != null;
        if (code == "StaleRevision" || code == "StaleLevel") GachaService.Refresh(_ => RefreshQuote(), c => GameLog.LogWarning("[Gacha] Upgrade refresh: " + c));
        if (code == "InsufficientCoin" && quote != null) CoinShortage((int)quote["CoinCost"]);
    }
}
