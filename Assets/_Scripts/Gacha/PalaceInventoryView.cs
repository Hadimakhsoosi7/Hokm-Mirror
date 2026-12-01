using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders the palace inventory, its item markers and upgrade effects.
/// </summary>
public sealed class PalaceInventoryView : MonoBehaviour
{
    [SerializeField] private ItemUpgradePanel upgradePanel;
    [SerializeField] private ItemUpgradeEffect upgradeEffect;
    [Tooltip("Footer palace button badge (Cosmetics_ICO/Badge); shown with the number of upgradable items.")]
    [SerializeField] private GameObject footerBadge;
    [SerializeField] private TMPro.TMP_Text footerBadgeCount;
    [SerializeField] private TMP_FontAsset roomProgressFont;

    private RectTransform roomBars;
    private RectTransform playFill, itemFill;
    private RTLTextMeshPro playLabel, itemLabel;

    internal const int RoomViewId = 2;
    private PalaceUpgradeItem[] items = new PalaceUpgradeItem[0];
    // Costs from GetUpgradeQuote. A negative card cost marks the max level.
    private readonly Dictionary<long, (int Cards, int Coins)> upgradeCosts = new();
    private readonly HashSet<long> quoting = new HashSet<long>();

    private void Awake()
    {
        items = GetComponentsInChildren<PalaceUpgradeItem>(true);
        if (!upgradePanel) Debug.LogError("[Gacha] PalaceInventoryView: upgradePanel is not assigned. Run Tools > Gacha > Setup Menu Scene.", this);
        if (items.Length == 0) Debug.LogWarning("[Gacha] PalaceInventoryView: no PalaceUpgradeItem found under " + name, this);
        foreach (var item in items)
        {
            var captured = item;
            if (item.itemId != RoomViewId && item.itemImage) BindClick(item.itemImage.gameObject, () => Open(captured));
            if (item.upgradeBadge)
            {
                BindClick(item.upgradeBadge, () => Open(captured));
                item.upgradeBadge.SetActive(false);
            }
        }
        if (upgradePanel) upgradePanel.Upgraded += PlayUpgradeEffect;
        if (footerBadge && !footerBadgeCount) footerBadgeCount = footerBadge.GetComponentInChildren<TMPro.TMP_Text>(true);
        SetFooterBadge(0);
    }

    private void OnDestroy() { if (upgradePanel) upgradePanel.Upgraded -= PlayUpgradeEffect; }

    private static void BindClick(GameObject go, System.Action click)
    {
        var button = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        if (button.targetGraphic) button.targetGraphic.raycastTarget = true;
        button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(() => click());
    }

    private void OnEnable()
    {
        GachaService.StateChanged += Changed; GachaService.CatalogChanged += Changed;
        CurrencyManager.OnCoinChanged += CoinChanged;
        Changed();
        if (ProgressManager.UsesAccountProgression && Tetra.TetraServer.IsOnline)
        {
            GachaService.Refresh(_ => { }, LogError);
            if (GachaService.CatalogSnapshot == null) GachaService.LoadCatalog(_ => { }, LogError);
        }
    }
    private void OnDisable()
    {
        GachaService.StateChanged -= Changed;
        GachaService.CatalogChanged -= Changed;
        CurrencyManager.OnCoinChanged -= CoinChanged;
        if (upgradePanel) upgradePanel.Close();
    }

    private void CoinChanged(int _) => Changed();

    private static JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }
    private static long Key(int id, int level) { return ((long)id << 32) | (uint)level; }

    private void Changed()
    {
        int upgradable = 0;
        var snapshot = GachaService.StateSnapshot;
        int roomStage = (int?)snapshot?["RoomStage"] ?? 0;
        var itemStates = snapshot?["Items"];
        UpdateRoomProgress(snapshot);
        foreach (var view in items)
        {
            bool isRoom = view.itemId == RoomViewId;
            var state = itemStates?[view.itemId.ToString()] as JObject;
            bool unlocked = isRoom ? roomStage > 0 : (bool?)state?["Owned"] == true;
            int level = isRoom ? roomStage : ((int?)state?["Level"] ?? 0);
            if (view.levelSprites != null && view.levelSprites.Length > 0 && view.itemImage)
                view.itemImage.sprite = unlocked ? ItemUpgradePanel.Appearance(view, level) : view.levelSprites[0];
            if (view.levelLabel)
                view.levelLabel.text = unlocked ? (isRoom ? "مرحلهٔ " : "سطح ") + level : string.Empty;
            view.SetLocked(!unlocked);
            bool canUpgrade = unlocked && !isRoom && CanUpgrade(view.itemId, level, (int?)state?["Cards"] ?? 0);
            view.SetUpgradeBadge(unlocked, canUpgrade);
            if (canUpgrade) upgradable++;
        }
        SetFooterBadge(upgradable);
    }

    private void UpdateRoomProgress(JObject snapshot)
    {
        if (!(snapshot?["RoomProgress"] is JObject room))
        {
            if (roomBars) roomBars.gameObject.SetActive(false);
            return;
        }

        if (!roomBars)
        {
            roomBars = CreateRect(transform, "RoomProgress", new Vector2(.16f, .78f), new Vector2(.84f, .94f));
            var backing = roomBars.gameObject.AddComponent<Image>();
            backing.color = new Color(.07f, .11f, .17f, .94f);
            backing.raycastTarget = false;
            playFill = CreateRoomBar(.53f, new Color(.22f, .65f, .96f), out playLabel);
            itemFill = CreateRoomBar(.05f, new Color(.96f, .67f, .28f), out itemLabel);
        }
        roomBars.gameObject.SetActive(true);

        int stage = (int)room["Stage"];
        if (room["NextAccountLevel"] == null)
        {
            SetRoomBar(playFill, playLabel, 1, $"اتاق سطح {stage} · سقف سطح اتاق");
            SetRoomBar(itemFill, itemLabel, 1, $"پیشرفت آیتم‌ها · {(double)room["ItemPercent"]:0.##}٪");
            return;
        }

        int nextLevel = (int)room["NextAccountLevel"];
        int startXp = (int)room["PreviousRoomXp"];
        int requiredXp = (int)room["NextAccountXp"] - startXp;
        int xp = Mathf.Clamp(((int?)snapshot["Wallet"]?["XP"] ?? 0) - startXp, 0, requiredXp);
        float percent = (float)room["ItemPercent"];
        int requiredPercent = (int)room["NextItemPercent"];
        SetRoomBar(playFill, playLabel, xp / (float)requiredXp,
            $"اتاق {stage + 1} · سطح {nextLevel} حساب · {xp} از {requiredXp} دست");
        SetRoomBar(itemFill, itemLabel, requiredPercent == 0 ? 1 : percent / requiredPercent,
            $"ارتقای آیتم‌ها · {percent:0.##}٪ از {requiredPercent}٪");
    }

    private RectTransform CreateRoomBar(float bottom, Color color, out RTLTextMeshPro label)
    {
        var track = CreateRect(roomBars, "Track", new Vector2(.04f, bottom), new Vector2(.96f, bottom + .12f));
        var trackImage = track.gameObject.AddComponent<Image>();
        trackImage.color = new Color(.19f, .24f, .31f);
        trackImage.raycastTarget = false;
        var fill = CreateRect(track, "Fill", Vector2.zero, Vector2.one);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = color;
        fillImage.raycastTarget = false;

        label = CreateRect(roomBars, "Label", new Vector2(.04f, bottom + .12f),
            new Vector2(.96f, bottom + .42f)).gameObject.AddComponent<RTLTextMeshPro>();
        if (roomProgressFont) label.font = roomProgressFont;
        else
        {
            var fontSource = items.Select(item => item.levelLabel).FirstOrDefault(text => text && text.font);
            if (fontSource) label.font = fontSource.font;
        }
        label.Farsi = true;
        label.alignment = TextAlignmentOptions.Right;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = 36;
        label.raycastTarget = false;
        return fill;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static void SetRoomBar(RectTransform fill, RTLTextMeshPro label, float fraction, string text)
    {
        fill.anchorMin = new Vector2(1 - Mathf.Clamp01(fraction), 0);
        label.text = text;
    }

    private void SetFooterBadge(int count)
    {
        if (footerBadgeCount) footerBadgeCount.text = count > 99 ? "99+" : count.ToString();
        if (footerBadge) footerBadge.SetActive(count > 0);
    }

    private bool CanUpgrade(int itemId, int level, int cards)
    {
        var catalog = Catalog(itemId);
        if (catalog != null && level >= ((int?)catalog["MaxLevel"] ?? int.MaxValue)) return false;
        long key = Key(itemId, level);
        if (upgradeCosts.TryGetValue(key, out var cost))
            return cost.Cards >= 0 && cards >= cost.Cards && CurrencyManager.Coin >= cost.Coins;
        if (cards <= 0 || !quoting.Add(key)) return false;
        GachaService.GetUpgradeQuote(itemId, quote =>
        {
            quoting.Remove(key);
            if ((int?)quote["FromLevel"] == level)
                upgradeCosts[key] = ((int?)quote["CardsCost"] ?? int.MaxValue, (int?)quote["CoinCost"] ?? int.MaxValue);
            if (this && isActiveAndEnabled && upgradeCosts.ContainsKey(key)) Changed();
        }, code =>
        {
            quoting.Remove(key);
            if (code == "MaxLevel") upgradeCosts[key] = (-1, 0);
            else LogError(code);
        });
        return false;
    }

    private void Open(PalaceUpgradeItem view)
    {
        if (upgradePanel) upgradePanel.Show(view);
    }

    private void PlayUpgradeEffect(int itemId, int fromLevel, int toLevel, int cardsSpent)
    {
        var view = items.FirstOrDefault(i => i.itemId == itemId);
        if (!upgradeEffect || !view) { Changed(); return; }
        var catalogItem = Catalog(itemId);
        string title = GachaText.ItemTitle(catalogItem?["Title"]);
        string rarity = (string)catalogItem?["Rarity"];
        // State was refreshed before the upgrade callback, so Cards is what is left after spending.
        int left = (int?)GachaService.StateSnapshot?["Items"]?[itemId.ToString()]?["Cards"] ?? 0;
        upgradeEffect.Play(title, ItemUpgradePanel.Icon(view, toLevel), rarity, fromLevel, toLevel, cardsSpent, left, Changed);
        // Next level requirement for the "left/next" text shown after the bar drains.
        GachaService.GetUpgradeQuote(itemId,
            quote => { if (upgradeEffect) upgradeEffect.SetNextCost((int?)quote["CardsCost"] ?? 0); },
            code => { if (upgradeEffect) upgradeEffect.SetNextCost(0); if (code != "MaxLevel") LogError(code); });
    }

    private void LogError(string code) { GameLog.LogWarning("[Gacha] Palace: " + code); }
}
