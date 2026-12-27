using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Explains missing palace cards and offers the existing chest-store route.</summary>
public sealed class PalaceCardShortageView : MonoBehaviour
{
    [SerializeField] private TMP_Text titleLabel, messageLabel, buyLabel;
    [SerializeField] private Button buyButton;
    private Action onBuy;

    private void Awake()
    {
        GachaText.DetachLocalization(titleLabel, messageLabel, buyLabel);
        buyButton.onClick.AddListener(Buy);
    }

    public void Show(Action buy)
    {
        onBuy = buy;
        titleLabel.text = "کارت کافی ندارید";
        messageLabel.text = "برای ارتقای این آیتم، کارت کافی ندارید. برای دریافت کارت‌های بیشتر، از فروشگاه صندوقچه تهیه کنید.";
        buyLabel.text = "خرید صندوقچه";
        AutoPanelAnimator.OpenPopup(gameObject);
    }

    private void Buy()
    {
        var action = onBuy;
        onBuy = null;
        AutoPanelAnimator.ClosePopup(gameObject);
        action?.Invoke();
    }

    private void OnDisable() => onBuy = null;
}
