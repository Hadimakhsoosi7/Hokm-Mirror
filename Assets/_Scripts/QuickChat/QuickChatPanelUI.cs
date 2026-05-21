using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Linq;

public class QuickChatPanelUI : MonoBehaviour
{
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

    [Header("Notification (Toast)")]
    [SerializeField] private CanvasGroup notificationGroup;
    [SerializeField] private TextMeshProUGUI notificationText;

    private string _currentSelectedPackId;
    private const string RECENT_TAB_ID = "RecentMessages"; // آیدی تب پیام‌های اخیر
    private const string PREFS_RECENT_KEY = "Hokm_RecentQuickChats"; // کلید ذخیره‌سازی در گوشی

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
        ClearContainer();

        // 🟢 هندل کردن تب ویژه: پیام‌های اخیر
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

    // ─── سیستم نوتیفیکیشن (Toast) ──────────────────────────────────
    private void ShowNotification(string message, bool isError)
    {
        if (notificationGroup == null || notificationText == null) return;

        notificationText.text = message;
        // مثلاً قرمز برای ارور و سبز برای موفقیت (رنگ‌ها رو می‌تونی تو ادیتور هم دیفالت بدی)
        notificationText.color = isError ? new Color(1f, 0.4f, 0.4f) : new Color(0.4f, 1f, 0.4f);

        LeanTween.cancel(notificationGroup.gameObject);

        notificationGroup.gameObject.SetActive(true);
        notificationGroup.alpha = 0f;

        // ظاهر شدن
        LeanTween.alphaCanvas(notificationGroup, 1f, 0.2f);

        // محو شدن بعد از ۳ ثانیه
        LeanTween.alphaCanvas(notificationGroup, 0f, 0.3f)
            .setDelay(3f)
            .setOnComplete(() => notificationGroup.gameObject.SetActive(false));
    }

    // ─── سیستم پیام‌های اخیر ────────────────────────────────────────
    public void AddToRecent(int msgId)
    {
        string recentData = PlayerPrefs.GetString(PREFS_RECENT_KEY, "");
        List<string> ids = recentData.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();

        string idStr = msgId.ToString();
        if (ids.Contains(idStr)) ids.Remove(idStr); // اگه بود حذفش کن بیاد اول لیست
        ids.Insert(0, idStr); // اضافه کردن به بالای لیست

        if (ids.Count > 15) ids.RemoveAt(ids.Count - 1); // نگه‌داشتن فقط ۱۵ تای آخر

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

                // چک می‌کنیم بسته وجود داشته باشه و اگر پولی بود، هنوز اعتبار داشته باشه
                if (pack != null && QuickChatManager.IsPackActive(pack.packId, pack.isPremium))
                {
                    string text = GetMessageTextFromPack(pack, msgId);
                    QuickChatItemUI newItem = Instantiate(messagePrefab, contentContainer);
                    newItem.Setup(msgId, text, gameSession, this);

                    validIds.Add(idStr); // این پیام معتبره، نگهش دار
                }
            }
        }

        // آپدیت لیست در گوشی: پیام‌هایی که بسته‌شون منقضی شده بودن کلاً از لیست گوشی پاک می‌شن
        PlayerPrefs.SetString(PREFS_RECENT_KEY, string.Join(",", validIds));
        PlayerPrefs.Save();
    }

    // ─── متدهای کمکی ────────────────────────────────────────────────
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
                ShowNotification(errorMsg, isError: true); // نمایش ارور توست (مثل اسکناس ناکافی)
            }
        );
    }

    private void ShowPurchaseOverlay(QuickChatDatabase.ChatPack pack)
    {
        purchaseOverlay.SetActive(true);
        purchaseDescText.text = $"بسته «{pack.packName}» قفل است!\nبرای استفاده به مدت ۳۰ روز آن را خریداری کنید.";

        if (pack.costCoins > 0) priceText.text = $"{pack.costCoins} سکه";
        else if (pack.costCash > 0) priceText.text = $"{pack.costCash} اسکناس";

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(() => OnBuyClicked(pack));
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