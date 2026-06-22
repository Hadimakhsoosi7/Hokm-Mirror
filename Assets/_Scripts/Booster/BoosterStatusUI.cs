using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using Tetra; // برای دسترسی به TetraServer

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

    [Header("Inactive State UI")]
    [SerializeField] private GameObject inactiveStateContainer;
    [SerializeField] private Button goToShopButton;

    [Header("Active State UI")]
    [SerializeField] private GameObject activeStateContainer;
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
        // بررسی مداوم وضعیت تایمر بوستر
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
        }
        else
        {
            if (isBoosterActive) SetBoosterState(false);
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

    private void OpenPopup()
    {
        if (popupPanel == null) return;

        RefreshPopupUI();
        popupPanel.SetActive(true);
    }

    private void RefreshPopupUI()
    {
        if (inactiveStateContainer != null) inactiveStateContainer.SetActive(!isBoosterActive);
        if (activeStateContainer != null) activeStateContainer.SetActive(isBoosterActive);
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