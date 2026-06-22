using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using Tetra;

public class BoosterStatusUI : MonoBehaviour
{
    [Header("Main Button Settings")]
    [SerializeField] private Button mainBoosterButton;
    [SerializeField] private Image mainBoosterIcon;
    [SerializeField] private Sprite activeBoosterSprite;
    [SerializeField] private Sprite inactiveBoosterSprite;

    [Header("Popup Panel Settings")]
    [SerializeField] private GameObject popupPanel;
    [SerializeField] private Button closePopupButton;
    [SerializeField] private TextMeshProUGUI detailsText;

    [Header("Inactive State UI")]
    [SerializeField] private GameObject[] inactiveStateObjects; // 🟢 تبدیل شد به آرایه
    [SerializeField] private Button goToShopButton;

    [Header("Active State UI")]
    [SerializeField] private GameObject[] activeStateObjects; // 🟢 تبدیل شد به آرایه
    [SerializeField] private TextMeshProUGUI timerText;

    private bool isBoosterActive = false;

    void Start()
    {
        if (mainBoosterButton != null) mainBoosterButton.onClick.AddListener(OpenPopup);
        if (closePopupButton != null) closePopupButton.onClick.AddListener(ClosePopup);
        if (goToShopButton != null) goToShopButton.onClick.AddListener(OnGoToShopClicked);

        if (popupPanel != null) popupPanel.SetActive(false);
    }

    void Update()
    {
        CheckBoosterTimer();
    }

    private void CheckBoosterTimer()
    {
        if (!TetraServer.IsOnline || TetraServer.ClientFlexData == null) return;

        DateTime expiryTime = TetraServer.ClientFlexData["Booster"]["ExpiryTime"].asDatetimeDef(DateTime.MinValue);
        DateTime now = DateTime.UtcNow;

        if (expiryTime > now)
        {
            if (!isBoosterActive) SetBoosterState(true);

            TimeSpan remainingTime = expiryTime - now;
            int totalHours = (int)remainingTime.TotalHours;
            string formattedTime = $"{totalHours:D2}:{remainingTime.Minutes:D2}:{remainingTime.Seconds:D2}";

            UpdateTimerDisplay(formattedTime);

            float currentMultiplier = TetraServer.ClientFlexData["Booster"]["Multiplier"].asFloatDef(1.0f);
            if (detailsText != null)
            {
                // 🟢 متن کوتاه و جذاب برای حالت روشن
                detailsText.text = $"شتاب‌دهنده شما فعاله! الان داری تروفی‌های بیشتری با ضریب {currentMultiplier}x می‌گیری. 🏆";
            }
        }
        else
        {
            if (isBoosterActive) SetBoosterState(false);

            if (detailsText != null)
            {
                // 🟢 متن کوتاه و جذاب برای حالت خاموش
                detailsText.text = "شتاب‌دهنده فعالی نداری! برای دریافت تروفی‌های بیشتر، یه سر به فروشگاه بزن.";
            }
        }
    }

    public void SetBoosterState(bool isActive)
    {
        isBoosterActive = isActive;

        if (mainBoosterIcon != null)
        {
            mainBoosterIcon.sprite = isActive ? activeBoosterSprite : inactiveBoosterSprite;
        }

        if (popupPanel != null && popupPanel.activeSelf)
        {
            RefreshPopupUI();
        }
    }

    public void OpenPopup()
    {
        if (popupPanel == null) return;

        CheckBoosterTimer(); 
        RefreshPopupUI();
        popupPanel.SetActive(true);
    }

    private void RefreshPopupUI()
    {
        // 🟢 روشن/خاموش کردن آرایه‌ی آبجکت‌های حالت غیرفعال
        if (inactiveStateObjects != null)
        {
            foreach (var obj in inactiveStateObjects)
            {
                if (obj != null) obj.SetActive(!isBoosterActive);
            }
        }

        // 🟢 روشن/خاموش کردن آرایه‌ی آبجکت‌های حالت فعال
        if (activeStateObjects != null)
        {
            foreach (var obj in activeStateObjects)
            {
                if (obj != null) obj.SetActive(isBoosterActive);
            }
        }
    }

    private void ClosePopup()
    {
        if (popupPanel != null) popupPanel.SetActive(false);
    }

    private void OnGoToShopClicked()
    {
        ClosePopup();

        if (FooterMenu.Instance != null)
        {
            FooterMenu.Instance.OnShopClicked();
        }
    }

    public void UpdateTimerDisplay(string timeString)
    {
        if (timerText != null)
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