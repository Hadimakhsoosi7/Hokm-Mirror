using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class DailyRewardUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject rewardPanel;

    [Header("Day Slots")]
    [SerializeField] private DailyRewardDayUI[] daySlots;

    [Header("Buttons")]
    [SerializeField] private Button claimButton;
    [SerializeField] private TextMeshProUGUI claimButtonText;
    [SerializeField] private Button closeButton;

    private DailyRewardManager manager;

    public bool IsPanelVisible => rewardPanel != null && rewardPanel.activeInHierarchy;
    private bool isTimerRunning = false;

    private void Start()
    {
        manager = DailyRewardManager.Instance;

        claimButton.onClick.AddListener(OnClaimClicked);
        closeButton.onClick.AddListener(Close);

        manager.OnRewardAvailable += OnRewardBecameAvailable;
        manager.OnRewardClaimed += OnRewardWasClaimed;
        manager.OnAllRewardsClaimed += OnAllDone;
        manager.OnRewardsUpdated += OnRewardsUpdated;
        RefreshRewardAmounts();
    }

    private void OnDestroy()
    {
        if (manager != null)
        {
            manager.OnRewardAvailable -= OnRewardBecameAvailable;
            manager.OnRewardClaimed -= OnRewardWasClaimed;
            manager.OnAllRewardsClaimed -= OnAllDone;
            manager.OnRewardsUpdated -= OnRewardsUpdated;
        }
    }

    private void Update()
    {
        if (isTimerRunning && manager != null)
        {
            var remaining = manager.GetTimeUntilReset();
            claimButtonText.text = $"جایزه بعدی: {remaining.Seconds:D2}:{remaining.Minutes:D2}:{remaining.Hours:D2}";
        }
    }

    public void TryAutoOpen()
    {
        if (manager == null) return;
        if (manager.IsCompleted) return;
        if (!manager.IsRewardAvailable) return;

        Open();
    }

    public void Open()
    {
        AutoPanelAnimator.OpenPopup(rewardPanel);
        RefreshUI();
    }

    public void Close()
    {
        isTimerRunning = false;

        if (rewardPanel != null)
        {
            AutoPanelAnimator animator = rewardPanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                AutoPanelAnimator.ClosePopup(rewardPanel);
            }
        }
    }

    private void RefreshUI()
    {
        RefreshRewardAmounts();

        if (manager.IsCompleted)
        {
            for (int i = 0; i < daySlots.Length; i++)
            {
                daySlots[i].Setup(DailyRewardManager.DayStatus.Claimed, null);
            }

            claimButton.gameObject.SetActive(true);
            claimButton.interactable = false;
            claimButtonText.text = "همه جوایز دریافت شد";
            isTimerRunning = false;
            return;
        }

        Action clickAction = manager.IsRewardAvailable ? OnClaimClicked : (Action)null;

        for (int i = 0; i < daySlots.Length; i++)
        {
            var status = manager.GetDayStatus(i + 1);
            daySlots[i].Setup(status, clickAction);
        }

        if (manager.IsRewardAvailable)
        {
            claimButton.gameObject.SetActive(true);
            claimButton.interactable = true;
            isTimerRunning = false;
            claimButtonText.text = "دریافت جایزه";
        }
        else
        {
            claimButton.gameObject.SetActive(true);
            claimButton.interactable = false;
            isTimerRunning = true;
        }
    }

    private void OnRewardsUpdated()
    {
        RefreshRewardAmounts();
    }

    private void RefreshRewardAmounts()
    {
        if (manager == null || daySlots == null) return;

        for (int i = 0; i < daySlots.Length; i++)
        {
            if (daySlots[i] != null)
                daySlots[i].SetRewardAmounts(manager.GetRewardForDay(i + 1));
        }
    }

    private void OnClaimClicked()
    {
        claimButton.interactable = false;

        foreach (var slot in daySlots)
        {
            var btn = slot.GetComponentInChildren<Button>();
            if (btn != null) btn.interactable = false;
        }

        claimButtonText.text = "در حال دریافت";
        manager.ClaimReward();
    }

    private void OnRewardBecameAvailable()
    {
        if (manager == null) return;
        if (manager.IsCompleted) return;
        if (!manager.IsRewardAvailable) return;

        Open();
    }

    private void OnRewardWasClaimed(DailyRewardManager.DayReward reward)
    {
        int currentDayIndex = reward.day - 1;

        if (currentDayIndex >= 0 && currentDayIndex < daySlots.Length)
        {
            DailyRewardDayUI activeSlot = daySlots[currentDayIndex];

            bool hasCoin = reward.coinAmount > 0;
            bool hasCash = reward.cashAmount > 0;
            CurrencyUI currencyUI = FindFirstObjectByType<CurrencyUI>(FindObjectsInactive.Include);
            currencyUI?.PrepareDailyReward(reward.coinAmount, reward.cashAmount);

            Action<float> onCoinProgress = progress =>
                currencyUI?.SetDailyRewardProgress(CurrencyVFXManager.CurrencyType.Coin, progress);
            Action<float> onCashProgress = progress =>
                currencyUI?.SetDailyRewardProgress(CurrencyVFXManager.CurrencyType.Cash, progress);

            if (hasCoin && hasCash)
            {
                int completedAnims = 0;
                Action onOneAnimComplete = () =>
                {
                    completedAnims++;
                    if (completedAnims == 2) RefreshUI();
                };

                activeSlot.PlayRewardVFX(reward.coinAmount, CurrencyVFXManager.CurrencyType.Coin,
                    onOneAnimComplete, onCoinProgress);
                activeSlot.PlayRewardVFX(reward.cashAmount, CurrencyVFXManager.CurrencyType.Cash,
                    onOneAnimComplete, onCashProgress);
            }
            else if (hasCoin)
            {
                activeSlot.PlayRewardVFX(reward.coinAmount, CurrencyVFXManager.CurrencyType.Coin,
                    () => RefreshUI(), onCoinProgress);
            }
            else if (hasCash)
            {
                activeSlot.PlayRewardVFX(reward.cashAmount, CurrencyVFXManager.CurrencyType.Cash,
                    () => RefreshUI(), onCashProgress);
            }
            else
            {
                RefreshUI();
            }
        }
        else
        {
            RefreshUI();
        }
    }

    private void OnAllDone()
    {
        RefreshUI();
    }
}
