using System;
using System.Xml;
using Tetra;
using Tetra.Data;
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
            string accountId = currentMessage.User.AccountId; // در صورت نیاز اگر نام متغیر در SDK متفاوت است (مثل Id) تغییر بده
            string nickname = currentMessage.User.Nickname ?? "کاربر ناشناس";
            string avatarStr = currentMessage.User.Avatar;

            FlexData parsedAvatar = new FlexData();
            int level = 1;
            int trophy = 0;

            // سیستم هوشمند استخراج آواتار، لول و تروفی از استرینگ
            if (!string.IsNullOrEmpty(avatarStr) && avatarStr != "{}" && avatarStr != "null")
            {
                try
                {
                    if (avatarStr.Trim().StartsWith("{"))
                    {
                        // 🟢 فرمت جدید: دارای دیتای کامل جیسون
                        parsedAvatar = FlexData.Parse(avatarStr);

                        // استخراج اکس‌پی و محاسبه لول
                        int xp = parsedAvatar["Stats"]["XP"].asIntDef(0);
                        if (xp > 0)
                        {
                            level = ProgressManager.GetLevelFromTotalXP(xp);
                        }

                        // استخراج تروفی
                        trophy = parsedAvatar["Stats"]["Trophy"].asIntDef(0);
                    }
                    else
                    {
                        // 🟠 فرمت قدیمی: سرور فقط یک اسم (مثل "Avatar05") فرستاده است
                        parsedAvatar["Appearance"]["Selected"].asString = avatarStr.Trim();
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[MessageContextMenuUI] Avatar parse error: {e.Message}");
                }
            }

            // پیدا کردن وضعیت دوستی (آیا این شخص در لیست دوستان ما هست یا نه؟)
            Tetra.TetraServer.FriendState state = ProfilePanelUI.GetFriendState(accountId);

            // ارسال دیتای تمیز و آماده شده به پنل پروفایل
            ProfilePanelUI.Instance.ShowLeaderboardProfile(accountId, "", nickname, parsedAvatar, state, level, trophy);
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