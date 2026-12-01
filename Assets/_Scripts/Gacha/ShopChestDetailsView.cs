using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

public sealed class ShopChestDetailsView : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text cardText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private GameObject guaranteedTitle;
    [SerializeField] private Transform guaranteedPanel;
    [SerializeField] private ShopChestGuaranteedCardView guaranteedCardPrefab;
    [SerializeField] private Color insufficientCashColor = new Color(1f, 0.3f, 0.3f);

    private static readonly string[] Rarities = { "Legendary", "Epic", "Rare" };
    private readonly ShopChestGuaranteedCardView[] guaranteedCards = new ShopChestGuaranteedCardView[Rarities.Length];
    private Color normalPriceColor;

    public void Bind(Action confirm, Action close)
    {
        normalPriceColor = priceText.color;
        confirmButton.onClick.AddListener(() => confirm());
        closeButton.onClick.AddListener(() => close());

        for (int i = 0; i < Rarities.Length; i++)
            guaranteedCards[i] = Instantiate(guaranteedCardPrefab, guaranteedPanel, false);
    }

    public void Render(string title, JObject row, ISet<string> availableRarities, int cost, bool cashShort,
        bool retry, bool canConfirm, bool canClose, string status)
    {
        titleText.text = title;
        int? maxCoin = (int?)row?["maxCoin"];
        int? minCoin = (int?)row?["minCoin"];
        coinText.text = maxCoin.HasValue
            ? minCoin.HasValue && minCoin != maxCoin ? $"{minCoin} تا {maxCoin}" : maxCoin.Value.ToString()
            : "—";
        cardText.text = (int?)row?["totalCards"] is int count ? count.ToString() : "—";
        priceText.text = retry ? "بررسی خرید قبلی" : cost > 0 ? cost.ToString() : "—";
        priceText.color = cashShort ? insufficientCashColor : normalPriceColor;
        statusText.text = status ?? string.Empty;
        confirmButton.interactable = canConfirm;
        closeButton.interactable = canClose;

        bool hasGuaranteedCards = false;
        for (int i = 0; i < Rarities.Length; i++)
        {
            string rarity = Rarities[i];
            int guaranteedCount = availableRarities.Contains(rarity) ? (int?)row?[$"Guaranteed{rarity}Cards"] ?? 0 : 0;
            guaranteedCards[i].Render(rarity, guaranteedCount);
            hasGuaranteedCards |= guaranteedCount > 0;
        }
        guaranteedTitle.SetActive(hasGuaranteedCards);
        guaranteedPanel.gameObject.SetActive(hasGuaranteedCards);
    }
}
