using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private GameObject lockIcon;
    [SerializeField] private GameObject claimedIcon;

    [Header("Reward Amounts")]
    [SerializeField] private TMP_Text coinAmountText;
    [SerializeField] private TMP_Text cashAmountText;

    [Header("Interaction")]
    [SerializeField] private Button slotButton;

    public void SetRewardAmounts(DailyRewardManager.DayReward reward)
    {
        if (reward == null) return;

        if (coinAmountText != null) coinAmountText.text = reward.coinAmount.ToString();
        if (cashAmountText != null) cashAmountText.text = reward.cashAmount.ToString();
    }

    public void Setup(DailyRewardManager.DayStatus status, Action onSlotClicked = null)
    {
        bool isLocked = status == DailyRewardManager.DayStatus.Locked;
        bool isClaimed = status == DailyRewardManager.DayStatus.Claimed;
        bool isCurrent = status == DailyRewardManager.DayStatus.Current;

        if (lockIcon != null) lockIcon.SetActive(isLocked);
        if (claimedIcon != null) claimedIcon.SetActive(isClaimed);

        if (slotButton != null)
        {
            slotButton.interactable = isCurrent;
            slotButton.onClick.RemoveAllListeners();

            if (isCurrent && onSlotClicked != null)
            {
                slotButton.onClick.AddListener(() => onSlotClicked.Invoke());
            }
        }
    }

    // 🔥 تابع جدید برای پخش جادوی بصری از روی همین کارتِ جایزه
    public void PlayRewardVFX(int rewardAmount, CurrencyVFXManager.CurrencyType currencyType,
        Action onVFXComplete = null, Action<float> onVFXProgress = null)
    {
        // برای جایزه روزانه، استایل Fountain (فواره) معمولاً حس بهتری نسبت به Burst دارد
        CurrencyVFXManager.AnimStyle style = CurrencyVFXManager.AnimStyle.Fountain;

        CurrencyVFXManager.Instance.PlayCurrencyVFX(
            startScreenPos: slotButton.transform.position, // سکه‌ها از وسط همین دکمه فوران می‌کنند
            actualAmount: rewardAmount,
            type: currencyType,
            style: style,
            onAllTokensReached: () =>
            {
                // وقتی انیمیشن تمام شد، تیک Claimed را روشن کن
                if (claimedIcon != null) claimedIcon.SetActive(true);

                // اجرای کدهای اضافه (مثل بستن پنجره جوایز روزانه)
                onVFXComplete?.Invoke();
            },
            onProgress: onVFXProgress
        );
    }
}
