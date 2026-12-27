using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System;
using System.Globalization;
using Newtonsoft.Json.Linq;

[System.Serializable]
public struct GoldenPathRewardData
{
    [Header("Free Reward")]
    public Sprite freeRewardIcon;
    public string freeRewardText;
    public bool freeIsCurrency;
    public CurrencyVFXManager.CurrencyType freeCurrencyType;
    public int freeAmount;

    [Header("Premium Reward")]
    public Sprite premiumRewardIcon;
    public string premiumRewardText;
    public bool premiumIsCurrency;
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

    [Header("Reward Available Objects")]
    [SerializeField] private GameObject[] objectsToActivateWhenRewardAvailable;
    [SerializeField] private GameObject[] objectsToDeactivateWhenRewardAvailable;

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
    [SerializeField] private Slider roadProgressBar;
    [SerializeField] private TextMeshProUGUI totalPointsText;
    [SerializeField] private GameObject buyPassButton; // دکمه اصلی در صفحه
    [SerializeField] private TMP_Text timerText;

    // === فیلدهای جدید برای شخصی‌سازی ظاهر دکمه اصلی در اینسپکتور ===
    [Header("Main Buy Button Visuals")]
    [SerializeField] private Image mainBuyButtonImage; // کامپوننت Image دکمه اصلی
    [SerializeField] private TMP_Text mainBuyButtonText; // متن داخل دکمه اصلی
    [SerializeField] private TMP_Text mainBuyButtonTextOutline; // متن اوت لاین داخل دکمه اصلی

    [Tooltip("تنظیمات زمانی که بازیکن هنوز اشتراک را نخریده است")]
    [SerializeField] private string textWhenNotPurchased = "خرید اشتراک طلایی";
    [SerializeField] private Sprite spriteWhenNotPurchased;

    [Tooltip("تنظیمات زمانی که بازیکن اشتراک را خریده است")]
    [SerializeField] private string textWhenPurchased = "اشتراک فعال است";
    [SerializeField] private Sprite spriteWhenPurchased;
    // ================================================================

    [Header("Buy Pass Popup")]
    [SerializeField] private GameObject buyPassPopupPanel;
    [SerializeField] private Button confirmPurchaseButton;
    [SerializeField] private Button secondConfirmPurchaseButton;
    [SerializeField] private Button closePopupButton;

    private List<GoldenPathSlotUI> spawnedSlots = new List<GoldenPathSlotUI>();
    private bool isInitialized = false;
    private Coroutine timerCoroutine;
    private bool purchaseInProgress;
    private MenuChestSlots chestSlots;

    private void Start()
    {
        if (goldenPathPanel != null) goldenPathPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        if (buyPassPopupPanel != null) buyPassPopupPanel.SetActive(false);

        if (confirmPurchaseButton != null) confirmPurchaseButton.onClick.AddListener(OnConfirmPurchasePass);
        if (secondConfirmPurchaseButton != null) secondConfirmPurchaseButton.onClick.AddListener(OnConfirmPurchasePass);
        if (closePopupButton != null) closePopupButton.onClick.AddListener(CloseBuyPassPopup);

        if (buyPassButton != null)
        {
            Button mainBtn = buyPassButton.GetComponent<Button>();
            if (mainBtn != null)
            {
                mainBtn.onClick.RemoveAllListeners();
                mainBtn.onClick.AddListener(OpenBuyPassPopup);
            }
            else
            {
                GameLog.LogWarning("[GoldenPathUI] buyPassButton does not have a Button component!");
            }
        }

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
            if (QuickChatManager.UsesServerSnapshot)
                GoldenPathManager.Instance.Initialize();
            else
            {
                RefreshUI();
                GoldenPathManager.Instance.Refresh();
            }
        }

        if (timerCoroutine != null) StopCoroutine(timerCoroutine);
        timerCoroutine = StartCoroutine(UpdateSeasonTimer());
    }

    private void OnDisable()
    {
        if (GoldenPathManager.Instance != null)
        {
            GoldenPathManager.Instance.OnDataUpdated -= RefreshUI;
        }

        if (timerCoroutine != null)
        {
            StopCoroutine(timerCoroutine);
            timerCoroutine = null;
        }
    }

    public void OpenGoldenPathMenu()
    {
        AnalyticsManager.Track("golden_path_open", new { schema_v = 2, origin = "menu" });
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (goldenPathPanel != null) goldenPathPanel.SetActive(true);

        if (GoldenPathManager.Instance != null)
        {
            GoldenPathManager.Instance.FetchRewards();
            GoldenPathManager.Instance.Refresh();
        }

        if (gameObject.activeInHierarchy && scrollRect != null)
        {
            StartCoroutine(ScrollToCurrentLevelCoroutine());
        }
    }

    public void CloseGoldenPathMenu()
    {
        if (goldenPathPanel != null)
        {
            AutoPanelAnimator animator = goldenPathPanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                goldenPathPanel.SetActive(false);
            }
        }

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    private void GenerateSlots()
    {
        chestSlots = FindFirstObjectByType<MenuChestSlots>(FindObjectsInactive.Include);
        for (int i = 1; i <= GoldenPathRewardTable.LevelCount; i++)
        {
            GoldenPathSlotUI newSlot = Instantiate(slotPrefab, contentParent);
            newSlot.SetPassPurchaseAction(OpenBuyPassPopup);
            newSlot.SetChestRewardAction(ShowChestReward);
            spawnedSlots.Add(newSlot);
        }

        isInitialized = true;
        RefreshUI();
    }

    private void ShowChestReward(JObject contents, string chestType)
    {
        if (!goldenPathPanel || !goldenPathPanel.activeInHierarchy || !chestSlots) return;
        var flow = chestSlots.GetComponent<MenuChestFlow>();
        var canvas = goldenPathPanel.GetComponentInParent<Canvas>();
        if (flow && canvas)
            flow.ShowGoldenPathReward(contents, chestType, canvas.rootCanvas.transform);
    }

    private void RefreshUI()
    {
        if (GoldenPathManager.Instance == null || !isInitialized) return;

        int currentLevel = GoldenPathManager.Instance.CurrentLevel;
        bool hasPass = GoldenPathManager.Instance.IsPremium;
        bool hasUnclaimedRewards = GoldenPathManager.Instance.HasAnyUnclaimedReward();

        if (rewardNumberText != null)
        {
            rewardNumberText.text = $"{GoldenPathManager.Instance.ProgressToNextLevel}/2";
        }

        if (mainMenuGlowEffect != null)
        {
            mainMenuGlowEffect.SetActive(hasUnclaimedRewards);
        }

        foreach (GameObject obj in objectsToActivateWhenRewardAvailable)
        {
            if (obj != null) obj.SetActive(hasUnclaimedRewards);
        }

        foreach (GameObject obj in objectsToDeactivateWhenRewardAvailable)
        {
            if (obj != null) obj.SetActive(!hasUnclaimedRewards);
        }

        if (progressText != null)
            progressText.text = $"{GoldenPathManager.Instance.ProgressToNextLevel}/2";

        if (progressBar != null)
        {
            progressBar.minValue = 0;
            progressBar.maxValue = 2;
            progressBar.value = GoldenPathManager.Instance.ProgressToNextLevel;
        }
        if (roadProgressBar != null)
        {
            roadProgressBar.minValue = 0;
            roadProgressBar.maxValue = 2;
            roadProgressBar.value = GoldenPathManager.Instance.ProgressToNextLevel;
        }

        if (totalPointsText != null)
            totalPointsText.text = GoldenPathManager.Instance.HandsWon.ToString();

        // --- منطق جدید برای ظاهر دکمه اصلی (متن و عکس داینامیک) ---
        if (buyPassButton != null)
        {
            buyPassButton.SetActive(true); // همیشه روشن می‌ماند تا وضعیت را نشان دهد

            Button btnComponent = buyPassButton.GetComponent<Button>();
            if (btnComponent != null)
            {
                // اگر اشتراک را خریده باشد، دکمه غیرفعال (غیرقابل کلیک) می‌شود
                btnComponent.interactable = !hasPass;
            }

            if (mainBuyButtonImage != null && spriteWhenNotPurchased != null && spriteWhenPurchased != null)
            {
                mainBuyButtonImage.sprite = hasPass ? spriteWhenPurchased : spriteWhenNotPurchased;
            }

            if (mainBuyButtonText != null && mainBuyButtonTextOutline != null)
            {
                mainBuyButtonText.text = hasPass ? textWhenPurchased : textWhenNotPurchased;
                mainBuyButtonTextOutline.text = hasPass ? textWhenPurchased : textWhenNotPurchased;
            }
        }
        // ---------------------------------------------------------

        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            int level = i + 1;
            bool freeClaimed = GoldenPathManager.Instance.IsRewardClaimed(level, false);
            bool premiumClaimed = GoldenPathManager.Instance.IsRewardClaimed(level, true);

            var manager = GoldenPathManager.Instance;
            var table = manager.RewardTable;
            var visualData = default(GoldenPathRewardData);
            if (manager.RewardsReady && table != null)
            {
                var free = table.GetReward(level, false);
                var premium = table.GetReward(level, true);
                visualData = new GoldenPathRewardData
                {
                    freeRewardIcon = RewardIcon(free),
                    freeRewardText = free.Text,
                    freeIsCurrency = free.Kind != "Chest",
                    freeCurrencyType = free.CurrencyType,
                    freeAmount = free.Amount,
                    premiumRewardIcon = RewardIcon(premium),
                    premiumRewardText = premium.Text,
                    premiumIsCurrency = premium.Kind != "Chest",
                    premiumCurrencyType = premium.CurrencyType,
                    premiumAmount = premium.Amount
                };
            }
            else if (manager.RewardsReady && rewardsList != null && i < rewardsList.Length)
            {
                visualData = rewardsList[i];
            }
            else if (!manager.RewardsReady)
            {
                visualData.freeRewardText = manager.RewardStatus;
                visualData.premiumRewardText = manager.RewardStatus;
            }

            spawnedSlots[i].Setup(level, currentLevel, hasPass, freeClaimed, premiumClaimed, visualData,
                manager.CanClaim, manager.RewardsReady && table == null);
        }
    }

    private Sprite RewardIcon(GoldenPathRewardTable.Reward reward)
    {
        if (reward.Kind == "Chest")
            return chestSlots ? chestSlots.GetChestIcon(reward.ChestType) : null;
        var currency = CurrencyVFXManager.Instance;
        if (!currency) return null;
        return reward.Kind == "Cash" ? currency.cashSprite : currency.coinSprite;
    }

    public void OpenBuyPassPopup()
    {
        if (GoldenPathManager.Instance != null && GoldenPathManager.Instance.IsPremium) return;
        if (buyPassPopupPanel != null)
        {
            AutoPanelAnimator.OpenPopup(buyPassPopupPanel);
            AnalyticsManager.Track("golden_interaction", new { schema_v = 2, action = "benefits", premium = false });

            buyPassPopupPanel.transform.localScale = Vector3.one * 0.8f;
            LeanTween.scale(buyPassPopupPanel, Vector3.one, 0.3f).setEaseOutBack();
        }
    }

    public void CloseBuyPassPopup()
    {
        if (buyPassPopupPanel != null)
        {
            LeanTween.scale(buyPassPopupPanel, Vector3.zero, 0.2f).setEaseInBack().setOnComplete(() =>
            {
                AutoPanelAnimator.ClosePopup(buyPassPopupPanel);
            });
        }
    }

    private void OnConfirmPurchasePass()
    {
        if (purchaseInProgress || (GoldenPathManager.Instance != null && GoldenPathManager.Instance.IsPremium)) return;
        purchaseInProgress = true;
        if (confirmPurchaseButton != null) confirmPurchaseButton.interactable = false;
        if (secondConfirmPurchaseButton != null) secondConfirmPurchaseButton.interactable = false;
        ShopManager.PurchaseProduct("goldenpath2", "", (result) =>
        {
            purchaseInProgress = false;
            if (this == null) return;
            if (confirmPurchaseButton != null) confirmPurchaseButton.interactable = true;
            if (secondConfirmPurchaseButton != null) secondConfirmPurchaseButton.interactable = true;
            if (result.success)
            {
                // ۱. بستن پاپ‌آپ پس از خرید موفق
                CloseBuyPassPopup();

                // ۲. به‌روزرسانی UI برای تغییر متن دکمه به "اشتراک فعال است" و باز شدن قفل جوایز
                RefreshUI();
            }
        });
    }

    private static TimeSpan GetSeasonTimeRemaining(DateTime nowUtc)
    {
        // Match GetGoldenPathSeasonId on the server, including its fixed offset.
        DateTime seasonTime = nowUtc.AddMinutes(270);
        var calendar = new PersianCalendar();
        DateTime monthStart = calendar.ToDateTime(calendar.GetYear(seasonTime),
            calendar.GetMonth(seasonTime), 1, 0, 0, 0, 0);
        DateTime nextMonth = calendar.AddMonths(monthStart, 1);
        return nextMonth - seasonTime;
    }

    private IEnumerator UpdateSeasonTimer()
    {
        while (true)
        {
            DateTime now;
            bool hasTime = true;
            if (QuickChatManager.UsesServerSnapshot)
                hasTime = ServerClock.TryGetUtcNow(out now);
            else
                now = DateTime.UtcNow;

            TimeSpan timeRemaining = hasTime ? GetSeasonTimeRemaining(now) : TimeSpan.Zero;
            if (hasTime && goldenPathPanel != null && goldenPathPanel.activeInHierarchy)
                GoldenPathManager.Instance?.CheckRewardSeason(now);

            if (timerText != null)
            {
                if (!hasTime)
                {
                    timerText.text = "--:--:--";
                }
                else if (timeRemaining.Days > 0)
                {
                    timerText.text = $"{timeRemaining.Days} روز {timeRemaining.Hours} ساعت";
                }
                else
                {
                    timerText.text = $"{timeRemaining.Hours:D2}:{timeRemaining.Minutes:D2}:{timeRemaining.Seconds:D2}";
                }
            }

            yield return new WaitForSecondsRealtime(1f);
        }
    }

    private IEnumerator ScrollToCurrentLevelCoroutine()
    {
        yield return new WaitForEndOfFrame();
        Canvas.ForceUpdateCanvases();

        int targetLevel = 1;

        if (useDebugScroll)
        {
            targetLevel = debugTargetLevel;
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
