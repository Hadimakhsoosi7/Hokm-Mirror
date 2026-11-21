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

    [Header("Swipe Settings - Messages")]
    [SerializeField] private GameObject messagesSwipeArea;
    [Header("Swipe Settings - Stickers")]
    [SerializeField] private GameObject stickersSwipeArea;

    [SerializeField] private float swipeThreshold = 50f;
    [SerializeField] private float fastSwipeVelocity = 500f;
    private float _dragStartTime;
    private bool _isDragging = false;

    [Header("Pack Info - Messages")]
    [SerializeField] private GameObject messagesRemainingTimeContainer;
    [SerializeField] private TextMeshProUGUI messagesRemainingTimeText;

    [Header("Pack Info - Stickers")]
    [SerializeField] private GameObject stickersRemainingTimeContainer;
    [SerializeField] private TextMeshProUGUI stickersRemainingTimeText;

    [Header("Databases")]
    [SerializeField] private QuickChatDatabase chatDatabase;
    [SerializeField] private StickerDatabase stickerDatabase;

    [Header("References")]
    [SerializeField] private HokmGameSession gameSession;
    [SerializeField] private GameObject panelRoot;

    [Header("UI Box Container")]
    [SerializeField] private GameObject messagesScrollView;
    [SerializeField] private GameObject stickersScrollView;
    [SerializeField] private Transform messagesContentContainer;
    [SerializeField] private Transform stickersContentContainer;
    [SerializeField] private QuickChatItemUI messagePrefab;
    [SerializeField] private StickerItemUI stickerPrefab;

    [Header("Purchase Overlay - Messages")]
    [SerializeField] private GameObject messagesPurchaseOverlay;
    [SerializeField] private TextMeshProUGUI messagesPurchaseDescText;
    [SerializeField] private TextMeshProUGUI messagesPriceText;
    [SerializeField] private Button messagesBuyButton;
    [SerializeField] private Button messagesPremiumUnlockButton;

    [Header("Purchase Overlay - Stickers")]
    [SerializeField] private GameObject stickersPurchaseOverlay;
    [SerializeField] private TextMeshProUGUI stickersPurchaseDescText;
    [SerializeField] private TextMeshProUGUI stickersPriceText;
    [SerializeField] private Button stickersBuyButton;
    [SerializeField] private Button stickersPremiumUnlockButton;

    [Header("Notification - Messages")]
    [SerializeField] private CanvasGroup messagesNotificationGroup;
    [SerializeField] private TextMeshProUGUI messagesNotificationText;

    [Header("Notification - Stickers")]
    [SerializeField] private CanvasGroup stickersNotificationGroup;
    [SerializeField] private TextMeshProUGUI stickersNotificationText;

    private string _currentSelectedPackId;
    private MainCategory _currentCategory = MainCategory.Messages;
    private bool showingPaidPack;
    private double nextClockUpdate;

    private const string RECENT_TAB_ID = "RecentMessages";
    private const string PREFS_RECENT_MESSAGES_KEY = "Hokm_RecentQuickChats";
    private const string PREFS_RECENT_STICKERS_KEY = "Hokm_RecentStickers";

    private void Awake()
    {
        // 🟢 وصل کردن سوایپ دتکتور به هر دو قسمت
        if (messagesSwipeArea != null)
        {
            QuickChatSwipeDetector detector = messagesSwipeArea.GetComponent<QuickChatSwipeDetector>() ?? messagesSwipeArea.AddComponent<QuickChatSwipeDetector>();
            detector.mainUI = this;
        }

        if (stickersSwipeArea != null)
        {
            QuickChatSwipeDetector detector = stickersSwipeArea.GetComponent<QuickChatSwipeDetector>() ?? stickersSwipeArea.AddComponent<QuickChatSwipeDetector>();
            detector.mainUI = this;
        }
    }

    private void OnEnable() { QuickChatManager.OnPacksUpdated += HandlePacksUpdated; }
    private void OnDisable() { QuickChatManager.OnPacksUpdated -= HandlePacksUpdated; }

    private void Update()
    {
        if (!QuickChatManager.UsesServerSnapshot || panelRoot == null || !panelRoot.activeInHierarchy ||
            Time.realtimeSinceStartupAsDouble < nextClockUpdate)
            return;

        nextClockUpdate = Time.realtimeSinceStartupAsDouble + 1;
        if (!showingPaidPack) return;

        if (QuickChatManager.IsPackActive(_currentSelectedPackId, true))
            ShowRemainingTime(_currentSelectedPackId, true);
        else
            OpenTab(_currentSelectedPackId);
    }

    // Server pack state arrived: redraw the open tab (locked/unlocked may have changed).
    private void HandlePacksUpdated()
    {
        if (this == null || panelRoot == null || !panelRoot.activeInHierarchy) return;
        if (!string.IsNullOrEmpty(_currentSelectedPackId)) OpenTab(_currentSelectedPackId);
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

        if (messagesScrollView != null) messagesScrollView.SetActive(isMessages);
        if (stickersScrollView != null) stickersScrollView.SetActive(!isMessages);

        List<TabButton> activeTabsList = GetCurrentActiveTabList();
        if (activeTabsList != null && activeTabsList.Count > 0)
        {
            OpenTab(activeTabsList[0].packId);
        }
        else
        {
            ClearContainers();
        }
    }

    public void OpenTab(string packId)
    {
        _currentSelectedPackId = packId;
        showingPaidPack = false;
        UpdateTabVisuals(packId);
        ClearContainers();

        if (messagesRemainingTimeContainer != null) messagesRemainingTimeContainer.SetActive(false);
        if (stickersRemainingTimeContainer != null) stickersRemainingTimeContainer.SetActive(false);

        if (messagesPurchaseOverlay != null) messagesPurchaseOverlay.SetActive(false);
        if (stickersPurchaseOverlay != null) stickersPurchaseOverlay.SetActive(false);

        if (packId == RECENT_TAB_ID)
        {
            LoadRecentItems();
            return;
        }

        if (_currentCategory == MainCategory.Messages)
        {
            QuickChatDatabase.ChatPack currentPack = GetChatPackById(packId);
            if (currentPack == null) return;

            bool isActive = QuickChatManager.IsPackActive(currentPack.packId, currentPack.isPremium);

            if (isActive)
            {
                ShowRemainingTime(currentPack.packId, currentPack.isPremium);
                foreach (var msg in currentPack.messages)
                {
                    QuickChatItemUI newItem = Instantiate(messagePrefab, messagesContentContainer);
                    newItem.Setup(msg.id, msg.text, gameSession, this);
                }
            }
            else
            {
                ShowPurchaseOverlay(currentPack.packId, currentPack.packName, currentPack.costCoins, currentPack.costCash, currentPack.isPremium);
            }
        }
        else if (_currentCategory == MainCategory.Stickers)
        {
            // اول چک می‌کنیم آیا این آیدی مربوط به یک پک متحرک است؟
            StickerDatabase.StickerPack animPack = GetStickerPackById(packId);
            if (animPack != null)
            {
                bool isActive = QuickChatManager.IsPackActive(animPack.packId, animPack.isPremium);
                if (isActive)
                {
                    ShowRemainingTime(animPack.packId, animPack.isPremium);
                    foreach (var sticker in animPack.stickers)
                    {
                        StickerItemUI newItem = Instantiate(stickerPrefab, stickersContentContainer);
                        newItem.SetupAnimated(sticker.id, sticker.texture, gameSession, this); // 🟢 استفاده از متد جدید
                    }
                }
                else
                {
                    ShowPurchaseOverlay(animPack.packId, animPack.packName, animPack.costCoins, animPack.costCash, animPack.isPremium);
                }
                return; // کار تمام شد، خارج می‌شویم
            }

            // اگر متحرک نبود، در پک‌های ثابت می‌گردیم
            StickerDatabase.StaticStickerPack staticPack = GetStaticStickerPackById(packId);
            if (staticPack != null)
            {
                bool isActive = QuickChatManager.IsPackActive(staticPack.packId, staticPack.isPremium);
                if (isActive)
                {
                    ShowRemainingTime(staticPack.packId, staticPack.isPremium);
                    foreach (var sticker in staticPack.stickers)
                    {
                        // مختصات برش را از دیتابیس می‌گیریم
                        if (stickerDatabase.TryGetStaticStickerUV(sticker.id, out Rect uvRect))
                        {
                            StickerItemUI newItem = Instantiate(stickerPrefab, stickersContentContainer);
                            newItem.SetupStatic(sticker.id, stickerDatabase.staticStickersAtlas, uvRect, gameSession, this); // 🟢 استفاده از متد جدید
                        }
                    }
                }
                else
                {
                    ShowPurchaseOverlay(staticPack.packId, staticPack.packName, staticPack.costCoins, staticPack.costCash, staticPack.isPremium);
                }
            }
        }
    }

    public void HandleBeginDrag(PointerEventData eventData)
    {
        _isDragging = true;
        _dragStartTime = Time.time;
    }

    public void HandleDrag(PointerEventData eventData) { }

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

            if (dragDeltaX < -swipeThreshold || swipeVelocity < -fastSwipeVelocity) nextIndex = currentIndex - 1;
            else if (dragDeltaX > swipeThreshold || swipeVelocity > fastSwipeVelocity) nextIndex = currentIndex + 1;

            if (nextIndex >= 0 && nextIndex < currentList.Count && nextIndex != currentIndex)
            {
                OpenTab(currentList[nextIndex].packId);
            }
        }
    }

    private List<TabButton> GetCurrentActiveTabList() => _currentCategory == MainCategory.Messages ? messageTabButtons : stickerTabButtons;

    private int GetCurrentTabIndex(List<TabButton> currentList)
    {
        for (int i = 0; i < currentList.Count; i++)
        {
            if (currentList[i].packId == _currentSelectedPackId) return i;
        }
        return 0;
    }

    private void ShowRemainingTime(string packId, bool isPremium)
    {
        showingPaidPack = isPremium;
        // 🟢 انتخاب داینامیک تایمر بر اساس تب فعلی
        GameObject activeContainer = _currentCategory == MainCategory.Messages ? messagesRemainingTimeContainer : stickersRemainingTimeContainer;
        TextMeshProUGUI activeText = _currentCategory == MainCategory.Messages ? messagesRemainingTimeText : stickersRemainingTimeText;

        if (activeText == null) return;

        if (!isPremium)
        {
            if (activeContainer != null) activeContainer.SetActive(false);
            activeText.gameObject.SetActive(false);
            return;
        }

        if (activeContainer != null) activeContainer.SetActive(true);
        activeText.gameObject.SetActive(true);

        if (QuickChatManager.IsUserPremium())
        {
            activeText.text = "اشتراک طلایی";
            return;
        }

        activeText.text = QuickChatManager.GetRemainingTimeMinimal(packId);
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

    // 🟢 متد داینامیک نوتیفیکیشن
    private void ShowNotification(string message, bool isError)
    {
        CanvasGroup activeGroup = _currentCategory == MainCategory.Messages ? messagesNotificationGroup : stickersNotificationGroup;
        TextMeshProUGUI activeText = _currentCategory == MainCategory.Messages ? messagesNotificationText : stickersNotificationText;

        if (activeGroup == null || activeText == null) return;

        activeText.text = message;
        activeText.color = isError ? new Color(1f, 0.4f, 0.4f) : new Color(0.4f, 1f, 0.4f);

        LeanTween.cancel(activeGroup.gameObject);
        activeGroup.gameObject.SetActive(true);
        activeGroup.alpha = 0f;
        LeanTween.alphaCanvas(activeGroup, 1f, 0.2f);
        LeanTween.alphaCanvas(activeGroup, 0f, 0.3f).setDelay(3f).setOnComplete(() => activeGroup.gameObject.SetActive(false));
    }

    public void AddToRecent(int id)
    {
        string key = _currentCategory == MainCategory.Messages ? PREFS_RECENT_MESSAGES_KEY : PREFS_RECENT_STICKERS_KEY;

        int maxLimit = _currentCategory == MainCategory.Messages ? 15 : 12;

        string recentData = PlayerPrefs.GetString(key, "");
        List<string> ids = recentData.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();

        string idStr = id.ToString();
        if (ids.Contains(idStr)) ids.Remove(idStr);
        ids.Insert(0, idStr);

        while (ids.Count > maxLimit)
        {
            ids.RemoveAt(ids.Count - 1);
        }

        PlayerPrefs.SetString(key, string.Join(",", ids));
        PlayerPrefs.Save();
    }

    private void LoadRecentItems()
    {
        string key = _currentCategory == MainCategory.Messages ? PREFS_RECENT_MESSAGES_KEY : PREFS_RECENT_STICKERS_KEY;
        string recentData = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrEmpty(recentData)) return;

        string[] ids = recentData.Split(',');
        List<string> validIds = new List<string>();

        foreach (string idStr in ids)
        {
            if (int.TryParse(idStr, out int id))
            {
                if (_currentCategory == MainCategory.Messages)
                {
                    QuickChatDatabase.ChatPack pack = GetChatPackByMessageId(id);
                    if (pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium))
                    {
                        string text = GetMessageTextFromPack(pack, id);
                        QuickChatItemUI newItem = Instantiate(messagePrefab, messagesContentContainer);
                        newItem.Setup(id, text, gameSession, this);
                        validIds.Add(idStr);
                    }
                }
                else
                {
                    // 🟢 چک می‌کنیم که این استیکر ثابت است یا متحرک
                    if (stickerDatabase.IsStaticSticker(id))
                    {
                        StickerDatabase.StaticStickerPack pack = GetStaticStickerPackByStickerId(id);
                        if (pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium))
                        {
                            if (stickerDatabase.TryGetStaticStickerUV(id, out Rect uvRect))
                            {
                                StickerItemUI newItem = Instantiate(stickerPrefab, stickersContentContainer);
                                newItem.SetupStatic(id, stickerDatabase.staticStickersAtlas, uvRect, gameSession, this);
                                validIds.Add(idStr);
                            }
                        }
                    }
                    else
                    {
                        StickerDatabase.StickerPack pack = GetStickerPackByStickerId(id);
                        if (pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium))
                        {
                            Texture2D tex = GetStickerTextureFromPack(pack, id);
                            StickerItemUI newItem = Instantiate(stickerPrefab, stickersContentContainer);
                            newItem.SetupAnimated(id, tex, gameSession, this);
                            validIds.Add(idStr);
                        }
                    }
                }
            }
        }
        if (!QuickChatManager.UsesServerSnapshot)
        {
            PlayerPrefs.SetString(key, string.Join(",", validIds));
            PlayerPrefs.Save();
        }
    }

    // 🟢 متد داینامیک Purchase Overlay
    private void ShowPurchaseOverlay(string packId, string packName, int costCoins, int costCash, bool isPremium)
    {
        GameObject overlay = _currentCategory == MainCategory.Messages ? messagesPurchaseOverlay : stickersPurchaseOverlay;
        TextMeshProUGUI desc = _currentCategory == MainCategory.Messages ? messagesPurchaseDescText : stickersPurchaseDescText;
        TextMeshProUGUI price = _currentCategory == MainCategory.Messages ? messagesPriceText : stickersPriceText;
        Button buyBtn = _currentCategory == MainCategory.Messages ? messagesBuyButton : stickersBuyButton;
        Button premBtn = _currentCategory == MainCategory.Messages ? messagesPremiumUnlockButton : stickersPremiumUnlockButton;

        if (overlay == null) return;

        overlay.SetActive(true);
        if (desc != null) desc.text = QuickChatManager.IsLoaded
            ? $"فعال‌سازی یک‌ماههٔ بستهٔ {packName}"
            : QuickChatManager.IsLoading ? "در حال دریافت وضعیت پک‌ها…" : "وضعیت پک‌ها دریافت نشد. دوباره وارد بازی شوید.";
        if (price != null)
        {
            if (costCoins > 0) price.text = $"{costCoins} سکه";
            else if (costCash > 0) price.text = $"{costCash} اسکناس";
        }

        if (buyBtn != null)
        {
            buyBtn.interactable = QuickChatManager.IsLoaded && !QuickChatManager.IsPurchasePending(packId);
            buyBtn.onClick.RemoveAllListeners();
            buyBtn.onClick.AddListener(() => OnBuyClicked(packId, packName, buyBtn));
        }

        if (premBtn != null)
        {
            premBtn.onClick.RemoveAllListeners();
            premBtn.onClick.AddListener(() => OnPremiumUnlockClicked(packId, isPremium));
        }
    }

    private void OnBuyClicked(string packId, string packName, Button clickedButton)
    {
        clickedButton.interactable = false;
        QuickChatManager.BuyChatPack(packId,
            onSuccess: () =>
            {
                clickedButton.interactable = true;
                ShowNotification($"بسته {packName} با موفقیت فعال شد!", isError: false);
                OpenTab(packId);
            },
            onError: (errorMsg) =>
            {
                clickedButton.interactable = true;
                ShowNotification(errorMsg, isError: true);
            }
        );
    }

    private void OnPremiumUnlockClicked(string packId, bool isPremium)
    {
        if (QuickChatManager.IsUserPremium())
        {
            ShowNotification("بسته با موفقیت از طریق اشتراک طلایی فعال شد!", isError: false);
            OpenTab(packId);
        }
        else
        {
            ShowNotification("شما اشتراک طلایی ندارید!", isError: true);
        }
    }

    private void ClearContainers()
    {
        if (messagesContentContainer != null)
            foreach (Transform child in messagesContentContainer) Destroy(child.gameObject);

        if (stickersContentContainer != null)
            foreach (Transform child in stickersContentContainer) Destroy(child.gameObject);
    }

    private QuickChatDatabase.ChatPack GetChatPackById(string id) { foreach (var p in chatDatabase.packs) if (p.packId == id) return p; return null; }
    private StickerDatabase.StickerPack GetStickerPackById(string id) { foreach (var p in stickerDatabase.packs) if (p.packId == id) return p; return null; }

    private QuickChatDatabase.ChatPack GetChatPackByMessageId(int msgId) { foreach (var p in chatDatabase.packs) foreach (var m in p.messages) if (m.id == msgId) return p; return null; }
    private StickerDatabase.StickerPack GetStickerPackByStickerId(int sId) { foreach (var p in stickerDatabase.packs) foreach (var s in p.stickers) if (s.id == sId) return p; return null; }

    private string GetMessageTextFromPack(QuickChatDatabase.ChatPack pack, int msgId) { foreach (var m in pack.messages) if (m.id == msgId) return m.text; return ""; }
    private Texture2D GetStickerTextureFromPack(StickerDatabase.StickerPack pack, int sId) { foreach (var s in pack.stickers) if (s.id == sId) return s.texture; return null; }
    private StickerDatabase.StaticStickerPack GetStaticStickerPackById(string id) { foreach (var p in stickerDatabase.staticPacks) if (p.packId == id) return p; return null; }
    private StickerDatabase.StaticStickerPack GetStaticStickerPackByStickerId(int sId) { foreach (var p in stickerDatabase.staticPacks) foreach (var s in p.stickers) if (s.id == sId) return p; return null; }
    internal bool CanSendItem(int id, bool isSticker)
    {
        if (!QuickChatManager.UsesServerSnapshot) return true;
        if (!isSticker)
        {
            var pack = GetChatPackByMessageId(id);
            return pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium);
        }

        if (stickerDatabase.IsStaticSticker(id))
        {
            var pack = GetStaticStickerPackByStickerId(id);
            return pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium);
        }

        var animatedPack = GetStickerPackByStickerId(id);
        return animatedPack != null && QuickChatManager.IsPackActive(animatedPack.packId, animatedPack.isPremium);
    }

    public void ClosePanel()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }
}

public class QuickChatSwipeDetector : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public QuickChatPanelUI mainUI;
    public void OnBeginDrag(PointerEventData eventData) { if (mainUI != null) mainUI.HandleBeginDrag(eventData); }
    public void OnDrag(PointerEventData eventData) { if (mainUI != null) mainUI.HandleDrag(eventData); }
    public void OnEndDrag(PointerEventData eventData) { if (mainUI != null) mainUI.HandleEndDrag(eventData); }
}
