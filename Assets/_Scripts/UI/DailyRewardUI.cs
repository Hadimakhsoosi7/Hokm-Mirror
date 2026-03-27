using UnityEngine;
using UnityEngine.UI;
using TMPro;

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

    [Header("Info")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI titleText;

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
        if (isTimerRunning && timerText != null && manager != null)
        {
            var remaining = manager.GetTimeUntilReset();
            timerText.text = $"جایزه بعدی: {remaining.Hours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
        }
    }

    public void TryAutoOpen()
    {
        if (manager == null) return;

        if (manager.IsRewardAvailable)
        {
            Open();
        }
        else if (!manager.IsCompleted)
        {
            Debug.Log("[DailyRewardUI] Reward not available yet, timer running");
        }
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
        if (titleText != null)
        {
            titleText.text = manager.IsCompleted
                ? "🎉 همه هدایا دریافت شد!"
                : "🎁 هدایای روزانه";
        }

        // ✅ ست کردن هر ۷ خونه — فقط status
        for (int i = 0; i < daySlots.Length; i++)
        {
            var status = manager.GetDayStatus(i + 1);
            daySlots[i].Setup(status);
        }

        // دکمه Claim
        if (manager.IsRewardAvailable && !manager.IsCompleted)
        {
            claimButton.gameObject.SetActive(true);
            claimButton.interactable = true;

            var todayReward = manager.GetRewardForDay(manager.CurrentDay);
            string btnText = "دریافت جایزه روز " + manager.CurrentDay;
            if (todayReward != null)
            {
                if (todayReward.coinAmount > 0)
                    btnText += $"\n+{todayReward.coinAmount} سکه";
                if (todayReward.cashAmount > 0)
                    btnText += $" +{todayReward.cashAmount} کش";
            }
            claimButtonText.text = btnText;
            isTimerRunning = false;
            if (timerText != null) timerText.text = "";
        }
        else
        {
            claimButton.interactable = false;

            if (manager.IsCompleted)
            {
                claimButton.gameObject.SetActive(false);
                isTimerRunning = false;
                if (timerText != null) timerText.text = "همه هدایا دریافت شد ✅";
            }
            else
            {
                claimButtonText.text = "امروز دریافت شده ✓";
                isTimerRunning = true;
            }
        }
    }

    private void OnClaimClicked()
    {
        claimButton.interactable = false;
        claimButtonText.text = "در حال دریافت...";
        manager.ClaimReward();
    }

    private void OnRewardBecameAvailable()
    {
        TryAutoOpen();
    }

    private void OnRewardWasClaimed(DailyRewardManager.DayReward reward)
    {
        Debug.Log($"[DailyRewardUI] Claimed day {reward.day}!");
        RefreshUI();
    }

    private void OnAllDone()
    {
        Debug.Log("[DailyRewardUI] All 7 days claimed!");
        RefreshUI();
    }
}
