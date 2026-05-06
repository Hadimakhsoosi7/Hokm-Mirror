using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ساختاری برای نگهداری ظاهر جوایز در اینسپکتور یونیتی
[System.Serializable]
public struct GoldenPathRewardData
{
    [Header("Free Reward")]
    public Sprite freeRewardIcon;
    public string freeRewardText; // مثلا: 100 یا X2

    [Header("Premium Reward")]
    public Sprite premiumRewardIcon;
    public string premiumRewardText; // مثلا: 500 یا X5
}

public class GoldenPathUI : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject goldenPathPanel;
    [SerializeField] private GameObject mainMenuPanel;

    [Header("Main Menu Notification")]
    [SerializeField] private GameObject mainMenuGlowEffect;

    [Header("Prefabs & Parents")]
    [SerializeField] private GoldenPathSlotUI slotPrefab;
    [SerializeField] private Transform contentParent;

    [Header("Rewards Configuration")]
    [Tooltip("دقیقا 30 المنت در اینجا بسازید و عکس‌ها و متن‌های هر مرحله را پر کنید")]
    public GoldenPathRewardData[] rewardsList = new GoldenPathRewardData[30];

    [Header("Top Info")]
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private Slider progressBar;
    [SerializeField] private TextMeshProUGUI totalPointsText;
    [SerializeField] private GameObject buyPassButton;

    private List<GoldenPathSlotUI> spawnedSlots = new List<GoldenPathSlotUI>();
    private bool isInitialized = false;

    private void Start()
    {
        if (goldenPathPanel != null) goldenPathPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        if (!isInitialized)
        {
            GenerateSlots();
        }
    }

    private void OnEnable()
    {
        if (GoldenPathManager.Instance != null)
        {
            GoldenPathManager.Instance.OnDataUpdated += RefreshUI;
            RefreshUI();
        }
    }

    private void OnDisable()
    {
        if (GoldenPathManager.Instance != null)
        {
            GoldenPathManager.Instance.OnDataUpdated -= RefreshUI;
        }
    }

    public void OpenGoldenPathMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (goldenPathPanel != null) goldenPathPanel.SetActive(true);

        if (GoldenPathManager.Instance != null)
        {
            GoldenPathManager.Instance.Initialize();
        }
    }

    public void CloseGoldenPathMenu()
    {
        if (goldenPathPanel != null) goldenPathPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    private void GenerateSlots()
    {
        for (int i = 1; i <= 30; i++)
        {
            GoldenPathSlotUI newSlot = Instantiate(slotPrefab, contentParent);
            spawnedSlots.Add(newSlot);
        }

        isInitialized = true;
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (GoldenPathManager.Instance == null || !isInitialized) return;

        int currentLevel = GoldenPathManager.Instance.CurrentLevel;
        bool hasPass = GoldenPathManager.Instance.IsPremium;

        if (mainMenuGlowEffect != null)
        {
            bool showGlow = GoldenPathManager.Instance.HasAnyUnclaimedReward();
            mainMenuGlowEffect.SetActive(showGlow);
        }

        if (progressText != null)
            progressText.text = $"{GoldenPathManager.Instance.ProgressToNextLevel} / 5";

        if (progressBar != null)
        {
            progressBar.maxValue = 5;
            progressBar.value = GoldenPathManager.Instance.ProgressToNextLevel;
        }

        if (totalPointsText != null)
            totalPointsText.text = GoldenPathManager.Instance.HandsWon.ToString();

        if (buyPassButton != null)
            buyPassButton.SetActive(!hasPass);

        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            int level = i + 1;
            bool freeClaimed = GoldenPathManager.Instance.IsRewardClaimed(level, false);
            bool premiumClaimed = GoldenPathManager.Instance.IsRewardClaimed(level, true);

            // اطلاعات ظاهری را از لیستی که در یونیتی تنظیم کردی می‌گیریم
            GoldenPathRewardData visualData = new GoldenPathRewardData();
            if (rewardsList != null && i < rewardsList.Length)
            {
                visualData = rewardsList[i];
            }

            spawnedSlots[i].Setup(level, currentLevel, hasPass, freeClaimed, premiumClaimed, visualData);
        }
    }

    public void OnClickBuyPass()
    {
        GoldenPathManager.Instance.BuyGoldenPass();
    }
}