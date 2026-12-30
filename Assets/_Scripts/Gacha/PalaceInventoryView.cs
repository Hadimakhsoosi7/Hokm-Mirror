using System.Collections;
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
    [SerializeField] private ItemUpgradePanel multiColorPanelPrefab;
    [SerializeField] private ItemUpgradeEffect upgradeEffect;
    [SerializeField] private ItemUpgradeEffect palaceUpgradeEffect;
    [SerializeField] private GameObject palaceAccessPanel;
    [Tooltip("Footer palace button badge (Cosmetics_ICO/Badge); shown with the number of upgradable items.")]
    [SerializeField] private GameObject footerBadge;
    [SerializeField] private TMP_Text footerBadgeCount;
    [SerializeField] private GameObject palaceLevelEntry;
    [SerializeField] private GameObject richLeaderboardEntry;
    [SerializeField] private GameObject popularPalacesLeaderboardEntry;
    [SerializeField] private TMP_Text palaceLevelLabel;
    [SerializeField] private PalaceLevelPanelView palaceLevelPanel;
    [SerializeField] private PalaceNarrativeView narrative;

    [Header("Item Upgrade Reveal")]
    [Tooltip("Seconds after the item's PalaceItemFlashUpgradeEffect.Play before switching to its upgraded sprite. Uses unscaled time.")]
    [SerializeField, Min(0f)] private float itemUpgradeImageDelay = .1f;
    [Tooltip("Scene AudioSource used for the small upgrade effect on palace items.")]
    [SerializeField] private AudioSource itemUpgradeAudioSource;
    [SerializeField] private AudioClip itemUpgradeSound;

    private sealed class PendingItemReveal
    {
        public string accountId;
        public int previousLevel;
        public Coroutine routine;
        public bool playingLocalEffect;
        public readonly Dictionary<PalaceUpgradeItem, PalaceUpgradeItem.Appearance> previousAppearances = new();
    }

    private readonly Dictionary<int, PendingItemReveal> pendingItemReveals = new();

    [Header("Palace Item Layers")]
    [SerializeField] private RectTransform palaceItemsRoot;
    [SerializeField] private Button layoutEditButton;
    [SerializeField] private RectTransform layoutFooter;
    [SerializeField] private AvrinGames.Palace.PalaceController layoutBoard;
    private PalaceLayoutEditor layout;
    private bool layoutEntriesHidden;
    private bool restoreEditButton, restoreLevelEntry, restoreLeaderboardEntry;
    private bool restorePopularLeaderboardEntry;
    internal bool EditingLayout => layout?.Editing == true;
    internal RectTransform LayoutHintAnchor => palaceLevelEntry ? palaceLevelEntry.transform as RectTransform : null;
    internal bool CanArrange => palaceAvailable && itemFocusState == ItemFocusState.None &&
        !IsNarrativeShowing && pendingItemReveals.Count == 0 && FooterMenu.Instance &&
        FooterMenu.Instance.CanArrangePalace && !(palaceLevelPanel && palaceLevelPanel.gameObject.activeInHierarchy);
    [Tooltip("Item roots ordered from back to front. Drag entries to reorder; Room always stays behind other items. Use the component context menu to capture or apply the order in Edit Mode.")]
    [SerializeField] private Transform[] itemLayers = new Transform[0];

    [Header("Selected Item Overlay")]
    [Tooltip("Full-size dark image directly under Palace Items Root, beside the item prefabs.")]
    [SerializeField] private Image darkOverlay;
    [Tooltip("Target image alpha in Unity's 0-255 color scale.")]
    [SerializeField, Range(0f, 255f)] private float darkOverlayAlpha = 80f;
    [Tooltip("Seconds to fade in before opening the item panel. Zero opens immediately.")]
    [SerializeField, Min(0f)] private float darkOverlayFadeInDuration = .2f;
    [Tooltip("Seconds to fade out after the item panel has closed.")]
    [SerializeField, Min(0f)] private float darkOverlayFadeOutDuration = .2f;

    private enum ItemFocusState { None, FadingIn, Showing, FadingOut }
    private ItemFocusState itemFocusState;
    private PalaceUpgradeItem focusedItem;
    private ItemUpgradePanel multiColorPanel, openUpgradePanel;
    private readonly List<(Transform transform, int siblingIndex)> focusedItemLayers = new();
    private float overlayElapsed, overlayStartAlpha;

    private string narrativeAccountId;
    private bool palaceAvailable;

    internal const int RoomViewId = 2;
    private const int CarpetViewId = 3;
    private bool IsPalaceUpgradePlaying => palaceUpgradeEffect && palaceUpgradeEffect.gameObject.activeInHierarchy;
    internal bool IsUpgradeRequired => IsPalaceUpgradePlaying || (palaceLevelPanel && palaceLevelPanel.RequiresUpgrade);
    private static bool IsPalaceTabSelected => FooterMenu.Instance && FooterMenu.Instance.IsPalaceTabSelected;
    internal TMP_Text TutorialTextStyle => narrative ? narrative.TextStyle : palaceLevelLabel;
    internal bool IsNarrativeShowing => narrative && narrative.gameObject.activeInHierarchy;
    internal RectTransform TutorialPalaceLevelTarget => palaceLevelPanel ? palaceLevelPanel.TutorialTarget : null;
    private PalaceUpgradeItem[] items = new PalaceUpgradeItem[0];
    // Costs from GetUpgradeQuote. A negative card cost marks the max level.
    private readonly Dictionary<long, (int cards, int coins)> upgradeCosts = new();
    private readonly HashSet<long> quoting = new HashSet<long>();
    private bool quoteRefreshPending;

    private void Awake()
    {
        if (palaceAccessPanel)
        {
            foreach (var label in palaceAccessPanel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name != "PalaceAccessText") continue;
                GachaText.DetachLocalization(label);
                label.text = $"قصر با {ProgressManager.PalaceUnlockTrophy} کاپ باز می‌شود";
            }
        }
        items = GetComponentsInChildren<PalaceUpgradeItem>(true);
        ApplyItemLayers();
        if (layoutBoard && layoutFooter && palaceItemsRoot)
            layout = new PalaceLayoutEditor(this, palaceItemsRoot, layoutFooter, layoutBoard, items);
        if (layoutEditButton) layoutEditButton.onClick.AddListener(BeginLayoutEdit);
        if (darkOverlay)
        {
            BindClick(darkOverlay.gameObject, CloseItemFocus);
            var overlayButton = darkOverlay.GetComponent<Button>();
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.navigation = new Navigation { mode = Navigation.Mode.None };
            SetOverlayAlpha(0f);
            darkOverlay.gameObject.SetActive(false);
            if (!palaceItemsRoot || darkOverlay.transform.parent != palaceItemsRoot)
                Debug.LogWarning("[Gacha] Dark Overlay must be a direct child of Palace Items Root for item highlighting.", this);
        }
        if (!upgradePanel) Debug.LogError("[Gacha] PalaceInventoryView: upgradePanel is not assigned. Run Tools > Gacha > Setup Menu Scene.", this);
        if (items.Length == 0) Debug.LogWarning("[Gacha] PalaceInventoryView: no PalaceUpgradeItem found under " + name, this);
        foreach (var item in items)
        {
            if (item.itemId == RoomViewId) continue;
            var captured = item;
            if (item.clickArea) BindClick(item.clickArea.gameObject, () => Open(captured));
            if (item.upgradeBadge)
            {
                BindClick(item.upgradeBadge, () => Open(captured));
                item.upgradeBadge.SetActive(false);
            }
        }
        if (palaceLevelEntry && palaceLevelPanel)
            BindClick(palaceLevelEntry, () =>
            {
                if (palaceAvailable && !EditingLayout && !IsPalaceUpgradePlaying)
                    palaceLevelPanel.Open(GachaService.StateSnapshot);
            });
        if (upgradePanel) BindUpgradePanel(upgradePanel, true);
        if (palaceLevelPanel)
        {
            palaceLevelPanel.ColorPreviewChanged += UpdateColorPreview;
            palaceLevelPanel.ColorChangeRequested += HoldItemAppearance;
            palaceLevelPanel.ColorRevealCanceled += CancelItemReveal;
            palaceLevelPanel.ColorPurchased += PlayColorPurchaseEffect;
        }
        if (narrative) narrative.Completed += CompleteNarrative;
        if (footerBadge && !footerBadgeCount) footerBadgeCount = footerBadge.GetComponentInChildren<TMPro.TMP_Text>(true);
        SetFooterBadge(0);
    }

    private void OnDestroy()
    {
        if (layoutEditButton) layoutEditButton.onClick.RemoveListener(BeginLayoutEdit);
        layout?.Dispose();
        if (upgradePanel) BindUpgradePanel(upgradePanel, false);
        if (multiColorPanel) BindUpgradePanel(multiColorPanel, false);
        if (palaceLevelPanel)
        {
            palaceLevelPanel.ColorPreviewChanged -= UpdateColorPreview;
            palaceLevelPanel.ColorChangeRequested -= HoldItemAppearance;
            palaceLevelPanel.ColorRevealCanceled -= CancelItemReveal;
            palaceLevelPanel.ColorPurchased -= PlayColorPurchaseEffect;
        }
        ResetItemFocus();
        CancelItemReveals(false);
        if (narrative) narrative.Completed -= CompleteNarrative;
    }

    private void BindUpgradePanel(ItemUpgradePanel panel, bool bind)
    {
        if (bind)
        {
            panel.Upgraded += PlayUpgradeEffect;
            panel.AppearanceChangeRequested += HoldItemAppearance;
            panel.AppearanceRevealCanceled += CancelItemReveal;
            panel.ColorPurchased += PlayColorPurchaseEffect;
            panel.ColorPreviewChanged += UpdateColorPreview;
            panel.Closed += OnUpgradePanelClosed;
        }
        else
        {
            panel.Upgraded -= PlayUpgradeEffect;
            panel.AppearanceChangeRequested -= HoldItemAppearance;
            panel.AppearanceRevealCanceled -= CancelItemReveal;
            panel.ColorPurchased -= PlayColorPurchaseEffect;
            panel.ColorPreviewChanged -= UpdateColorPreview;
            panel.Closed -= OnUpgradePanelClosed;
        }
    }

    private static void BindClick(GameObject go, System.Action click)
    {
        var button = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        if (button.targetGraphic) button.targetGraphic.raycastTarget = true;
        button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(() => click());
    }

    private readonly PlayerEngagementAnalytics.PalaceVisit analyticsVisit = new();
    private void OnApplicationPause(bool paused)
    {
        analyticsVisit.SetVisible(!paused && isActiveAndEnabled && IsPalaceTabSelected && palaceAvailable, "self", "menu");
    }

    private void OnEnable()
    {
        GachaService.StateChanged += Changed; GachaService.CatalogChanged += Changed;
        CurrencyManager.OnCoinChanged += CoinChanged;
        FooterMenu.TabChanged += OnTabChanged;
        Changed();
        SetLayoutEditing(EditingLayout);
        if (ProgressManager.UsesAccountProgression && Tetra.TetraServer.IsOnline)
        {
            GachaService.Refresh(null, LogError);
            if (!GachaService.HasCatalog) GachaService.LoadCatalog(null, LogError);
        }
    }
    private void OnDisable()
    {
        analyticsVisit.SetVisible(false, "self", "menu");
        layout?.Cancel();
        SetLayoutEditing(false);
        GachaService.StateChanged -= Changed;
        GachaService.CatalogChanged -= Changed;
        CurrencyManager.OnCoinChanged -= CoinChanged;
        FooterMenu.TabChanged -= OnTabChanged;
        CancelItemReveals(true);
        ResetItemFocus();
        if (openUpgradePanel) openUpgradePanel.Close();
        if (palaceLevelPanel) palaceLevelPanel.Dismiss();
        if (narrative) narrative.Hide();
        foreach (var view in items) view.SetUpgradeGlow(false);
    }

    private void OnTabChanged()
    {
        if (!IsPalaceTabSelected)
        {
            analyticsVisit.SetVisible(false, "self", "menu");
            layout?.Cancel();
            SetLayoutEditing(false);
            CancelItemReveals(true);
            ResetItemFocus();
            if (openUpgradePanel) openUpgradePanel.Close();
            if (palaceLevelPanel) palaceLevelPanel.Dismiss();
            if (narrative) narrative.Hide();
            return;
        }

        Changed();
        if (ProgressManager.UsesAccountProgression && Tetra.TetraServer.IsOnline)
            GachaService.Refresh(null, LogError, skipUnchanged: true);
    }

    private static JObject Catalog(int id) { return (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == id); }
    private static long Key(int id, int level) { return ((long)id << 32) | (uint)level; }

    private void Changed()
    {
        quoteRefreshPending = false;
        int upgradable = 0;
        var snapshot = GachaService.StateSnapshot;
        int earnedRoomStage = (int?)snapshot?["RoomStage"] ?? 0;
        int roomStage = earnedRoomStage;
        string accountId = Tetra.TetraServer.AccountId;
        layout?.Load(accountId, (string)snapshot?["LayoutJson"]);
        var roomProgress = snapshot?["RoomProgress"] as JObject;
        palaceAvailable = roomProgress != null && earnedRoomStage > 0 && !GachaService.IsLocked;
        analyticsVisit.SetVisible(isActiveAndEnabled && IsPalaceTabSelected && palaceAvailable, "self", "menu");
        if (pendingItemReveals.Count > 0 && (!palaceAvailable ||
            pendingItemReveals.Values.Any(reveal => reveal.accountId != accountId)))
            CancelItemReveals(false);
        if (palaceAccessPanel) palaceAccessPanel.SetActive(!palaceAvailable);
        if (!palaceAvailable)
        {
            if (openUpgradePanel) openUpgradePanel.Close();
            if (palaceLevelPanel) palaceLevelPanel.Dismiss();
        }
        bool waitingForFirstChest = PalaceTutorialGuide.IsFirstChestPending(snapshot);
        int tutorialUpgradeItem = waitingForFirstChest ? 0 : PalaceTutorialGuide.PendingUpgradeItem(snapshot);
        bool showingNarrative = UpdateNarrative(accountId, palaceAvailable && !waitingForFirstChest,
            tutorialUpgradeItem > 0);
        if (palaceAvailable && palaceLevelPanel && !string.IsNullOrEmpty(accountId))
        {
            var confirmed = Tetra.TetraServer.ClientFlexData["UI"]["ConfirmedPalaceStage"];
            roomStage = Mathf.Clamp(confirmed.asIntDef(0), 0, earnedRoomStage);
            if (IsPalaceTabSelected && !waitingForFirstChest && !showingNarrative && !IsPalaceUpgradePlaying &&
                roomStage < earnedRoomStage)
            {
                if (openUpgradePanel) openUpgradePanel.Close();
                palaceLevelPanel.OpenUpgrade(snapshot, earnedRoomStage, stage =>
                {
                    if (accountId != Tetra.TetraServer.AccountId) return;
                    // Keep the previous room sprite until its celebration closes and the local flash starts.
                    HoldItemAppearance(RoomViewId);
                    var reveal = pendingItemReveals[RoomViewId];
                    reveal.previousLevel = roomStage;
                    confirmed.asInt = stage;
                    AnalyticsManager.Track("palace_action", new { schema_v = 2, action = "room_upgrade", result = "success", level = stage });
                    if (palaceUpgradeEffect)
                        palaceUpgradeEffect.PlayLevels(roomStage, stage, () => BeginItemReveal(RoomViewId, reveal));
                    else BeginItemReveal(RoomViewId, reveal);
                    Tetra.TetraServer.CheckSyncClientFlexData(null);
                    Changed();
                });
            }
        }
        var itemStates = snapshot?["Items"];
        var itemColors = snapshot?["PalaceColors"];
        int coins = palaceAvailable ? CurrencyManager.Coin : 0;
        if (palaceLevelLabel) palaceLevelLabel.text = roomStage > 0 ? $"قصر سطح {roomStage}" : "—";
        if (palaceAvailable && palaceLevelPanel && palaceLevelPanel.gameObject.activeSelf &&
            !palaceLevelPanel.RequiresUpgrade && !IsPalaceUpgradePlaying)
            palaceLevelPanel.Render(snapshot);
        foreach (var view in items)
        {
            bool isRoom = view.itemId == RoomViewId;
            var levels = GachaService.GetItemLevels(view.itemId);
            var state = itemStates?[view.itemId.ToString()] as JObject;
            bool unlocked = palaceAvailable && (isRoom ? roomStage > 0 : (bool?)state?["Owned"] == true);
            int level = isRoom ? roomStage : ((int?)state?["Level"] ?? 0);
            string color = !isRoom || roomStage == earnedRoomStage
                ? (string)itemColors?[view.itemId.ToString()]?["Selected"] : null;
            DrawItemAppearance(view, level, isRoom ? 1 : levels.startLevel, unlocked, color);
            if (view.levelLabel)
                view.levelLabel.text = unlocked ? (isRoom ? "مرحلهٔ " : "سطح ") + level : string.Empty;
            view.SetLocked(!unlocked);
            layout?.InventoryChanged(view, palaceAvailable);
            if (!isRoom) view.SetUnlockRequirement(earnedRoomStage, levels.unlockRoomLevel);
            int coinCost = int.MaxValue;
            bool hasRequiredCards = unlocked && !isRoom && level < levels.maxLevel &&
                HasRequiredCards(view.itemId, level, (int?)state?["Cards"] ?? 0, out coinCost);
            view.SetUpgradeGlow(hasRequiredCards && ItemUpgradePanel.CanAffordUpgrade(coins, coinCost) &&
                !pendingItemReveals.ContainsKey(view.itemId));
            // Retain markers only for the pending tutorial upgrade; normal play uses the item's ClickArea.
            view.SetUpgradeBadge(unlocked && !isRoom && view.itemId == tutorialUpgradeItem, hasRequiredCards);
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
        if (itemFocusState == ItemFocusState.FadingIn || itemFocusState == ItemFocusState.FadingOut) return null;
        if (!palaceAvailable || IsPalaceUpgradePlaying || (narrative && narrative.gameObject.activeInHierarchy) ||
            (palaceLevelPanel && palaceLevelPanel.gameObject.activeInHierarchy) ||
            (upgradeEffect && upgradeEffect.gameObject.activeInHierarchy)) return null;

        if (openUpgradePanel && openUpgradePanel.gameObject.activeInHierarchy)
        {
            isUpgradeButton = true;
            return openUpgradePanel.TutorialUpgradeTarget(itemId);
        }

        var target = PanelItem(items.FirstOrDefault(view => view.itemId == itemId));
        return target && target.clickArea ? (RectTransform)target.clickArea.transform : null;
    }

    private void SetFooterBadge(int count)
    {
        if (footerBadgeCount) footerBadgeCount.text = count > 99 ? "99+" : count.ToString();
        if (footerBadge) footerBadge.SetActive(count > 0);
    }

    private void CoinChanged(int coins) => quoteRefreshPending = true;

    private bool HasRequiredCards(int itemId, int level, int cards, out int coinCost)
    {
        coinCost = int.MaxValue;
        long key = Key(itemId, level);
        if (upgradeCosts.TryGetValue(key, out var cost))
        {
            coinCost = cost.coins;
            return cost.cards >= 0 && cards >= cost.cards;
        }
        if (cards <= 0 || !quoting.Add(key)) return false;
        GachaService.GetUpgradeQuote(itemId, quote =>
        {
            quoting.Remove(key);
            if ((int?)quote["FromLevel"] == level)
                upgradeCosts[key] = ((int?)quote["CardsCost"] ?? int.MaxValue, (int?)quote["CoinCost"] ?? int.MaxValue);
            if (this && isActiveAndEnabled && upgradeCosts.ContainsKey(key)) quoteRefreshPending = true;
        }, code =>
        {
            quoting.Remove(key);
            if (code == "MaxLevel") upgradeCosts[key] = (-1, int.MaxValue);
            else LogError(code);
        });
        return false;
    }

    private PalaceUpgradeItem PanelItem(PalaceUpgradeItem view) =>
        view ? items.FirstOrDefault(item => item && item.itemId == view.itemId && item.upgradeBadge) ?? view : null;

    private void DrawItemAppearance(PalaceUpgradeItem view, int level, int startLevel, bool unlocked, string selectedColor)
    {
        if (pendingItemReveals.ContainsKey(view.itemId) || !view.itemImage ||
            view.levelSprites == null || view.levelSprites.Length == 0) return;

        string preview = GetColorPreview(view.itemId);
        var appearance = unlocked ? view.GetAppearance(level, startLevel, preview ?? selectedColor)
            : view.GetAppearance(startLevel, startLevel);
        appearance.Apply(view.itemImage);
    }

    private string GetColorPreview(int itemId) => itemId == RoomViewId
        ? (palaceLevelPanel ? palaceLevelPanel.PreviewColor : null)
        : (openUpgradePanel ? openUpgradePanel.GetColorPreview(itemId) : null);

    private static int ConfirmedRoomStage(int earnedStage)
    {
        int confirmed = Tetra.TetraServer.ClientFlexData["UI"]["ConfirmedPalaceStage"].asIntDef(0);
        return Mathf.Clamp(confirmed, 0, earnedStage);
    }

    internal void RedrawItem(int itemId) => UpdateColorPreview(itemId);

    private void UpdateColorPreview(int itemId)
    {
        if (pendingItemReveals.TryGetValue(itemId, out var reveal))
        {
            if (!reveal.playingLocalEffect) RestoreHeldAppearance(reveal);
            return;
        }

        var snapshot = GachaService.StateSnapshot;
        string key = itemId.ToString();
        var item = snapshot?["Items"]?[key];
        bool isRoom = itemId == RoomViewId;
        int earnedStage = (int?)snapshot?["RoomStage"] ?? 0;
        if (isRoom ? earnedStage <= 0 : (bool?)item?["Owned"] != true) return;

        int level = isRoom ? ConfirmedRoomStage(earnedStage) : (int)item["Level"];
        int startLevel = isRoom ? 1 : GachaService.GetItemLevels(itemId).startLevel;
        string selectedColor = !isRoom || level == earnedStage ? (string)snapshot["PalaceColors"]?[key]?["Selected"] : null;
        foreach (var view in items)
            if (view && view.itemId == itemId)
                DrawItemAppearance(view, level, startLevel, palaceAvailable && level > 0, selectedColor);
    }

    private void Open(PalaceUpgradeItem view)
    {
        if (EditingLayout) return;
        // Shared visuals use the one remaining upgrade marker as the panel anchor.
        view = PanelItem(view);
        if (focusedItem == view && itemFocusState != ItemFocusState.None)
        {
            CloseItemFocus();
            return;
        }
        if (itemFocusState != ItemFocusState.None || !CanOpenItem(view)) return;
        if (!darkOverlay || !palaceItemsRoot || darkOverlay.transform.parent != palaceItemsRoot ||
            view.transform.parent != palaceItemsRoot)
        {
            ShowUpgradePanel(view);
            return;
        }

        darkOverlay.transform.SetAsLastSibling();
        focusedItem = view;
        foreach (var item in items.Where(item => item && item.itemId == view.itemId &&
                     item.transform.parent == palaceItemsRoot).OrderBy(item => item.transform.GetSiblingIndex()))
            focusedItemLayers.Add((item.transform, item.transform.GetSiblingIndex()));
        foreach (var layer in focusedItemLayers) layer.transform.SetAsLastSibling();
        SetOverlayAlpha(0f);
        darkOverlay.gameObject.SetActive(true);
        overlayElapsed = 0f;
        itemFocusState = ItemFocusState.FadingIn;
    }

    private bool CanOpenItem(PalaceUpgradeItem view) =>
        palaceAvailable && !IsUpgradeRequired && !IsNarrativeShowing &&
        (!upgradeEffect || !upgradeEffect.gameObject.activeInHierarchy) && upgradePanel && upgradePanel.CanShow(view);

    private void ShowUpgradePanel(PalaceUpgradeItem view)
    {
        openUpgradePanel = upgradePanel;
        if (multiColorPanelPrefab && GachaService.HasPalaceColors(view.itemId))
        {
            if (!multiColorPanel)
            {
                multiColorPanel = Instantiate(multiColorPanelPrefab, upgradePanel.transform.parent, false);
                BindUpgradePanel(multiColorPanel, true);
            }
            openUpgradePanel = multiColorPanel;
        }
        openUpgradePanel.Show(view);
    }

    private void BeginLayoutEdit() => layout?.BeginFromButton();

    internal void SetLayoutEditing(bool editing)
    {
        // Capture visibility once per edit session; repeated notifications must not capture hidden entries.
        if (layoutEntriesHidden == editing) return;
        layoutEntriesHidden = editing;
        if (editing)
        {
            restoreEditButton = layoutEditButton && layoutEditButton.gameObject.activeSelf;
            restoreLevelEntry = palaceLevelEntry && palaceLevelEntry.activeSelf;
            restoreLeaderboardEntry = richLeaderboardEntry && richLeaderboardEntry.activeSelf;
            restorePopularLeaderboardEntry = popularPalacesLeaderboardEntry && popularPalacesLeaderboardEntry.activeSelf;

            if (layoutEditButton)
            {
                layoutEditButton.interactable = false;
                layoutEditButton.gameObject.SetActive(false);
            }
            if (palaceLevelEntry) palaceLevelEntry.SetActive(false);
            if (richLeaderboardEntry) richLeaderboardEntry.SetActive(false);
            if (popularPalacesLeaderboardEntry) popularPalacesLeaderboardEntry.SetActive(false);
            return;
        }

        if (layoutEditButton)
        {
            layoutEditButton.gameObject.SetActive(restoreEditButton);
            layoutEditButton.interactable = layout != null && CanArrange;
        }
        if (palaceLevelEntry) palaceLevelEntry.SetActive(restoreLevelEntry);
        if (richLeaderboardEntry) richLeaderboardEntry.SetActive(restoreLeaderboardEntry);
        if (popularPalacesLeaderboardEntry) popularPalacesLeaderboardEntry.SetActive(restorePopularLeaderboardEntry);
    }

    private void Update()
    {
        // Several item quotes can arrive together. Refresh the inventory once for the batch.
        if (quoteRefreshPending) Changed();
        if (EditingLayout && (!CanArrange || Input.GetKeyDown(KeyCode.Escape))) layout.Cancel();
        if (layoutEditButton) layoutEditButton.interactable = layout != null && !EditingLayout && CanArrange;
        if (itemFocusState == ItemFocusState.None) return;
        if (!darkOverlay || !upgradePanel || !focusedItem || !focusedItem.isActiveAndEnabled || !palaceAvailable)
        {
            ResetItemFocus();
            if (openUpgradePanel) openUpgradePanel.Close();
            return;
        }
        if (itemFocusState == ItemFocusState.FadingIn &&
            (Input.GetKeyDown(KeyCode.Escape) || !CanOpenItem(focusedItem)))
            CloseItemFocus();
        if (itemFocusState != ItemFocusState.FadingIn && itemFocusState != ItemFocusState.FadingOut) return;

        bool opening = itemFocusState == ItemFocusState.FadingIn;
        float duration = opening ? darkOverlayFadeInDuration : darkOverlayFadeOutDuration;
        overlayElapsed += Time.unscaledDeltaTime;
        float t = duration <= 0f ? 1f : Mathf.Clamp01(overlayElapsed / duration);
        SetOverlayAlpha(Mathf.Lerp(opening ? 0f : overlayStartAlpha,
            opening ? Mathf.Clamp01(darkOverlayAlpha / 255f) : 0f, t));
        if (t < 1f) return;

        if (opening)
        {
            itemFocusState = ItemFocusState.Showing;
            ShowUpgradePanel(focusedItem);
            if (!openUpgradePanel.gameObject.activeSelf) OnUpgradePanelClosed();
        }
        else ResetItemFocus();
    }

    private void CloseItemFocus()
    {
        if (itemFocusState == ItemFocusState.None || itemFocusState == ItemFocusState.FadingOut) return;
        if (openUpgradePanel && openUpgradePanel.gameObject.activeSelf) openUpgradePanel.Close();
        else OnUpgradePanelClosed();
    }

    private void OnUpgradePanelClosed()
    {
        if (itemFocusState == ItemFocusState.None || itemFocusState == ItemFocusState.FadingOut) return;
        if (!isActiveAndEnabled || !darkOverlay)
        {
            ResetItemFocus();
            return;
        }
        overlayStartAlpha = darkOverlay.color.a;
        overlayElapsed = 0f;
        itemFocusState = ItemFocusState.FadingOut;
    }

    private void ResetItemFocus()
    {
        // Keep every visual above the overlay until fading out is complete, then restore their order.
        foreach (var layer in focusedItemLayers)
            if (layer.transform && layer.transform.parent == palaceItemsRoot)
                layer.transform.SetSiblingIndex(layer.siblingIndex);
        focusedItemLayers.Clear();
        focusedItem = null;
        itemFocusState = ItemFocusState.None;
        if (darkOverlay)
        {
            SetOverlayAlpha(0f);
            darkOverlay.gameObject.SetActive(false);
        }
    }

    private void SetOverlayAlpha(float alpha)
    {
        var color = darkOverlay.color;
        color.a = alpha;
        darkOverlay.color = color;
    }

    [ContextMenu("Capture Item Layers From Hierarchy")]
    private void CaptureItemLayers()
    {
        if (!palaceItemsRoot || itemFocusState != ItemFocusState.None) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.Undo.RecordObject(this, "Capture Palace Item Layers");
#endif
        itemLayers = palaceItemsRoot.Cast<Transform>().Where(t => t.GetComponent<PalaceUpgradeItem>()).ToArray();
    }

    [ContextMenu("Apply Item Layers To Hierarchy")]
    private void ApplyItemLayers()
    {
        if (!palaceItemsRoot || itemFocusState != ItemFocusState.None) return;
        var children = palaceItemsRoot.Cast<Transform>().ToArray();
        var siblings = children.Where(t => t.GetComponent<PalaceUpgradeItem>()).ToArray();
        var slots = siblings.Select(t => t.GetSiblingIndex()).ToArray();
        // The room and carpet stay below furniture, regardless of inspector order.
        var ordered = siblings.Where(t => t.GetComponent<PalaceUpgradeItem>().itemId == RoomViewId)
            .Concat(siblings.Where(t => t.GetComponent<PalaceUpgradeItem>().itemId == CarpetViewId))
            .Concat((itemLayers ?? new Transform[0]).Where(t => t && t.parent == palaceItemsRoot && t.GetComponent<PalaceUpgradeItem>()))
            .Concat(siblings).Distinct().ToArray();
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.Undo.RegisterFullObjectHierarchyUndo(palaceItemsRoot.gameObject, "Apply Palace Item Layers");
#endif
        for (int i = 0; i < ordered.Length; i++) children[slots[i]] = ordered[i];
        for (int i = 0; i < children.Length; i++) children[i].SetSiblingIndex(i);
        if (darkOverlay && darkOverlay.transform.parent == palaceItemsRoot)
            darkOverlay.transform.SetAsLastSibling();
    }

    private void PlayUpgradeEffect(int itemId, int fromLevel, int toLevel, int cardsSpent)
    {
        var view = items.FirstOrDefault(i => i.itemId == itemId);
        if (!view || itemId == RoomViewId) { CancelItemReveal(itemId); return; }
        if (!pendingItemReveals.TryGetValue(itemId, out var reveal))
        {
            HoldItemAppearance(itemId);
            reveal = pendingItemReveals[itemId];
        }
        var snapshot = GachaService.StateSnapshot;
        string key = itemId.ToString();
        string color = (string)snapshot?["PalaceColors"]?[key]?["Selected"];
        // A retried receipt can arrive after another refresh already showed the new level.
        if (reveal.previousLevel != fromLevel)
            foreach (var target in reveal.previousAppearances.Keys.ToArray())
                if (target) reveal.previousAppearances[target] = ItemUpgradePanel.Appearance(target, fromLevel, color);
        RestoreHeldAppearance(reveal);
        if (!upgradeEffect)
        {
            BeginItemReveal(itemId, reveal);
            return;
        }
        var catalogItem = Catalog(itemId);
        string title = GachaText.ItemTitle(catalogItem?["Title"]);
        string rarity = (string)catalogItem?["Rarity"];
        // State was refreshed before the upgrade callback, so Cards is what is left after spending.
        int left = (int?)snapshot?["Items"]?[key]?["Cards"] ?? 0;
        upgradeEffect.Play(title, ItemUpgradePanel.Icon(view, toLevel), rarity, fromLevel, toLevel, cardsSpent, left,
            () => BeginItemReveal(itemId, reveal));
        // Next level requirement for the "left/next" text shown after the bar drains.
        GachaService.GetUpgradeQuote(itemId,
            quote => { if (upgradeEffect) upgradeEffect.SetNextCost((int?)quote["CardsCost"] ?? 0); },
            code => { if (upgradeEffect) upgradeEffect.SetNextCost(0); if (code != "MaxLevel") LogError(code); });
    }

    private void PlayColorPurchaseEffect(int itemId)
    {
        if (pendingItemReveals.TryGetValue(itemId, out var reveal))
            BeginItemReveal(itemId, reveal);
    }

    private static void RestoreHeldAppearance(PendingItemReveal reveal)
    {
        foreach (var pair in reveal.previousAppearances)
            if (pair.Key && pair.Key.itemImage) pair.Value.Apply(pair.Key.itemImage);
    }

    private void HoldItemAppearance(int itemId)
    {
        CancelItemReveal(itemId);
        var snapshot = GachaService.StateSnapshot;
        string key = itemId.ToString();
        bool isRoom = itemId == RoomViewId;
        string preview = GetColorPreview(itemId);
        string selectedColor = (string)snapshot?["PalaceColors"]?[key]?["Selected"];
        int startLevel = isRoom ? 1 : GachaService.GetItemLevels(itemId).startLevel;
        var reveal = new PendingItemReveal
        {
            accountId = Tetra.TetraServer.AccountId,
            previousLevel = isRoom ? ConfirmedRoomStage((int?)snapshot?["RoomStage"] ?? 0)
                : (int?)snapshot?["Items"]?[key]?["Level"] ?? 0
        };
        foreach (var view in items)
            if (view && view.itemId == itemId && view.itemImage)
                reveal.previousAppearances[view] = preview == null ? PalaceUpgradeItem.Appearance.Capture(view.itemImage) :
                    view.GetAppearance(reveal.previousLevel, startLevel, selectedColor);
        pendingItemReveals[itemId] = reveal;
    }

    private void BeginItemReveal(int itemId, PendingItemReveal reveal)
    {
        if (!this || !pendingItemReveals.TryGetValue(itemId, out var current) || current != reveal) return;
        if (!isActiveAndEnabled || !IsPalaceTabSelected || reveal.accountId != Tetra.TetraServer.AccountId)
        {
            CancelItemReveal(itemId);
            return;
        }
        if (reveal.playingLocalEffect) return;
        reveal.routine = StartCoroutine(RevealItemAppearance(itemId, reveal));
    }

    private IEnumerator RevealItemAppearance(int itemId, PendingItemReveal reveal)
    {
        reveal.playingLocalEffect = true;
        bool playedEffect = false;
        foreach (var pair in reveal.previousAppearances)
        {
            var view = pair.Key;
            if (!view || !view.itemImage) continue;
            pair.Value.Apply(view.itemImage);
            var effect = view.itemImage.GetComponent<PalaceItemFlashUpgradeEffect>();
            if (effect && effect.isActiveAndEnabled)
            {
                effect.Play(null);
                playedEffect = true;
            }
        }
        // Play one sound for a shared item, even when it has multiple visuals.
        if (playedEffect && itemUpgradeAudioSource && itemUpgradeSound && itemUpgradeAudioSource.isActiveAndEnabled)
            itemUpgradeAudioSource.PlayOneShot(itemUpgradeSound);
        if (itemUpgradeImageDelay > 0f) yield return new WaitForSecondsRealtime(itemUpgradeImageDelay);
        if (!pendingItemReveals.TryGetValue(itemId, out var current) || current != reveal) yield break;
        if (reveal.accountId != Tetra.TetraServer.AccountId)
        {
            CancelItemReveal(itemId);
            yield break;
        }
        reveal.routine = null;
        pendingItemReveals.Remove(itemId);
        Changed();
    }

    private void CancelItemReveal(int itemId)
    {
        CancelItemReveal(itemId, true);
    }

    private void CancelItemReveal(int itemId, bool restoreImages)
    {
        if (!pendingItemReveals.TryGetValue(itemId, out var reveal)) return;
        pendingItemReveals.Remove(itemId);
        if (reveal.routine != null) StopCoroutine(reveal.routine);
        foreach (var pair in reveal.previousAppearances)
        {
            var view = pair.Key;
            if (!view || !view.itemImage) continue;
            if (reveal.playingLocalEffect)
            {
                var effect = view.itemImage.GetComponent<PalaceItemFlashUpgradeEffect>();
                if (effect) effect.CancelUpgrade();
            }
            if (!restoreImages) continue;
            if (itemId == RoomViewId) continue;
            var snapshot = GachaService.StateSnapshot;
            string key = itemId.ToString();
            var state = snapshot?["Items"]?[key];
            DrawItemAppearance(view, (int?)state?["Level"] ?? 0, GachaService.GetItemLevels(itemId).startLevel,
                (bool?)state?["Owned"] == true, (string)snapshot?["PalaceColors"]?[key]?["Selected"]);
        }
        if (restoreImages && itemId == RoomViewId) UpdateColorPreview(itemId);
    }

    private void CancelItemReveals(bool restoreImages)
    {
        foreach (int itemId in pendingItemReveals.Keys.ToArray()) CancelItemReveal(itemId, restoreImages);
    }

    private void LogError(string code) { GameLog.LogWarning("[Gacha] Palace: " + code); }
}
