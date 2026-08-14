using System;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class QuickChatPanelUI : MonoBehaviour
{
    public enum MainCategory { Messages, Stickers }

    [System.Serializable]
    public class TabButton
    {
        public string packId;
        public GameObject darkOverlay;
    }

    [Header("Main Categories Configuration")]
    [SerializeField] private GameObject messagesDarkOverlay;
    [SerializeField] private GameObject stickersDarkOverlay;
    [SerializeField] private GameObject messagesSubTabsContainer;
    [SerializeField] private GameObject stickersSubTabsContainer;

    [Header("Tabs Configuration")]
    [SerializeField] private List<TabButton> messageTabButtons;
    [SerializeField] private List<TabButton> stickerTabButtons;

    [Header("Swipe Settings")]
    [SerializeField] private GameObject swipeArea; // رفرنس به گیم‌آبجکتی که Image دارد
    [SerializeField] private float swipeThreshold = 50f;
    [SerializeField] private float fastSwipeVelocity = 500f;
    private float _dragStartTime;
    private bool _isDragging = false;

    [Header("Pack Info")]
    [SerializeField] private GameObject remainingTimeContainer;
    [SerializeField] private TextMeshProUGUI remainingTimeText;

    [Header("References")]
    [SerializeField] private QuickChatDatabase chatDatabase;
    [SerializeField] private HokmGameSession gameSession;
    [SerializeField] private GameObject panelRoot;

    [Header("UI Box Container")]
    [SerializeField] private Transform contentContainer;
    [SerializeField] private QuickChatItemUI messagePrefab;
    [SerializeField] private QuickChatItemUI stickerPrefab;

    [Header("Purchase Overlay")]
    [SerializeField] private GameObject purchaseOverlay;
    [SerializeField] private TextMeshProUGUI purchaseDescText;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private Button buyButton;
    [SerializeField] private Button premiumUnlockButton;

    [Header("Notification (Toast)")]
    [SerializeField] private CanvasGroup notificationGroup;
    [SerializeField] private TextMeshProUGUI notificationText;

    private string _currentSelectedPackId;
    private MainCategory _currentCategory = MainCategory.Messages;

    private const string RECENT_TAB_ID = "RecentMessages";
    private const string PREFS_RECENT_KEY = "Hokm_RecentQuickChats";

    private void Awake()
    {
        // به صورت خودکار سیستم تشخیص سوایپ را به آبجکتی که مشخص کرده‌اید متصل می‌کنیم
        if (swipeArea != null)
        {
            QuickChatSwipeDetector detector = swipeArea.GetComponent<QuickChatSwipeDetector>();
            if (detector == null)
            {
                detector = swipeArea.AddComponent<QuickChatSwipeDetector>();
            }
            detector.mainUI = this;
        }
        else
        {
            Debug.LogWarning("Swipe Area is not assigned in QuickChatPanelUI!");
        }
    }

    public void OpenPanel()
    {
        if (panelRoot != null) panelRoot.SetActive(true);
        SetMainCategory((int)MainCategory.Messages);
    }

    public void SetMainCategory(int categoryIndex)
    {
        _currentCategory = (MainCategory)categoryIndex;
        bool isMessages = _currentCategory == MainCategory.Messages;

        if (messagesDarkOverlay != null) messagesDarkOverlay.SetActive(!isMessages);
        if (stickersDarkOverlay != null) stickersDarkOverlay.SetActive(isMessages);

        if (messagesSubTabsContainer != null) messagesSubTabsContainer.SetActive(isMessages);
        if (stickersSubTabsContainer != null) stickersSubTabsContainer.SetActive(!isMessages);

        List<TabButton> activeTabsList = GetCurrentActiveTabList();
        if (activeTabsList != null && activeTabsList.Count > 0)
        {
            OpenTab(activeTabsList[0].packId);
        }
        else
        {
            ClearContainer();
        }
    }

    public void OpenTab(string packId)
    {
        _currentSelectedPackId = packId;
        UpdateTabVisuals(packId);
        ClearContainer();

        if (remainingTimeContainer != null) remainingTimeContainer.SetActive(false);

        if (packId == RECENT_TAB_ID)
        {
            purchaseOverlay.SetActive(false);
            LoadRecentMessages();
            return;
        }

        QuickChatDatabase.ChatPack currentPack = GetPackById(packId);
        if (currentPack == null) return;

        bool isActive = QuickChatManager.IsPackActive(currentPack.packId, currentPack.isPremium);

        if (isActive)
        {
            purchaseOverlay.SetActive(false);
            ShowRemainingTime(currentPack);

            QuickChatItemUI prefabToUse = (_currentCategory == MainCategory.Stickers && stickerPrefab != null)
                                          ? stickerPrefab : messagePrefab;

            foreach (var msg in currentPack.messages)
            {
                QuickChatItemUI newItem = Instantiate(prefabToUse, contentContainer);
                newItem.Setup(msg.id, msg.text, gameSession, this);
            }
        }
        else
        {
            ShowPurchaseOverlay(currentPack);
        }
    }

    // ==========================================
    // بخش متدهای سوایپ که توسط کلاس واسطه صدا زده می‌شوند
    // ==========================================

    public void HandleBeginDrag(PointerEventData eventData)
    {
        _isDragging = true;
        _dragStartTime = Time.time;
    }

    public void HandleDrag(PointerEventData eventData)
    {
        // درگ در حال انجام است
    }

    public void HandleEndDrag(PointerEventData eventData)
    {
        if (!_isDragging) return;
        _isDragging = false;

        float dragDeltaX = eventData.position.x - eventData.pressPosition.x;
        float dragDuration = Time.time - _dragStartTime;
        float swipeVelocity = dragDeltaX / dragDuration;

        if (Mathf.Abs(dragDeltaX) > swipeThreshold || Mathf.Abs(swipeVelocity) > fastSwipeVelocity)
        {
            List<TabButton> currentList = GetCurrentActiveTabList();
            if (currentList == null || currentList.Count == 0) return;

            int currentIndex = GetCurrentTabIndex(currentList);
            int nextIndex = currentIndex;

            if (dragDeltaX < -swipeThreshold || swipeVelocity < -fastSwipeVelocity)
            {
                nextIndex = currentIndex - 1;
            }
            else if (dragDeltaX > swipeThreshold || swipeVelocity > fastSwipeVelocity)
            {
                nextIndex = currentIndex + 1;
            }

            if (nextIndex >= 0 && nextIndex < currentList.Count && nextIndex != currentIndex)
            {
                OpenTab(currentList[nextIndex].packId);
            }
        }
    }

    private List<TabButton> GetCurrentActiveTabList()
    {
        return _currentCategory == MainCategory.Messages ? messageTabButtons : stickerTabButtons;
    }

    private int GetCurrentTabIndex(List<TabButton> currentList)
    {
        for (int i = 0; i < currentList.Count; i++)
        {
            if (currentList[i].packId == _currentSelectedPackId)
                return i;
        }
        return 0;
    }

    // ==========================================

    private void ShowRemainingTime(QuickChatDatabase.ChatPack pack)
    {
        if (remainingTimeText == null) return;
        if (!pack.isPremium)
        {
            if (remainingTimeContainer != null) remainingTimeContainer.SetActive(false);
            remainingTimeText.gameObject.SetActive(false);
            return;
        }
        if (remainingTimeContainer != null) remainingTimeContainer.SetActive(true);
        remainingTimeText.gameObject.SetActive(true);

        if (QuickChatManager.IsUserPremium())
        {
            remainingTimeText.text = "VIP";
            return;
        }
        remainingTimeText.text = QuickChatManager.GetRemainingTimeMinimal(pack.packId);
    }

    private void UpdateTabVisuals(string activePackId)
    {
        if (messageTabButtons != null)
            foreach (var tab in messageTabButtons)
                if (tab.darkOverlay != null) tab.darkOverlay.SetActive(tab.packId != activePackId);

        if (stickerTabButtons != null)
            foreach (var tab in stickerTabButtons)
                if (tab.darkOverlay != null) tab.darkOverlay.SetActive(tab.packId != activePackId);
    }

    private void ShowNotification(string message, bool isError)
    {
        if (notificationGroup == null || notificationText == null) return;
        notificationText.text = message;
        notificationText.color = isError ? new Color(1f, 0.4f, 0.4f) : new Color(0.4f, 1f, 0.4f);
        LeanTween.cancel(notificationGroup.gameObject);
        notificationGroup.gameObject.SetActive(true);
        notificationGroup.alpha = 0f;
        LeanTween.alphaCanvas(notificationGroup, 1f, 0.2f);
        LeanTween.alphaCanvas(notificationGroup, 0f, 0.3f)
            .setDelay(3f)
            .setOnComplete(() => notificationGroup.gameObject.SetActive(false));
    }

    public void AddToRecent(int msgId)
    {
        string recentData = PlayerPrefs.GetString(PREFS_RECENT_KEY, "");
        List<string> ids = recentData.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
        string idStr = msgId.ToString();
        if (ids.Contains(idStr)) ids.Remove(idStr);
        ids.Insert(0, idStr);
        if (ids.Count > 15) ids.RemoveAt(ids.Count - 1);
        PlayerPrefs.SetString(PREFS_RECENT_KEY, string.Join(",", ids));
        PlayerPrefs.Save();
    }

    private void LoadRecentMessages()
    {
        string recentData = PlayerPrefs.GetString(PREFS_RECENT_KEY, "");
        if (string.IsNullOrEmpty(recentData)) return;
        string[] ids = recentData.Split(',');
        List<string> validIds = new List<string>();

        foreach (string idStr in ids)
        {
            if (int.TryParse(idStr, out int msgId))
            {
                QuickChatDatabase.ChatPack pack = GetPackByMessageId(msgId);
                if (pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium))
                {
                    string text = GetMessageTextFromPack(pack, msgId);
                    QuickChatItemUI prefabToUse = (_currentCategory == MainCategory.Stickers && stickerPrefab != null)
                                                  ? stickerPrefab : messagePrefab;
                    QuickChatItemUI newItem = Instantiate(prefabToUse, contentContainer);
                    newItem.Setup(msgId, text, gameSession, this);
                    validIds.Add(idStr);
                }
            }
        }
        PlayerPrefs.SetString(PREFS_RECENT_KEY, string.Join(",", validIds));
        PlayerPrefs.Save();
    }

    private void OnBuyClicked(QuickChatDatabase.ChatPack pack)
    {
        buyButton.interactable = false;
        QuickChatManager.BuyChatPack(pack.packId,
            onSuccess: () =>
            {
                buyButton.interactable = true;
                ShowNotification($"بسته {pack.packName} با موفقیت فعال شد!", isError: false);
                OpenTab(pack.packId);
            },
            onError: (errorMsg) =>
            {
                buyButton.interactable = true;
                ShowNotification(errorMsg, isError: true);
            }
        );
    }

    private void OnPremiumUnlockClicked(QuickChatDatabase.ChatPack pack)
    {
        if (QuickChatManager.IsUserPremium())
        {
            ShowNotification("بسته با موفقیت از طریق اشتراک طلایی فعال شد!", isError: false);
            OpenTab(pack.packId);
        }
        else
        {
            ShowNotification("شما اشتراک طلایی ندارید!", isError: true);
        }
    }

    private void ShowPurchaseOverlay(QuickChatDatabase.ChatPack pack)
    {
        purchaseOverlay.SetActive(true);
        purchaseDescText.text = "فعال سازی 1 ماهه بسته پیام:";
        if (pack.costCoins > 0) priceText.text = $"{pack.costCoins} سکه";
        else if (pack.costCash > 0) priceText.text = $"{pack.costCash} اسکناس";

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(() => OnBuyClicked(pack));

        if (premiumUnlockButton != null)
        {
            premiumUnlockButton.onClick.RemoveAllListeners();
            premiumUnlockButton.onClick.AddListener(() => OnPremiumUnlockClicked(pack));
        }
    }

    private void ClearContainer()
    {
        foreach (Transform child in contentContainer) Destroy(child.gameObject);
    }

    private QuickChatDatabase.ChatPack GetPackById(string id)
    {
        foreach (var pack in chatDatabase.packs) if (pack.packId == id) return pack;
        return null;
    }

    private QuickChatDatabase.ChatPack GetPackByMessageId(int msgId)
    {
        foreach (var pack in chatDatabase.packs)
            foreach (var msg in pack.messages)
                if (msg.id == msgId) return pack;
        return null;
    }

    private string GetMessageTextFromPack(QuickChatDatabase.ChatPack pack, int msgId)
    {
        foreach (var msg in pack.messages) if (msg.id == msgId) return msg.text;
        return "";
    }

    public void ClosePanel()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }
}

/// <summary>
/// کلاس واسطه برای دریافت رویدادهای لمسی از گیم‌آبجکتی که Image دارد
/// این کلاس نیازی به اتصال دستی ندارد و توسط اسکریپت بالا متصل می‌شود
/// </summary>
public class QuickChatSwipeDetector : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public QuickChatPanelUI mainUI;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (mainUI != null) mainUI.HandleBeginDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (mainUI != null) mainUI.HandleDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (mainUI != null) mainUI.HandleEndDrag(eventData);
    }
}