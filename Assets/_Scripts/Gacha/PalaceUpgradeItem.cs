using Hokm.Shaders;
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
    [Tooltip("Main item image used for the item's appearance.")]
    public Image itemImage;
    [Tooltip("Mirrors the item image and shadow together, leaving the lock overlay and upgrade badge unchanged.")]
    public RectTransform visualRoot;
    [Tooltip("Transparent ClickArea child used to open the item panel. Not needed for the room.")]
    public Button clickArea;
    [Tooltip("Upgrade_BTN child. Kept inactive except for the pending palace tutorial upgrade.")]
    public GameObject upgradeBadge;
    [Tooltip("Shader-driven silhouette glow behind the item visual, shown only when its upgrade is affordable.")]
    [SerializeField] private AvrinGames.Palace.PalaceUpgradeGlow upgradeGlow;
    [Tooltip("Card icon shown in chest rewards, the upgrade panel and the upgrade effect. Empty = level sprite.")]
    public Sprite icon;
    [Tooltip("Optional level label.")]
    public TMP_Text levelLabel;
    [Tooltip("Optional sprite per level, starting at the catalog StartLevel. Empty keeps the prefab sprite.")]
    public Sprite[] levelSprites;
    [SerializeField] private ColorPresets colorAppearances;
    [SerializeField] private RoomColorAppearance[] roomColorAppearances;
    internal bool HasColorPresets => colorAppearances.red || colorAppearances.green ||
        colorAppearances.purple || colorAppearances.cyan;

    [System.Serializable]
    private struct ColorPresets
    {
        public SelectiveHueSaturationVariation red, green, purple, cyan;

        public SelectiveHueSaturationVariation Resolve(int id, int level, string color)
        {
            // Match GachaInventory.PalaceColorRules even for previews and remote profiles.
            var (minimum, fallback) = id switch
            {
                1 or 3 => (10, green),
                6 => (9, red),
                13 => (10, purple),
                _ => (int.MaxValue, null)
            };
            if (level < minimum) return fallback;
            var selected = color switch
            {
                "red" => red,
                "green" => green,
                "purple" => purple,
                "cyan" => cyan,
                _ => null
            };
            return selected ? selected : fallback;
        }
    }

    [System.Serializable]
    private sealed class RoomColorAppearance
    {
        public string color = string.Empty;
        public int firstLevel = 1;
        public Sprite[] sprites = System.Array.Empty<Sprite>();
    }
    [Tooltip("Topmost image shown while the item is locked. Assign its Source Image on the prefab.")]
    [SerializeField] private UnityEngine.UI.Image lockedOverlay;

    [Tooltip("LockIMG_BG under LockedOverlay. Hidden once the required palace level is reached.")]
    [SerializeField] private GameObject lockImageBackground;

    [Tooltip("UnlockPalaceLVL_TXT under LockedOverlay. Shows the required palace level or undiscovered status.")]
    [SerializeField] private TMP_Text unlockPalaceLevelLabel;

    internal Image LockedOverlay => lockedOverlay;
    internal RectTransform FlipRoot => visualRoot ? visualRoot : itemImage.rectTransform;

    private Color? profileItemColor;
    private PalaceUpgradeItem viewSource;

    /// <summary>Use another prefab's artwork, e.g. the back view of a turned chair. Returns true when it changed.</summary>
    internal bool ShowViewOf(PalaceUpgradeItem source)
    {
        if (source == this) source = null;
        if (viewSource == source) return false;
        viewSource = source;
        return true;
    }

    /// <summary>Applies the saved mirror or rotation. The badge and lock overlay stay upright.</summary>
    internal void ApplyPose(AvrinGames.Palace.PalacePlacedItem pose)
    {
        var scale = FlipRoot.localScale;
        scale.x = Mathf.Abs(scale.x) * (PalaceLayoutData.IsMirrored(pose) ? -1 : 1);
        FlipRoot.localScale = scale;
        var turn = Quaternion.Euler(0f, 0f, PalaceLayoutData.Angle(pose));
        FlipRoot.localRotation = turn;
        if (clickArea) clickArea.transform.localRotation = turn;
    }

    internal void ShowInProfile(int level, int startLevel, bool locked, string color = null)
    {
        bool showOverlay = locked && lockedOverlay && lockedOverlay.sprite;
        if (itemImage)
        {
            profileItemColor ??= itemImage.color;
            GetAppearance(level, startLevel, locked ? null : color).Apply(itemImage);
            itemImage.enabled = !showOverlay;
            // Some furniture has no lock artwork. Dim its base sprite so it still appears in the layout.
            itemImage.color = locked && !showOverlay
                ? profileItemColor.Value * new Color(0.45f, 0.45f, 0.45f, 1f)
                : profileItemColor.Value;
        }

        if (unlockPalaceLevelLabel) unlockPalaceLevelLabel.transform.parent.gameObject.SetActive(false);
        if (lockedOverlay) lockedOverlay.gameObject.SetActive(showOverlay);
        if (upgradeBadge) upgradeBadge.SetActive(false);
        SetUpgradeGlow(false);
        if (levelLabel) levelLabel.gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    internal readonly struct Appearance
    {
        public readonly Sprite Sprite;
        private readonly SelectiveHueSaturationVariation variation;

        public Appearance(Sprite sprite, SelectiveHueSaturationVariation variation = null)
        {
            Sprite = sprite;
            this.variation = variation;
        }

        public static Appearance Capture(Image image) =>
            new Appearance(image.sprite, image.TryGetComponent(out SelectiveHueSaturationImage effect)
                && effect.enabled ? effect.ColorVariation : null);

        public void Apply(Image image)
        {
            image.sprite = Sprite;
            // Gameplay, layout editing and the shared preview create their own Images.
            if (!image.TryGetComponent(out SelectiveHueSaturationImage effect))
            {
                if (!variation) return;
                effect = image.gameObject.AddComponent<SelectiveHueSaturationImage>();
            }
            if (effect.ColorVariation != variation) effect.SetColorVariation(variation);
            effect.enabled = variation != null;
        }
    }

    internal Appearance GetAppearance(int level, int startLevel, string color = null) =>
        (viewSource ? viewSource : this).GetOwnAppearance(level, startLevel, color);

    /// <summary>The prefab's own artwork, ignoring the chair rotation.</summary>
    internal Appearance GetOwnAppearance(int level, int startLevel, string color = null)
    {
        if (itemId == PalaceInventoryView.RoomViewId && roomColorAppearances != null)
            foreach (var room in roomColorAppearances)
            {
                if (room.color != color || level < room.firstLevel || room.sprites == null || room.sprites.Length == 0) continue;
                var sprite = room.sprites[Mathf.Min(level - room.firstLevel, room.sprites.Length - 1)];
                if (sprite) return new Appearance(sprite);
            }

        var artwork = levelSprites != null && levelSprites.Length > 0
            ? levelSprites[Mathf.Clamp(level - startLevel, 0, levelSprites.Length - 1)]
            : itemImage ? itemImage.sprite : null;
        return new Appearance(artwork, colorAppearances.Resolve(itemId, level, color));
    }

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
        // Disable only the graphic, keeping the ClickArea child available for clicks.
        if (itemImage && !isRoom) itemImage.enabled = !locked;
        if (locked && upgradeBadge) upgradeBadge.SetActive(false);
        if (locked) SetUpgradeGlow(false);

        if (lockedOverlay)
            lockedOverlay.gameObject.SetActive(locked && lockedOverlay.sprite != null);

        gameObject.SetActive(true);
    }

    public void SetUnlockRequirement(int palaceLevel, int? requiredLevel)
    {
        if (lockImageBackground)
            lockImageBackground.SetActive(!requiredLevel.HasValue || palaceLevel < requiredLevel.Value);
        if (!unlockPalaceLevelLabel) return;
        GachaText.DetachLocalization(unlockPalaceLevelLabel);
        unlockPalaceLevelLabel.text = !requiredLevel.HasValue ? string.Empty :
            palaceLevel < requiredLevel.Value ? $"Lvl.{requiredLevel.Value}" : "کشف نشده";
    }

    internal void SetUpgradeGlow(bool available)
    {
        if (!upgradeGlow) return;
        bool visible = available && itemId != PalaceInventoryView.RoomViewId && itemImage && itemImage.enabled;
        if (upgradeGlow.gameObject.activeSelf != visible) upgradeGlow.gameObject.SetActive(visible);
    }

    public void SetUpgradeBadge(bool visible, bool canUpgrade)
    {
        if (!upgradeBadge) return;
        if (!badgeDot) badgeDot = upgradeBadge.transform.Find("GlowingDot");
        if (!badgeArrow) badgeArrow = upgradeBadge.transform.Find("UpgradeUP_ARROW_IMG");

        if (badgeDot) badgeDot.gameObject.SetActive(visible && !canUpgrade);
        if (badgeArrow) badgeArrow.gameObject.SetActive(visible && canUpgrade);
        upgradeBadge.SetActive(visible);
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
