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
    public GameObject lockIndicator;
    public TMP_Text unlockRequirementText;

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

    public void SetAvailability(ThrowableNetworkManager.Offer offer, bool busy)
    {
        bool available = offer != null && offer.available;
        bool unlocked = available && offer.unlocked;
        // Locked items remain clickable so the panel can explain the palace requirement.
        itemButton.interactable = available && !busy;
        if (lockIndicator != null) lockIndicator.SetActive(available && !unlocked && offer.palaceItemId > 0);
        string requirement = available && !unlocked ? "سطح " + offer.requiredLevel : "";
        if (unlockRequirementText != null)
        {
            unlockRequirementText.text = requirement;
            unlockRequirementText.gameObject.SetActive(!string.IsNullOrEmpty(requirement));
        }
        if (!available) priceText.text = "—";
        else if (!unlocked && unlockRequirementText == null && lockIndicator == null) priceText.text = requirement;
        bool showRequirementFallback = available && !unlocked && unlockRequirementText == null && lockIndicator == null;
        priceText.gameObject.SetActive(unlocked || !available || showRequirementFallback);
        if (currencyIcon != null) currencyIcon.gameObject.SetActive(unlocked);
        Color tint = iconImage.color;
        tint.a = available && (unlocked || lockIndicator != null) ? 1f : 0.4f;
        iconImage.color = tint;
    }
}
