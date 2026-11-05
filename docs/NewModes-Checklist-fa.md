# چک‌لیست مودهای جدید

مودها: شلم، کودتا، دنیای وارونه، گنج و بمب، رعد و برق.
راهنمای کلی افزودن مود: `docs/AddGameMode-fa.md`

## وضعیت

| مورد | وضعیت |
|---|---|
| تست خودکار و کامپایل بیرون از Unity | پاس |
| بازی واقعی در Unity و چند کلاینت | **تست نشده** |
| پنل‌ها و دکمه‌های میز | باید منوهای Unity اجرا شوند |
| سرور | باید دستی اعمال شود |
| `RecordRewardedMatch` در `GachaInventory` | **بررسی نشده**؛ کدش را ندیده‌ام |

## ۱. Unity

به همین ترتیب اجرا کن. هر منو دوباره هم اجرا شود چیزی را خراب نمی‌کند.

| منو | می‌سازد | `tableIndex` |
|---|---|---|
| `Tools > Shelem > Build UI` | ۴ پنل شلم و `ShelemButton` | 6 |
| `Tools > Coup > Build Table Button` | `CoupButton` | 7 |
| `Tools > Upside > Build Table Button` | `UpsideButton` | 8 |
| `Tools > Treasure > Build UI` | `TreasurePanel` و `TreasureButton` | 9 |
| `Tools > Thunder > Build UI` | `ThunderPanel` و `ThunderButton` | 10 |

این منوها `GameScene - Copy.unity`، `Menu.unity` و `FreeCompetitionPanel.prefab` را تغییر می‌دهند.

## ۲. `TablesData`

بعد از ردیف ترنیب و **دقیقاً به همین ترتیب** اضافه کن:

```json
  ,{
    "modeName": "Shelem",
    "titleFa": "شلم",
    "handsPerRound": 1165,
    "entryCost": 100,
    "rewardAmount": 150,
    "winTrophy": 25,
    "xpReward": 15,
    "loseTrophyPenalty": 13,
    "entryType": 0,
    "rewardType": 0
  }
  ,{
    "modeName": "Coup",
    "titleFa": "کودتا",
    "handsPerRound": 3,
    "entryCost": 100,
    "rewardAmount": 150,
    "winTrophy": 25,
    "xpReward": 15,
    "loseTrophyPenalty": 13,
    "entryType": 0,
    "rewardType": 0,
    "coupOnCut": true,
    "coupOnJack": true
  }
  ,{
    "modeName": "Upside",
    "titleFa": "دنیای وارونه",
    "handsPerRound": 3,
    "entryCost": 100,
    "rewardAmount": 150,
    "winTrophy": 25,
    "xpReward": 15,
    "loseTrophyPenalty": 13,
    "entryType": 0,
    "rewardType": 0,
    "upsideRevolution": true,
    "upsideBlindHakem": true,
    "upsideFlame": true
  }
  ,{
    "modeName": "Treasure",
    "titleFa": "گنج و بمب",
    "handsPerRound": 3,
    "entryCost": 100,
    "rewardAmount": 150,
    "winTrophy": 25,
    "xpReward": 15,
    "loseTrophyPenalty": 13,
    "entryType": 0,
    "rewardType": 0,
    "treasureStars": true,
    "treasureBomb": true,
    "treasureGolden": true
  }
  ,{
    "modeName": "Thunder",
    "titleFa": "رعد و برق",
    "handsPerRound": 3,
    "entryCost": 100,
    "rewardAmount": 150,
    "winTrophy": 25,
    "xpReward": 15,
    "loseTrophyPenalty": 13,
    "entryType": 0,
    "rewardType": 0,
    "thunderTenCard": true,
    "thunderSpeedRumble": true
  }
```

عددهای ورودی و پاداش از ترنیب کپی شده‌اند.

| نکته | توضیح |
|---|---|
| طول بازی | در شلم، وارونه، گنج و رعد از `handsPerRound` می‌آید؛ در کودتا ثابت ۳ است و این عدد فقط نمایش است |
| سوییچ‌ها | `true` یا `false`؛ فقط روی بازی‌های جدید اثر دارد |
| کلاینت باز | احتمالاً تا ورود دوباره مقدار قبلی را می‌فرستد |

## ۳. Match

هر مود یک Match کپی از `match_tarneeb`:

| Match | `Session time out` | `matchData.Key` | `GetEntryCost` |
|---|---|---|---|
| `match_shelem` | `120` | `match_shelem` | `"Shelem"` |
| `match_coup` | `60` | `match_coup` | `"Coup"` |
| `match_upside` | `60` | `match_upside` | `"Upside"` |
| `match_treasure` | `60` | `match_treasure` | `"Treasure"` |
| `match_thunder` | `60` | `match_thunder` | `"Thunder"` |

تنظیمات فرم: `Teams 4`، `Team players 1`، `TurnBase_deterministic`، `MMR BY Trophy`، `Match timeout 5`، `Has bot` روشن.

در هر Match فقط این دو تغییر (مثال شلم):

```csharp
// GetEntryCost
case "Shelem":
    return 100;

// OnUserStartMatching
matchData.Key              = "match_shelem";
```

عدد `GetEntryCost` باید با `entryCost` در `TablesData` یکی باشد.

## ۴. `ClaimMatchReward`

در Entity با نام `Economy`، قبل از `default`:

```csharp
            case "Shelem":
            case "Coup":
            case "Upside":
            case "Treasure":
            case "Thunder":
                baseRewardAmount  = 150;
                baseXpReward      = 15;
                baseWinTrophy     = 25;
                loseTrophyPenalty = 13;
                break;
```

این عددها باید با `TablesData` یکی باشند. **قبل از اولین بازی اعمال کن**؛ مود ناشناخته `IsCheater` می‌شود.

## ۵. قوانین هر مود

| مود | پایه | قوانین | جای عددها |
|---|---|---|---|
| شلم | ۱۲ کارت و ۴ وسط؛ خواندن ۱۰۰ تا ۱۶۵ پله ۵ | آس و ۱۰: ۱۰، پنج: ۵، هر دست: ۵؛ کارت کنار گذاشته برای حاکم با ۵ امتیاز یک دست؛ جمع ۱۶۵؛ بونوس شلم ندارد | `ShelemRules.cs` |
| کودتا | حکم | بریدن: خال زمین حکم می‌شود؛ بردن با سرباز: خال سرباز حکم می‌شود؛ سرباز اولویت دارد | `CoupRules.cs` |
| وارونه | حکم | ترتیب برعکس؛ حاکم کور؛ ۳ دست عقب: کارت شعله برای هر بازیکن تیم، یک‌بار در دور | `UpsideRules.cs` |
| گنج و بمب | حکم؛ دور تا ۷ امتیاز | ۲ ستاره: هر کدام ۱+؛ بمب: ۲-؛ دست طلایی ۳ تا ۷: ۲+ | `TreasureRules.cs` |
| رعد و برق | حکم؛ ۴۰ کارت، هدف دور ۶ | ۶ ثانیه برای هر حرکت؛ دست دارای ۱۰: ۱+ | `ThunderRules.cs` |

مودهای امتیازی وقتی همه دست‌ها بازی شود و کسی به هدف نرسد، با امتیاز بیشتر تمام می‌شوند؛ تساوی به ضرر تیم حاکم است.

## ۶. فایل‌های کد

| بخش | فایل |
|---|---|
| ثبت مود و هدف از سرور | `Core/GameModes.cs` (`CreateRules`، `CreateBotPolicy`، `ResolveWinsNeeded`) |
| قرارداد قوانین | `Core/IGameRules.cs`، `Core/StandardTrickRules.cs` |
| قوانین | `Core/ShelemRules.cs`، `CoupRules.cs`، `UpsideRules.cs`، `TreasureRules.cs`، `ThunderRules.cs` |
| بات | `Core/ShelemBotPolicy.cs`، `UpsideBotPolicy.cs`، `TreasureBotPolicy.cs`، `ThunderBotPolicy.cs`؛ کودتا از `HokmBotPolicy` استفاده می‌کند |
| سوییچ‌های کلاینت | `Core/GameModeConfig.cs`، `Core/HokmMatchConfig.cs` |
| فرستادن سوییچ و `matchKey` | `Network/MatchmakingManager.cs` (`StartActualMatch`) |
| خواندن سوییچ در سشن | `HokmGameSession.Rounds.cs` (`CreateSessionRules`) |
| کارت وسط و امتیاز دور | `HokmGameSession.Kitty.cs` |
| تغییر حکم و کارت ویژه | `HokmGameSession.Play.cs` (`Net_PlayCard`) |
| UI | `HokmUIManager/` : `BiddingUILogic`، `ShelemKittyUILogic`، `ShelemScoreUILogic`، `UpsideUILogic`، `TreasureUILogic`، `ThunderUILogic`، `TrumpUILogic` |
| منوهای Unity | `_Scripts/Shelem/Editor/` |
| تست | `Tests/HokmRules/` : `ShelemTests`، `CoupTests`، `UpsideTests`، `TreasureTests`، `ThunderTests` |

```bash
powershell -ExecutionPolicy Bypass -File Tests/HokmRules/Run.ps1
```

باید `PASSED: 1314 lines match golden.txt.` بیاید.

## ۷. تصمیم‌هایی که من گرفتم

اگر چیزی را جور دیگری می‌خواهی، اینجا را ببین:

| تصمیم | جا |
|---|---|
| هدف شلم فعلاً ۱۱۶۵؛ تصمیم نهایی با تو | `handsPerRound` در `TablesData` |
| هدف کودتا ثابت ۳ | `CoupRules.MatchWinsNeeded` |
| ReDeal در مودهای جدید خاموش | `SupportsReDeal` در کلاس قوانین |
| کارت خودکار رعد و برق: اولین کارت مجاز، نه تصادفی | `HandlePlayCardTimeout`، `TryProxyResolveTimedOutAction` |
| وقت کارت وسط شلم: ۳۰ ثانیه | `KittyExchangeDuration` |
| متن Toast خواندن: «با خواندن n حاکم شد» | `BiddingUILogic.cs` |

## ۸. موارد قابل بررسی در تست

| مورد | چه چیزی را ببین |
|---|---|
| جای پنل‌های امتیاز شلم، گنج و رعد | روی چیز دیگری نیفتند |
| امتیاز کل شلم | چهار رقم و منفی جا شود |
| انیمیشن تغییر حکم در کودتا | تکرار وسط دست درست باشد |
| حاکم کور | کارت‌ها بعد از حکم و بعد از reconnect رو شوند |
| کارت شعله، ستاره و بمب | دور رنگی در دست دیده شود |
| چیدمان دست وارونه | قوی‌ترین کارت سمت دیگر دست است |
| رعد و برق روی اینترنت موبایل | ۶ ثانیه کافی باشد؛ سه نوبت از دست رفته AFK می‌شود |
| بات کودتا | پیامد تغییر حکم را حساب نمی‌کند |
| لاگ `[HOKM-004][Rules]` | مود و `WinsNeeded` درست باشد |
| لاگ `[Desync]` | نیاید |
