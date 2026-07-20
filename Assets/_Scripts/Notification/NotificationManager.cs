using System;
using UnityEngine;
using Unity.Notifications.Android;
using UnityEngine.Android;
using Random = UnityEngine.Random;

public class NotificationManager : MonoBehaviour
{
    public static NotificationManager Instance { get; private set; }

    [Header("Competitive Texts (Every 8 Hours)")]
    private readonly string[] competitiveTexts = new string[]
    {
        "حاکم، میز منتظرته! 🃏 بیا یه دست بزنیم حریفا رو کوت کنیم.",
        "حریفا دارن پررو میشن! 😠 وقتشه بیای سر میز و پودرشون کنی.",
        "دست‌ها بُر خورده حاکم! ♠️ فقط جای تو سر میز خالیه.",
        "دلت برای یه حکم آنلاینِ مشتی تنگ نشده؟ بساطش حاضره!",
        "بچه‌ها سر میز منتظرن! سریع بیا تو بازی که الان وقتشه. 🏃‍♂️",
        "امتیازت داره جا می‌مونه! یه دست حکم بزن و خودتو بکش بالا. 🏆"
    };

    [Header("Weekend Texts")]
    private readonly string[] weekendTexts = new string[]
    {
        "آخر هفته و بساط حکم! ☕ چایی رو بیار، میز آنلاین حاضره.",
        "پنجشنبه‌ست حاکم! وقتشه یه دست حکم جانانه بزنیم. 🃏",
        "تعطیلات بدون حکم نمیشه! بیا سر میز ببینیم چند مرده حلاجی. ⚔️"
    };

    [Header("Onboarding Texts (First 7 Days)")]
    private readonly string[] onboardingTexts = new string[]
    {
        "بازی چطور بود؟ آماده‌ای برای یه دست دیگه؟ 🃏", // 4 hours
        "حاکم، دستگرمیِ دیروز چطور بود؟ بیا امروز یه دست جدی‌تر بزنیم! ⚔️", // 12 hours
        "میزها شلوغ شده و جای تو خالیه! حریفا دارن امتیاز جمع می‌کنن، جا نمونی. 🏃‍♂️", // 24 hours
        "روز دوم رقابت‌ها! بیا مهارتت رو به بقیه نشون بده. 👑", // 48 hours
        "سه روز گذشت! وقتشه بیای سر میز و نشون بده رئیس کیه. 💪", // 72 hours
        "یک هفته گذشت و هنوز خیلی‌ها حریف تو نمیشن! دوباره بیا سر میز. ♠️" // 168 hours
    };

    private const string CHANNEL_ID = "game_notifications";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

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
        RequestNotificationPermission();
    }

    private void RequestNotificationPermission()
    {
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
        // زمان‌های حیاتی برای درگیر کردن کاربر در هفته اول
        int[] hoursDelay = { 4, 12, 24, 48, 72, 168 };

        for (int i = 0; i < hoursDelay.Length; i++)
        {
            SendNotification("حکم باز", onboardingTexts[i % onboardingTexts.Length], DateTime.Now.AddHours(hoursDelay[i]));
        }
    }

    private void ScheduleCompetitiveLoop()
    {
        // رزرو نوتیفیکیشن برای ۵ روز آینده (هر ۸ ساعت)
        // این کار باعث میشه اگه کاربر چند روز نیومد، بازم نوتیف بگیره
        int totalNotifications = 15;

        for (int i = 1; i <= totalNotifications; i++)
        {
            int hoursDelay = i * 8; // روزی ۳ بار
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