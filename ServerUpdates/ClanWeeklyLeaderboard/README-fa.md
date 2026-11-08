# لیدربرد هفتگی کلن‌ها

- هفته مثل لیدربرد هفتگی بازیکنان از شنبه ۰۰:۰۰ به وقت ایران شروع می‌شود (UTC+4:30).
- امتیاز کلن جمع تغییر کاپ اعضایش در بازی‌های همان هفته است: برد مثبت، باخت منفی.
- عضو در انتظار تأیید امتیاز نمی‌دهد. اگر عضوی کلن را ترک کند، امتیازی که تا آن لحظه آورده برای کلن می‌ماند.
- بازی‌ای که شناسهٔ جلسه نداشته باشد حساب نمی‌شود.
- شناسهٔ لیدربرد: `clan_weekly_yyyy-MM-dd` با تاریخ شنبهٔ شروع هفته.
- هفته‌ی نصب از لحظهٔ نصب شمرده می‌شود و بازی‌های قبل از آن حساب نمی‌شوند.

## نصب روی سرور

ترتیب مهم است.

1. در پنل سرور یک Entity جدید بسازید: Group برابر `Manager`، Name برابر `ClanWeeklyLeaderboard`، بدون Private و SubEntity.
2. کل محتوای `Manager_ClanWeeklyLeaderboard.cs` را در اسکریپت همین Entity بگذارید.
3. در اسکریپت `Manager>Economy` داخل `ClaimMatchReward` این خط را پیدا کنید:

   ```csharp
   CustomLeaderboardManager.IncValue(GetWeeklyLeaderboardId(), user.Id, trophyDelta, metaDataString);
   ```

   محتوای `Manager_Economy_Hook.cs` را درست بعد از آن بگذارید. بقیهٔ اسکریپت تغییری نمی‌کند.

## بعد از نصب

- با یک حساب عضو کلن یک بازی کامل کنید و RPC زیر را بخوانید. کلن باید با همان تغییر کاپ در لیست باشد.
- خطاها در لاگ سرور با `ClanWeekly record failed` و `ClanWeekly read failed` دیده می‌شوند.

## API برای کلاینت

Entity با `GetEntity("ClanWeeklyLeaderboard", "Manager")` و RPC به نام `Global`. فیلد `Type` یکی از این‌هاست:

- `clan_weekly`: هفتهٔ جاری (پیش‌فرض)
- `previous_clan_weekly`: هفتهٔ قبل

```json
{
  "Status": "Success",
  "rows": [
    {
      "Rank": 1,
      "Delta": 0,
      "Score": 1250,
      "ClanInfo": { "ClanId": "...", "UniqueId": "...", "Name": "...", "EmblemIndex": 3 }
    }
  ],
  "MyClan": { "Rank": 73, "Delta": 0, "Score": 80, "ClanInfo": { } },
  "Type": "clan_weekly",
  "LeaderboardId": "clan_weekly_2026-11-07",
  "UtcOffsetMinutes": 270,
  "ServerTimeUtc": "2026-11-08T08:00:00.0000000Z",
  "StartsAtUtc": "2026-11-06T19:30:00Z",
  "EndsAtUtc": "2026-11-13T19:30:00Z"
}
```

- `rows` حداکثر ۵۰ کلن برتر است.
- `MyClan` فقط وقتی هست که بازیکن عضو فعال کلن باشد و کلنش در آن هفته امتیاز داشته باشد. برای کلن‌های خارج از ۵۰ نفر اول هم برمی‌گردد.
- در خطا: `{"Status":"Error","Code":"...","rows":[]}`.
