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
    [Tooltip("Upgrade_BTN child; shown only when an upgrade is affordable in cards.")]
    public GameObject upgradeBadge;
    [Tooltip("Card icon shown in chest rewards, the upgrade panel and the upgrade effect. Empty = level sprite.")]
    public Sprite icon;
    [Tooltip("Optional level label.")]
    public TMP_Text levelLabel;
    [Tooltip("Optional sprite per level, starting at the catalog StartLevel. Empty keeps the prefab sprite.")]
    public Sprite[] levelSprites;
    [Tooltip("Hide the whole item while the server says it is not owned.")]
    public bool hideWhenNotOwned = true;

    private static System.Collections.Generic.Dictionary<int, Sprite> icons;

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
