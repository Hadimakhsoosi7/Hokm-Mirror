# راهنمای افزودن مود بازی (با مثال شلم)

تاریخ بررسی: 2026-11-05، از روی کد و چهار کامیت `7e3d96cf`، `8e245720`، `cb3834f1` و `7fc6e56b`.

| وضعیت این راهنما | توضیح |
|---|---|
| نام فایل‌ها و متدها | با کد فعلی چک شد |
| شلم | در پروژه اضافه شد و کد واقعی‌اش الگوی بهتری از بخش ۶ است؛ `HokmGameSession.Kitty.cs`، `ShelemKittyUILogic.cs`، `ShelemScoreUILogic.cs` و منوی `Tools > Shelem > Build UI` را ببین |
| قوانین شلم | با تست خودکار پاس شد؛ بازی واقعی در Unity هنوز تست نشده |
| ترنیب | تست کامل چند کلاینته هنوز مانده (`GameplayTasks-fa.md` بخش ۱۵) |

---

## ۱. بازی چطور کار می‌کند

همه کلاینت‌های یک میز منطق بازی را خودشان اجرا می‌کنند. سرور فقط پیام‌ها را پخش می‌کند.

```
کلیک بازیکن → Request*  → NetCall("Net_*") → همه کلاینت‌ها → Net_* → تغییر state → event → UI
```

| قانون طلایی | اگر رعایت نشود |
|---|---|
| state بازی فقط داخل `Net_*` و کدی که از آن اجرا می‌شود عوض شود | desync |
| قوانین `Random` و زمان و Unity نداشته باشند؛ تصادف فقط از `seed` دور بیاید | desync |
| تصمیم بات و تایم‌اوت روی یک کلاینت گرفته و با `NetCall` فرستاده شود | چند حرکت هم‌زمان |
| `Request*` فقط پیام بفرستد و state بازی را عوض نکند | desync |
| UI فقط event گوش بدهد و در `IsCatchingUp` انیمیشن و صدا اجرا نکند | به‌هم‌ریختگی بعد از reconnect |
| رفتار حکم عوض نشود؛ کد جدید پشت شرط مود باشد | desync بین نسخه‌های قدیم و جدید |

Reconnect یعنی بازپخش همه پیام‌ها. هر state جدید اگر فقط از `Net_*` ساخته شود، خودش بعد از reconnect درست می‌شود.

---

## ۲. نقشه کد

| لایه | فایل | کارش | برای مود جدید |
|---|---|---|---|
| قرارداد قوانین | `Core/IGameRules.cs` | هر چیزی که بین مودها فرق دارد | شاید کمی گسترش |
| قوانین مشترک | `Core/StandardTrickRules.cs` | پیروی از خال، قدرت کارت، بریدن | معمولاً ارث‌بری |
| قوانین هر مود | `Core/HokmRules.cs`، `Core/TarneebRules.cs` | پخش، امتیاز، پایان بازی | **فایل جدید** |
| ثبت مود | `Core/GameModes.cs` | نام مود به قوانین و بات | **یک خط** |
| بات | `Core/IBotPolicy.cs`، `Core/TarneebBotPolicy.cs` | تصمیم بات | **فایل جدید** |
| تعداد امتیاز بازی | `Core/HokmMatchConfig.cs` | `TryGetWinsNeededForMode` | **یک خط** |
| مچ‌میکینگ | `Network/MatchmakingManager.cs` | نام مود به `matchKey` | **یک خط** |
| روند سشن | `HokmGameSession/*.cs` | شبکه، نوبت، تایمر، AFK، catch-up | فقط اگر فاز جدید دارد |
| UI بازی | `HokmUIManager/*UILogic.cs`، `UI/HokmUIManager.cs` | پنل‌ها | اگر پنل جدید دارد |
| ورود از منو | `TablesConfig/TableUIItem.cs`، `FreeCompetitionPanel.prefab` | دکمه میز | **یک دکمه** |
| تست | `Tests/HokmRules/` | تست بیرون از Unity | **فایل جدید** |
| سرور | پنل سرور، به‌صورت دستی | Match، ورودی، پاداش، لیست میزها | **بخش ۷** |

| فایل سشن | مسئولیت |
|---|---|
| `HokmGameSession.Rounds.cs` | شروع و پایان دور، پخش، انتخاب قوانین از `ModeName`، `EndMatch` |
| `HokmGameSession.Bidding.cs` | خواندن |
| `HokmGameSession.Play.cs` | انتخاب حکم، بازی کارت، پایان دست، ReDeal |
| `HokmGameSession.Timer.cs` | تایم‌اوت و بازی به‌جای بازیکن AFK |
| `HokmGameSession.Bot.cs` | شروع حرکت بات در هر فاز |
| `HokmGameSession.CatchUp.cs` | بازپخش سریع بعد از reconnect |
| `HokmGameSession.Desync.cs` | هش state برای تشخیص desync |

### مسیر یک دور

| مرحله | حکم | ترنیب |
|---|---|---|
| ۱ | `IE_StartRound`: دسته با `seed` | همان |
| ۲ | ۵ کارت به حاکم | پخش ۱۳ کارت (`IE_DealAndStartBidding`) |
| ۳ | — | فاز `Bidding`، برنده خواندن حاکم می‌شود |
| ۴ | `BeginTrumpSelection` | همان |
| ۵ | `Net_ChooseTrump` | همان |
| ۶ | پخش بقیه کارت‌ها | پخش انجام شده؛ این قسمت رد می‌شود |
| ۷ | `Net_PlayCard` تا پایان دست‌ها | همان |
| ۸ | `IE_EndRound`: `ScoreRound` و `GetNextHakem` | همان |
| ۹ | `TryGetMatchWinner`، سپس دور بعد یا `EndMatch` | همان |

انتخاب مود در `RestoreMatchRulesFromSession` انجام می‌شود و از `ModeName` همان سشن می‌آید؛ پس همه کلاینت‌ها و reconnect قوانین یکسان می‌گیرند.

---

## ۳. اول تشخیص بده مودت چقدر کار دارد

| نیاز مود | چه می‌کنی | سختی |
|---|---|---|
| میز جدید حکم با قوانین قبلی | بخش ۷ و سه ثبت بخش ۴ (بدون فایل قوانین) | کم |
| پخش و امتیاز متفاوت | یک کلاس قوانین | کم |
| خواندن | یک `IAuction` جدید؛ `BiddingUILogic` از همان auction مقدار دکمه‌ها را می‌گیرد | کم تا متوسط |
| امتیاز کارت | افزودن امتیاز به سشن و `RoundContext` | متوسط |
| یک فاز جدید (مثل کارت وسط) | چک‌لیست بخش ۵ | زیاد |
| قدرت کارت متفاوت یا دسته ۳۲تایی (بلوط) | `Beats`، `IsOverCut`، `CreateDeck` در `StandardTrickRules` ثابت‌اند؛ مستقیم `IGameRules` را پیاده کن و `Deck` را گسترش بده | زیاد |
| تعداد بازیکن غیر از ۴ | پیشنهاد نمی‌شود؛ `PLAYER_COUNT`، صندلی‌ها و `TrickManager.IsComplete` همه روی ۴ نوشته شده‌اند | خیلی زیاد |

---

## ۴. چک‌لیست هر مود جدید

| # | کار | فایل | اگر فراموش شود |
|---|---|---|---|
| 1 | کلاس قوانین با `ModeName` | `Core/XRules.cs` | — |
| 2 | ثبت در `CreateRules` | `GameModes` | **بی‌صدا حکم بازی می‌شود** |
| 3 | ثبت در `CreateBotPolicy` | `GameModes` | بی‌صدا بات حکم |
| 4 | `case` در `TryGetWinsNeededForMode` | `HokmMatchConfig.cs` | **پاداش فرستاده نمی‌شود** |
| 5 | `matchKey` | `MatchmakingManager.cs` | **بی‌صدا وارد صف `main` می‌شود** |
| 6 | تست و افزودن به `$sources` در `Run.ps1` و صدا زدن در `Program.cs` | `Tests/HokmRules/` | بدون تست می‌ماند |
| 7 | تنظیمات سرور | بخش ۷ | کاربر `IsCheater` می‌شود |
| 8 | دکمه منو با `TableUIItem` | پرفب | راه ورود نیست |
| 9 | تصویر میز، در صورت نیاز | `TableBackgroundManager` | پس‌زمینه پیش‌فرض |
| 10 | تست‌های بخش ۸ | — | — |

نام مود باید در کلاینت، `TablesData` و `ClaimMatchReward` **دقیقاً یکی** باشد.

`GameModes` را با `switch` بنویس تا مود سوم جا بیفتد:

```csharp
public static IGameRules CreateRules(string modeName)
{
    switch (modeName)
    {
        case TarneebRules.ModeName: return new TarneebRules();
        case ShelemRules.ModeName: return new ShelemRules();
        default: return new HokmRules();
    }
}
```

`CreateBotPolicy` هم به همین شکل.

### معنی متدهای `IGameRules`

| متد | چیست | مثال ترنیب |
|---|---|---|
| `InitialDealCount` | کارت حاکم قبل از انتخاب حکم | `0` |
| `RemainingDealSteps` | بقیه پخش؛ صندلی نسبت به پخش‌کننده | ۱۳ کارت برای هر نفر |
| `SupportsReDeal` | دکمه پخش مجدد | `false` |
| `CreateAuction` | `null` یعنی بدون خواندن | `TarneebAuction` |
| `TryGetRoundWinner` | دور چه زمانی تمام می‌شود | بعد از ۱۳ دست |
| `ScoreRound` | امتیاز هر تیم در دور | طبق خواندن |
| `TryGetMatchWinner` | پایان بازی | ۳۱؛ تساوی ادامه دارد |
| `GetNextHakem` | پخش‌کننده یا حاکم دور بعد | نفر بعدی |
| `GetRewardPoints` | عدد `MyPoints` برای سرور | برد یا باخت؛ نه امتیاز خام |
| `Clone` | کپی مستقل برای شبیه‌سازی بات؛ مودی که `List` یا `HashSet` دور دارد باید `override` کند | لازم نیست؛ نمونه: `UpsideRules` |

`WinsNeeded` در مودهای امتیازی یعنی امتیاز هدف. در ترنیب همان ۳۱ است و در کلاینت ثابت مانده. هدف شلم از `handsPerRound` ردیفش در `TablesData` می‌آید؛ برای مودی که بخواهی هدفش از سرور بیاید، نامش را در `GameModes.ResolveWinsNeeded` اضافه کن.

---

## ۵. چک‌لیست فاز جدید

ترنیب دقیقاً همین‌ها را برای `Bidding` انجام داد. برای الگو، `HokmGameSession.Bidding.cs` را کنار دستت باز کن.

| # | کار | جا |
|---|---|---|
| 1 | مقدار جدید را **آخر** enum اضافه کن | `GamePhase`، `TimerType` |
| 2 | فایل `HokmGameSession.X.cs` با state فاز | سشن |
| 3 | `RequestX` برای بازیکن: بررسی و `NetCall` | همان فایل |
| 4 | `Net_X`: اول همه ورودی‌ها را چک کن، بعد `RecordAcceptedTurnAction` و تغییر state | همان فایل |
| 5 | تایمر با `StartGameplayTimer` | شروع فاز |
| 6 | `case` جدید در `HandleBoundTimerExpired` و `IsTimedOutStateCurrent` | `Timer.cs` |
| 7 | `HandleXTimeout`: روی خود بازیکن `NetCall`، روی بقیه `ScheduleRemoteTimeoutTakeover` | فایل فاز |
| 8 | شاخه جدید در `TryProxyResolveTimedOutAction` | `Timer.cs` |
| 9 | دو شاخه در `TryBotAction` و یک `IE_BotX` | `Bot.cs` و فایل فاز |
| 10 | متد جدید در `IBotPolicy` و **همه** پیاده‌سازی‌هایش | `Core/` |
| 11 | state اثرگذار را با شرط مود در هش بگذار | `Desync.cs` |
| 12 | Reset در شروع هر دور | `Rounds.cs` |
| 13 | `XUILogic` و ثبت در `HokmUIManager` | UI |
| 14 | در UI به `OnCatchupCompletedEvent` گوش بده و در catch-up انیمیشن نزن | UI |

`Net_*` را هرگز به این فرض ننویس که پیام معتبر است. هر کلاینت ممکن است دیر برسد یا پیام تکراری بفرستد.

---

## ۶. مثال کامل: شلم

### تصمیم‌هایی که اول باید خودت بگیری

عددهای زیر نمونه‌اند. شلم نسخه‌های مختلف دارد؛ قبل از کدنویسی نهایی‌شان کن.

| قانون | مقدار نمونه |
|---|---|
| پخش | ۱۲ کارت برای هر نفر و ۴ کارت وسط |
| خواندن | ۱۰۰ تا ۱۶۵، پله ۵؛ پاس یعنی خروج |
| همه پاس بدهند | پخش‌کننده مجبور به خواندن ۱۰۰ |
| کارت وسط | حاکم ۴ کارت می‌گیرد و ۴ کارت کنار می‌گذارد، سپس حکم می‌کند |
| امتیاز کارت | آس و ۱۰: ۱۰ امتیاز، ۵: ۵ امتیاز (جمع ۱۰۰) |
| امتیاز دست | هر دست ۵ امتیاز |
| کارت‌های کنار گذاشته | امتیازشان و ۵ امتیاز یک دست برای تیم حاکم (جمع کل ۱۶۵) |
| پایان بازی | ۱۱۶۵ امتیاز |

### الف) قوانین: `Core/ShelemRules.cs`

`TarneebRules.cs` را کپی کن، `GameModes` را از کپی حذف کن و این‌ها را عوض کن. نسخه کامل این دو کلاس تست شده است.

```csharp
public sealed class ShelemRules : StandardTrickRules
{
    public const string ModeName = "Shelem";
    public const int MatchTargetScore = 1165;
    public const int MinimumBidValue = 100;
    public const int MaximumBidValue = 165;
    public const int BidStepValue = 5;
    public const int KittyCardCount = 4;
    public const int PointsPerTrick = 5;

    private const int TricksPerRound = 12;

    private static readonly DealStep[] RemainingSteps =
    {
        new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4),
        new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4),
        new DealStep(1, 4), new DealStep(2, 4), new DealStep(3, 4), new DealStep(0, 4)
    };

    public static int GetCardPoints(Card card)
    {
        if (card.Rank == Rank.Ace || card.Rank == Rank.Ten) return 10;
        if (card.Rank == Rank.Five) return 5;
        return 0;
    }

    public override RoundScore ScoreRound(RoundContext context)
    {
        int bidderTeam = context.HakemTeam;
        int bidderPoints = bidderTeam == 0 ? context.Team0Points : context.Team1Points;
        int otherPoints = bidderTeam == 0 ? context.Team1Points : context.Team0Points;
        bool bidMade = bidderPoints >= context.WinningBid;

        int bidderDelta = bidMade ? bidderPoints : -context.WinningBid;
        int winningTeam = bidMade ? bidderTeam : 1 - bidderTeam;

        return bidderTeam == 0
            ? new RoundScore(winningTeam, bidderDelta, otherPoints)
            : new RoundScore(winningTeam, otherPoints, bidderDelta);
    }

    // Other members match TarneebRules; CreateAuction returns ShelemAuction.
}
```

چون فقط ۴۸ کارت پخش می‌شود، ۴ کارت آخر در `deck` می‌ماند و بعداً روی همه کلاینت‌ها یکسان است.

`ShelemAuction` کپی `TarneebAuction` است و فقط این سه خط عوض می‌شود. `IsLegalBid` همان می‌ماند و پله ۵ را خودش چک می‌کند.

```csharp
public int FirstBid => ShelemRules.MinimumBidValue;
public int BidStep => ShelemRules.BidStepValue;
public int MaximumBid => ShelemRules.MaximumBidValue;
```

| قرارداد `IAuction` | توضیح |
|---|---|
| `Auction.PassBid` | در همه مودها `0` است؛ پس کمترین خواندن هر مود باید بالاتر از `0` باشد |
| `FirstBid` و `BidStep` | مقدار دکمه‌ها از این دو ساخته می‌شود: `FirstBid + index * BidStep` |
| `BidStep` | باید حداقل `1` باشد |
| `IsLegalBid` | تنها جایی که قانون قانونی بودن خواندن نوشته می‌شود؛ `TryApply` و سشن و UI از آن استفاده می‌کنند |

### ب) امتیاز کارت

الان `RoundContext` فقط تعداد دست‌ها را دارد. پارامتر اختیاری باعث می‌شود حکم، ترنیب و تست‌ها دست نخورند.

```csharp
// RoundContext
public readonly int Team0Points;
public readonly int Team1Points;

public RoundContext(int trickWinningTeam, int team0Tricks, int team1Tricks, int hakemTeam,
    int winningBid, int team0Points = 0, int team1Points = 0)
```

| جا | تغییر |
|---|---|
| `IGameRules` | `int GetTrickPoints(TrickManager trick);` |
| `StandardTrickRules` | `public virtual int GetTrickPoints(TrickManager trick) => 0;` |
| `ShelemRules` | جمع `GetCardPoints` کارت‌های `trick.PlayedCards` به‌علاوه `PointsPerTrick` |
| `Net_PlayCard` | امتیاز را **قبل از** خط `currentTrick = new TrickManager(...)` به تیم برنده اضافه کن |
| `IE_EndRound` | امتیازها را به `RoundContext` بده |
| شروع دور | صفر کردن امتیازها |
| `Desync.cs` | هش امتیاز فقط با شرط `gameRules.KittySize > 0`، تا هش حکم عوض نشود |

### ج) فاز کارت وسط (طبق بخش ۵)

آخر `Net_PlaceBid`، به‌جای صدا زدن مستقیم `BeginTrumpSelection`:

```csharp
if (gameRules.KittySize > 0) BeginKittyExchange();
else BeginTrumpSelection(players[hakemIndex].Hand);
```

```csharp
private void BeginKittyExchange()
{
    SetPhase(GamePhase.ExchangingKitty);
    players[hakemIndex].AddCards(deck.Deal(gameRules.KittySize));
    players[hakemIndex].SortHand();
    InvokeGameEventSafely(OnKittyTaken, nameof(OnKittyTaken), hakemIndex);
    StartGameplayTimer(TimerType.ExchangingKitty, TurnTimerConfig.I.chooseTrumpDuration, hakemIndex);
    TryBotAction();
}

public void Net_DiscardKitty(int playerIndex, int card0, int card1, int card2, int card3)
{
    if (currentPhase != GamePhase.ExchangingKitty || playerIndex != hakemIndex) return;

    // Validate all four ids first: in range, distinct and in the hand. Reject before any change.
    // Then remove the cards with Player.PlayCard and add their points to the Hakem team.

    RecordAcceptedTurnAction(playerIndex);
    StopGameplayTimer();
    BeginTrumpSelection(players[hakemIndex].Hand);
}
```

| نکته | توضیح |
|---|---|
| `KittySize` | به `IGameRules` اضافه کن؛ در `StandardTrickRules` با `public virtual int KittySize => 0;` و در `ShelemRules` با `public override int KittySize => KittyCardCount;` |
| تایم‌اوت | ۴ کارت کم‌ارزش را یک متد کمکی انتخاب کند و با `NetCall` بفرستد؛ مثل `GetFallbackBid` |
| بات | `ChooseDiscards(BotContext)` به `IBotPolicy`؛ بات از دست خودش تصمیم بگیرد |
| `playedCardsThisRound` | کارت کنار گذاشته را اضافه نکن؛ وگرنه بات بقیه از آن خبر دارد |
| بعد از فاز | `BeginTrumpSelection` و `IE_DealAndStartPlay` همان مسیر ترنیب را ادامه می‌دهند |

### د) بات: `Core/ShelemBotPolicy.cs`

| متد | نسخه اول |
|---|---|
| `ChooseCard`، `ChooseTrump` | مثل ترنیب از `HokmBotPolicy` با `Hard` |
| `ChooseBid` | تخمین امتیاز دست با `GetCardPoints` و خال بلند |
| `ChooseDiscards` | کارت کم‌ارزش و غیر امتیازی |

بات حکم فقط برای بردن دست بازی می‌کند و ارزش ۵، ۱۰ و آس را نمی‌داند. نسخه اول قابل بازی است، ولی برای کیفیت خوب باید `ChooseCard` جدا تنظیم شود. قدرتش را مثل `TestBotStrength` با تست بسنج.

### هـ) UI

| کار | جا | نکته |
|---|---|---|
| پنل خواندن هر مود | `HokmUIManager.Start` | هر پنل یک نمونه `BiddingUILogic` با دکمه‌های خودش دارد؛ شرط آخر سازنده مشخص می‌کند پنل برای کدام auction است |
| پنل کارت وسط | `KittyUILogic.cs` جدید | انتخاب ۴ کارت و تأیید؛ فقط برای حاکم |
| دست ۱۶ کارتی | `CardDealAnimator` | چیدمان را در Unity چک کن |
| حذف کارت کنار گذاشته از دست | `CardDealAnimator` | در catch-up هم درست باشد |
| نمایش امتیاز | `DealAndTurnUILogic`، `MatchResultUILogic` | UI فعلی تعداد دست را نشان می‌دهد؛ امتیاز کارت را باید جدا نشان بدهی |
| نقطه‌های دست | `TrickDotSlots` | تا ۱۳ دست از قبل کار می‌کند |

صحنه بازی `Assets/_Scenes/GameScene - Copy.unity` است؛ پنل‌ها را در همین صحنه به `HokmUIManager` وصل کن.

### و) ترتیب پیشنهادی کار

| مرحله | خروجی | چطور مطمئن می‌شوی |
|---|---|---|
| 1 | قوانین و auction و تست | `Run.ps1` |
| 2 | ثبت مود و بات ساده | `Run.ps1` |
| 3 | امتیاز کارت | تست و پاس بودن golden حکم |
| 4 | فاز کارت وسط در سشن | کامپایل Unity |
| 5 | UI | یک بازی با بات |
| 6 | سرور با کلید خاموش | ورود به میز و پاداش |
| 7 | تست کامل بخش ۸ | چند کلاینت |
| 8 | انتشار | روشن کردن کلید |

---

## ۷. کارهای سرور

`ServerReference/HokmbazServer/` کپی محلی برای بررسی است و تنظیمات مچ و کد Entityها در `ServerReference/HokmbazServer/Data/Setup.db` قرار دارند. `ServerReference/BezanBahadorServer/` فقط مرجع و فقط‌خواندنی است. هر دو پوشه باید بیرون از `Assets/` بمانند تا Unity فایل‌های سرور، از جمله DLLهای موقت، را وارد نکند.

کد و تنظیمات هر مچ را در `ServerUpdates/Matchmaking/` و Entityهای وابسته را در `ServerUpdates/Entities/<group>/<name>/` ویرایش کن. برای هر آپدیت پوشه نساز. [راهنمای سرور](../ServerUpdates/README.md) را ببین. صاحب پروژه این تغییرها را دستی از پنل روی سرور اصلی اعمال می‌کند، **پیش از** انتشار کلاینت.

| # | کار | جا |
|---|---|---|
| 1 | ساخت Match با کپی از `match_table_3` (مراحل `GameplayTasks-fa.md` بخش ۱۵) | پنل |
| 2 | تغییر `matchData.Key` به `match_shelem` | کد Match |
| 3 | حالت جدید در `GetEntryCost` | تنظیم Match |
| 4 | پاداش در `ClaimMatchReward` | Entity `Economy` |
| 5 | لیست داخل `RecordRewardedMatch` | Entity `Economy` |
| 6 | `redealPrices`، فقط اگر ReDeal دارد | سرور |
| 7 | ردیف جدید در `TablesData` | Entity `TablesConfig` |
| 8 | کلید قطع و وصل در `CanEnterToLobby`، اول خاموش | کد Match |

| نکته `TablesData` | توضیح |
|---|---|
| ترتیب | `tableIndex` در `TableUIItem` شماره ردیف است؛ ترنیب ۵ است، پس شلم را به **آخر** اضافه کن |
| بات‌ها | `hardBotCount` را ۳ بگذار؛ `TarneebBotPolicy` همیشه سخت بازی می‌کند، پس اگر شلم هم از همین الگو برود این عدد روی رفتارش اثری ندارد |
| نسخه قدیمی | کلاینت قدیمی دکمه ردیف جدید را ندارد، پس آسیب نمی‌بیند |

---

## ۸. تست و عیب‌یابی

از ریشه پروژه اجرا کن (به .NET SDK 9 نیاز دارد):

```bash
powershell -ExecutionPolicy Bypass -File Tests/HokmRules/Run.ps1
```

نتیجه سالم: `Tarneeb tests passed.` و `PASSED: 1314 lines match golden.txt.`

`-Update` فقط وقتی مجاز است که رفتار حکم را عمداً عوض کرده باشی.

| تست قبل از انتشار | نتیجه درست |
|---|---|
| یک بازی کامل با ۳ بات | تا `EndMatch` بدون خطا؛ پاداش یک بار |
| reconnect وسط هر فاز | همان state و همان نوبت |
| AFK در هر فاز | تایم‌اوت، بازی جایگزین، بدون گیر کردن نوبت |
| دو یا چند کلاینت با `desyncSamplePercent = 100` | لاگ `[Desync]` نمی‌آید |
| یک بازی حکم بعد از تغییرات | مثل قبل |
| حداقل امتیاز، منفی شدن و تساوی | طبق قانون |

| لاگ | معنی |
|---|---|
| `[HOKM-004][Rules] Mode=...` | چه مودی انتخاب شد؛ اول از همه این را ببین |
| `[ROUND]`، `[MATCH]` | امتیاز دور و پایان بازی |
| `[Reward] Could not resolve...` | نام مود در `TryGetWinsNeededForMode` نیست |
| `[Desync]` (سرور) | کلاینت‌ها نتیجه متفاوت گرفته‌اند |
| `[HOKM-002][CatchUp]` | ورود به بازپخش |

| نشانه | علت محتمل |
|---|---|
| میز جدید حکم بازی می‌شود | ثبت نکردن در `GameModes` یا فرق نام مود |
| با بازیکن‌های حکم هم‌میز می‌شوم | `matchKey` اضافه نشده |
| پاداش نمی‌آید یا `IsCheater` | نام مود روی سرور نیست |
| نوبت گیر می‌کند | شاخه فاز در `TryBotAction` یا تایم‌اوت جا افتاده |
| بعد از reconnect بازی به‌هم می‌ریزد | state بیرون از `Net_*` عوض شده یا Reset نشده |
| desync فقط در مود جدید | `Random`، زمان یا ترتیب `Dictionary` در قوانین |
| desync در حکم | کد جدید بدون شرط مود اجرا شده |

---

## ۹. برای کارهای غیر از مود

| می‌خواهم | از کجا شروع کنم | الگو |
|---|---|---|
| میز جدید با قوانین موجود | بخش ۷، `TryGetWinsNeededForMode`، `matchKey` | `Table_3` |
| قانون کوچک برای یک مود | کلاس قوانین همان مود، با تست | `TarneebRules` |
| تغییر قانون مشترک | `StandardTrickRules` با اجرای `Run.ps1`؛ روی حکم زنده اثر دارد | — |
| پنل جدید در بازی | `XUILogic` و ثبت در `HokmUIManager` | `BiddingUILogic` |
| پنل جدید در منو | فایل در `MainMenuUI` و یک prefab | `FreeCompetitionPanel` |
| سیستم مستقل بزرگ | پوشه خودش در `_Scripts` و سند در `docs/` | `Palace` |
| RPC سرور | یک متد `[RPC]` در Entity، اعمال دستی، بعد کلاینت | `GameplayTasks-fa.md` بخش ۱۳ |

| قبل از هر انتشار | |
|---|---|
| منطق `Net_*` موجود برای بازی زنده عوض نشده؟ | اگر شده، Force Update لازم است |
| سرور قبل از کلاینت منتشر شده؟ | مود ناشناخته `IsCheater` می‌شود |
| چیزی زیر `Assets/TetraSDK/` تغییر نکرده؟ | ممنوع است |
