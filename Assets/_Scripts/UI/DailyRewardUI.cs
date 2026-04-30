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
        if (manager == null) return;

        if (manager.IsRewardAvailable)
        {
            Open();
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
        for (int i = 0; i < daySlots.Length; i++)
        {
            var status = manager.GetDayStatus(i + 1);
            daySlots[i].Setup(status);
        }

        if (manager.IsRewardAvailable && !manager.IsCompleted)
        {
            claimButton.gameObject.SetActive(true);
            claimButton.interactable = true;
            isTimerRunning = false;
            claimButtonText.text = "دریافت جایزه";
        }
        else
        {
            claimButton.interactable = false;

            if (manager.IsCompleted)
            {
                claimButton.gameObject.SetActive(false);
                isTimerRunning = false;
                claimButtonText.text = "همه هدایا دریافت شد";
            }
            else
            {
                isTimerRunning = true;
            }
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
        TryAutoOpen();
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
