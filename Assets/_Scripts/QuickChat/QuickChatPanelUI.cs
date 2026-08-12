using System;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuickChatPanelUI : MonoBehaviour
{
    [System.Serializable]
    public class TabButton
    {
        public string packId;
        public GameObject darkOverlay;
    }

    [Header("Tabs Configuration")]
    [SerializeField] private List<TabButton> tabButtons;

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
    private const string RECENT_TAB_ID = "RecentMessages";
    private const string PREFS_RECENT_KEY = "Hokm_RecentQuickChats";

    public void OpenPanel()
    {
        if (panelRoot != null) panelRoot.SetActive(true);

        if (chatDatabase != null && chatDatabase.packs.Length > 0)
        {
            string tabToOpen = string.IsNullOrEmpty(_currentSelectedPackId) ? chatDatabase.packs[0].packId : _currentSelectedPackId;
            OpenTab(tabToOpen);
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

            foreach (var msg in currentPack.messages)
            {
                QuickChatItemUI newItem = Instantiate(messagePrefab, contentContainer);
                newItem.Setup(msg.id, msg.text, gameSession, this);
            }
        }
        else
        {
            ShowPurchaseOverlay(currentPack);
        }
    }

    private void ShowRemainingTime(QuickChatDatabase.ChatPack pack)
    {
        if (remainingTimeText == null) return;

        // اگر بسته رایگان باشه، کلاً کانتینر و متن رو مخفی می‌کنیم
        if (!pack.isPremium)
        {
            if (remainingTimeContainer != null) remainingTimeContainer.SetActive(false);
            remainingTimeText.gameObject.SetActive(false);
            return;
        }

        // فعال کردن کانتینر و متن
        if (remainingTimeContainer != null) remainingTimeContainer.SetActive(true);
        remainingTimeText.gameObject.SetActive(true);

        // اگر کاربر اشتراک طلایی داره، یه متن کوتاه مثل VIP نشون می‌دیم
        if (QuickChatManager.IsUserPremium())
        {
            remainingTimeText.text = "VIP";
            return;
        }

        // گرفتن زمان به شکل مینیمال و نمایش اون
        remainingTimeText.text = QuickChatManager.GetRemainingTimeMinimal(pack.packId);
    }

    private void UpdateTabVisuals(string activePackId)
    {
        if (tabButtons == null) return;

        foreach (var tab in tabButtons)
        {
            if (tab.darkOverlay != null)
            {
                bool isSelected = (tab.packId == activePackId);
                tab.darkOverlay.SetActive(!isSelected);
            }
        }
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
                    QuickChatItemUI newItem = Instantiate(messagePrefab, contentContainer);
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