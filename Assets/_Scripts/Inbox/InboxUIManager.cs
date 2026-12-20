using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using Tetra;

public class InboxUIManager : MonoBehaviour
{
    [Header("Envelope Button (Main Screen)")]
    [SerializeField] private Button envelopeButton;
    [SerializeField] private GameObject redDotObj;
    [SerializeField] private TextMeshProUGUI unreadCountText;

    [Header("Inbox Panel")]
    [SerializeField] private AutoPanelAnimator panelAnimator;
    [SerializeField] private Transform contentContainer;
    [SerializeField] private InboxMessageItem messagePrefab;
    [SerializeField] private GameObject emptyStateText; 

    private List<InboxMessageItem> _spawnedItems = new List<InboxMessageItem>();

    private void Awake()
    {
        if (envelopeButton != null)
        {
            envelopeButton.onClick.AddListener(OpenInboxPanel);
        }
    }

    private void OnEnable()
    {
        InboxManager.OnUnreadCountUpdated += UpdateRedDot;
        InboxManager.OnMessagesLoaded += PopulateList;

        // همون اول چک کن ببین پیام نخونده داریم یا نه
        //UpdateRedDot(TetraServer.Inbox.UnreadMessages);
    }

    private void Start()
    {
        // در شروع کار، از منیجر می‌خوایم وضعیت واقعی رو بر اساس حافظه گوشی چک کنه
        if (InboxManager.Instance != null)
        {
            InboxManager.Instance.CheckInitialUnreadCount();
        }
    }

    private void OnDisable()
    {
        InboxManager.OnUnreadCountUpdated -= UpdateRedDot;
        InboxManager.OnMessagesLoaded -= PopulateList;
    }

    private void UpdateRedDot(int unreadCount)
    {
        if (redDotObj == null) return;

        if (unreadCount > 0)
        {
            redDotObj.SetActive(true);
            // یه انیمیشن کوچیک pop برای وقتی که عدد عوض میشه
            LeanTween.scale(redDotObj, Vector3.one * 1.2f, 0.15f).setLoopPingPong(1);

            if (unreadCountText != null)
                unreadCountText.text = unreadCount > 99 ? "+99" : unreadCount.ToString();
        }
        else
        {
            redDotObj.SetActive(false);
        }
    }

    private void OpenInboxPanel()
    {
        AnalyticsManager.Track("inbox_open");
        // 1. نمایش پنل با استفاده از AutoPanelAnimator
        if (panelAnimator != null)
        {
            panelAnimator.gameObject.SetActive(true); // فعال کردن گیم‌ابجکت تا Awake/OnEnable انیماتور اجرا بشه
        }

        // 2. درخواست دریافت لیست پیام‌ها از منیجر
        InboxManager.Instance.LoadMessages();
    }

    private void PopulateList(List<InboxMessage> messages)
    {
        // پاک کردن پیام‌های قبلی از UI
        foreach (var item in _spawnedItems)
        {
            if (item != null) Destroy(item.gameObject);
        }
        _spawnedItems.Clear();

        if (messages == null || messages.Count == 0)
        {
            if (emptyStateText != null) emptyStateText.SetActive(true);
            return;
        }

        if (emptyStateText != null) emptyStateText.SetActive(false);

        // ساخت پریفب برای هر پیام
        foreach (var msg in messages)
        {
            var newItem = Instantiate(messagePrefab, contentContainer);
            newItem.Setup(msg);
            _spawnedItems.Add(newItem);
        }
    }
}