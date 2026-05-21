using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuickChatPanelUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private QuickChatDatabase chatDatabase;
    [SerializeField] private HokmGameSession gameSession;
    [SerializeField] private GameObject panelRoot; // 👈 رفرنس خود آبجکت پنل اصلی چت

    [Header("UI Box Container")]
    [SerializeField] private Transform contentContainer; // همون باکس خالی وسط تصویر
    [SerializeField] private QuickChatItemUI messagePrefab;

    [Header("Purchase Overlay (When Pack is Locked)")]
    [SerializeField] private GameObject purchaseOverlay; // یک پنل که روی محتوای وسط میاد
    [SerializeField] private TextMeshProUGUI purchaseDescText;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private Button buyButton;

    private string _currentSelectedPackId;

    /// <summary>
    /// این متد را به دکمه چت در گیم‌پلی بازی (مثلاً آیکون چت کنار صفحه) وصل کنید.
    /// </summary>
    public void OpenPanel()
    {
        // ۱. فعال کردن خود گیم‌ابجکت پنل از روی رفرنس
        if (panelRoot != null)
        {
            panelRoot.SetActive(true);

            // اگر از افکت‌های LeanTween استفاده می‌کنی، باید روی panelRoot اعمال بشن:
            /*
            panelRoot.transform.localScale = Vector3.one * 0.8f;
            LeanTween.scale(panelRoot, Vector3.one, 0.25f).setEase(LeanTweenType.easeOutBack);
            */
        }

        // ۲. لود کردن خودکار اولین تب به محض باز شدن
        if (chatDatabase != null && chatDatabase.packs.Length > 0)
        {
            string tabToOpen = string.IsNullOrEmpty(_currentSelectedPackId) ? chatDatabase.packs[0].packId : _currentSelectedPackId;
            OpenTab(tabToOpen);
        }
    }

    // این متد رو به دکمه‌های بالای صفحه (تب‌ها) وصل کن (On Click)
    // و تو بخش String، آیدی همون تب (مثلاً KalKal) رو بنویس
    public void OpenTab(string packId)
    {
        _currentSelectedPackId = packId;

        // پیدا کردن دیتا بیسِ این بسته
        QuickChatDatabase.ChatPack currentPack = GetPackById(packId);
        if (currentPack == null) return;

        // پاک کردن پیام‌های قبلیِ داخل باکس
        ClearContainer();

        // چک کردن اینکه آیا بسته برای بازیکن فعاله؟
        bool isActive = QuickChatManager.IsPackActive(currentPack.packId, currentPack.isPremium);

        if (isActive)
        {
            // مخفی کردن صفحه خرید
            purchaseOverlay.SetActive(false);

            // لود کردن پیام‌ها
            foreach (var msg in currentPack.messages)
            {
                QuickChatItemUI newItem = Instantiate(messagePrefab, contentContainer);
                newItem.Setup(msg.id, msg.text, gameSession, this);
            }
        }
        else
        {
            // نمایش صفحه خرید
            ShowPurchaseOverlay(currentPack);
        }
    }

    private void ShowPurchaseOverlay(QuickChatDatabase.ChatPack pack)
    {
        purchaseOverlay.SetActive(true);

        purchaseDescText.text = $"بسته «{pack.packName}» قفل است!\nبرای استفاده به مدت ۳۰ روز آن را خریداری کنید.";

        if (pack.costCoins > 0)
            priceText.text = $"{pack.costCoins} سکه";
        else if (pack.costCash > 0)
            priceText.text = $"{pack.costCash} اسکناس";

        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(() => OnBuyClicked(pack));
    }

    private void OnBuyClicked(QuickChatDatabase.ChatPack pack)
    {
        // غیرفعال کردن دکمه حین ریکوئست برای جلوگیری از کلیک اسپم
        buyButton.interactable = false;

        QuickChatManager.BuyChatPack(pack.packId,
            onSuccess: () =>
            {
                buyButton.interactable = true;
                Debug.Log($"[QuickChat] بسته {pack.packName} خریداری شد!");
                // رفرش کردن تب فعلی تا پیام‌ها نمایش داده بشن
                OpenTab(pack.packId);
            },
            onError: (errorMsg) =>
            {
                buyButton.interactable = true;
                Debug.LogError($"[QuickChat] Purchase Failed: {errorMsg}");
            }
        );
    }

    private void ClearContainer()
    {
        // حذف تمام فرزندهای (پیام‌های) داخل باکس
        foreach (Transform child in contentContainer)
        {
            Destroy(child.gameObject);
        }
    }

    private QuickChatDatabase.ChatPack GetPackById(string id)
    {
        foreach (var pack in chatDatabase.packs)
        {
            if (pack.packId == id) return pack;
        }
        return null;
    }

    // متد برای دکمه "برگشت"
    public void ClosePanel()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }
}