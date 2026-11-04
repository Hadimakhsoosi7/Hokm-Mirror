# تسک‌های گیم‌پلی حکم

## الان کجای کاریم

| مرحله | کار | وضعیت |
|---|---|---|
| 1 تا 4 | AFK، بازی دوستانه، ReDeal و لاگ desync | کد نوشته شد؛ یک بازی عادی بدون مشکل بود؛ چک‌لیست بخش ۱۴ مانده |
| 5 | جمع‌آوری لاگ‌ها | بعد از انتشار آپدیت |
| 6 | تست مرجع رفتار حکم | انجام شد؛ `Tests/HokmRules/Run.ps1` پاس می‌شود |
| 7 | جدا کردن قوانین و بات | کد نوشته شد؛ تست مرجع پاس است؛ کامپایل و بازی در Unity مانده |
| 8 | تست بات در برابر بات | **بعدی** |
| 9 | ثبت مرکزی مودها | در انتظار |
| 10 | فاز خواندن و منوی انتخاب بازی | در انتظار |
| 11 | ترنیب | در انتظار |

| مورد | توضیح |
|---|---|
| تاریخ بررسی | 2026-11-04 |
| کد کلاینت | از `Assets/_Scripts` خوانده شد |
| کد سرور | از کپی `HokmbazServer/Data/Setup.db` خوانده شد؛ بخش‌های پاداش، مچ‌میکینگ، خروج و ReDeal |
| بررسی نشده | API داخلی موتور سرور (DLL) و لاگ سرور واقعی |
| اجرا | بازی اجرا نشد؛ این نتیجه‌ها از خواندن کد است |
| زمان‌ها | تخمین هستند، برای یک برنامه‌نویس آشنا با این کد |

---

## ۱. خلاصه تسک‌ها

| # | تسک | سمت | اولویت | زمان تخمینی | نیاز به Force Update | وضعیت |
|---|---|---|---|---|---|---|
| 1 | هر سشن فقط یک پاداش | سرور | انجام شد | — | ندارد | روی سرور اعمال شد؛ لاگ `Duplicate ignored` دیده شد |
| 2 | تأیید برنده واقعی | سرور، شاید هر دو | بالا | نامشخص | بستگی به راه‌حل دارد | منتظر API موتور |
| 3 | تایمر AFK بعد از پایان بازی | کلاینت | بالا | چند ساعت | ندارد | کد نوشته شد؛ تست نشده |
| 4 | کم شدن جام در بازی دوستانه | کلاینت | بالا | کمتر از ۱ ساعت | ندارد | کد نوشته شد؛ تست نشده |
| 5 | جریمه خروج با بستن برنامه | — | حذف شد | — | — | عمدی است؛ ورودی میز قبلاً پرداخت شده |
| 6 | سوختن سکه در ReDeal | کلاینت | متوسط | نصف روز | ندارد | کد نوشته شد؛ تست نشده |
| 7 | جابه‌جایی صندلی دوستانه | — | حذف شد | — | — | این قابلیت در بازی دوستانه استفاده نمی‌شود |
| 8 | لاگ تشخیص desync | کلاینت و یک RPC کوچک سرور | بالا | ۱ تا ۲ روز | ندارد | کد کلاینت نوشته شد؛ RPC سرور (بخش ۱۳) باید اول اعمال شود؛ تست نشده |
| 9 | شرط `"bazaa"` در مچ‌میکینگ | — | حذف شد | — | — | عمدی است و تغییر نمی‌کند |
| 10 | خطای `target of an invocation` | سرور | انجام شد | — | ندارد | `GetRoomPlayerCount` اصلاح شد؛ لاگ `[RpcError]` برای خطاهای جدید فعال است |
| 11 | محدود کردن `NukeAllRooms` | — | حذف شد | — | — | طبق تصمیم تو می‌ماند و در کلاینت دکمه ندارد؛ RPC سمت سرور هنوز بررسی دسترسی ندارد |
| 12 | هشدار `Verify without Validation` در Cafebazaar | — | حذف شد | — | — | طبق تصمیم تو کاری لازم نیست |
| 13 | سیستم قوانین برای مودهای جدید | بیشتر کلاینت | بعد از باگ‌ها | بخش ۱۱ | برای رفتار یکسان حکم ندارد | شروع نشده |
| 14 | سیستم بات مشترک برای همه مودها | کلاینت | همراه تسک ۱۳ | بخش ۱۲ | ندارد | شروع نشده |

---

## ۲. جزئیات هر تسک

| # | الان چطور است | چه چیزی را اصلاح می‌کنیم | بعد از اصلاح چه می‌شود | محدودیت یا ریسک |
|---|---|---|---|---|
| 1 | `ClaimMatchReward` هر بار پاداش می‌دهد. مقدار پاداش از خود سرور می‌آید، ولی تکرار محدود نیست. `ProcessedMatches` فقط صندوق Gacha را محافظت می‌کند. | شناسه سشن پاداش‌گرفته در `ServerFlexData` ذخیره می‌شود. درخواست تکراری بدون پاداش، جواب `Success` می‌گیرد. | تکرار داخل یک سشن سکه و جام اضافه نمی‌دهد. | درخواست با شناسه خالی فعلاً مثل قبل پاداش می‌گیرد و فقط لاگ می‌شود، چون رد کردنش ممکن است به برنده واقعی آسیب بزند. |
| 2 | `IsWinner` و `MyPoints` از کلاینت پذیرفته می‌شوند و `OnFinishedGame` در همه تنظیمات مچ خالی است. | درخواست پاداش با نتیجه‌ای که `FinishGame` به سرور می‌فرستد مقایسه می‌شود. | کلاینت دستکاری‌شده نمی‌تواند باخت را برد اعلام کند. | مشخص نیست موتور این نتیجه را به اسکریپت می‌دهد یا نه. |
| 3 | تایمر AFK بعد از `EndMatch` زنده می‌ماند. وقتی تمام شود، یک باخت دیگر ثبت می‌شود و بازیکن از صفحه نتیجه بیرون می‌افتد. | تایمرها در `EndMatch` متوقف می‌شوند و `IE_GiveUpTimer` در فاز `MatchOver` کاری نمی‌کند. | نتیجه بازیکن عوض نمی‌شود و در صفحه نتیجه می‌ماند. | تغییر محلی است و desync نمی‌سازد. نسخه‌های قدیمی تا آپدیت باگ را دارند. |
| 4 | `Net_ForceGiveUp` بازی دوستانه را چک نمی‌کند و نام میز قبلی را می‌فرستد. سرور هم بازی دوستانه را در پاداش نمی‌شناسد. | همان شرط دوستانه دکمه تسلیم به `Net_ForceGiveUp` اضافه می‌شود. | اخراج از بازی دوستانه روی جام، XP و تعداد بازی‌ها اثری ندارد. | ریسک کم. فقط ارسال پاداش محدود می‌شود. |
| 5 | `OnGiveupMember` و `OnExitMember` در هر شش تنظیم مچ خالی‌اند. با بستن برنامه جریمه‌ای اعمال نمی‌شود، ولی ورودی میز قبلاً کم شده است. | در کلاینت همه خروج‌ها به یک مسیر می‌رسند و نام میز از `GetActiveMode` خوانده می‌شود. سرور جلوی جریمه دوباره را می‌گیرد. | هر خروج فقط یک بار جریمه دارد. | بدون تسک ۱ ممکن است جریمه دو بار اعمال شود. اگر رفتار فعلی عمدی است، این تسک حذف می‌شود. |
| 6 | `RequestReDeal` اول پول می‌گیرد و `Net_ReDeal` بعداً فاز را چک می‌کند. `PayForReDeal` وضعیت بازی را نمی‌داند و سکه را برنمی‌گرداند. بعد از خطا هم دکمه غیرفعال می‌ماند. | انتخاب حکم تا پخش جدید قفل می‌شود. نزدیک پایان تایمر ReDeal شروع نمی‌شود. بعد از خطا دکمه فعال می‌شود و پیام نشان می‌دهد. | بازیکن معمولی سکه‌اش را از دست نمی‌دهد. | `Net_ReDeal` نباید تغییر کند، چون نسخه‌های مختلف در یک میز هستند. |
| 7 | سرور `Seat` را فقط در داده لابی عوض می‌کند. کلاینت تیم را از ترتیب `Members` می‌سازد و `Seat` را نمی‌خواند. | اول تست می‌کنیم. اگر خراب بود، ترتیب بازیکن‌ها باید از `Seat` ساخته شود. | تیم واقعی با چیزی که در لابی دیده می‌شود یکی می‌شود. | موتور شاید خودش `Seat` را اعمال کند. اصلاح احتمالی به Force Update نیاز دارد. |
| 8 | اگر state کلاینت‌ها از هم جدا شود، هیچ نشانه‌ای ثبت نمی‌شود. | در پایان هر دست، هش state فقط در لاگ ثبت می‌شود. | می‌فهمیم desync واقعاً چقدر رخ می‌دهد. | محاسبه هش نباید هیچ state بازی را تغییر دهد. |
| 9 | شرط `user.BuildName == "bazaa" && user.Version > 1.73` نوشته شده، ولی نام بیلد در تنظیمات `bazaar` است. پس `OnlyBot` احتمالاً اجرا نمی‌شود. | بسته به تصمیم تو: یا شرط حذف می‌شود، یا نام درست می‌شود. | رفتار مچ‌میکینگ واضح می‌شود. | اصلاح نام، کاربران جدید بازار را فقط با بات بازی می‌دهد. خودکار درستش نکن. |

---

## ۳. جای کد هر تسک

| # | کلاینت | سرور (داخل `Setup.db`) |
|---|---|---|
| 1 | ندارد | Entity با نام `Economy`، متد `ClaimMatchReward` |
| 2 | `HokmGameSession.Rounds.cs` (`EndMatch`) | `ClaimMatchReward` و `OnFinishedGame` |
| 3 | `HokmGameSession.cs` (`IE_GiveUpTimer`)، `HokmGameSession.Rounds.cs` (`EndMatch`) | ندارد |
| 4 | `HokmGameSession.cs` (`Net_ForceGiveUp`) | ندارد |
| 5 | `SystemAndChatUILogic.cs`، `HokmGameplayLifecycleHandler.cs`، `LoginManager.cs` | `ClaimMatchReward` و `OnGiveupMember` |
| 6 | `HokmGameSession.Play.cs` (`RequestReDeal`، `RequestChooseTrump`)، `TrumpUILogic.cs` | ندارد |
| 7 | `HokmGameSession.cs` (`MyPlayerIndex`)، `Player.cs` (`TeamIndex`) | `FriendlyMatch` (`OnLobbyMessage`) |
| 8 | `HokmGameSession.Play.cs` (`IE_CompleteTrickTransition`) | ندارد |
| 9 | ندارد | تنظیمات مچ، متد `OnUserStartMatching` |

---

## ۴. رفتارهای عمدی که تغییر نمی‌کنند

| رفتار | چرا عمدی است | کار ما |
|---|---|---|
| برش برای برش‌دهنده همان لحظه نمایش داده می‌شود | بازیکن باید بازخورد فوری بگیرد | تغییر نمی‌کند |
| برش برای بقیه بعد از رسیدن بسته نمایش داده می‌شود | بقیه باید حرکت تأییدشده را ببینند | تغییر نمی‌کند |
| انیمیشن فوری کارت با retry و rollback | بازی بدون انتظار برای شبکه روان می‌ماند | تغییر نمی‌کند |
| اجرای منطق بازی و بات روی کلاینت | معماری فعلی بازی `TurnBase_deterministic` است | تغییر نمی‌کند |

---

## ۵. کارهایی که فقط تو می‌توانی انجام بدهی

| # | کار | چرا لازم است | روی کدام تسک اثر دارد |
|---|---|---|---|
| 1 | اعمال تغییر بخش ۹ و شمردن پیام `[Reward] Missing session id` در لاگ سرور | نشان می‌دهد شناسه سشن چند بار خالی است و آیا می‌شود این حالت را هم بست | ۱ |
| 2 | پیدا کردن API نتیجه سشن در مستندات Tetra | بدون آن نمی‌شود برنده را در سرور تأیید کرد | ۲ |

---

## ۶. ترتیب پیشنهادی

| مرحله | کار | انجام‌دهنده | شرط شروع |
|---|---|---|---|
| 1 | تسک‌های ۳، ۴ و ۶ | من، با انتشار آپدیت کلاینت توسط تو | تأیید تو |
| 2 | تسک ۸ در همان آپدیت یا آپدیت بعدی | من | بعد از مرحله ۱ |
| 3 | بررسی لاگ `Missing session id` و `[RpcError]` | تو | چند روز بعد از تسک ۱ |
| 4 | تسک ۱۳: سیستم قوانین، طبق بخش ۱۱ | من | پایان مراحل ۱ و ۲ |
| 5 | تسک ۱۴: سیستم بات، طبق بخش ۱۲ | من | هم‌زمان با مرحله ۲ بخش ۱۱ |
| موازی | تسک ۲ | بعد از مشخص شدن API | جواب مستندات Tetra |

---

## ۷. قوانین انتشار برای بازی زنده

| قانون | دلیل |
|---|---|
| منطق `Net_*` در آپدیت عادی تغییر نکند | نسخه‌های مختلف در یک میز ممکن است نتیجه متفاوت بگیرند و desync شوند |
| جدا کردن قوانین نباید رفتار حکم را تغییر دهد | حتی ترتیب رخدادها و مصرف عدد تصادفی باید ثابت بماند |
| تغییر مود جدید اول روی سرور منتشر شود | `ClaimMatchReward` کاربر با مود ناشناخته را `IsCheater` می‌کند |
| تغییر سرور فوری است، تغییر کلاینت نه | نسخه‌های قدیمی تا آپدیت یا Force Update باگ را نگه می‌دارند |

---

## ۸. تخمین مودهای جدید

| کار | سمت | روز کاری |
|---|---|---|
| آماده‌سازی مشترک: رفع باگ‌ها، جدا کردن قوانین با تست، فاز خواندن، منوی انتخاب بازی، یکی کردن نام میزها | هر دو | ۱۳ تا ۲۰ |
| ترنیب | بیشتر کلاینت | ۸ تا ۱۲ |
| شلم | بیشتر کلاینت | ۱۴ تا ۲۰ |
| بلوط | بیشتر کلاینت | ۱۷ تا ۲۴ |
| **ترنیب به‌همراه آماده‌سازی** | هر دو | **۲۱ تا ۳۲** |
| **هر سه مود به‌همراه آماده‌سازی** | هر دو | **۵۲ تا ۷۶** |

| جای تکرار نام میز در سرور | باید برای مود جدید اضافه شود |
|---|---|
| `ClaimMatchReward` | بله |
| `GetEntryCost` در هر تنظیم مچ | بله |
| `redealPrices` | بله |
| لیست داخل `RecordRewardedMatch` | بله |
| `TablesData` | بله |

---

## ۹. تغییر سرور برای تسک ۱

| مورد | توضیح |
|---|---|
| جای تغییر | Entity با نام `Economy` |
| وضعیت | کامپایل و اجرا نشده؛ روی سرور اعمال نشده |
| داده جدید | `ServerFlexData["MatchReward"]["LastSessionId"]` |
| نیاز به کلاینت | ندارد؛ کلاینت فقط `callback.Success` را می‌خواند |

**تغییر اول:** کنار `MonthlySyncGate` این فیلد را اضافه کن.

```csharp
private static readonly object RewardSessionGate = new object();
```

**تغییر دوم:** در `ClaimMatchReward`، درست قبل از خط `PrepareMonthlySeasonForMatch(user);` این کد را بگذار.

```csharp
// One reward per game session. Empty IDs still pass and are only logged.
if (string.IsNullOrEmpty(gachaRewardSessionId))
{
    Debug.Log("[Reward] Missing session id: user=" + user.Id + " mode=" + modeName);
}
else
{
    bool alreadyRewarded;
    lock (RewardSessionGate)
    {
        alreadyRewarded =
            user.ServerFlexData["MatchReward"]["LastSessionId"].asStringDef("") == gachaRewardSessionId;

        if (!alreadyRewarded)
            user.ServerFlexData["MatchReward"]["LastSessionId"].asString = gachaRewardSessionId;
    }

    if (alreadyRewarded)
    {
        Debug.Log("[Reward] Duplicate ignored: user=" + user.Id + " session=" + gachaRewardSessionId);

        var duplicateResponse = new Newtonsoft.Json.Linq.JObject();
        duplicateResponse.Add("Status", "Success");
        duplicateResponse.Add("Mode", modeName);
        duplicateResponse.Add("IsWinner", isWinner);
        duplicateResponse.Add("XpGiven", 0);
        duplicateResponse.Add("TrophyChange", 0);
        duplicateResponse.Add("CoinsGiven", 0);
        duplicateResponse.Add("BoosterMultiplier", 1.0f);
        duplicateResponse.Add("Duplicate", true);
        response.Echo(duplicateResponse);
        return;
    }
}
```

| تست بعد از اعمال | نتیجه درست |
|---|---|
| یک بازی عادی را تا آخر برو | پاداش یک بار می‌آید و لاگ `Duplicate ignored` ندارد |
| یک بازی را تسلیم شو | جریمه یک بار اعمال می‌شود |
| بازی دوم را با همان حساب تمام کن | پاداش دوباره می‌آید، چون سشن جدید است |
| بازی دوستانه را تمام کن | مثل قبل پاداشی نمی‌دهد |

---

## ۱۰. پیدا کردن خطای `Exception has been thrown by the target of an invocation`

| مورد | توضیح |
|---|---|
| معنی خطا | یک متد `[RPC]` خطا داده و موتور فقط پوشش بیرونی آن را لاگ کرده است |
| مظنون اصلی | `GetRoomPlayerCount` در Entity با نام `LiveKit`؛ کلاینت هر ۲ ثانیه صدایش می‌زند و اگر اتاق نباشد خطا می‌دهد |
| مظنون‌های دیگر | `JoinVoiceRoom` و `CreateVoiceRoom` که عمداً `throw` دارند؛ RPCهای بدون `try` مثل `ClaimMatchReward` |
| وضعیت | از خواندن کد به دست آمده و با لاگ تأیید نشده؛ کدها کامپایل نشده‌اند |

**قدم اول:** یک LiveScript جدید با این کد بساز. رفتار هیچ RPC را تغییر نمی‌دهد و خطای واقعی را لاگ می‌کند.

```csharp
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TetraEngine.Runtime;
using TetraEngine.Data;

public class RpcExceptionLogger : LiveScript
{
    [ThreadStatic] private static bool isLogging;
    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();

    public override void OnStartup()
    {
        AppDomain.CurrentDomain.FirstChanceException += OnFirstChance;
        Debug.Log("RpcExceptionLogger is started");
    }

    public override void OnDestroy()
    {
        AppDomain.CurrentDomain.FirstChanceException -= OnFirstChance;
    }

    private void OnFirstChance(object sender, FirstChanceExceptionEventArgs e)
    {
        var wrapper = e.Exception as TargetInvocationException;
        if (wrapper == null || wrapper.InnerException == null || isLogging) return;

        isLogging = true;
        try
        {
            Exception inner = wrapper.InnerException;
            string stack = inner.StackTrace ?? "";
            string key = inner.GetType().Name + "|" + inner.Message + "|" + stack.Split('\n')[0];

            int count;
            lock (counts)
            {
                if (counts.Count > 500) counts.Clear();
                counts.TryGetValue(key, out count);
                count++;
                counts[key] = count;
            }

            // Log the first hit, then once per 100 hits, to survive bursts.
            if (count == 1 || count % 100 == 0)
            {
                if (stack.Length > 1500) stack = stack.Substring(0, 1500);
                Debug.Log("[RpcError] count=" + count + " " + inner.GetType().Name + ": " + inner.Message + "\n" + stack);
            }
        }
        catch { }
        finally
        {
            isLogging = false;
        }
    }
}
```

**قدم دوم:** در Entity با نام `LiveKit`، داخل `GetRoomPlayerCount` این بخش را عوض کن.

| الان | بعد از تغییر |
|---|---|
| اگر اتاق نباشد و `voice_match_` نباشد، `throw new Exception("اتاق وجود ندارد")` | `if (room == null) return 0;` |

| نتیجه | توضیح |
|---|---|
| کلاینت | به‌جای عدد قبلی، عدد ۰ می‌بیند؛ نیاز به آپدیت ندارد |
| لاگ | اگر مظنون درست باشد، موج خطاها کم می‌شود |
| بعد از پیدا شدن منبع‌ها | `RpcExceptionLogger` را حذف کن |

---

## ۱۱. نقشه سیستم قوانین (تسک ۱۳)

| مرحله | کار | خروجی | روز کاری (تخمین) | روی کاربران فعلی اثر دارد؟ |
|---|---|---|---|---|
| 1 | تست مرجع حکم بیرون از Unity، با seed ثابت | ثبت رفتار فعلی پخش، بازی، برنده و امتیاز | ۲ تا ۳ | نه |
| 2 | جدا کردن `IGameRules` و ساخت `HokmRules` | همان رفتار حکم، پشت یک رابط جدید | ۳ تا ۵ | نباید؛ با تست مرجع کنترل می‌شود |
| 3 | ثبت مرکزی مود در کلاینت و سرور | افزودن مود بدون پخش شدن نامش در چند فایل | ۲ تا ۳ | نه |
| 4 | فاز خواندن با تایمر، AFK، بات و reconnect | زیرساخت مشترک هر سه مود | ۴ تا ۶ | نه؛ فقط مودهای جدید از آن استفاده می‌کنند |
| 5 | منوی انتخاب بازی | ورود کاربر به مود جدید | ۱ تا ۲ | بعد از فعال شدن مود جدید |
| 6 | ترنیب به‌عنوان اولین مود واقعی | آزمودن سیستم با یک بازی واقعی | ۸ تا ۱۲ | فقط میزهای جدید |

| چیزی که پشت `IGameRules` می‌رود | حکم | ترنیب | شلم | بلوط |
|---|---|---|---|---|
| دسته کارت | ۵۲ | ۵۲ | ۵۲ | ۳۲ |
| ترتیب پخش | ۵-۵-۴-۴ | معمولاً ۱۳ کارت | ۱۲ کارت و ۴ کارت وسط | طبق نسخه انتخابی |
| انتخاب حکم | حاکم بعد از ۵ کارت | خواندن | خواندن و گرفتن کارت‌های وسط | چند دور خواندن |
| کارت‌های مجاز | پیروی از خال | پیروی از خال | پیروی از خال | پیروی، بریدن و بالا زدن |
| قدرت کارت | ترتیب عادی | ترتیب عادی | ترتیب عادی | ترتیب مخصوص حکم |
| پایان دور | ۷ دست | همه دست‌ها | همه دست‌ها | همه دست‌ها |
| امتیاز | برد دور و کُت | طبق خواندن | امتیاز کارت و دست | امتیاز کارت و اعلان‌ها |

| قانون طراحی | دلیل |
|---|---|
| سیستم فقط برای نیاز همین سه مود ساخته می‌شود | زبان یا موتور قانون‌نویسی عمومی هزینه زیادی دارد و الان لازم نیست |
| شبکه، پیش‌بینی کارت، تایمر و catch-up در سشن می‌مانند | این بخش‌ها سالم‌اند و نباید برای هر مود کپی شوند |
| قوانین هر مود C# خالص و بدون Unity هستند | بدون اجرای بازی تست می‌شوند |
| قوانین و نتیجه‌شان باید قطعی باشند | همه کلاینت‌های یک میز باید نتیجه یکسان بگیرند |
| قوانین حکم تغییر نمی‌کنند و فقط جابه‌جا می‌شوند | کاربران فعلی نباید تفاوتی ببینند |

---

## ۱۲. نقشه سیستم بات (تسک ۱۴)

| لایه | کارش | برای هر مود جدا نوشته می‌شود؟ |
|---|---|---|
| قوانین (`IGameRules`) | کارت مجاز، قدرت کارت، امتیاز کارت | بله، ولی جزو تسک ۱۳ است |
| نمای بات | دست خود بات، کارت‌های بازی‌شده، یار، حکم؛ بدون دیدن دست بقیه | نه |
| بازی کارت | کارت سر، کمترین کارت برنده، رد دادن، کمک به یار | نه |
| تنظیم مود | وزن‌هایی مثل ارزش گرفتن یک دست یا کارت امتیازی | بله، چند عدد |
| خواندن | تخمین قدرت دست و انتخاب خواندن یا حکم | بله، کوچک‌ترین بخش مخصوص مود |

| سطح بات | روش | برای مود جدید چه می‌خواهد؟ |
|---|---|---|
| آسان | کارت مجاز تصادفی | هیچ |
| متوسط | قوانین ساده لایه بازی کارت | چند عدد تنظیم |
| سخت | همان لایه با وزن‌های کامل | تنظیم و تست بات در برابر بات |

| مرحله | کار | روز کاری (تخمین) |
|---|---|---|
| 1 | جدا کردن بات از `HokmGameSession` با همان رفتار حکم | جزو مرحله ۲ بخش ۱۱ |
| 2 | تست خودکار بات در برابر بات، بیرون از Unity | ۱ تا ۲ |
| 3 | خواندن و تنظیم ترنیب | جزو تخمین ترنیب |
| 4 | شبیه‌سازی Monte Carlo برای بات سخت، فقط اگر لازم شد | ۳ تا ۵ (اختیاری) |

| نکته | توضیح |
|---|---|
| تغییر تصمیم بات | desync نمی‌سازد، چون فقط یک کلاینت تصمیم می‌گیرد و نتیجه را با `NetCall` می‌فرستد |
| Monte Carlo | روی گوشی تست نشده؛ زمان پردازش باید اندازه‌گیری شود |
| عدالت بازی | بات نباید از دست بقیه استفاده کند، حتی اگر در حافظه کلاینت موجود باشد |

---

## ۱۳. RPC سرور برای لاگ desync (تسک ۸)

این کد را داخل Entity با نام `Economy` و کنار متدهای دیگر اضافه کن. باید **قبل از** آپدیت کلاینت منتشر شود.

```csharp
    private static readonly object RoundHashGate = new object();
    private static readonly System.Collections.Generic.Dictionary<string, string> RoundHashes =
        new System.Collections.Generic.Dictionary<string, string>();
    private static int roundHashChecks = 0;
    private static int roundHashMismatches = 0;

    [RPC]
    public void ReportRoundHash(RPCResponse response, User user, FlexData request)
    {
        string sessionId = request["SessionId"].asStringDef("");
        int round = request["Round"].asIntDef(0);
        string hash = request["Hash"].asStringDef("");
        string version = request["Version"].asStringDef("");

        if (sessionId.Length == 0 || sessionId.Length > 128 || hash.Length == 0 || hash.Length > 16 || version.Length > 32)
        {
            response.Echo("Ignored");
            return;
        }

        string key = sessionId + ":" + round;
        string current = hash + "@" + version;
        string first = null;
        bool isMismatch = false;
        bool logSummary = false;
        int checks = 0;
        int mismatches = 0;

        lock (RoundHashGate)
        {
            if (RoundHashes.Count > 20000) RoundHashes.Clear();

            if (!RoundHashes.TryGetValue(key, out first))
            {
                RoundHashes[key] = current;
            }
            else
            {
                roundHashChecks++;
                isMismatch = !first.StartsWith(hash + "@");
                if (isMismatch) roundHashMismatches++;
                logSummary = roundHashChecks % 200 == 0;
            }

            checks = roundHashChecks;
            mismatches = roundHashMismatches;
        }

        if (isMismatch)
            Debug.Log("[Desync] session=" + sessionId + " round=" + round + " first=" + first + " now=" + current + " user=" + user.Id);

        if (logSummary)
            Debug.Log("[DesyncCheck] checks=" + checks + " mismatches=" + mismatches);

        response.Echo("OK");
    }
```

| لاگ سرور | معنی |
|---|---|
| `[DesyncCheck] checks=... mismatches=...` | هر ۲۰۰ مقایسه یک‌بار؛ نسبت desync را نشان می‌دهد |
| `[Desync] session=... first=... now=...` | دو کلاینت در یک دور به نتیجه متفاوت رسیده‌اند |

---

## ۱۴. چک‌لیست تست قبل از انتشار آپدیت

| انجام شد | تست | نتیجه درست |
|---|---|---|
| ☑ | یک بازی عادی تا برگشت به منو (قبل از مرحله ۷) | بدون خطای گیم‌پلی |
| ☐ | کامپایل در Unity بعد از مرحله ۷ | Console خطای کامپایل ندارد |
| ☐ | بازی کامل با بات بعد از مرحله ۷ | پخش، حکم، برش، امتیاز و حاکم بعدی مثل قبل است |
| ☐ | بازی با یک کلاینت نسخه قبلی و یک کلاینت نسخه جدید | لاگ `[Desync]` نمی‌آید و بازی تا آخر هم‌زمان می‌ماند |
| ☐ | AFK شدن تا بازی کردن بات به‌جای تو | بات کارت مجاز بازی می‌کند و نوبت گیر نمی‌کند |
| ☐ | AFK شدن خودت تا پایان بازی و ۶۰ ثانیه ماندن در صفحه نتیجه | در صفحه می‌مانی و باخت دوم ثبت نمی‌شود |
| ☐ | اول میز عادی، بعد AFK و اخراج از بازی دوستانه | جام و XP عوض نمی‌شوند |
| ☐ | ReDeal و انتخاب سریع حکم | حکم نادیده گرفته می‌شود و پخش جدید می‌آید |
| ☐ | ReDeal با سکه ناکافی یا اینترنت قطع | پیام خطا می‌آید و دکمه دوباره فعال می‌شود |
| ☐ | ReDeal وقتی کمتر از ۵ ثانیه مانده | پیام می‌آید و سکه کم نمی‌شود |
| ☐ | اعمال RPC بخش ۱۳ روی سرور، `desyncSamplePercent` روی ۱۰۰ و بازی با دو کلاینت | لاگ `[Desync]` نمی‌آید |
| ☐ | برگرداندن `desyncSamplePercent` به ۱۰ قبل از بیلد | مقدار Inspector برابر ۱۰ است |
| ☐ | اصلاح `items` در `PalaceInventoryView`، قبل از آپدیتی که Gacha را فعال می‌کند | `NullReferenceException` نمی‌آید |
