using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Quantity controls for the profile's paid-like confirmation.</summary>
public sealed class CashPaymentQuantitySelector : MonoBehaviour
{
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Button decreaseButton, increaseButton;
    [SerializeField] private RectTransform descriptionRect;
    private bool initialized, layoutChanged;
    private Vector2 originalMin, originalMax, originalOffsetMin, originalOffsetMax;
    private int unitCost;
    private Action<int> costChanged;

    public int Quantity { get; private set; } = 1;
    public int TotalCost => checked(Quantity * unitCost);

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        GachaText.DetachLocalization(quantityText);
        decreaseButton.onClick.AddListener(() => Change(-1));
        increaseButton.onClick.AddListener(() => Change(1));
    }

    public void Show(int pricePerUnit, Action<int> onCostChanged)
    {
        if (pricePerUnit <= 0) throw new ArgumentOutOfRangeException(nameof(pricePerUnit));
        Initialize();
        RestoreLayout();
        unitCost = pricePerUnit;
        Quantity = 1;
        costChanged = onCostChanged;
        if (descriptionRect)
        {
            originalMin = descriptionRect.anchorMin;
            originalMax = descriptionRect.anchorMax;
            originalOffsetMin = descriptionRect.offsetMin;
            originalOffsetMax = descriptionRect.offsetMax;
            layoutChanged = true;
            descriptionRect.anchorMin = new Vector2(.1f, .68f);
            descriptionRect.anchorMax = new Vector2(.9f, .96f);
            descriptionRect.offsetMin = descriptionRect.offsetMax = Vector2.zero;
        }
        gameObject.SetActive(true);
        Render();
    }

    private void Change(int step)
    {
        if (step < 0 && Quantity > 1) Quantity--;
        else if (step > 0 && Quantity < int.MaxValue / unitCost) Quantity++;
        Render();
    }

    private void Render()
    {
        string text = PalaceLikesClient.FormatCount(Quantity);
        if (quantityText is RTLTMPro.RTLTextMeshPro rtl) { rtl.text = text; rtl.UpdateText(); }
        else quantityText.text = text;
        decreaseButton.interactable = Quantity > 1;
        increaseButton.interactable = Quantity < int.MaxValue / unitCost;
        costChanged?.Invoke(TotalCost);
    }

    public void Hide() => gameObject.SetActive(false);

    private void OnDisable()
    {
        costChanged = null;
        RestoreLayout();
    }

    private void RestoreLayout()
    {
        if (!layoutChanged) return;
        layoutChanged = false;
        if (!descriptionRect) return;
        descriptionRect.anchorMin = originalMin;
        descriptionRect.anchorMax = originalMax;
        descriptionRect.offsetMin = originalOffsetMin;
        descriptionRect.offsetMax = originalOffsetMax;
    }
}
