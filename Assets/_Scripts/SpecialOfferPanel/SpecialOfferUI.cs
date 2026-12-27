using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class SpecialOfferUI : MonoBehaviour
{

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
    private static bool hasShownThisSession;
    public bool IsPanelVisible => offerPanel != null && offerPanel.activeInHierarchy;
    // True until the first startup decision (shown, no offer, or timed out). Other startup popups wait for it.
    public bool IsLoadingPanel { get; private set; }
    public bool IsStartupResolved { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        hasShownThisSession = false;
    }

    private IEnumerator Start()
    {
        if (offerPanel != null)
            offerPanel.SetActive(false);

        // Scene changes must not restart the startup offer sequence.
        if (hasShownThisSession) { IsStartupResolved = true; yield break; }

        IsLoadingPanel = true;

        // Let every scene component finish Start first, especially AnnouncementUI.
        yield return null;

        yield return RunCampaigns();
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

    private IEnumerator RunCampaigns()
    {
        string shownWindow = null;
        var refreshDelay = new WaitForSecondsRealtime(30f);
        while (true)
        {
            while (isPurchaseInProgress) yield return null;
            // Prevent purchasing the previous banner while a replacement
            // campaign is being selected/downloaded asynchronously.
            if (buyButton != null) buyButton.interactable = false;
            bool loaded = false;
            SpecialOfferManager.PreloadSpecialOffer(this, () => loaded = true);
            // Allow config requests and the complete 60-second image budget.
            float deadline = Time.realtimeSinceStartup + 90f;
            while (!loaded && Time.realtimeSinceStartup < deadline) yield return null;
            while (announcementUI != null &&
                   (!announcementUI.IsStartupResolved || announcementUI.IsPanelVisible))
                yield return null;
            IsStartupResolved = true;
            if (!loaded)
            {
                SpecialOfferManager.CancelPendingCampaignPreload();
                if (buyButton != null) buyButton.interactable = SpecialOfferManager.CanPurchase;
                GameLog.LogWarning("[SpecialOffersV2] Refresh timed out; will retry.");
                IsLoadingPanel = false;
                yield return refreshDelay;
                continue;
            }
            if (!SpecialOfferManager.CanPurchase)
            {
                ClosePanel();
                IsLoadingPanel = false;
                yield return refreshDelay;
                continue;
            }

            var data = SpecialOfferManager.CachedData;
            string window = data.offerId + ":" + data.startTimeUtc.Ticks;
            if (!hasShownThisSession && window != shownWindow)
            {
                if (!hasShownThisSession && SpecialOfferManager.CanPurchase && ValidateReferences())
                {
                    if (countdownCoroutine != null) StopCoroutine(countdownCoroutine);
                    ApplyContent(data);
                    SetupButtons();
                    buyButton.interactable = true;
                    offerPanel.SetActive(true);
                    offerActionRecorded = false;
                    shownOfferId = AnalyticsManager.CatalogOffer(data.offerId);
                    AnalyticsManager.Track("offer_shown", new { schema_v = 2, origin = "menu", offer_type = "special", offer_id = shownOfferId });
                    hasShownThisSession = true;
                    GameLog.Log("[SpecialOffersV2] Showing " + data.offerId + "; activeInHierarchy=" + offerPanel.activeInHierarchy);
                    countdownCoroutine = StartCoroutine(UpdateCountdown());
                    shownWindow = window;
                }
            }
            else if (offerPanel != null && offerPanel.activeInHierarchy)
            {
                // Remote text/image edits update the open panel without reopening
                // a panel the player dismissed during this game session.
                ApplyContent(data);
                if (buyButton != null) buyButton.interactable = true;
            }
            IsLoadingPanel = false;
            yield return refreshDelay;
        }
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
            closeButton.onClick.RemoveListener(ReportClose);
            closeButton.onClick.AddListener(ReportClose);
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
        // Recheck current entitlement while visible too: the pass may have
        // been purchased elsewhere after this banner was selected.
        return SpecialOfferManager.CanPurchase;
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
        string offerId = SpecialOfferManager.OfferId;
        onBuyClicked?.Invoke();
        offerActionRecorded = true;
        AnalyticsManager.Track("popup_action", new { schema_v = 2, panel = "offer", action = "buy",
            offer_type = "special", offer_id = AnalyticsManager.CatalogOffer(offerId) });

        isPurchaseInProgress = true;
        buyButton.interactable = false;
        buyButtonText.text = "در حال اتصال...";

        ShopManager.PurchaseProduct(
            productId,
            offerId,
            result => HandlePurchaseCompleted(result, offerId));
    }

    private void HandlePurchaseCompleted(ShopManager.PurchaseResult result, string offerId)
    {
        isPurchaseInProgress = false;

        if (result != null && result.success)
        {
            SpecialOfferManager.MarkPurchasedLocally(offerId);
            GameLog.Log($"[SpecialOfferUI] Purchase completed: {result.productId}, offer: {offerId}");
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

    private string shownOfferId;
    private bool offerActionRecorded;
    private void ReportClose()
    {
        if (!offerActionRecorded)
        {
            offerActionRecorded = true;
            var current = SpecialOfferManager.CachedData;
            bool expired = current != null && current.endTimeUtc <= SpecialOfferManager.ServerUtcNow;
            AnalyticsManager.Track("popup_action", new { schema_v = 2, panel = "offer", action = expired ? "expire" : "dismiss",
                offer_type = "special", offer_id = shownOfferId });
        }
    }

    public void ClosePanel()
    {
        if (offerPanel == null || !offerPanel.activeSelf) return;
        ReportClose();
        AutoPanelAnimator animator = offerPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
            animator.ClosePanel();
        else
            offerPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(ReportClose);
        SpecialOfferManager.CancelPendingCampaignPreload();
        if (countdownCoroutine != null)
            StopCoroutine(countdownCoroutine);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePanel);

        if (buyButton != null)
            buyButton.onClick.RemoveListener(HandleBuyClicked);
    }
}
