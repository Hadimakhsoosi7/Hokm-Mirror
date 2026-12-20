using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using Tetra;

public class BoosterStatusUI : MonoBehaviour
{
    [Header("Main Button Settings")]
    [SerializeField] private Button mainBoosterButton;
    [SerializeField] private Image mainBoosterIconBG;
    [SerializeField] private Sprite activeBoosterSpriteBG;
    [SerializeField] private Sprite inactiveBoosterSpriteBG;

    [Header("Popup Panel Settings")]
    [SerializeField] private GameObject popupPanel;
    [SerializeField] private Button closePopupButton;
    [SerializeField] private TextMeshProUGUI detailsText;
    [SerializeField] private TextMeshProUGUI detailsOutlineText;
    [SerializeField] private TextMeshProUGUI FactorText;

    [Header("Inactive State UI")]
    [SerializeField] private GameObject[] inactiveStateObjects;
    [SerializeField] private Button goToShopButton;

    [Header("Active State UI")]
    [SerializeField] private GameObject[] activeStateObjects;
    [SerializeField] private TextMeshProUGUI timerText;

    [SerializeField] private GameObject boosterActiveTab;
    [SerializeField] private GameObject noBoosterTab;
    [SerializeField] private GameObject bronzeBooster;
    [SerializeField] private GameObject silverBooster;
    [SerializeField] private GameObject goldBooster;

    private void Awake()
    {
        if (popupPanel == null) return;
        foreach (Transform child in popupPanel.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "BoosterActiveTab") boosterActiveTab = child.gameObject;
            if (child.name == "NoBoosterTab") noBoosterTab = child.gameObject;
        }
        if (boosterActiveTab == null) return;
        foreach (Transform child in boosterActiveTab.GetComponentsInChildren<Transform>(true))
        {
            switch (child.name)
            {
                case "Booster Pack Bronze": bronzeBooster = child.gameObject; break;
                case "Booster Pack Silver": silverBooster = child.gameObject; break;
                case "Booster Pack Gold": goldBooster = child.gameObject; break;
                case "TimerTXT": timerText = child.GetComponent<TextMeshProUGUI>(); break;
                case "BoosterStatusTextOutline": detailsOutlineText = child.GetComponent<TextMeshProUGUI>(); break;
            }
        }
    }

    private void RefreshBoosterTabs()
    {
        if (boosterActiveTab != null) boosterActiveTab.SetActive(isBoosterActive);
        if (noBoosterTab != null) noBoosterTab.SetActive(!isBoosterActive);

        // Bronze and silver share a multiplier; use purchase history to distinguish them.
        var history = TetraServer.ClientFlexData["BoosterHistory"];
        bool isGold = isBoosterActive && lastMultiplier > 1.5f;
        bool isSilver = isBoosterActive && !isGold &&
            history["Last_Silver"].asDatetimeDef(DateTime.MinValue) >
            history["Last_Bronze"].asDatetimeDef(DateTime.MinValue);
        if (goldBooster != null) goldBooster.SetActive(isGold);
        if (silverBooster != null) silverBooster.SetActive(isSilver);
        if (bronzeBooster != null) bronzeBooster.SetActive(isBoosterActive && !isGold && !isSilver);
    }

    private bool isBoosterActive = false;
    private bool isInitialized = false;

    // متغیرهای جدید برای بهینه‌سازی
    private float updateTimer = 0f;
    private float lastMultiplier = -1f; // برای چک کردن تغییر ضریب

    void Start()
    {
        if (mainBoosterButton != null) mainBoosterButton.onClick.AddListener(OpenPopup);
        if (closePopupButton != null) closePopupButton.onClick.AddListener(ClosePopup);
        if (goToShopButton != null) goToShopButton.onClick.AddListener(OnGoToShopClicked);

        if (popupPanel != null) popupPanel.SetActive(false);
    }

    void Update()
    {
        // به جای اجرای 60 بار در ثانیه، فقط 1 بار در ثانیه اجرا می‌شود
        updateTimer += Time.deltaTime;
        if (updateTimer >= 1f)
        {
            updateTimer = 0f;
            CheckBoosterTimer();
        }
    }

    private void CheckBoosterTimer()
    {
        if (!TetraServer.IsOnline || TetraServer.ClientFlexData == null) return;

        DateTime expiryTime = TetraServer.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(DateTime.MinValue);
        DateTime now = DateTime.UtcNow;

        if (expiryTime > now && TetraServer.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1f) > 1f)
        {
            if (!isBoosterActive || !isInitialized) SetBoosterState(true);

            TimeSpan remainingTime = expiryTime - now;
            int totalHours = (int)remainingTime.TotalHours;

            // آپدیت تایمر (این بخش هر ثانیه یکبار اجرا می‌شود که کاملاً منطقی است)
            string formattedTime = $"{totalHours:D2}:{remainingTime.Minutes:D2}:{remainingTime.Seconds:D2}";
            UpdateTimerDisplay(formattedTime);

            float currentMultiplier = TetraServer.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1.0f);

            // فقط زمانی متن‌ها رو آپدیت کن که ضریب تغییر کرده باشه یا تازه وارد این حالت شده باشیم
            if (currentMultiplier != lastMultiplier || !isInitialized)
            {
                SetStatusText("شتاب دهنده شما فعال است");

                if (FactorText != null)
                {
                    FactorText.text = $"{currentMultiplier:0.#}x";
                }
                lastMultiplier = currentMultiplier;
            }
        }
        else
        {
            if (isBoosterActive || !isInitialized)
            {
                SetBoosterState(false);

                SetStatusText("شتاب‌دهنده فعالی نداری! برای دریافت جوایز بیشتر، یه سر به فروشگاه بزن.");
            }
        }

        isInitialized = true;
        RefreshBoosterTabs();
    }

    private void SetStatusText(string text)
    {
        if (detailsText != null) detailsText.text = text;
        if (detailsOutlineText != null) detailsOutlineText.text = text;
    }

    public void SetBoosterState(bool isActive)
    {
        if (isBoosterActive != isActive) AnalyticsManager.Track("booster_state", new { active = isActive });
        isBoosterActive = isActive;

        if (mainBoosterIconBG != null)
        {
            mainBoosterIconBG.sprite = isActive ? activeBoosterSpriteBG : inactiveBoosterSpriteBG;
        }

        if (popupPanel != null && popupPanel.activeSelf)
        {
            RefreshPopupUI();
        }
    }

    public void OpenPopup()
    {
        if (popupPanel == null) return;

        // وقتی پنل باز میشه یکبار همون لحظه دیتا رو بروز میکنیم تا کاربر 1 ثانیه منتظر نمونه
        CheckBoosterTimer();
        RefreshPopupUI();
        AutoPanelAnimator.OpenPopup(popupPanel);
    }

    private void RefreshPopupUI()
    {
        if (inactiveStateObjects != null)
        {
            foreach (var obj in inactiveStateObjects)
            {
                if (obj != null) obj.SetActive(!isBoosterActive);
            }
        }

        if (activeStateObjects != null)
        {
            foreach (var obj in activeStateObjects)
            {
                if (obj != null) obj.SetActive(isBoosterActive);
            }
        }
        RefreshBoosterTabs();
    }

    private void ClosePopup()
    {
        if (popupPanel == null) return;

        var animator = popupPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
        {
            animator.ClosePanel();
        }
        else
        {
            AutoPanelAnimator.ClosePopup(popupPanel);
        }
    }

    private void OnGoToShopClicked()
    {
        ClosePopup();

        // فرض بر این است که FooterMenu همه جا در دسترس است
        if (FooterMenu.Instance != null)
        {
            FooterMenu.Instance.OnShopClicked();
        }
    }

    public void UpdateTimerDisplay(string timeString)
    {
        if (timerText != null && timerText.text != timeString)
        {
            timerText.text = timeString;
        }
    }

    void OnDestroy()
    {
        if (mainBoosterButton != null) mainBoosterButton.onClick.RemoveListener(OpenPopup);
        if (closePopupButton != null) closePopupButton.onClick.RemoveListener(ClosePopup);
        if (goToShopButton != null) goToShopButton.onClick.RemoveListener(OnGoToShopClicked);
    }
}
