using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

[System.Serializable]
public struct GoldenPathRewardData
{
    [Header("Free Reward")]
    public Sprite freeRewardIcon;
    public string freeRewardText;
    // --- مقادیر مربوط به VFX ---
    public bool freeIsCurrency; // تیک بزنید اگر جایزه سکه یا اسکناس است
    public CurrencyVFXManager.CurrencyType freeCurrencyType;
    public int freeAmount;

    [Header("Premium Reward")]
    public Sprite premiumRewardIcon;
    public string premiumRewardText;
    // --- مقادیر مربوط به VFX ---
    public bool premiumIsCurrency; // تیک بزنید اگر جایزه سکه یا اسکناس است
    public CurrencyVFXManager.CurrencyType premiumCurrencyType;
    public int premiumAmount;
}

public class GoldenPathUI : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject goldenPathPanel;
    [SerializeField] private GameObject mainMenuPanel;

    [Header("Main Menu Notification")]
    [SerializeField] private GameObject mainMenuGlowEffect;

    // ==========================================
    // متغیرهای جدید برای مدیریت آبجکت‌ها بر اساس در دسترس بودن جایزه
    [Header("Reward Available Objects")]
    [Tooltip("آبجکت هایی که وقتی جایزه آماده دریافت است باید فعال شوند")]
    [SerializeField] private GameObject[] objectsToActivateWhenRewardAvailable;

    [Tooltip("آبجکت هایی که وقتی جایزه آماده دریافت است باید غیرفعال شوند")]
    [SerializeField] private GameObject[] objectsToDeactivateWhenRewardAvailable;
    // ==========================================

    [Header("Prefabs & Parents")]
    [SerializeField] private GoldenPathSlotUI slotPrefab;
    [SerializeField] private Transform contentParent;

    [Header("Rewards Configuration")]
    public GoldenPathRewardData[] rewardsList = new GoldenPathRewardData[30];

    [Header("Auto Scroll")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private bool isHorizontalScroll = false;

    [Header("Debug")]
    [SerializeField] private bool useDebugScroll = false;
    [Range(1, 30)]
    [SerializeField] private int debugTargetLevel = 1;

    [Header("Top Info")]
    [SerializeField] private TextMeshProUGUI rewardNumberText;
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

        if (gameObject.activeInHierarchy && scrollRect != null)
        {
            StartCoroutine(ScrollToCurrentLevelCoroutine());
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

        // چک کردن اینکه آیا جایزه‌ای برای دریافت وجود دارد یا خیر
        bool hasUnclaimedRewards = GoldenPathManager.Instance.HasAnyUnclaimedReward();

        if (rewardNumberText != null)
        {
            rewardNumberText.text = currentLevel.ToString();
        }

        if (mainMenuGlowEffect != null)
        {
            mainMenuGlowEffect.SetActive(hasUnclaimedRewards);
        }

        // ==========================================
        // اعمال وضعیت جدید برای آبجکت‌های تعریف شده

        // فعال کردن آبجکت‌های گروه اول (و غیرفعال شدنشان وقتی جایزه‌ای نیست)
        foreach (GameObject obj in objectsToActivateWhenRewardAvailable)
        {
            if (obj != null) obj.SetActive(hasUnclaimedRewards);
        }

        // غیرفعال کردن آبجکت‌های گروه دوم (و فعال شدنشان وقتی جایزه‌ای نیست)
        foreach (GameObject obj in objectsToDeactivateWhenRewardAvailable)
        {
            if (obj != null) obj.SetActive(!hasUnclaimedRewards);
        }
        // ==========================================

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

    private System.Collections.IEnumerator ScrollToCurrentLevelCoroutine()
    {
        yield return new WaitForEndOfFrame();
        Canvas.ForceUpdateCanvases();

        int targetLevel = 1;

        if (useDebugScroll)
        {
            targetLevel = debugTargetLevel;
            Debug.Log($"[Debug Mode] Scrolling to test level: {targetLevel}");
        }
        else
        {
            targetLevel = GoldenPathManager.Instance.CurrentLevel;
        }

        if (targetLevel < 1) targetLevel = 1;
        if (targetLevel > 30) targetLevel = 30;

        float scrollFactor = (float)(targetLevel - 1) / 29f;

        if (isHorizontalScroll)
        {
            scrollRect.horizontalNormalizedPosition = scrollFactor;
        }
        else
        {
            scrollRect.verticalNormalizedPosition = 1f - scrollFactor;
        }
    }
}