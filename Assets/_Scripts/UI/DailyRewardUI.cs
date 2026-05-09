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
    private bool isTimerRunning = false;

    private void Start()
    {
        manager = DailyRewardManager.Instance;

        claimButton.onClick.AddListener(OnClaimClicked);
        closeButton.onClick.AddListener(Close);

        manager.OnRewardAvailable += OnRewardBecameAvailable;
        manager.OnRewardClaimed += OnRewardWasClaimed;
        manager.OnAllRewardsClaimed += OnAllDone;
    }

    private void OnDestroy()
    {
        if (manager != null)
        {
            manager.OnRewardAvailable -= OnRewardBecameAvailable;
            manager.OnRewardClaimed -= OnRewardWasClaimed;
            manager.OnAllRewardsClaimed -= OnAllDone;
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
        if (manager == null)
        {
            Debug.Log("[DailyRewardUI] TryAutoOpen - manager is null");
            return;
        }

        Debug.Log($"[DailyRewardUI] TryAutoOpen - IsCompleted: {manager.IsCompleted}, IsRewardAvailable: {manager.IsRewardAvailable}, CurrentDay: {manager.CurrentDay}");

        if (manager.IsCompleted)
        {
            Debug.Log("[DailyRewardUI] TryAutoOpen - BLOCKED by IsCompleted");
            return;
        }

        if (!manager.IsRewardAvailable)
        {
            Debug.Log("[DailyRewardUI] TryAutoOpen - BLOCKED by !IsRewardAvailable");
            return;
        }

        Debug.Log("[DailyRewardUI] TryAutoOpen - Opening panel");
        Open();
    }


    public void Open()
    {
        rewardPanel.SetActive(true);
        RefreshUI();
    }

    public void Close()
    {
        rewardPanel.SetActive(false);
        isTimerRunning = false;
    }

    private void RefreshUI()
    {
        if (manager.IsCompleted)
        {
            for (int i = 0; i < daySlots.Length; i++)
            {
                // در حالت تکمیل شده، قابلیت کلیک نیازی نیست
                daySlots[i].Setup(DailyRewardManager.DayStatus.Claimed, null);
            }

            claimButton.gameObject.SetActive(true);
            claimButton.interactable = false;
            claimButtonText.text = "همه جوایز دریافت شد";
            isTimerRunning = false;
            return;
        }

        // اکشنی که به اسلات‌ها پاس می‌دیم همون متد OnClaimClicked هست
        // اما فقط در صورتی که جایزه‌ای در دسترس باشه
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

    private void OnClaimClicked()
    {
        claimButton.interactable = false;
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
        RefreshUI();
    }

    private void OnAllDone()
    {
        RefreshUI();
    }
}