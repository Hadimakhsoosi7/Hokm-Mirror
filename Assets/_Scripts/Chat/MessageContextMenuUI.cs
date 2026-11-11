using System;
using System.Collections.Generic;
using Hokm.Clans;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MessageContextMenuUI : MonoBehaviour
{
    private static MessageContextMenuUI instance;
    public static MessageContextMenuUI Instance
    {
        get
        {
            if (instance == null)
                instance = FindFirstObjectByType<MessageContextMenuUI>(FindObjectsInactive.Include);
            return instance;
        }
    }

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

    public bool IsOpen => popupPanel != null && popupPanel.activeInHierarchy;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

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
        OpenActions(msg.User.Nickname ?? "کاربر ناشناس", new[]
        {
            new ClanListItemView.ItemAction { Label = "نمایش پروفایل", Enabled = true,
                Invoke = () => { if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.OpenProfileFromNetwork(msg.User.AccountId); } },
            new ClanListItemView.ItemAction { Label = "گزارش تخلف", Enabled = true,
                Invoke = () => ShowReportPopup(msg) }
        }, targetRect);
    }

    public void OpenActions(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform targetRect)
    {
        var canvas = popupPanel.GetComponentInParent<Canvas>(true);
        if (canvas != null) popupPanel.transform.SetParent(canvas.rootCanvas.transform, true);
        usernameTitleText.text = title;
        ClanListItemView.ItemAction profile = null, report = null;
        foreach (var action in actions)
        {
            if (action.Label == "نمایش پروفایل") profile = action;
            else if (action.Label == "گزارش" || action.Label == "گزارش تخلف") report = action;
        }
        BindAction(viewProfileButton, profile);
        BindAction(reportButton, report);
        closeBackgroundButton.onClick.RemoveAllListeners();
        closeBackgroundButton.onClick.AddListener(CloseMenu);
        AutoPanelAnimator.OpenPopup(popupPanel);
        popupPanel.transform.SetAsLastSibling();
    }

    private void BindAction(Button button, ClanListItemView.ItemAction action)
    {
        button.gameObject.SetActive(true);
        button.interactable = action != null && action.Enabled;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => { CloseMenu(); action?.Invoke?.Invoke(); });
    }

    public void CloseMenu()
    {
        AutoPanelAnimator.ClosePopup(popupPanel);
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
        var message = currentMessage;
        CloseMenu();
        ShowReportPopup(message);
    }

    // Asks for a reason first; the popup shows the result to the player.
    private static void ShowReportPopup(TetraServer.ChatRoom.Message message)
    {
        if (message == null) return;
        ReportReasonPopup.Show("گزارش پیام " + (message.User?.Nickname ?? ""), (reason, done) =>
        {
            if (ChatRoomManager.Instance == null) { done(false); return; }
            ChatRoomManager.Instance.ReportMessage(message, reason, () => done(true), () => done(false));
        });
    }
}