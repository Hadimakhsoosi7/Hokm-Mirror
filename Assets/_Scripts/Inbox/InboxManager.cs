using UnityEngine;
using System.Collections.Generic;
using Tetra;
using System;

public class InboxManager : MonoBehaviour
{
    public static InboxManager Instance;

    public List<InboxMessage> CachedMessages = new List<InboxMessage>();

    public static event Action<int> OnUnreadCountUpdated;
    public static event Action<List<InboxMessage>> OnMessagesLoaded;

    // متغیر لوکال برای نگه داشتن تعداد پیام‌های واقعاً نخونده
    private int _localUnreadCount = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        TetraServer.Inbox.OnNewMessage += HandleNewMessage;
    }

    private void OnDisable()
    {
        TetraServer.Inbox.OnNewMessage -= HandleNewMessage;
    }

    private void HandleNewMessage(InboxMessage message)
    {
        Debug.Log($"پیام جدید دریافت شد! موضوع: {message.subject}");
        CachedMessages.Insert(0, message);

        // وقتی پیام جدید میاد، قطعا نخونده است پس یکی به کنتور لوکال اضافه میکنیم
        _localUnreadCount++;
        OnUnreadCountUpdated?.Invoke(_localUnreadCount);
    }

    public void LoadMessages(int page = 1, int perPage = 20)
    {
        TetraServer.Inbox.Get(page, perPage, (messages) =>
        {
            CachedMessages = messages;
            _localUnreadCount = 0; // ریست میکنیم تا دوباره بشمریم

            foreach (var msg in CachedMessages)
            {
                // چک میکنیم ببینیم آیدی این پیام قبلا تو گوشی ذخیره شده یا نه (0 یعنی جدیده)
                if (PlayerPrefs.GetInt("MsgRead_" + msg.id, 0) == 0)
                {
                    _localUnreadCount++; // یک پیام نخونده واقعی پیدا کردیم

                    // حالا که لودش کردیم، تو حافظه گوشی تیک "خوانده شده" رو براش میزنیم (عدد 1)
                    // تا دفعه بعد که بازی باز شد، دیگه نخونده حساب نشه
                    PlayerPrefs.SetInt("MsgRead_" + msg.id, 1);
                }
            }

            PlayerPrefs.Save(); // حتما ذخیره میکنیم که رو حافظه نوشته بشه

            OnMessagesLoaded?.Invoke(CachedMessages);

            // آپدیت نقطه قرمز (UI) بر اساس تعداد واقعی پیام‌های جدید
            OnUnreadCountUpdated?.Invoke(_localUnreadCount);

            // صفر کردن عدد خود سرور تترا که سیستم داخلیش الکی بهم نریزه
            if (TetraServer.Inbox.UnreadMessages > 0)
            {
                TetraServer.Inbox.UnreadMessages = 0;
            }
        });
    }
    public void CheckInitialUnreadCount()
    {
        // پیام‌ها را از سرور می‌گیریم اما فقط برای شمارش
        TetraServer.Inbox.Get(1, 20, (messages) =>
        {
            int realUnreadCount = 0;

            foreach (var msg in messages)
            {
                // اگر در حافظه گوشی نبود، یعنی واقعا جدید است
                if (PlayerPrefs.GetInt("MsgRead_" + msg.id, 0) == 0)
                {
                    realUnreadCount++;
                }
            }

            _localUnreadCount = realUnreadCount;
            OnUnreadCountUpdated?.Invoke(_localUnreadCount);
        });
    }
    public void DeleteMessage(string messageId)
    {
        TetraServer.Inbox.Remove(messageId, (success) =>
        {
            if (success)
            {
                CachedMessages.RemoveAll(m => m.id == messageId);

                // پاک کردن آیدی از حافظه گوشی که حجم الکی نگیره
                PlayerPrefs.DeleteKey("MsgRead_" + messageId);

                OnMessagesLoaded?.Invoke(CachedMessages);
            }
        });
    }
}