using System;
using UnityEngine;
using UnityEngine.UI; // برای دسترسی به Button

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private GameObject lockIcon;
    [SerializeField] private GameObject claimedIcon;

    [Header("Interaction")]
    [SerializeField] private Button slotButton; // دکمه‌ای که روی اسلات قرار می‌گیره

    public void Setup(DailyRewardManager.DayStatus status, Action onSlotClicked = null)
    {
        bool isLocked = status == DailyRewardManager.DayStatus.Locked;
        bool isClaimed = status == DailyRewardManager.DayStatus.Claimed;
        bool isCurrent = status == DailyRewardManager.DayStatus.Current;

        if (lockIcon != null) lockIcon.SetActive(isLocked);
        if (claimedIcon != null) claimedIcon.SetActive(isClaimed);

        // مدیریت دکمه اسلات
        if (slotButton != null)
        {
            // دکمه فقط در صورتی قابل کلیک است که وضعیت روز "Current" باشد
            slotButton.interactable = isCurrent;

            // پاک کردن لیسنرهای قبلی برای جلوگیری از اجرای چندباره
            slotButton.onClick.RemoveAllListeners();

            if (isCurrent && onSlotClicked != null)
            {
                slotButton.onClick.AddListener(() => onSlotClicked.Invoke());
            }
        }
    }
}