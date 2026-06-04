using System;
using UnityEngine;
using Unity.Notifications.Android;
using UnityEngine.Android;
using Random = UnityEngine.Random;

public class NotificationManager : MonoBehaviour
{
    public static NotificationManager Instance { get; private set; }

    [Header("48-Hour Competitive Texts")]
    private readonly string[] competitiveTexts = new string[]
    {
        "حاکم، میز منتظرته! 🃏 بیا یه دست بزنیم حریفا رو کوت کنیم.",
        "حریفا دارن پررو میشن! 😠 وقتشه بیای سر میز و پودرشون کنی.",
        "دست‌ها بُر خورده حاکم! ♠️ فقط جای تو سر میز خالیه.",
        "دلت برای یه حکم آنلاینِ مشتی تنگ نشده؟ بساطش حاضره!"
    };

    [Header("Weekend Texts")]
    private readonly string[] weekendTexts = new string[]
    {
        "آخر هفته و بساط حکم! ☕ چایی رو بیار، میز آنلاین حاضره.",
        "پنجشنبه‌ست حاکم! وقتشه یه دست حکم جانانه بزنیم. 🃏"
    };

    [Header("First 7 Days Texts")]
    private readonly string[] onboardingTexts = new string[]
    {
        "حاکم، دستگرمیِ دیروز چطور بود؟ بیا امروز یه دست جدی‌تر بزنیم! 🃏",
        "میزها شلوغ شده و جای تو خالیه! حریفا دارن امتیاز جمع می‌کنن، جا نمونی. 🏃‍♂️",
        "یک هفته گذشت و هنوز خیلی‌ها حریف تو نمیشن! 👑 بیا سر میز و نشون بده رئیس کیه."
    };

    private const string CHANNEL_ID = "game_notifications";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // ذخیره تاریخ نصب اگر وجود نداشت
            if (!PlayerPrefs.HasKey("InstallDate"))
            {
                PlayerPrefs.SetString("InstallDate", DateTime.Now.ToString("o"));
                PlayerPrefs.Save();
            }

            InitializeNotifications();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // در شروع بازی دسترسی نوتیفیکیشن را چک می‌کنیم
        RequestNotificationPermission();
    }

    private void RequestNotificationPermission()
    {
        // این پرمیشن مخصوص اندروید 13 به بالا است
        string permissionName = "android.permission.POST_NOTIFICATIONS";

        if (!Permission.HasUserAuthorizedPermission(permissionName))
        {
            Permission.RequestUserPermission(permissionName);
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

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            ScheduleAllNotifications();
        }
        else
        {
            AndroidNotificationCenter.CancelAllNotifications();
        }
    }

    private void OnApplicationQuit()
    {
        ScheduleAllNotifications();
    }

    private void ScheduleAllNotifications()
    {
        AndroidNotificationCenter.CancelAllNotifications();

        DateTime installDate = DateTime.Parse(PlayerPrefs.GetString("InstallDate", DateTime.Now.ToString("o")));
        TimeSpan timeSinceInstall = DateTime.Now - installDate;

        if (timeSinceInstall.TotalDays <= 7)
        {
            ScheduleOnboardingLoop();
        }
        else
        {
            ScheduleCompetitiveLoop();
        }

        ScheduleWeekendNotification();
    }

    private void ScheduleOnboardingLoop()
    {
        // روز اول (24 ساعت)
        SendNotification("حکم باز", onboardingTexts[0], DateTime.Now.AddHours(24));

        // روز سوم (72 ساعت)
        SendNotification("حکم باز", onboardingTexts[1], DateTime.Now.AddHours(72));

        // روز هفتم (168 ساعت)
        SendNotification("حکم باز", onboardingTexts[2], DateTime.Now.AddHours(168));
    }

    private void ScheduleCompetitiveLoop()
    {
        for (int i = 1; i <= 5; i++)
        {
            int hoursDelay = i * 48;
            string randomText = competitiveTexts[Random.Range(0, competitiveTexts.Length)];

            SendNotification("حکم باز", randomText, DateTime.Now.AddHours(hoursDelay));
        }
    }

    private void ScheduleWeekendNotification()
    {
        DateTime now = DateTime.Now;
        int daysUntilThursday = ((int)DayOfWeek.Thursday - (int)now.DayOfWeek + 7) % 7;

        if (daysUntilThursday == 0 && now.Hour >= 19)
        {
            daysUntilThursday = 7;
        }

        DateTime nextThursday = new DateTime(now.Year, now.Month, now.Day, 19, 0, 0).AddDays(daysUntilThursday);
        string randomWeekendText = weekendTexts[Random.Range(0, weekendTexts.Length)];

        SendNotification("بساط آخر هفته", randomWeekendText, nextThursday);
    }

    private void SendNotification(string title, string text, DateTime fireTime)
    {
        // اگر کاربر دسترسی نداده باشد، ارسال نوتیفیکیشن را متوقف می‌کنیم تا ارور ندهد
        if (!Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS")) return;

        var notification = new AndroidNotification
        {
            Title = title,
            Text = text,
            FireTime = fireTime,
            SmallIcon = "icon_small",
            LargeIcon = "icon_large"
        };

        AndroidNotificationCenter.SendNotification(notification, CHANNEL_ID);
    }

    public void UIButton_TestNotification()
    {
        string testText = competitiveTexts[Random.Range(0, competitiveTexts.Length)];
        SendNotification("System Test", testText, DateTime.Now.AddSeconds(10));
        Debug.Log("Test notification scheduled for 10 seconds from now. Close the game to see it.");
    }
}