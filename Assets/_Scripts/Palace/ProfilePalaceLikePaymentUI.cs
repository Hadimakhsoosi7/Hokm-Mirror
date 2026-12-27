using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Profile-owned confirmation for a paid quantity of palace likes.</summary>
public sealed class ProfilePalaceLikePaymentUI : MonoBehaviour
{
    [SerializeField] private CashPaymentQuantitySelector quantitySelector;
    [SerializeField] private TMP_Text cashCostText;
    [SerializeField] private Button confirmButton, closeButton, backdropButton;
    private Action<int> confirmed;
    private bool initialized, submitted;

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        GachaText.DetachLocalization(cashCostText);
        confirmButton.onClick.AddListener(Confirm);
        closeButton.onClick.AddListener(Close);
        backdropButton.onClick.AddListener(Close);
    }

    public void Show(int unitCost, Action<int> onConfirm)
    {
        if (unitCost <= 0) return;
        Initialize();
        confirmed = onConfirm;
        submitted = false;
        confirmButton.interactable = true;
        AutoPanelAnimator.OpenPopup(gameObject);
        quantitySelector.Show(unitCost, cost =>
        {
            string value = PalaceLikesClient.FormatCount(cost);
            if (cashCostText is RTLTMPro.RTLTextMeshPro rtl) { rtl.text = value; rtl.UpdateText(); }
            else cashCostText.text = value;
        });
    }

    private void Confirm()
    {
        if (submitted) return;
        submitted = true;
        confirmButton.interactable = false;
        int quantity = quantitySelector.Quantity, cost = quantitySelector.TotalCost;
        if (!CurrencyManager.HasEnoughCash(cost))
        {
            Close();
            if (NotEnoughCurrencyManager.Instance) NotEnoughCurrencyManager.Instance.HandleCashShortage(cost, null);
            return;
        }
        var action = confirmed;
        Close();
        action?.Invoke(quantity);
    }

    public void Close()
    {
        confirmed = null;
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    public void Hide()
    {
        confirmed = null;
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        confirmed = null;
        if (quantitySelector) quantitySelector.Hide();
    }
}
