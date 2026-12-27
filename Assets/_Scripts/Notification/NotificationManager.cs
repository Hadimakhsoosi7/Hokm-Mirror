using System;
using UnityEngine;
using Unity.Notifications.Android;
using UnityEngine.Android;
using Random = UnityEngine.Random;

public class NotificationManager : MonoBehaviour
{
    public static NotificationManager Instance { get; private set; }

    [Header("Retention Texts (D1, D2, D4, D7, D14)")]
    private readonly string[] competitiveTexts = new string[]
    {
        "حاکم، جایزه روزانه‌ات حاضره! 🎁 بیا سر میز یه دست بزنیم.",
        "حریفا دارن امتیاز جمع می‌کنن! 🏆 وقتشه بیای سر میز و نشون بدی رئیس کیه.",
        "دست‌ها بُر خورده حاکم! ♠️ فقط جای تو سر میز خالیه.",
        "یک هفته گذشت! دلت برای یه حکم آنلاینِ مشتی تنگ نشده؟ بساطش حاضره! 🃏",
        "حاکم، میزها بدون تو صفایی نداره! 👑 برگرد و حریفا رو کوت کن."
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
        "بازی چطور بود؟ آماده‌ای برای یه دست دیگه؟ 🃏", // 4 hours (Only on Install Day / D0)
        "حاکم، جایزه روز اولت منتظره! 🎁 بیا امروز یه دست جدی‌تر بزنیم.", // 24 hours (D1)
        "روز دوم رقابت‌ها! بیا مهارتت رو به بقیه نشون بده. 👑", // 48 hours (D2)
        "سه روز گذشت! وقتشه بیای سر میز و نشون بدی رئیس کیه. 💪", // 72 hours (D3)
        "یک هفته گذشت و هنوز خیلی‌ها حریف تو نمیشن! دوباره بیا سر میز. ♠️", // 168 hours (D7)
        "حاکم، دلت برای حکم تنگ نشده؟ بیا سر میز که جایزه‌ها منتظرن! 🏆" // 336 hours (D14)
    };

    private const string CHANNEL_ID = "game_notifications";
    private const int QUIET_HOUR_START = 23; // 11:00 PM (No notifications after this)
    private const int QUIET_HOUR_END = 10;   // 10:00 AM (Earliest time to send)

    private DateTime lastScheduleTime = DateTime.MinValue;

    // False when the native plugin failed to start; every later call would throw again.
    private bool notificationsReady;
    private bool started;
    private const string LastOpened = "AppMetrica.LastLocalNotification";

    private void ObserveOpen(string launch)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            var intent = AndroidNotificationCenter.GetLastNotificationIntent();
            if (intent == null) return;
            string data = intent.Notification.IntentData;
            if (string.IsNullOrEmpty(data) || PlayerPrefs.GetString(LastOpened, "") == data) return;
            var fields = data.Split(':');
            if (fields.Length != 3 || fields[0] != "hokm" ||
                !(fields[1] is "onboarding" or "retention" or "weekend") ||
                !Guid.TryParseExact(fields[2], "N", out _)) return;
            if (AnalyticsManager.Track("notification_open", new { schema_v = 2, kind = fields[1], launch, origin = "local" }))
            {
                PlayerPrefs.SetString(LastOpened, data);
                PlayerPrefs.Save();
            }
        }
        catch (Exception) { Debug.LogWarning("Notification attribution unavailable."); }
#endif
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (!PlayerPrefs.HasKey(PrefsKeys.InstallDate))
            {
                PlayerPrefs.SetString(PrefsKeys.InstallDate, DateTime.Now.ToString("o"));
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
        if (!notificationsReady) return;

        ObserveOpen("cold");
        started = true;
        RequestNotificationPermission();
        // Cancel any pending notifications while the player is actively inside the game
        AndroidNotificationCenter.CancelAllScheduledNotifications();
        AndroidNotificationCenter.CancelAllDisplayedNotifications();
    }

    private void RequestNotificationPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // درخواست پرمیشن فقط برای اندروید ۱۳ (API 33) و بالاتر
        using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
        {
            if (version.GetStatic<int>("SDK_INT") >= 33)
            {
                string permissionName = "android.permission.POST_NOTIFICATIONS";
                if (!Permission.HasUserAuthorizedPermission(permissionName))
                {
                    AnalyticsManager.Track("permission_result", new { schema_v = 2, permission = "notifications", origin = "menu", stage = "request", state = "unknown" });
                    var callbacks = new UnityEngine.Android.PermissionCallbacks();
                    callbacks.PermissionGranted += _ => ReportPermission("granted");
                    callbacks.PermissionDenied += _ => ReportPermission("denied");
                    callbacks.PermissionDeniedAndDontAskAgain += _ => ReportPermission("blocked");
                    Permission.RequestUserPermission(permissionName, callbacks);
                }
                else ReportPermission("granted", "check");
            }
        }
#endif
    }

    private static void ReportPermission(string state, string stage = "result")
    {
        AnalyticsManager.Track("permission_result", new { schema_v = 2, permission = "notifications", origin = "menu", stage, state });
    }

    private void InitializeNotifications()
    {
        var channel = new AndroidNotificationChannel()
        {
            Id = CHANNEL_ID,
            Name = "Game Notifications",
            Importance = Importance.Default,
            Description = "Game and reward reminders"
        };

        try
        {
            AndroidNotificationCenter.RegisterNotificationChannel(channel);
            notificationsReady = true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Notification] Initialization failed: {e.Message}");
        }
    }

    // جایگزین OnApplicationQuit برای دور زدن Swipe To Kill
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!notificationsReady) return;
        if (hasFocus && started) ObserveOpen("warm");

        if (!hasFocus)
        {
            // کاربر از بازی خارج شده یا برنامه را مینیمایز کرده است
            ScheduleAllNotifications();
        }
        else
        {
            // کاربر به بازی برگشته است
            lastScheduleTime = DateTime.MinValue;
            AndroidNotificationCenter.CancelAllScheduledNotifications(); // جلوگیری از دریافت نوتیف حین بازی
            AndroidNotificationCenter.CancelAllDisplayedNotifications(); // پاک کردن نوتیف‌های قبلی از استاتوس بار
        }
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (!notificationsReady) return;
        if (!isPaused && started) ObserveOpen("warm");

        // پشتیبان برای گوشی‌هایی که Focus در آن‌ها درست عمل نمی‌کند
        if (isPaused)
        {
            ScheduleAllNotifications();
        }
        else
        {
            lastScheduleTime = DateTime.MinValue;
            AndroidNotificationCenter.CancelAllScheduledNotifications();
            AndroidNotificationCenter.CancelAllDisplayedNotifications();
        }
    }

    private void ScheduleAllNotifications()
    {
        if (!notificationsReady) return;

        // Prevent duplicate scheduling when both OnApplicationFocus(false) and OnApplicationPause(true) fire together
        if ((DateTime.Now - lastScheduleTime).TotalSeconds < 5)
            return;

        lastScheduleTime = DateTime.Now;

        // ابتدا تمام زمان‌بندی‌های قبلی را لغو می‌کنیم تا تکراری نشوند
        AndroidNotificationCenter.CancelAllScheduledNotifications();

        DateTime installDate = DateTime.Now;
        if (DateTime.TryParse(PlayerPrefs.GetString(PrefsKeys.InstallDate, ""), out DateTime parsedDate))
        {
            installDate = parsedDate;
        }

        TimeSpan timeSinceInstall = DateTime.Now - installDate;

        if (timeSinceInstall.TotalDays <= 7)
        {
            ScheduleOnboardingLoop(timeSinceInstall);
        }
        else
        {
            ScheduleCompetitiveLoop();
        }

        ScheduleWeekendNotification();
    }

    private void ScheduleOnboardingLoop(TimeSpan timeSinceInstall)
    {
        // Industry standard retention milestones: +4h (D0 only), D1 (24h), D2 (48h), D3 (72h), D7 (168h), D14 (336h)
        int[] hoursDelay = { 4, 24, 48, 72, 168, 336 };

        for (int i = 0; i < hoursDelay.Length; i++)
        {
            // Only send the +4h nudge on the very first day of install (D0)
            if (hoursDelay[i] == 4 && timeSinceInstall.TotalHours >= 18)
                continue;

            DateTime fireTime = ApplyQuietHours(DateTime.Now.AddHours(hoursDelay[i]));
            SendNotification("حکم باز", onboardingTexts[i % onboardingTexts.Length], fireTime, "onboarding");
        }
    }

    private void ScheduleCompetitiveLoop()
    {
        // Industry standard re-engagement milestones after last session:
        // D1 (24h), D2 (48h), D4 (96h), D7 (168h), D14 (336h) — never more than once per day, tapering off
        int[] hoursDelay = { 24, 48, 96, 168, 336 };

        for (int i = 0; i < hoursDelay.Length; i++)
        {
            DateTime fireTime = ApplyQuietHours(DateTime.Now.AddHours(hoursDelay[i]));
            string text = competitiveTexts[i % competitiveTexts.Length];

            SendNotification("حکم باز", text, fireTime, "retention");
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

        // Avoid sending the weekend notification if it's less than 6 hours away from when the player just played
        if ((nextThursday - now).TotalHours < 6)
        {
            nextThursday = nextThursday.AddDays(7);
        }

        string randomWeekendText = weekendTexts[Random.Range(0, weekendTexts.Length)];
        SendNotification("بساط آخر هفته", randomWeekendText, nextThursday, "weekend");
    }

    /// <summary>
    /// Shifts notifications landing during sleep hours (23:00 to 10:00) to the next day's noon/afternoon window (12:30),
    /// matching standard mobile game quiet-hours practices.
    /// </summary>
    private DateTime ApplyQuietHours(DateTime targetTime)
    {
        if (targetTime.Hour >= QUIET_HOUR_START)
        {
            // Move from late night (23:00-23:59) to next day at 12:30 PM
            DateTime nextDay = targetTime.Date.AddDays(1);
            return new DateTime(nextDay.Year, nextDay.Month, nextDay.Day, 12, 30, 0);
        }
        else if (targetTime.Hour < QUIET_HOUR_END)
        {
            // Move from early morning (00:00-09:59) to same day at 12:30 PM
            return new DateTime(targetTime.Year, targetTime.Month, targetTime.Day, 12, 30, 0);
        }

        return targetTime;
    }

    private void SendNotification(string title, string text, DateTime fireTime, string kind = "test")
    {
        if (!notificationsReady) return;

        var notification = new AndroidNotification
        {
            Title = RTLLocalizationStudio.SourceTextIndex.Translate(title),
            Text = RTLLocalizationStudio.SourceTextIndex.Translate(text),
            FireTime = fireTime,
            IntentData = "hokm:" + kind + ":" + Guid.NewGuid().ToString("N"),
            SmallIcon = "icon_small",
            LargeIcon = "icon_large"
        };

        AndroidNotificationCenter.SendNotification(notification, CHANNEL_ID);
    }

    public void UpdateSchedulesSilently()
    {
        lastScheduleTime = DateTime.MinValue;
        ScheduleAllNotifications();
    }

    public void UIButton_TestNotification()
    {
        string testText = competitiveTexts[Random.Range(0, competitiveTexts.Length)];
        SendNotification("System Test", testText, DateTime.Now.AddSeconds(10));
        GameLog.Log("Test notification scheduled for 10 seconds from now. Minimized the game to see it.");
    }
}
