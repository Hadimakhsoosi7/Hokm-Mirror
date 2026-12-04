using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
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
    [SerializeField] private ItemUpgradeEffect palaceUpgradeEffect;
    [SerializeField] private GameObject palaceAccessPanel;
    [Tooltip("Footer palace button badge (Cosmetics_ICO/Badge); shown with the number of upgradable items.")]
    [SerializeField] private GameObject footerBadge;
    [SerializeField] private TMP_Text footerBadgeCount;
    [SerializeField] private GameObject palaceLevelEntry;
    [SerializeField] private TMP_Text palaceLevelLabel;
    [SerializeField] private PalaceLevelPanelView palaceLevelPanel;
    [SerializeField] private PalaceNarrativeView narrative;

    private string narrativeAccountId;
    private bool palaceAvailable;

    internal const int RoomViewId = 2;
    private bool IsPalaceUpgradePlaying => palaceUpgradeEffect && palaceUpgradeEffect.gameObject.activeInHierarchy;
    internal bool IsUpgradeRequired => IsPalaceUpgradePlaying || (palaceLevelPanel && palaceLevelPanel.RequiresUpgrade);
    private static bool IsPalaceTabSelected => FooterMenu.Instance && FooterMenu.Instance.IsPalaceTabSelected;
    internal TMP_Text TutorialTextStyle => narrative ? narrative.TextStyle : palaceLevelLabel;
    internal bool IsNarrativeShowing => narrative && narrative.gameObject.activeInHierarchy;
    internal RectTransform TutorialPalaceLevelTarget => palaceLevelPanel ? palaceLevelPanel.TutorialTarget : null;
    private PalaceUpgradeItem[] items = new PalaceUpgradeItem[0];
    // Costs from GetUpgradeQuote. A negative card cost marks the max level.
    private readonly Dictionary<long, int> upgradeCardCosts = new();
    private readonly HashSet<long> quoting = new HashSet<long>();

    private void Awake()
    {
        items = GetComponentsInChildren<PalaceUpgradeItem>(true);
        if (!upgradePanel) Debug.LogError("[Gacha] PalaceInventoryView: upgradePanel is not assigned. Run Tools > Gacha > Setup Menu Scene.", this);
        if (items.Length == 0) Debug.LogWarning("[Gacha] PalaceInventoryView: no PalaceUpgradeItem found under " + name, this);
        foreach (var item in items)
        {
            if (item.itemId == RoomViewId) continue;
            var captured = item;
            if (item.itemImage) BindClick(item.itemImage.gameObject, () => Open(captured));
            if (item.upgradeBadge)
            {
                BindClick(item.upgradeBadge, () => Open(captured));
                item.upgradeBadge.SetActive(false);
            }
        }
        if (palaceLevelEntry && palaceLevelPanel)
            BindClick(palaceLevelEntry, () =>
            {
                if (palaceAvailable) palaceLevelPanel.Open(GachaService.StateSnapshot);
            });
        if (upgradePanel) upgradePanel.Upgraded += PlayUpgradeEffect;
        if (narrative) narrative.Completed += CompleteNarrative;
        if (footerBadge && !footerBadgeCount) footerBadgeCount = footerBadge.GetComponentInChildren<TMPro.TMP_Text>(true);
        SetFooterBadge(0);
    }

    private void OnDestroy()
    {
        if (upgradePanel) upgradePanel.Upgraded -= PlayUpgradeEffect;
        if (narrative) narrative.Completed -= CompleteNarrative;
    }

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
        FooterMenu.TabChanged += OnTabChanged;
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
        FooterMenu.TabChanged -= OnTabChanged;
        if (upgradePanel) upgradePanel.Close();
        if (palaceLevelPanel) palaceLevelPanel.Dismiss();
        if (narrative) narrative.Hide();
    }

    private void OnTabChanged()
    {
        if (!IsPalaceTabSelected)
        {
            if (upgradePanel) upgradePanel.Close();
            if (palaceLevelPanel) palaceLevelPanel.Dismiss();
            if (narrative) narrative.Hide();
            return;
        }

        Changed();
        if (ProgressManager.UsesAccountProgression && Tetra.TetraServer.IsOnline)
            GachaService.Refresh(null, LogError);
    }

    private static JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }
    private static long Key(int id, int level) { return ((long)id << 32) | (uint)level; }

    private void Changed()
    {
        int upgradable = 0;
        var snapshot = GachaService.StateSnapshot;
        int earnedRoomStage = (int?)snapshot?["RoomStage"] ?? 0;
        int roomStage = earnedRoomStage;
        string accountId = Tetra.TetraServer.AccountId;
        var roomProgress = snapshot?["RoomProgress"] as JObject;
        palaceAvailable = roomProgress != null && earnedRoomStage > 0 && !GachaService.IsLocked;
        if (palaceAccessPanel) palaceAccessPanel.SetActive(!palaceAvailable);
        if (!palaceAvailable)
        {
            if (upgradePanel) upgradePanel.Close();
            if (palaceLevelPanel) palaceLevelPanel.Dismiss();
        }
        bool waitingForFirstChest = PalaceTutorialGuide.IsFirstChestPending(snapshot);
        bool showingNarrative = UpdateNarrative(accountId, palaceAvailable && !waitingForFirstChest,
            PalaceTutorialGuide.PendingUpgradeItem(snapshot) > 0);
        if (palaceAvailable && palaceLevelPanel && !string.IsNullOrEmpty(accountId))
        {
            var confirmed = Tetra.TetraServer.ClientFlexData["UI"]["ConfirmedPalaceStage"];
            roomStage = Mathf.Clamp(confirmed.asIntDef(0), 0, earnedRoomStage);
            if (IsPalaceTabSelected && !waitingForFirstChest && !showingNarrative && !IsPalaceUpgradePlaying &&
                roomStage < earnedRoomStage)
            {
                if (upgradePanel) upgradePanel.Close();
                palaceLevelPanel.OpenUpgrade(snapshot, earnedRoomStage, stage =>
                {
                    if (accountId != Tetra.TetraServer.AccountId) return;
                    confirmed.asInt = stage;
                    if (palaceUpgradeEffect) palaceUpgradeEffect.PlayLevels(roomStage, stage, Changed);
                    Tetra.TetraServer.CheckSyncClientFlexData(null);
                    Changed();
                });
            }
        }
        var itemStates = snapshot?["Items"];
        if (palaceLevelLabel) palaceLevelLabel.text = roomStage > 0 ? $"سطح {roomStage}" : "—";
        if (palaceAvailable && palaceLevelPanel && palaceLevelPanel.gameObject.activeSelf &&
            !palaceLevelPanel.RequiresUpgrade && !IsPalaceUpgradePlaying)
            palaceLevelPanel.Render(snapshot);
        foreach (var view in items)
        {
            bool isRoom = view.itemId == RoomViewId;
            var state = itemStates?[view.itemId.ToString()] as JObject;
            bool unlocked = palaceAvailable && (isRoom ? roomStage > 0 : (bool?)state?["Owned"] == true);
            int level = isRoom ? roomStage : ((int?)state?["Level"] ?? 0);
            if (view.levelSprites != null && view.levelSprites.Length > 0 && view.itemImage)
                view.itemImage.sprite = unlocked ? ItemUpgradePanel.Appearance(view, level) : view.levelSprites[0];
            if (view.levelLabel)
                view.levelLabel.text = unlocked ? (isRoom ? "مرحلهٔ " : "سطح ") + level : string.Empty;
            view.SetLocked(!unlocked);
            bool hasRequiredCards = unlocked && !isRoom && HasRequiredCards(view.itemId, level, (int?)state?["Cards"] ?? 0);
            view.SetUpgradeBadge(unlocked && !isRoom, hasRequiredCards);
            if (hasRequiredCards) upgradable++;
        }
        SetFooterBadge(upgradable);
    }

    private bool UpdateNarrative(string accountId, bool palaceAvailable, bool guided)
    {
        if (!narrative) return false;
        if (narrativeAccountId != accountId) narrative.Hide();
        if (!IsPalaceTabSelected || !palaceAvailable || string.IsNullOrEmpty(accountId) ||
            Tetra.TetraServer.ClientFlexData["UI"]["PalaceNarrativeSeen"].asIntDef(0) != 0)
        {
            narrative.Hide();
            return false;
        }

        narrativeAccountId = accountId;
        narrative.Show(guided);
        return true;
    }

    private void CompleteNarrative()
    {
        if (narrativeAccountId != Tetra.TetraServer.AccountId) return;
        Tetra.TetraServer.ClientFlexData["UI"]["PalaceNarrativeSeen"].asInt = 1;
        Tetra.TetraServer.CheckSyncClientFlexData(null);
        Changed();
    }

    internal RectTransform GetTutorialTarget(int itemId, out bool isUpgradeButton)
    {
        isUpgradeButton = false;
        if (!palaceAvailable || IsPalaceUpgradePlaying || (narrative && narrative.gameObject.activeInHierarchy) ||
            (palaceLevelPanel && palaceLevelPanel.gameObject.activeInHierarchy) ||
            (upgradeEffect && upgradeEffect.gameObject.activeInHierarchy)) return null;

        if (upgradePanel && upgradePanel.gameObject.activeInHierarchy)
        {
            isUpgradeButton = true;
            return upgradePanel.TutorialUpgradeTarget(itemId);
        }

        var target = items.FirstOrDefault(view => view.itemId == itemId);
        return target && target.itemImage ? target.itemImage.rectTransform : null;
    }

    private void SetFooterBadge(int count)
    {
        if (footerBadgeCount) footerBadgeCount.text = count > 99 ? "99+" : count.ToString();
        if (footerBadge) footerBadge.SetActive(count > 0);
    }

    private bool HasRequiredCards(int itemId, int level, int cards)
    {
        var catalog = Catalog(itemId);
        if (catalog != null && level >= ((int?)catalog["MaxLevel"] ?? int.MaxValue)) return false;
        long key = Key(itemId, level);
        if (upgradeCardCosts.TryGetValue(key, out int cardCost))
            return cardCost >= 0 && cards >= cardCost;
        if (cards <= 0 || !quoting.Add(key)) return false;
        GachaService.GetUpgradeQuote(itemId, quote =>
        {
            quoting.Remove(key);
            if ((int?)quote["FromLevel"] == level)
                upgradeCardCosts[key] = (int?)quote["CardsCost"] ?? int.MaxValue;
            if (this && isActiveAndEnabled && upgradeCardCosts.ContainsKey(key)) Changed();
        }, code =>
        {
            quoting.Remove(key);
            if (code == "MaxLevel") upgradeCardCosts[key] = -1;
            else LogError(code);
        });
        return false;
    }

    private void Open(PalaceUpgradeItem view)
    {
        if (palaceAvailable && upgradePanel) upgradePanel.Show(view);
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
