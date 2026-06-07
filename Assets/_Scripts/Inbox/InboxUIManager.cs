using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Tetra;
using RTLTMPro;

public class InboxUIManager : MonoBehaviour
{
    [Header("Main Menu UI")]
    public GameObject inboxPanel;
    public GameObject redDotObject;
    public RTLTextMeshPro redDotCountText;

    [Header("Inbox Panel UI")]
    public Transform contentContainer;
    public GameObject messagePrefab;

    private List<InboxMessage> lastFetchedMessages = new List<InboxMessage>();
    private HashSet<string> unreadUserIds = new HashSet<string>();
    private HashSet<string> locallyDeletedUsers = new HashSet<string>();

    private void Start()
    {
        TetraServer.Inbox.OnNewMessage += HandleNewMessage;

        // در ابتدا اطلاعات را از سرور می‌گیریم تا دات قرمز تنظیم شود
        RefreshInboxFromServer();
    }

    private void OnDestroy()
    {
        TetraServer.Inbox.OnNewMessage -= HandleNewMessage;
    }

    private void HandleNewMessage(InboxMessage message)
    {
        // فیلتر امنیتی برای پیام‌های باگ‌دار سرور
        if (message == null || string.IsNullOrEmpty(message.fromId)) return;

        locallyDeletedUsers.Remove(message.fromId);

        if (!inboxPanel.activeInHierarchy)
        {
            unreadUserIds.Add(message.fromId);
            UpdateRedDot();
        }
    }

    public void UpdateRedDot()
    {
        if (inboxPanel.activeInHierarchy)
        {
            if (redDotObject != null) redDotObject.SetActive(false);
            return;
        }

        // حذف آیدی‌های خالی برای احتیاط بیشتر
        unreadUserIds.RemoveWhere(id => string.IsNullOrEmpty(id));

        int count = unreadUserIds.Count;

        // 🔴 لاگ مچ‌گیری: این خط در کنسول چاپ می‌کند دقیقاً چه کسانی شمرده شده‌اند
        Debug.Log($"[RedDot Debug] تعداد واقعی افراد: {count} | آیدی‌ها: {string.Join(", ", unreadUserIds)}");

        if (count > 0)
        {
            if (redDotObject != null) redDotObject.SetActive(true);
            if (redDotCountText != null) redDotCountText.text = count.ToString();
        }
        else
        {
            if (redDotObject != null) redDotObject.SetActive(false);
        }
    }

    public void OnInboxButtonClicked()
    {
        inboxPanel.SetActive(true);
        RefreshInboxFromServer();

        // پاک کردن دات قرمز موقع باز شدن پنل
        unreadUserIds.Clear();
        UpdateRedDot();
    }

    private void RefreshInboxFromServer()
    {
        // پاک کردن پریفب‌های قبلی
        foreach (Transform child in contentContainer)
        {
            Destroy(child.gameObject);
        }

        TetraServer.Inbox.Get(page: 1, perPage: 50, onResult: (messages) =>
        {
            if (messages == null) return;

            lastFetchedMessages = messages;
            HashSet<string> addedUsers = new HashSet<string>();

            foreach (var msg in messages)
            {
                // نادیده گرفتن پیام‌های بدون آیدی یا پاک شده
                if (string.IsNullOrEmpty(msg.fromId)) continue;
                if (locallyDeletedUsers.Contains(msg.fromId)) continue;

                if (addedUsers.Contains(msg.fromId)) continue;

                addedUsers.Add(msg.fromId);

                // ساخت پریفب
                GameObject go = Instantiate(messagePrefab, contentContainer);
                InboxMessageItem item = go.GetComponent<InboxMessageItem>();
                item.Setup(msg, this);
            }

            // قفل کردن عدد کادر قرمز دقیقاً با تعداد پریفب‌هایی که الان ساخته شد
            if (!inboxPanel.activeInHierarchy)
            {
                unreadUserIds = new HashSet<string>(addedUsers);
                UpdateRedDot();
            }
        });
    }

    public void RemoveAllMessagesFromUser(string targetUserId)
    {
        if (string.IsNullOrEmpty(targetUserId)) return;

        // اضافه کردن به لیست سیاه محلی و حذف از کانتر
        locallyDeletedUsers.Add(targetUserId);
        unreadUserIds.Remove(targetUserId);

        foreach (var msg in lastFetchedMessages)
        {
            if (msg.fromId == targetUserId)
            {
                TetraServer.Inbox.Remove(msg.id, (success) => { });
            }
        }

        UpdateRedDot();
    }
}