using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

public sealed class ShopChestGuaranteedCardView : MonoBehaviour
{
    [SerializeField] private TMP_Text countText;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private Image cardIcon;
    [SerializeField] private PalaceCardArt cardArt;

    public void Render(string rarity, int count)
    {
        gameObject.SetActive(count > 0);
        if (count <= 0) return;

        countText.text = $"×{count}";
        rarityText.text = GachaText.Rarity(rarity);
        cardIcon.sprite = cardArt.ForRarity(rarity);
    }
}
