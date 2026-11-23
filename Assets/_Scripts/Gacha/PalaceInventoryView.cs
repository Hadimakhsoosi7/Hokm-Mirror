using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lives on CosmeticsPanel. Renders every PalaceUpgradeItem from server ownership, shows Upgrade_BTN
/// when the player has enough cards, and opens ItemUpgradePanel / ItemUpgradeEffect.
/// </summary>
public sealed class PalaceInventoryView : MonoBehaviour
{
    [SerializeField] private ItemUpgradePanel upgradePanel;
    [SerializeField] private ItemUpgradeEffect upgradeEffect;
    [Tooltip("Footer palace button badge (Cosmetics_ICO/Badge); shown with the number of upgradable items.")]
    [SerializeField] private GameObject footerBadge;
    [SerializeField] private TMPro.TMP_Text footerBadgeCount;

    private const int RoomViewId = 2;
    private PalaceUpgradeItem[] items = new PalaceUpgradeItem[0];
    // Cards needed per (itemId, level), from GetUpgradeQuote. -1 = max level.
    private readonly Dictionary<long, int> cardsCost = new Dictionary<long, int>();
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
            if (item.upgradeBadge) { if (item.itemId != RoomViewId) BindClick(item.upgradeBadge, () => Open(captured)); item.upgradeBadge.SetActive(false); }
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
        Changed();
        if (ProgressManager.UsesAccountProgression && Tetra.TetraServer.IsOnline)
        {
            GachaService.Refresh(_ => { }, LogError);
            if (GachaService.CatalogSnapshot == null) GachaService.LoadCatalog(_ => { }, LogError);
        }
    }
    private void OnDisable() { GachaService.StateChanged -= Changed; GachaService.CatalogChanged -= Changed; }

    private static JObject State(int id) { return GachaService.StateSnapshot?["Items"]?[id.ToString()] as JObject; }
    private static JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }
    private static long Key(int id, int level) { return ((long)id << 32) | (uint)level; }

    private void Changed()
    {
        if (!GachaService.IsReady)
        {
            foreach (var view in items) if (view.hideWhenNotOwned) view.gameObject.SetActive(false);
            SetFooterBadge(0);
            return;
        }
        int upgradable = 0;
        var snapshot = GachaService.StateSnapshot;
        foreach (var view in items)
        {
            if (view.itemId == RoomViewId)
            {
                int stage = (int?)snapshot?["RoomStage"] ?? 0;
                view.gameObject.SetActive(stage > 0);
                if (stage > 0 && view.itemImage)
                    view.itemImage.sprite = ItemUpgradePanel.Appearance(view, stage);
                if (view.upgradeBadge) view.upgradeBadge.SetActive(false);
                if (view.levelLabel) view.levelLabel.text = "مرحلهٔ " + stage;
                continue;
            }

            var state = snapshot?["Items"]?[view.itemId.ToString()] as JObject;
            bool owned = (bool?)state?["Owned"] ?? false;
            if (view.hideWhenNotOwned) view.gameObject.SetActive(owned);
            if (view.upgradeBadge) view.upgradeBadge.SetActive(false);
            if (!owned) continue;
            int level = (int)state["Level"];
            if (view.levelSprites != null && view.levelSprites.Length > 0 && view.itemImage)
                view.itemImage.sprite = ItemUpgradePanel.Appearance(view, level);
            if (view.levelLabel) view.levelLabel.text = "سطح " + level;
            if (UpdateBadge(view, level, (int?)state["Cards"] ?? 0)) upgradable++;
        }
        SetFooterBadge(upgradable);
    }

    private void SetFooterBadge(int count)
    {
        if (footerBadgeCount) footerBadgeCount.text = count > 99 ? "99+" : count.ToString();
        if (footerBadge) footerBadge.SetActive(count > 0);
    }

    /// <summary>Returns true when the item can be upgraded now (enough cards, not max level).</summary>
    private bool UpdateBadge(PalaceUpgradeItem view, int level, int cards)
    {
        var catalog = Catalog(view.itemId);
        if (catalog != null && level >= ((int?)catalog["MaxLevel"] ?? int.MaxValue)) return false;
        long key = Key(view.itemId, level);
        if (cardsCost.TryGetValue(key, out int need))
        {
            bool can = need >= 0 && cards >= need;
            if (view.upgradeBadge) view.upgradeBadge.SetActive(can);
            return can;
        }
        if (cards <= 0 || !quoting.Add(key)) return false;
        // Read-only quote; cached per level so the badge does not re-query every state change.
        GachaService.GetUpgradeQuote(view.itemId, quote =>
        {
            quoting.Remove(key);
            cardsCost[key] = (int?)quote["CardsCost"] ?? int.MaxValue;
            if (this) Changed();
        }, code =>
        {
            quoting.Remove(key);
            if (code == "MaxLevel") cardsCost[key] = -1;
            else LogError(code);
        });
        return false;
    }

    private void Open(PalaceUpgradeItem view)
    {
        if (!upgradePanel || !((bool?)State(view.itemId)?["Owned"] ?? false)) return;
        upgradePanel.Show(view);
    }

    private void PlayUpgradeEffect(int itemId, int fromLevel, int toLevel, int cardsSpent)
    {
        var view = items.FirstOrDefault(i => i.itemId == itemId);
        if (!upgradeEffect || !view) { Changed(); return; }
        string title = GachaText.ItemTitle(Catalog(itemId)?["Title"]);
        // State was refreshed before the upgrade callback, so Cards is what is left after spending.
        int left = (int?)State(itemId)?["Cards"] ?? 0;
        upgradeEffect.Play(title, ItemUpgradePanel.Icon(view, toLevel), fromLevel, toLevel, cardsSpent, left, Changed);
        // Next level requirement for the "left/next" text shown after the bar drains.
        GachaService.GetUpgradeQuote(itemId,
            quote => { if (upgradeEffect) upgradeEffect.SetNextCost((int?)quote["CardsCost"] ?? 0); },
            code => { if (upgradeEffect) upgradeEffect.SetNextCost(0); if (code != "MaxLevel") LogError(code); });
    }

    private void LogError(string code) { GameLog.LogWarning("[Gacha] Palace: " + code); }
}
