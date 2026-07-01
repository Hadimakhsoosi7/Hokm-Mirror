using System;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MessageContextMenuUI : MonoBehaviour
{
    public static MessageContextMenuUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject popupPanel; // کل پنل پاپ‌آپ (شامل بک‌گراند و منو)
    [SerializeField] private Button closeBackgroundButton;

    // ---> این خط جدید اضافه شد <---
    [SerializeField] private RectTransform menuWindow; // این فقط همون پنجره کوچیکِ حاوی دکمه‌هاست

    [Header("Popup Elements")]
    [SerializeField] private TextMeshProUGUI usernameTitleText;
    [SerializeField] private Button viewProfileButton;
    [SerializeField] private Button reportButton;

    private TetraServer.ChatRoom.Message currentMessage;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        popupPanel.SetActive(false);

        if (closeBackgroundButton != null) closeBackgroundButton.onClick.AddListener(CloseMenu);
        if (viewProfileButton != null) viewProfileButton.onClick.AddListener(OnViewProfileClicked);
        if (reportButton != null) reportButton.onClick.AddListener(OnReportClicked);
    }

    // ---> ورودی دوم (targetRect) اضافه شد <---
    public void OpenMenu(TetraServer.ChatRoom.Message msg, RectTransform targetRect)
    {
        if (msg == null || msg.User == null) return;

        currentMessage = msg;

        if (usernameTitleText != null)
            usernameTitleText.text = msg.User.Nickname ?? "کاربر ناشناس";

        // انتقال پنجره منو به موقعیت پیامی که روش کلیک شده
        if (menuWindow != null && targetRect != null)
        {
            // منو رو می‌بریم دقیقاً روی موقعیت پیام
            menuWindow.position = targetRect.position;

            // (اختیاری) اگر خواستی منو یه مقدار بالاتر یا پایین‌تر باشه، می‌تونی مثل خط زیر آفست بدی:
            // menuWindow.position += new Vector3(-50f, 0, 0);
        }

        popupPanel.SetActive(true);
    }

    public void CloseMenu()
    {
        popupPanel.SetActive(false);
        currentMessage = null;
    }

    private void OnViewProfileClicked()
    {
        if (currentMessage == null || currentMessage.User == null) return;

        if (ProfilePanelUI.Instance != null)
        {
            string accountId = currentMessage.User.AccountId; // گرفتن آیدی کاربر فرستنده پیام

            // 🟢 فراخوانی متد جدید یکپارچه برای دریافت و نمایش پروفایل از سرور
            ProfilePanelUI.Instance.OpenProfileFromNetwork(accountId);
        }

        CloseMenu();
    }

    private void OnReportClicked()
    {
        if (currentMessage == null) return;

        if (ChatRoomManager.Instance != null)
        {
            ChatRoomManager.Instance.ReportMessage(currentMessage, () =>
            {
                Debug.Log("گزارش تخلف ثبت شد.");
            });
        }
        CloseMenu();
    }
}