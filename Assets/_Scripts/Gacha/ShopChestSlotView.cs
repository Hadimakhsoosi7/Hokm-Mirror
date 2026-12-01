using System;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

public sealed class ShopChestSlotView : MonoBehaviour
{
    [SerializeField] private string offer;
    [SerializeField] private Button openButton;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text priceText;

    public string Offer => offer;

    public void Bind(Action open)
    {
        const string prefix = "صندوق ";
        string title = MenuChestFlow.Title(offer);
        titleText.text = title.StartsWith(prefix, StringComparison.Ordinal) ? title.Substring(prefix.Length) : title;
        openButton.onClick.AddListener(() => open());
    }

    public void Render(int cost, int unlockLevel, int level, bool canOpen)
    {
        priceText.text = level < unlockLevel ? $"سطح {unlockLevel}" : cost > 0 ? cost.ToString() : "—";
        openButton.interactable = canOpen;
    }
}
