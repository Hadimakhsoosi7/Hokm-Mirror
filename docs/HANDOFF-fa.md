# سند تحویل پروژه حکم‌باز — برای برنامه‌نویس جدید

تاریخ: 2026-11-11 · نسخه بازی: `1.78` (کد `178`) · برنچ پایه: `main`

این سند نقطه شروع است. اول بخش ۰ تا ۳ را بخوان (حدود ۲۰ دقیقه)، بقیه را وقتی سراغ همان بخش رفتی.
جزئیات عمیق‌تر در اسناد دیگر است و در بخش ۱۰ لینک شده‌اند.

---

## ۰. خلاصه در ۷ خط

1. بازی کارتی آنلاین «حکم» و چند مود دیگر (شلم، ترنیب، کودتا، دنیای وارونه، گنج، رعد و برق، Liars) برای Android.
2. Unity `6000.3` + URP، زبان C#، متن فارسی با `RTLTMPro`.
3. بک‌اند: **Tetra** (SDK در `Assets/TetraSDK/`، سرور جداگانه). سرور اسکریپت‌هایی به اسم **Entity** دارد که کلاینت با `entity.RPC(...)` صدا می‌زند.
4. منطق بازی روی **همه کلاینت‌ها** به‌صورت deterministic اجرا می‌شود؛ سرور فقط پیام `Net_*` را پخش می‌کند.
5. کد ما فقط در `Assets/_Scripts/` است (~۵۴ هزار خط، یک پوشه برای هر قابلیت).
6. هر مارکت (بازار، مایکت، نسخه مستقیم) برنچ جدا دارد؛ `main` پایه مشترک است.
7. تغییر سرور از کلاینت جداست و **دستی** روی پنل Tetra نصب می‌شود.

---

## ۱. قوانین سخت (قبل از هر کاری)

| قانون | چرا |
|---|---|
| هرگز چیزی زیر `Assets/TetraSDK/` تغییر نده | SDK شخص ثالث است؛ فقط بخوان |
| `ServerReference/HokmbazServer/` کپی محلی سرور حکم‌باز است | برای بررسی |
| فایل‌های `ServerReference/HokmbazServer/Data/*.db` و بکاپ‌ها را بدون اجازه دست نزن | داده واقعی سرور در آن است |
| `ServerReference/BezanBahadorServer/` کپی سرور بازی بزن‌بهادر است | فقط مرجع و فقط‌خواندنی |
| هر دو کپی سرور باید بیرون از `Assets/` بمانند | تا Unity فایل‌های سرور، از جمله DLLهای موقت، را وارد نکند و خطای بارگذاری اسمبلی رخ ندهد |
| `GachaDevelopment/.../GachaRuntime` منسوخ است | کد فعلی گاچا: `GachaAdditive` |
| پوشه‌های third-party (TextMesh Pro، RTLTMPro، LeanTween، EnhancedScroller، UI Kitها، Plugins، GooglePackages، GA-SDK) را تغییر نده | آپدیت پکیج خرابشان می‌کند |
| منطق `Net_*` را در آپدیت عادی عوض نکن | نسخه قدیم و جدید در یک میز desync می‌شوند |
| رفتار حکم را هنگام کار روی مود دیگر عوض نکن؛ کد جدید پشت شرط مود | همان دلیل |

همین قوانین در `CLAUDE.md` و `AGENTS.md` ریشه پروژه هم هست.

---

## ۲. راه‌اندازی

| مورد | مقدار |
|---|---|
| Unity | `6000.3` با ماژول Android |
| صحنه‌های build | `LoginScene` → `Menu` → `GameScene - Copy` (نام واقعی صحنه بازی همین است) |
| شناسه اپ | `Com.awringames.Hokmbaz`، IL2CPP، Min SDK 25 |
| تست بیرون از Unity | .NET SDK 9 |
| پکیج‌های مهم | Addressables، Input System، Mobile Notifications، Newtonsoft، GameAnalytics، UMI (کیبورد)، rlottie |

اجرای تست‌ها (بدون Unity، چند ثانیه):

```bash
powershell -File Tests/HokmRules/Run.ps1
```

```bash
powershell -File Tests/BotArena/Run.ps1
```

- `HokmRules`: تست قوانین همه مودها + مقایسه با `golden.txt`. وضعیت فعلی: **پاس** (۱۳۱۴ خط).
- `-Update` فقط وقتی که عمداً قانونی را عوض کرده‌ای.
- `BotArena`: مسابقه بات‌ها برای سنجش قدرت.

---

## ۳. معماری

### ۳.۱ جریان کلی

```
LoginScene ── LoginManager: اتصال Tetra، Login، بن/حساب محدود، بازیابی سشن قبلی
   │
Menu ─────── منوها، فروشگاه، کلن، چت، دوستان، لیدربرد، انتخاب میز
   │            MatchmakingManager → TetraServer.Match.Make / Lobby دوستانه
   │
GameScene ── HokmGameSession (GameSessionBase) + HokmUIManager + CardDealAnimator
```

### ۳.۲ مدل شبکه بازی (مهم‌ترین مفهوم پروژه)

```
کلیک بازیکن → Request*() → NetCall("Net_*", args) → سرور پخش می‌کند
           → روی هر ۴ کلاینت Net_*() اجرا می‌شود → state عوض می‌شود → event → UI
```

| قانون طلایی | اگر رعایت نشود |
|---|---|
| state بازی فقط داخل `Net_*` (و کدی که از آن صدا زده می‌شود) عوض شود | desync |
| قوانین و بات `UnityEngine.Random`، زمان یا API یونیتی نداشته باشند؛ تصادف فقط از `roundSeed` | desync |
| تصمیم بات و تایم‌اوت فقط روی **یک** کلاینت گرفته و با `NetCall` فرستاده شود | حرکت تکراری |
| `Request*` فقط پیام بفرستد | desync |
| UI فقط به event گوش دهد و هنگام `IsCatchingUp` انیمیشن/صدا اجرا نکند | به‌هم‌ریختگی بعد از reconnect |

**Reconnect = بازپخش همه پیام‌های سشن** (Catch-up). پس هر stateی که فقط از `Net_*` ساخته شود، بعد از reconnect خودش درست می‌شود.

کارت خودی optimistic نمایش داده می‌شود (retry/timeout/rollback در `HokmGameSession.Play.cs`) و echoی `Net_PlayCard` آن را قطعی می‌کند.

### ۳.۳ ارتباط با سرور (Entity/RPC)

```csharp
Entity e = TetraServer.EntityManager.GetEntity("Economy", "Manager");
e.RPC("LoginOrRegister", (RPCCallBack cb) => { if (cb.Success) ... });
```

- داده بازیکن (سکه، XP، ...) در `TetraServer.ClientFlexData` است و با event تغییر می‌کند.
- کد Entityها روی سرور است (در کپی محلی، داخل `ServerReference/HokmbazServer/Data/Setup.db` ذخیره شده). سرور ~۳۰ Entity، ۱۳ Match config و ۷ Leaderboard دارد.
- Entityهایی که کلاینت صدا می‌زند: `Economy`، `MatchEconomy`، `DailyReward`، `Profile`، `Avatar`، `SocialMedia`، `Leaderboard`، `ClanAccess`، `GachaInventory`، `GoldenPath`، `Booster`، `Donation`، `Promo`، `QuickChat`، `ThrowableManager`، `SkinShop`، `TablesConfig`، `FreeCompetition`، `FriendlyMatch`، `LiveKit`، `Announcement`، `SpecialOffersV2`، `Settings/ChatAccess`، `Global/GameSetup`.
- **قانون انتشار:** تغییر سرور فوری روی همه اثر دارد، تغییر کلاینت فقط بعد از آپدیت. پس برای مود یا قابلیت جدید **اول سرور** منتشر شود (مثلاً `ClaimMatchReward` مود ناشناخته را `IsCheater` می‌کند).

---

## ۴. نقشه بخش‌ها

ستون «وضعیت»: ✅ پایدار · ⚠️ کار باز دارد · 🧪 کد شده، تست واقعی نشده

### ۴.۱ هسته بازی

| بخش | پوشه / فایل اصلی | کار | وضعیت |
|---|---|---|---|
| مدل کارت | `Core/Card.cs`، `Deck.cs`، `Player.cs`، `TrickManager.cs`، `GamePhase.cs` | کارت، دست، دور | ✅ |
| قوانین مودها | `Core/IGameRules.cs` → `StandardTrickRules.cs` → `HokmRules`، `ShelemRules`، `TarneebRules`، `CoupRules`، `UpsideRules`، `TreasureRules`، `ThunderRules` | هر چیزی که بین مودها فرق دارد | ✅ تست خودکار؛ مودهای جدید 🧪 در Unity |
| Liars | `Core/LiarsGame.cs`، `LiarsBotPolicy.cs`، `HokmGameSession.Liars.cs`، `Liars/` | مود جدا، مسیر خودش را دارد | ✅ (آخرین commit) |
| ثبت مود | `Core/GameModes.cs` | نام مود → Rules و Bot | ✅ |
| بات | `Core/IBotPolicy.cs`، `*BotPolicy.cs`، `GenericBotPolicy.cs`، `SearchBotPolicy.cs`، `WorldSampler.cs`، `RoundSimulator.cs` | تصمیم بات (Hard از جستجو استفاده می‌کند) | ✅ |
| تنظیم میز | `Core/GameModeConfig.cs`، `HokmMatchConfig.cs`، `TablesConfig/` | ورودی، تعداد دست، قوانین از `TablesData` سرور | ✅ |

### ۴.۲ سشن بازی — `HokmGameSession/` (partial class، هر فایل یک مسئولیت)

| فایل | مسئولیت |
|---|---|
| `HokmGameSession.cs` | state، eventها، `MyPlayerIndex`، AFK، Suspend، GiveUp، QuickChat، Throwable |
| `.Rounds.cs` | شروع/پایان دور و مسابقه، انتخاب Rules از `ModeName`، `EndMatch` و درخواست پاداش |
| `.Play.cs` | انتخاب حکم، بازی کارت (optimistic + ACK)، پایان دست، ReDeal |
| `.Bidding.cs` / `.Kitty.cs` | خواندن و کارت‌های وسط (شلم/ترنیب) |
| `.Timer.cs` | تایمر نوبت، تایم‌اوت، بازی خودکار به‌جای AFK |
| `.Bot.cs` / `.SearchBot.cs` | اجرای حرکت بات و authority واحد بات |
| `.CatchUp.cs` + `TetraGameSessionCatchUpBudget.cs` + `TetraGameSessionSandboxClock.cs` | بازپخش بودجه‌دار و ساعت deterministic |
| `.Desync.cs` | هش state برای تشخیص desync |
| `.Gacha.cs` / `.Tutorial.cs` | صندوق پایان بازی، آموزش مود |
| `HokmGameplayLifecycleHandler.cs` | Pause/Resume، heartbeat، بررسی شبکه پس از برگشت |

### ۴.۳ UI بازی

| بخش | فایل |
|---|---|
| مدیر اصلی UI | `UI/HokmUIManager.cs` |
| منطق‌های جدا | `HokmUIManager/*UILogic.cs` (پخش و نوبت، حکم، خواندن، Kitty، امتیاز شلم، نتیجه، پروفایل بازیکن، چت/سیستم، مودهای Thunder/Treasure/Upside)، `HokmAfkOverlayUI.cs`، `TableBackgroundManager.cs` |
| انیمیشن کارت | `Visuals/CardDealAnimator.cs`، `CardView.cs`، `CardInteraction.cs` |
| تایمر | `Timer/` |
| سازنده‌های UI مود (Editor) | `Shelem/Editor/*UIBuilder.cs`، `Liars/Editor/`، `ModeTutorial/Editor/` — از منوی `Tools` یونیتی اجرا می‌شوند |

### ۴.۴ ورود و شبکه

| بخش | فایل | نکته |
|---|---|---|
| Login | `Network/LoginManager.cs` | شرایط استفاده، اتصال، timeout، بن، بازیابی سشن قبلی |
| مچ‌میکینگ و لابی دوستانه | `Network/MatchmakingManager.cs`، `FriendlyMatch/FriendlyMatchUIManager.cs` | نام مود → `matchKey` |
| قطع اتصال | `Network/ConnectionMonitor.cs` | reconnect داخل بازی |
| بازیابی حساب با پیامک | `SMSManager/` | سرور HTTP جدا: `sv1.hokmbaz.ir` |
| آپدیت اجباری | `Update/UpdateManager.cs` | از Tetra |

### ۴.۵ اقتصاد و فروشگاه

| بخش | فایل | Entity |
|---|---|---|
| سکه/اسکناس | `Client/CurrencyManager.cs`، `NotEnoughCurrencyManager.cs` | `Economy` |
| پاداش روزانه | `Client/DailyRewardManager.cs` | `DailyReward` |
| XP و Level | `Progress/` | — |
| فروشگاه IAP | `Shop/` (`ShopManager`، `IStoreBridge`) | `TetraServer.Market` |
| پیشنهاد ویژه | `SpecialOfferPanel/` | `SpecialOffersV2` |
| مسیر طلایی (Pass) | `GoldenPath/` | `GoldenPath` |
| گاچا/صندوق | `Gacha/`، `Chest/`، `HokmGameSession.Gacha.cs` | `GachaInventory` |
| بوستر، اسکین، کد تخفیف، اهدا | `Booster/`، `SkinShop/`، `Promo/`، `Donation/` | هم‌نام |
| ReDeal پولی | `ReDeal/MatchEconomyManager.cs` | `MatchEconomy` |
| کاخ (Palace) | `Palace/` | `docs/Palace-fa.md` |

**نکته مهم فروشگاه:** روی `main` هیچ کلاسی `IStoreBridge` را پیاده نکرده، پس خرید روی `main` کار نمی‌کند. پیاده‌سازی هر مارکت روی برنچ خودش است (`MyketStoreBridge`، `BazaarStoreBridge`، `WebStoreBridge`). بخش ۶ را ببین.

### ۴.۶ اجتماعی و رقابتی

| بخش | پوشه | نکته |
|---|---|---|
| کلن | `Clan/` (`ClanService`، `TetraClanGateway`، `ClanMenuView`) | سرور: `ClanAccess`؛ هدیه Golden Pass و لیدربرد هفتگی کلن جدیدند |
| چت عمومی و کلن | `Chat/` | اموجی، استیکر، کیبورد، Shadow-ban، دسترسی با شماره تلفن |
| چت سریع و استیکر داخل بازی | `QuickChat/`، `Stickers/`، `Throwable/` | در بررسی قبلی، هر دو فراخوانی `GetEntity` در `QuickChatManager.cs` با تعریف `static` در Tetra SDK تطبیق داشتند. کامپایل Unity پس از انتقال کپی‌های سرور هنوز تأیید نشده است. |
| دوستان، صندوق پیام | `Friends/`، `Inbox/` | API خود Tetra |
| لیدربرد و جایزه ماهانه | `LeaderBoard/`، `Badges/` | `Leaderboard` |
| چت صوتی | `VoiceChat/`، `Assets/SRLivekit` | LiveKit |
| مسابقه رایگان، اطلاعیه، اخبار، نوتیفیکیشن، امتیازدهی | `MainMenuUI/FreeCompetition*`، `AnnouncementPanel/`، `News/`، `Notification/`، `Rate/` | |
| پروفایل و آواتار | `Client/Profile*`، `Profile/`، `Avatar/`، `ProfileSocialMedia/` | |
| آنالیتیکس | `Analytics/AnalyticsManager.cs` | فقط `Initialize`؛ رویدادی ثبت نمی‌شود |

---

## ۵. سرور

| مورد | توضیح |
|---|---|
| کد زنده | روی سرور Tetra؛ از پنل Tetra ویرایش می‌شود |
| دیتابیس تنظیمات کپی حکم‌باز | `ServerReference/HokmbazServer/Data/Setup.db` (LiteDB)، برای بررسی |
| دیتابیس‌های کپی بزن‌بهادر | `ServerReference/BezanBahadorServer/Data/*.db`، فقط برای مراجعه |
| فایل‌ها و یادداشت‌های تغییرات سرور | `ServerUpdates/<قابلیت>/` همراه با `README-fa.md` و مراحل اعمال |
| روش اعمال | صاحب پروژه تغییرات را دستی روی سرور اصلی اعمال می‌کند. پس از اعمال، لاگ سرور بررسی می‌شود. |
| تاریخ پنل | فرمت `MM/DD/YYYY` است؛ اشتباه خواندنش شبیه باگ «پک غیرفعال» می‌شود |

تغییرهای فعلی `ServerUpdates`: `ClanGoldenPassGift`، `ClanWeeklyLeaderboard`، `MonthlyLeaderboardPrize`، `SwearWordDetector`، `SwearWordSync`. وضعیت نصب هرکدام را از صاحب پروژه بپرس.

---

## ۶. برنچ‌ها و انتشار

| برنچ | کاربرد | وضعیت |
|---|---|---|
| `main` | توسعه؛ پایه مشترک همه مارکت‌ها | فعال |
| `myket` | build مایکت + `MyketStoreBridge` | ~۳۰۰ commit واگرا از `main` |
| `cafebazaar` | build کافه‌بازار + Poolakey + `BazaarStoreBridge` | ~۳۰۰ commit واگرا |
| `Direct_Android` | نسخه مستقیم + `WebStoreBridge` | ۳۳ commit جلو، ۲۸ عقب |
| `master` | **قدیمی** (مارس 2026)؛ ۶۹۸ commit عقب | استفاده نشود |

روال: کار روی `main` → همان commitها به برنچ هر مارکت منتقل می‌شوند → build از برنچ مارکت.
قبل از انتشار: چک‌لیست بخش ۱۴ در `GameplayTasks-fa.md` و تست چندکلاینته.

---

## ۷. افزودن یک مود جدید (خلاصه)

1. `Core/XxxRules.cs` (از `StandardTrickRules` ارث ببر) + `Core/XxxBotPolicy.cs`.
2. یک خط در `Core/GameModes.cs` و `HokmMatchConfig.cs` و `MatchmakingManager.cs`.
3. اگر فاز جدید دارد: partial جدید در `HokmGameSession/` و `*UILogic` جدید.
4. تست در `Tests/HokmRules/` و افزودن فایل به `Run.ps1`.
5. سرور: Match، ورودی، پاداش، لیست میز — **قبل از** کلاینت.

راهنمای کامل: `docs/AddGameMode-fa.md` و `docs/NewModes-Checklist-fa.md`.

---

## ۸. کارهای لازم با اولویت

P0 = قبل از انتشار بعدی / ریسک پول و امنیت · P1 = پایداری بازی · P2 = کارایی و کیفیت · P3 = تمیزکاری.
کدهای `HOKM-xxx` در `Assets/Hokm_Tetra_Code_Audit_FA(1).md` توضیح کامل دارند.

### P0

| # | مشکل | کجا | چه باید کرد |
|---|---|---|---|
| 1 | سرور `IsWinner` و امتیاز را از کلاینت قبول می‌کند؛ کلاینت دستکاری‌شده می‌تواند باخت را برد اعلام کند (HOKM-017، تسک ۲) | سرور: `Economy.ClaimMatchReward`؛ کلاینت: `HokmGameSession.Rounds.cs:715` | نتیجه را با `OnFinishedGame`/`FinishGame` سمت سرور مقایسه کن؛ اول API نتیجه سشن را در مستندات Tetra پیدا کن |
| 2 | RPC `NukeAllRooms` سمت سرور بررسی دسترسی ندارد؛ ابزارهای تست در کد انتشار مانده‌اند (HOKM-018) | سرور: `NukeAllRooms(User)`؛ کلاینت: `EconomyTester.cs`، `FlexDataSyncTester.cs`، `LeaderBoard/LeaderboardDevTools.cs` (داخل صحنه `Menu`) | روی سرور چک ادمین بگذار؛ ابزارها را از صحنه/build حذف یا پشت `#if UNITY_EDITOR` ببر |
| 3 | چند تغییر کد شده ولی تست نشده: تایمر AFK بعد از پایان بازی، جام در بازی دوستانه، سوختن سکه در ReDeal، لاگ desync | `GameplayTasks-fa.md` تسک‌های ۳، ۴، ۶، ۸ | تست چندکلاینته طبق بخش ۱۴ همان سند؛ RPC سرور تسک ۸ (بخش ۱۳) اول نصب شود |
| 4 | مودهای شلم، کودتا، وارونه، گنج، رعد و ترنیب فقط تست خودکار دارند | `docs/NewModes-Checklist-fa.md` | بازی واقعی ۴ کلاینت + reconnect قبل از باز کردن میزشان |
| 5 | هویت فرستنده `Net_*` بررسی نمی‌شود؛ هر کلاینت می‌تواند به‌جای دیگری حرکت بفرستد (HOKM-005، بخشی حل شده) | `HokmGameSession/*.cs` | محدودیت معماری Tetra است؛ راه‌حل (relay سرور یا قابلیت Tetra) باید تصمیم‌گیری شود، نه وصله سریع |

### P1

| # | مشکل | کجا | چه باید کرد |
|---|---|---|---|
| 6 | Login بسته `Giveup` دست‌ساز می‌فرستد و بدون تأیید سرور سشن را محلی پاک می‌کند (HOKM-016) | `Network/LoginManager.cs:485` (`ForceGiveUpFromLogin`) | مسیر رسمی GiveUp با ACK |
| 7 | اگر state گیر کند، راه خروجی (watchdog/resync) وجود ندارد (HOKM-019) | `HokmGameSession` | تشخیص ماندن طولانی در یک فاز + resync/خروج امن |
| 8 | آماده بودن Session بعد از Login state machine کامل ندارد (HOKM-011) | `LoginManager.cs`، `MatchmakingManager.cs` | stateهای Connecting → LoggedIn → SessionReady |
| 9 | بعد از restart برنامه، context کامل میز (دوستانه/پاداش) بازیابی نمی‌شود (HOKM-015) | `HokmGameSession.Rounds.cs` | یک `MatchContext` واحد از داده سشن |
| 10 | برنچ‌های مارکت ~۳۰۰ commit از `main` واگرا هستند | git | روال ثابت merge/cherry-pick + چک‌لیست؛ تفاوت برنچ‌ها را فقط به Bridge و تنظیمات build محدود کن |
| 11 | `ShopManager` در static constructor هر بار فایل لاگ را بازنویسی می‌کند و I/O بدون try/catch دارد؛ روی `main` کشف Bridge اولین `MonoBehaviour` صحنه را برمی‌دارد (HOKM-021) | `Shop/ShopManager.cs:19` و `:48` (روی همه برنچ‌ها) | try/catch، لاگ فقط در Debug build، Bridge با یک interface ثابت یا تنظیم صحنه |

### P2

| # | مشکل | کجا | چه باید کرد |
|---|---|---|---|
| 12 | replay تاریخی هنگام Catch-up هنوز GameObject/UI می‌سازد؛ hitch روی گوشی ضعیف (HOKM-010) | `HokmGameSession.CatchUp.cs`، UI Logicها | در Catch-up فقط state؛ UI یک‌بار در پایان |
| 13 | ۴۳۲ `Debug.Log` بدون خاموش‌شدن در release؛ `MyketIAB.enableLogging(true)`؛ فایل `shop_debug.txt` | سراسر، `MyketInit.cs:26` | `Debug.unityLogger.logEnabled = Debug.isDebugBuild` یا wrapper لاگ |
| 14 | ۳۷ بار `FindObjectOfType`، بعضی در مسیر داغ (مثلاً هر کارت) | مثلاً `HokmGameSession.Play.cs:108` | رفرنس cache شده |
| 15 | انتظار بی‌پایان در `WaitAndSetupFriends` (HOKM-013) | `UI/HokmUIManager.cs:393` | timeout |
| 16 | نام صحنه بازی `GameScene - Copy` و به‌صورت رشته hardcode | `ProjectSettings/EditorBuildSettings`، `LoadScene(...)` | تغییر نام با دقت (همه رفرنس‌ها) یا یک ثابت مرکزی |
| 17 | بات کودتا به `HokmBotPolicy` پیش‌فرض می‌افتد | `Core/GameModes.cs` | تأیید کن عمدی است |

### P3

| # | مشکل | کجا |
|---|---|---|
| 18 | کلاس‌های خیلی بزرگ | `Clan/ClanMenuView.cs` (۱۴۱۱ خط)، `Visuals/CardDealAnimator.cs` (۱۴۰۵) |
| 19 | پنج پیاده‌سازی مختلف جابجایی با کیبورد | `KeyboardOffset.cs`، `Chat/ChatKeyboardAdjuster.cs`، `MopsicusKeyboardAdjuster.cs`، `UMIKeyboardHandler.cs`، `Clan/ClanKeyboardLayout.cs` |
| 20 | فایل‌های اضافه داخل `Assets` | `_Scripts.zip`، `TetraSDK.zip`، `Hokm_Tetra_Code_Audit_FA(1).md`؛ اسکریپت‌های تست: `AudioTest`، `LeanTweenTest` و `CameraShakeTest` (در صحنه بازی)، `SessionDebugger`، `CustomLeaderBoardSample` |
| 21 | آدرس `sv1.hokmbaz.ir` در دو فایل تکرار شده | `SMSManager/AccountRecoveryClient.cs:25`، `PhoneRecoveryBridge.cs:30` |
| 22 | آنالیتیکس هیچ رویدادی ندارد | `Analytics/AnalyticsManager.cs` (تصمیم محصولی) |
| 23 | برنچ `master` قدیمی است ولی پیش‌فرض remote است | git — یا به‌روز یا بایگانی شود |

### رفتارهای عمدی (باگ نیستند، تغییر نده)

- برش برای خود بازیکن فوری، برای بقیه بعد از رسیدن بسته نمایش داده می‌شود.
- جریمه خروج با بستن برنامه نیست، چون ورودی میز قبلاً کم شده.
- شرط `"bazaa"` در مچ‌میکینگ سرور عمداً همین است.
- بات جایگزین بازیکن AFK/قطع همیشه `Hard` است.

---

## ۹. هفته اول پیشنهادی

| روز | کار |
|---|---|
| ۱ | راه‌اندازی، اجرای دو تست بخش ۲، خواندن بخش ۳ و `docs/AddGameMode-fa.md` بخش ۱ |
| ۲ | اجرای یک بازی کامل با ۲ دستگاه + یک reconnect؛ دنبال کردن یک کارت از `RequestPlayCard` تا UI در کد |
| ۳ | ساخت build یک مارکت از برنچش و شناخت تفاوتش با `main` |
| ۴ | شروع از P0 شماره ۳ (تست تغییرات آماده) — کم‌ریسک‌ترین راه آشنایی با کد |
| ۵ | با صاحب پروژه: وضعیت نصب `ServerUpdates` و تصمیم P0 شماره ۱، ۲ و ۵ |

---

## ۱۰. اسناد دیگر

| سند | محتوا |
|---|---|
| `Assets/Hokm_Tetra_Code_Audit_FA(1).md` | ممیزی فنی کامل با کدهای HOKM-001 تا 021 و تست‌های رگرسیون |
| `GameplayTasks-fa.md` | تسک‌های گیم‌پلی، تغییرات سرور، چک‌لیست قبل از انتشار (بخش ۱۴) |
| `docs/AddGameMode-fa.md` | راهنمای کامل افزودن مود (مثال شلم) |
| `docs/NewModes-Checklist-fa.md` | قدم‌های Unity و سرور برای مودهای جدید |
| `docs/LiarsMode-fa.md`، `Palace-fa.md`، `SearchBots-fa.md`، `FreeCompetition-fa.md`، `AnnouncementsV2-fa.md` | مستندات هر قابلیت |
| `ServerUpdates/*/README-fa.md` | نصب هر تغییر سرور |
| `CLAUDE.md`، `AGENTS.md` | قوانین پروژه و نقشه سریع |
