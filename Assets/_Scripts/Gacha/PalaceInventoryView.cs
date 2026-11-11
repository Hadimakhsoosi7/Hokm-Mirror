using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Renders the palace from server ownership and upgrades through GachaService.</summary>
public sealed class PalaceInventoryView : MonoBehaviour
{
    [Serializable] private sealed class ItemView
    {
        public int itemId;
        public Image image;
        public GameObject badge;
        public TMP_Text levelLabel;
        public Sprite[] levels;
    }

    [SerializeField] private ItemView[] items;
    private GameObject panel;
    private TMP_Text nameLabel, rarityLabel, currentLevel, nextLevel, cardsLabel, costLabel, upgradeLabel, status;
    private Image currentImage, nextImage;
    private Slider cardsSlider;
    private Button upgrade, close;
    private JObject quote;
    private int selected, quoteGeneration;
    private bool busy, retryUpgrade;

    private void Awake()
    {
        // The Menu scene has items with no image/badge/label assigned. Without them every
        // Awake and state change threw, and the throw also broke other GachaService listeners.
        if (items == null || items.Any(i => i == null || !i.image || !i.badge || !i.levelLabel))
        {
            Debug.LogWarning("[Gacha] PalaceInventoryView disabled: items have unassigned references.", this);
            enabled = false; // OnEnable never runs, so it never subscribes to GachaService.
            return;
        }

        foreach (var item in items)
        {
            BindClick(item.image.gameObject, item.itemId);
            BindClick(item.badge, item.itemId);
            item.image.sprite = item.levels.FirstOrDefault();
            item.image.gameObject.SetActive(false);
            item.badge.SetActive(false);
        }
        var canvas = GetComponentInParent<Canvas>();
        var root = canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ItemInfoAndUpgradePanel");
        if (!root) { Debug.LogError("[Gacha] ItemInfoAndUpgradePanel not found."); return; }
        panel = root.gameObject;
        nameLabel = Text("ItemName"); rarityLabel = Text("RarityTXT");
        currentImage = Find("CurrentLevelImage").Find("Image").GetComponent<Image>();
        nextImage = Find("NextLevelImage").Find("Image").GetComponent<Image>();
        currentLevel = Find("CurrentLevelImage").GetComponentInChildren<TMP_Text>(true);
        nextLevel = Find("NextLevelImage").GetComponentInChildren<TMP_Text>(true);
        cardsLabel = Text("HowManyHandsTXT");
        cardsSlider = Find("HandSlider").GetComponent<Slider>();
        var buttonObject = Find("UpgradeBTN").gameObject;
        upgrade = buttonObject.GetComponent<Button>() ?? buttonObject.AddComponent<Button>();
        upgrade.targetGraphic = buttonObject.GetComponent<Image>();
        upgradeLabel = buttonObject.transform.Find("Text - RTLTMP").GetComponent<TMP_Text>();
        costLabel = buttonObject.transform.Find("Text - RTLTMP (1)").GetComponent<TMP_Text>();
        upgrade.onClick = new Button.ButtonClickedEvent(); upgrade.onClick.AddListener(Upgrade);
        close = Find("CloseBTN").GetComponent<Button>();
        close.onClick = new Button.ButtonClickedEvent(); close.onClick.AddListener(() => { if (!busy) { AutoPanelAnimator.ClosePopup(panel); quoteGeneration++; } });
        // Existing RTL text components keep their shaping; static localization bindings must not overwrite data.
        foreach (var label in new[] { nameLabel, rarityLabel, currentLevel, nextLevel, cardsLabel, costLabel, upgradeLabel })
            foreach (var component in label.GetComponents<MonoBehaviour>())
                if (component != label) component.enabled = false;
        status = Instantiate(cardsLabel, Find("CollectedCardsPanelBG"));
        status.name = "UpgradeStatus"; status.text = ""; status.raycastTarget = false;
        status.rectTransform.anchorMin = new Vector2(.05f, -.3f);
        status.rectTransform.anchorMax = new Vector2(.95f, 0);
        status.rectTransform.offsetMin = status.rectTransform.offsetMax = Vector2.zero;
        status.enableAutoSizing = true; status.fontSizeMin = 20; status.fontSizeMax = 32;
        panel.SetActive(false);
    }

    private Transform Find(string name) { return panel.GetComponentsInChildren<Transform>(true).First(t => t.name == name); }
    private TMP_Text Text(string name) { return Find(name).GetComponent<TMP_Text>(); }
    private void BindClick(GameObject go, int id)
    {
        var button = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        if (button.targetGraphic) button.targetGraphic.raycastTarget = true;
        button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(() => Show(id));
    }
    private void OnEnable()
    {
        GachaService.StateChanged += Changed; GachaService.CatalogChanged += Changed;
        Changed();
        if (Tetra.TetraServer.IsOnline)
        {
            GachaService.Refresh(_ => { }, LogError);
            if (GachaService.CatalogSnapshot == null) GachaService.LoadCatalog(_ => { }, LogError);
        }
    }
    private void OnDisable() { GachaService.StateChanged -= Changed; GachaService.CatalogChanged -= Changed; }
    private JObject Item(int id) { return GachaService.StateSnapshot?["Items"]?[id.ToString()] as JObject; }
    private JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }
    private Sprite Appearance(ItemView view, int level)
    {
        int start = (int?)Catalog(view.itemId)?["StartLevel"] ?? 1;
        return view.levels.Length == 0 ? null : view.levels[Mathf.Clamp(level - start, 0, view.levels.Length - 1)];
    }
    private void Changed()
    {
        foreach (var view in items)
        {
            var item = Item(view.itemId);
            bool owned = (bool?)item?["Owned"] ?? false;
            view.image.gameObject.SetActive(owned); view.badge.SetActive(owned);
            if (!owned) continue;
            int level = (int)item["Level"];
            view.image.sprite = Appearance(view, level);
            view.levelLabel.text = "Lvl." + level;
        }
        if (panel && panel.activeSelf && !busy) RefreshQuote();
    }
    private static string Title(JToken token)
    {
        if (token == null) return "آیتم";
        if (token.Type == JTokenType.String)
        {
            string value = (string)token;
            if (!value.TrimStart().StartsWith("{")) return value;
            try { token = JObject.Parse(value); } catch { return "آیتم"; }
        }
        return (string)token["Fa"] ?? (string)token["fa"] ?? "آیتم";
    }
    private void Show(int id)
    {
        if (!panel || busy || !((bool?)Item(id)?["Owned"] ?? false)) return;
        selected = id; AutoPanelAnimator.OpenPopup(panel); panel.transform.SetAsLastSibling(); RefreshQuote();
    }
    private void RefreshQuote()
    {
        if (!panel || !panel.activeSelf) return;
        var item = Item(selected); var catalog = Catalog(selected);
        if (item == null || !((bool?)item["Owned"] ?? false)) { panel.SetActive(false); return; }
        var view = items.First(v => v.itemId == selected);
        int level = (int)item["Level"];
        nameLabel.text = Title(catalog?["Title"]);
        string rarity = (string)catalog?["Rarity"] ?? "Common";
        rarityLabel.text = rarity == "Legendary" ? "افسانه‌ای" : rarity == "Epic" ? "حماسی" : rarity == "Rare" ? "کمیاب" : "معمولی";
        foreach (var rarityName in new[] { "Common", "Rare", "Epic" }) Find("RarityBG-" + rarityName).gameObject.SetActive(rarityName == (rarity == "Legendary" ? "Epic" : rarity));
        currentImage.sprite = Appearance(view, level); nextImage.sprite = Appearance(view, level + 1);
        currentImage.preserveAspect = nextImage.preserveAspect = true;
        currentLevel.text = "سطح " + level; nextLevel.text = "سطح " + (level + 1);
        quote = null; upgrade.interactable = false; close.interactable = !busy;
        costLabel.text = "—"; upgradeLabel.text = "در حال دریافت…"; status.text = "";
        int generation = ++quoteGeneration;
        if (catalog != null && level >= (int)catalog["MaxLevel"]) { MaxLevel(); return; }
        GachaService.GetUpgradeQuote(selected, result =>
        {
            if (!this || generation != quoteGeneration || !panel.activeSelf) return;
            quote = result; int need = (int)quote["CardsCost"], count = (int)item["Cards"];
            cardsLabel.text = count + "/" + need;
            cardsSlider.minValue = 0; cardsSlider.maxValue = need; cardsSlider.value = Math.Min(count, need);
            cardsSlider.interactable = false;
            costLabel.text = ((int)quote["CoinCost"]).ToString("N0");
            upgradeLabel.text = retryUpgrade ? "بررسی درخواست" : "ارتقا";
            upgrade.interactable = !busy && !GachaService.IsBusy && (retryUpgrade || count >= need);
            if (count < need) status.text = "کارت بیشتری نیاز داری";
        }, code => { if (this && generation == quoteGeneration) { if (code == "MaxLevel") MaxLevel(); else Error(code); } });
    }
    private void MaxLevel()
    {
        upgrade.interactable = false; upgradeLabel.text = "بالاترین سطح"; costLabel.text = "";
        nextLevel.text = "بالاترین سطح"; nextImage.sprite = currentImage.sprite;
        cardsLabel.text = ((int?)Item(selected)?["Cards"] ?? 0).ToString();
        cardsSlider.minValue = 0; cardsSlider.maxValue = 1; cardsSlider.value = 1;
    }
    private void Upgrade()
    {
        if (busy || GachaService.IsBusy) return;
        if (retryUpgrade && GachaService.HasPendingOperation) { busy = true; upgrade.interactable = false; GachaService.RetryPending(Success, Error); return; }
        if (quote == null || GachaService.HasPendingOperation) return;
        int cost = (int)quote["CoinCost"];
        if (CurrencyManager.Coin < cost)
        {
            if (NotEnoughCurrencyManager.Instance)
            {
                panel.SetActive(false);
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(cost, cash =>
                {
                    if (!this || busy) return;
                    busy = true; upgrade.interactable = false;
                    CurrencyManager.ExchangeCashForCoin(cash, () =>
                    {
                        if (!this) return;
                        busy = false;
                        AutoPanelAnimator.OpenPopup(panel); panel.transform.SetAsLastSibling(); RefreshQuote();
                    }, Error);
                }, () => { if (panel) panel.SetActive(false); });
            }
            return;
        }
        busy = true; upgrade.interactable = close.interactable = false;
        GachaService.UpgradeItem(selected, (int)quote["FromLevel"], Success, Error);
    }
    private void Success(JObject result) { if (!this) return; busy = false; retryUpgrade = false; Changed(); }
    private void Error(string code)
    {
        if (!this) return;
        busy = false; close.interactable = true;
        retryUpgrade = GachaService.HasPendingOperation;
        status.text = code == "InsufficientCards" ? "کارت کافی نداری" : code == "InsufficientCoin" ? "سکه کافی نداری" : "ارتقا انجام نشد؛ دوباره تلاش کن";
        upgradeLabel.text = retryUpgrade ? "بررسی درخواست" : "ارتقا";
        upgrade.interactable = retryUpgrade || quote != null;
        if (code == "StaleRevision" || code == "StaleLevel") GachaService.Refresh(_ => RefreshQuote(), LogError);
        if (code == "InsufficientCoin" && quote != null && NotEnoughCurrencyManager.Instance)
            NotEnoughCurrencyManager.Instance.HandleCoinShortage((int)quote["CoinCost"], cash => CurrencyManager.ExchangeCashForCoin(cash, RefreshQuote, Error), () => panel.SetActive(false));
    }
    private void LogError(string code) { GameLog.LogWarning("[Gacha] Palace refresh: " + code); }
}
