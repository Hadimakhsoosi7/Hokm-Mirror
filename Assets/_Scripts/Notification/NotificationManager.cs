using System;
using UnityEngine;
using Unity.Notifications.Android;
using Random = UnityEngine.Random;

public class NotificationManager : MonoBehaviour
{
    public static NotificationManager Instance { get; private set; }

    [Header("48-Hour Competitive Texts")]
    private readonly string[] competitiveTexts = new string[]
    {
        "حاکم، میز منتظرته! 🃏 بیا یه دست بزنیم حریفا رو کوت کنیم.",
        "حریفا دارن پررو میشن! 😠 وقتشه بیای سر میز و سورشون کنی.",
        "دست‌ها بُر خورده حاکم! ♠️ فقط جای تو سر میز خالیه.",
        "دلت برای یه حکم آنلاینِ مشتی تنگ نشده؟ بساطش حاضره!"
    };

    [Header("Weekend Texts")]
    private readonly string[] weekendTexts = new string[]
    {
        "آخر هفته و بساط حکم! ☕ چایی رو بیار، میز آنلاین حاضره.",
        "پنجشنبه‌ست حاکم! وقتشه یه دست حکم جانانه بزنیم. 🃏"
    };

    private const string CHANNEL_ID = "game_notifications";

    private void Awake()
    {
        // Singleton implementation for easy access across the project
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeNotifications();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void InitializeNotifications()
    {
        var channel = new AndroidNotificationChannel()
        {
            Id = CHANNEL_ID,
            Name = "Game Notifications",
            Importance = Importance.High,
            Description = "Game and reward reminders"
        };
        AndroidNotificationCenter.RegisterNotificationChannel(channel);
    }

    // This method is called when the user opens or minimizes the game
    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            // User closed or minimized the game -> Schedule notifications
            ScheduleAllNotifications();
        }
        else
        {
            // User entered the game -> Cancel all previous notifications
            AndroidNotificationCenter.CancelAllNotifications();
        }
    }

    private void OnApplicationQuit()
    {
        ScheduleAllNotifications();
    }

    private void ScheduleAllNotifications()
    {
        AndroidNotificationCenter.CancelAllNotifications(); // Failsafe / Double check

        ScheduleCompetitiveLoop();
        ScheduleWeekendNotification();
    }

    /// <summary>
    /// Schedule 48-hour loop for the next 10 days (5 notifications)
    /// </summary>
    private void ScheduleCompetitiveLoop()
    {
        for (int i = 1; i <= 5; i++)
        {
            int hoursDelay = i * 48;
            string randomText = competitiveTexts[Random.Range(0, competitiveTexts.Length)];

            SendNotification("حکم باز", randomText, DateTime.Now.AddHours(hoursDelay));
        }
    }

    /// <summary>
    /// Find the nearest Thursday evening (19:00)
    /// </summary>
    private void ScheduleWeekendNotification()
    {
        DateTime now = DateTime.Now;
        int daysUntilThursday = ((int)DayOfWeek.Thursday - (int)now.DayOfWeek + 7) % 7;

        // If today is Thursday but past 19:00, schedule for next week
        if (daysUntilThursday == 0 && now.Hour >= 19)
        {
            daysUntilThursday = 7;
        }

        DateTime nextThursday = new DateTime(now.Year, now.Month, now.Day, 19, 0, 0).AddDays(daysUntilThursday);
        string randomWeekendText = weekendTexts[Random.Range(0, weekendTexts.Length)];

        SendNotification("بساط آخر هفته", randomWeekendText, nextThursday);
    }

    /// <summary>
    /// Core method to create and send Android notifications
    /// </summary>
    private void SendNotification(string title, string text, DateTime fireTime)
    {
        var notification = new AndroidNotification
        {
            Title = title,
            Text = text,
            FireTime = fireTime,
            SmallIcon = "icon_small", // Small icon name set in Mobile Notifications Settings
            LargeIcon = "icon_large"  // Large icon name
        };

        AndroidNotificationCenter.SendNotification(notification, CHANNEL_ID);
    }

    /// <summary>
    /// Dedicated method to connect to a UI Button for system testing
    /// </summary>
    public void UIButton_TestNotification()
    {
        // A test notification sent 10 seconds after pressing the UI button
        string testText = competitiveTexts[Random.Range(0, competitiveTexts.Length)];
        SendNotification("System Test", testText, DateTime.Now.AddSeconds(10));
        Debug.Log("Test notification scheduled for 10 seconds from now. Close the game to see it.");
    }
}