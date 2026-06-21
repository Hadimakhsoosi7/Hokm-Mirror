using UnityEngine;
using TMPro;
using Tetra;
using System;

public class InboxMessageItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI timeText;

    private string _messageId;

    public void Setup(InboxMessage message)
    {
        _messageId = message.id;

        if (titleText != null) titleText.text = message.subject;
        if (bodyText != null) bodyText.text = message.body;
        if (timeText != null) timeText.text = GetTimeAgo(message.dateTime);
    }

    // تبدیل تاریخ سرور به فرمت "X ساعت پیش" یا "X روز پیش"
    private string GetTimeAgo(DateTime messageDate)
    {
        TimeSpan timeSince = DateTime.UtcNow - messageDate;

        if (timeSince.TotalMinutes < 60)
            return $"{(int)timeSince.TotalMinutes} دقیقه پیش";
        if (timeSince.TotalHours < 24)
            return $"{(int)timeSince.TotalHours} ساعت پیش";

        return $"{(int)timeSince.TotalDays} روز پیش";
    }
}