using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class SpecialOfferUI : MonoBehaviour
{
    private static bool hasShownThisSession;

    [Header("Panel")]
    [SerializeField] private GameObject offerPanel;
    [SerializeField] private Button closeButton;
    [SerializeField] private AnnouncementUI announcementUI;

    [Header("Offer Image")]
    [SerializeField] private Image offerImage;

    [Header("Texts")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private string panelTitle = "آفر ویژه";
    [SerializeField] private TextMeshProUGUI countdownText;

    [Header("Buy Button")]
    [SerializeField] private Button buyButton;
    [SerializeField] private TextMeshProUGUI buyButtonText;
    [SerializeField] private UnityEvent onBuyClicked;

    private Coroutine countdownCoroutine;
    private string defaultBuyButtonText;
    private bool isPurchaseInProgress;

    private IEnumerator Start()
    {
        if (offerPanel != null)
            offerPanel.SetActive(false);

        // Let every scene component finish Start first, especially AnnouncementUI.
        yield return null;

        if (hasShownThisSession || !SpecialOfferManager.CanPurchase)
            yield break;

        while (announcementUI != null && announcementUI.IsPanelVisible)
        {
            if (!IsOfferStillActive())
                yield break;

            yield return null;
        }

        if (!ValidateReferences())
            yield break;

        ApplyContent(SpecialOfferManager.CachedData);
        SetupButtons();

        hasShownThisSession = true;
        offerPanel.SetActive(true);
        countdownCoroutine = StartCoroutine(UpdateCountdown());
    }

    private bool ValidateReferences()
    {
        if (offerPanel != null && closeButton != null && offerImage != null &&
            countdownText != null && buyButton != null && buyButtonText != null)
        {
            return true;
        }

        Debug.LogError("[SpecialOfferUI] One or more Inspector references are not assigned.", this);
        return false;
    }

    private void ApplyContent(SpecialOfferData data)
    {
        offerImage.sprite = SpecialOfferManager.CachedSprite;

        if (titleText != null)
            titleText.text = panelTitle;

        defaultBuyButtonText = string.IsNullOrWhiteSpace(data.buttonText) ? "خرید" : data.buttonText;
        buyButtonText.text = defaultBuyButtonText;
        RefreshCountdown(data.endTimeUtc - SpecialOfferManager.ServerUtcNow);
    }

    private void SetupButtons()
    {
        AutoPanelAnimator animator = offerPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
        {
            animator.closeButton = closeButton;
        }
        else
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(ClosePanel);
        }

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(HandleBuyClicked);
    }

    private IEnumerator UpdateCountdown()
    {
        WaitForSecondsRealtime delay = new WaitForSecondsRealtime(1f);

        while (IsOfferStillActive())
        {
            if (offerPanel == null || !offerPanel.activeInHierarchy)
            {
                countdownCoroutine = null;
                yield break;
            }

            RefreshCountdown(SpecialOfferManager.CachedData.endTimeUtc - SpecialOfferManager.ServerUtcNow);
            yield return delay;
        }

        countdownCoroutine = null;
        ClosePanel();
    }

    private bool IsOfferStillActive()
    {
        SpecialOfferData data = SpecialOfferManager.CachedData;
        return data != null && data.isActive && data.endTimeUtc > SpecialOfferManager.ServerUtcNow;
    }

    private void RefreshCountdown(TimeSpan remaining)
    {
        if (countdownText == null)
            return;

        long totalMinutes = Math.Max(0L, (long)Math.Ceiling(remaining.TotalMinutes));
        long days = totalMinutes / (24L * 60L);
        long hours = totalMinutes % (24L * 60L) / 60L;
        long minutes = totalMinutes % 60L;

        countdownText.text = $"{days:00} روز  {hours:00} ساعت  {minutes:00} دقیقه";
    }

    private void HandleBuyClicked()
    {
        if (isPurchaseInProgress || !SpecialOfferManager.CanPurchase)
            return;

        string productId = SpecialOfferManager.ProductId;
        onBuyClicked?.Invoke();

        isPurchaseInProgress = true;
        buyButton.interactable = false;
        buyButtonText.text = "در حال اتصال...";

        ShopManager.PurchaseProduct(
            productId,
            string.Empty,
            HandlePurchaseCompleted);
    }

    private void HandlePurchaseCompleted(ShopManager.PurchaseResult result)
    {
        isPurchaseInProgress = false;

        if (result != null && result.success)
        {
            SpecialOfferManager.MarkPurchasedLocally();
            Debug.Log($"[SpecialOfferUI] Purchase completed: {SpecialOfferManager.ProductId}");
            ClosePanel();
            return;
        }

        if (buyButton != null)
            buyButton.interactable = SpecialOfferManager.CanPurchase;

        if (buyButtonText != null)
            buyButtonText.text = defaultBuyButtonText;

        string errorMessage = result != null ? result.errorMessage : "Unknown purchase error";
        Debug.LogError($"[SpecialOfferUI] Purchase failed: {errorMessage}", this);
    }

    public void ClosePanel()
    {
        if (offerPanel == null || !offerPanel.activeSelf)
            return;

        AutoPanelAnimator animator = offerPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
            animator.ClosePanel();
        else
            offerPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (countdownCoroutine != null)
            StopCoroutine(countdownCoroutine);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePanel);

        if (buyButton != null)
            buyButton.onClick.RemoveListener(HandleBuyClicked);
    }
}
