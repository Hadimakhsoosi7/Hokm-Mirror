using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put on each palace item prefab (e.g. Plant_Prefab). Links the visual to a server ItemId.
/// PalaceInventoryView finds every instance under the palace panel.
/// </summary>
public sealed class PalaceUpgradeItem : MonoBehaviour
{
    [Tooltip("Server GachaInventory ItemId.")]
    public int itemId;
    [Tooltip("Main item image; tapping it opens the upgrade panel.")]
    public Image itemImage;
    [Tooltip("Upgrade_BTN child. Shows a dot or upgrade arrow on unlocked items.")]
    public GameObject upgradeBadge;
    [Tooltip("Card icon shown in chest rewards, the upgrade panel and the upgrade effect. Empty = level sprite.")]
    public Sprite icon;
    [Tooltip("Optional level label.")]
    public TMP_Text levelLabel;
    [Tooltip("Optional sprite per level, starting at the catalog StartLevel. Empty keeps the prefab sprite.")]
    public Sprite[] levelSprites;
    [Tooltip("Topmost image shown while the item is locked. Assign its Source Image on the prefab.")]
    [SerializeField] private UnityEngine.UI.Image lockedOverlay;

    [Tooltip("UnlockPalaceLVL_TXT under LockedOverlay. Shows the required palace level or undiscovered status.")]
    [SerializeField] private TMP_Text unlockPalaceLevelLabel;

    internal Image LockedOverlay => lockedOverlay;

    private CanvasGroup inputGroup;
    private Transform badgeDot, badgeArrow;
    private static System.Collections.Generic.Dictionary<int, Sprite> icons;

    public void SetLocked(bool locked)
    {
        if (!inputGroup) inputGroup = gameObject.AddComponent<CanvasGroup>();
        bool isRoom = itemId == PalaceInventoryView.RoomViewId;
        bool canInspect = !isRoom && lockedOverlay && lockedOverlay.sprite;
        inputGroup.interactable = !locked || canInspect;
        inputGroup.blocksRaycasts = !locked || canInspect;
        // Disable only the graphic, keeping any child lock overlay available for clicks.
        if (itemImage && !isRoom) itemImage.enabled = !locked;
        if (locked && upgradeBadge) upgradeBadge.SetActive(false);

        if (lockedOverlay)
            lockedOverlay.gameObject.SetActive(locked && lockedOverlay.sprite != null);

        gameObject.SetActive(true);
    }

    public void SetUnlockRequirement(int palaceLevel, int? requiredLevel)
    {
        if (!unlockPalaceLevelLabel) return;
        GachaText.DetachLocalization(unlockPalaceLevelLabel);
        unlockPalaceLevelLabel.text = !requiredLevel.HasValue ? string.Empty :
            palaceLevel < requiredLevel.Value ? $"Lvl.{requiredLevel.Value}" : "کشف نشده";
    }

    public void SetUpgradeBadge(bool unlocked, bool canUpgrade)
    {
        if (!upgradeBadge) return;
        if (!badgeDot) badgeDot = upgradeBadge.transform.Find("GlowingDot");
        if (!badgeArrow) badgeArrow = upgradeBadge.transform.Find("UpgradeUP_ARROW_IMG");

        if (badgeDot) badgeDot.gameObject.SetActive(unlocked && !canUpgrade);
        if (badgeArrow) badgeArrow.gameObject.SetActive(unlocked && canUpgrade);
        upgradeBadge.SetActive(unlocked);
    }

    /// <summary>Icon of the palace item prefab with this ItemId in the loaded scenes (inactive items included).</summary>
    public static Sprite FindIcon(int itemId)
    {
        if (icons == null || !icons.ContainsKey(itemId))
        {
            icons = new System.Collections.Generic.Dictionary<int, Sprite>();
            foreach (var item in FindObjectsByType<PalaceUpgradeItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.icon && !icons.ContainsKey(item.itemId)) icons[item.itemId] = item.icon;
        }
        return icons.TryGetValue(itemId, out var sprite) ? sprite : null;
    }

    private void OnDestroy() { icons = null; }
}
