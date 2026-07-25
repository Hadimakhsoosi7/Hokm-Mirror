using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ThrowableItemUI : MonoBehaviour
{
    [Header("UI References")]
    public Image iconImage;
    public TextMeshProUGUI priceText;
    public Image currencyIcon; // آیکون سکه یا اسکناس
    public Button itemButton;

    private string currentItemId;
    private int currentTargetSeat;
    private Action<string, int, Sprite> onClickCallback;

    /// <summary>
    /// مقداردهی اولیه آیتم هنگام ساخته شدن در پنل
    /// </summary>
    public void Setup(ThrowableDatabase.ThrowableItem itemData, int price, Sprite currencySprite, int targetSeat, Action<string, int, Sprite> callback)
    {
        currentItemId = itemData.itemId;
        currentTargetSeat = targetSeat;
        onClickCallback = callback;

        // تنظیمات بصری
        iconImage.sprite = itemData.icon;
        priceText.text = price.ToString();

        if (currencyIcon != null && currencySprite != null)
        {
            currencyIcon.sprite = currencySprite;
        }

        // تنظیم رویداد کلیک
        itemButton.onClick.RemoveAllListeners();
        itemButton.onClick.AddListener(OnClicked);
    }

    private void OnClicked()
    {
        // وقتی روی آیتم کلیک شد، اطلاعات رو به پنل اصلی می‌فرستیم
        onClickCallback?.Invoke(currentItemId, currentTargetSeat, iconImage.sprite);
    }
}