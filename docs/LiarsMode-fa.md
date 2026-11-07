# مود دروغگو (Liars)

نام داخلی مود: `Liars`. نام نمایشی موقت: «دروغگو». اگر نام داخلی را عوض می‌کنی، **قبل از** اعمال سرور عوضش کن؛ باید در کلاینت، `TablesData`، Match و `ClaimMatchReward` یکی باشد.

## وضعیت

| مورد | وضعیت |
|---|---|
| قوانین و بات (`LiarsGame`، `LiarsBotPolicy`) | تست خودکار پاس (`Liars tests passed`) |
| golden حکم | بدون تغییر (`1314 lines match`) |
| کامپایل Unity | **انجام نشده**؛ اول Unity را باز کن و خطاها را ببین |
| بازی واقعی، چند کلاینت، reconnect | **تست نشده** |
| سرور | باید دستی اعمال شود (پایین) |

## قوانین پیاده‌شده

| قانون | پیاده‌سازی |
|---|---|
| دسته | ۶ شاه، ۶ بی‌بی، ۶ آس + جوکر (پیش‌فرض ۲) + کارت شیطان (اختیاری) |
| پخش | هر بازیکن زنده ۵ کارت؛ کارت هدف تصادفی از شاه/بی‌بی/آس |
| نوبت | ۱ تا ۳ کارت به پشت؛ جوکر همیشه راست است؛ کارت شیطان فقط تکی |
| مچ‌گیری | فقط نفر بعدی (کسی که نوبتش است) می‌تواند «دروغگو» بزند؛ اگر کارت بیندازد حق مچ‌گیری به نفر بعد می‌رسد |
| دست خالی | نوبت بازیکن بی‌کارت رد می‌شود |
| دوئل | اگر فقط یک نفر کارت دارد، خودکار مچ آخرین بازیکن را می‌گیرد |
| هفت‌تیر | هر بازیکن تفنگ خودش؛ جای گلوله از اول بازی ثابت؛ هر شلیک سالم یک خانه جلو؛ شانس ۱/۶، ۱/۵ … ۱/۱ |
| شیطان | اگر مچ کارت شیطانِ تکی گرفته شود، همه بازیکنان زنده به‌جز صاحب کارت شلیک می‌کنند (اول مچ‌گیر) |
| پایان راند | بعد از هر مچ‌گیری؛ بازنده (اگر زنده ماند) راند بعد را شروع می‌کند، وگرنه نفر زنده بعدی |
| پایان بازی | آخرین بازیکن زنده تنها برنده است؛ بقیه بازنده |
| روح | بازیکن مرده می‌ماند، دست همه را می‌بیند، نمی‌تواند چت سریع یا پرتاب آیتم بفرستد |
| تایم‌اوت | اولین کارت راست (یا اولین کارت) خودکار بازی می‌شود؛ هرگز خودکار مچ نمی‌گیرد؛ بعد از ۳ بار، بات |

## ۱. Unity

1. پروژه را باز کن و منتظر کامپایل بمان.
2. `Tools > Liars > Build UI` را اجرا کن. این منو:
   - `LiarsTableUI` را در `GameScene - Copy.unity` می‌سازد (کنار پنل‌های دیگر)؛ اگر از قبل ساخته شده، فقط اجزای نسخه قبلی (`HandArea`، `Reveal_n`، `GhostHand`) را پاک می‌کند،
   - `LiarsButton` را با `tableIndex = 11` در `FreeCompetitionPanel.prefab` می‌سازد،
   - دکمه را در `Menu.unity` به `MatchmakingManager` وصل می‌کند.
3. عکس‌های موقت را عوض کن:

| شیء در صحنه | چه عکسی |
|---|---|
| `LiarsSeat_n/Gun`، `ShotOverlay/ShotGun` | هفت‌تیر (متن «هفت‌تیر» داخلش را بعد از گذاشتن عکس پاک کن) |
| `LiarsDeadOverlay/BulletHole` (روی هر آواتار) | جای گلوله |
| فیلدهای `jokerSprite`، `devilSprite` در `LiarsTableUI` | کارت جوکر و شیطان؛ تا خالی‌اند جوکر = سرباز اسکین، شیطان = ۲ پیک |
| `kingSprite`، `queenSprite`، `aceSprite` | خالی بگذار تا از اسکین کارت بازیکن بیایند (هر کپی یک خال)؛ اگر پر کنی همه کپی‌ها یک عکس می‌شوند |

4. جای اجزا را در صحنه تنظیم کن (رزولوشن مرجع ۲۵۳۲×۱۱۷۰). لیست `hideInLiarsMode` اجزای حکم (امتیاز تیم‌ها، نقطه‌های دست، تاج) را در این مود پنهان می‌کند؛ اگر چیز دیگری هم اضافی بود، اضافه‌اش کن.

### کارت‌ها مثل حکم

دست، پخش، کارت انداختن و نور نوبت همان `CardDealAnimator` حکم است:

| حرکت | رفتار |
|---|---|
| ضربه روی کارت | کارت بالا می‌آید یا پایین می‌رود؛ تا ۳ کارت با هم (کارت شیطان فقط تنها) |
| کشیدن کارت روی میز | آن کارت همراه کارت‌های بالا آمده بازی می‌شود |
| دکمه «بازی کن» | کارت‌های بالا آمده بازی می‌شوند |
| کارت انداخته‌شده | به پشت، روی جای همان بازیکن در میز (مثل حکم) |
| بازی بعدی | کارت‌های قبلی روی دسته وسط جمع می‌شوند |
| مچ‌گیری | کارت‌های آخر روی میز برمی‌گردند |
| روح | دست همه بازیکنان رو است |

تغییرات کد مشترک فقط در مود `Liars` فعال‌اند: `CardView.FaceSpriteOverride`، `CardInteraction.MultiSelect`، و در `CardDealAnimator` متدهای `PlayCardFaceDown`، `FinishDeal` و رویداد `OnLiarsCardDropped`. در حکم کارت‌ها دقیقاً مثل قبل رفتار می‌کنند.

همه انیمیشن‌های مود با LeanTween هستند.

## ۲. `TablesData` (سرور، Entity `TablesConfig`)

بعد از ردیف رعد و برق (ردیف ۱۱، **دقیقاً همین جا**):

```json
  ,{
    "modeName": "Liars",
    "titleFa": "دروغگو",
    "handsPerRound": 1,
    "entryCost": 100,
    "rewardAmount": 300,
    "winTrophy": 30,
    "xpReward": 15,
    "loseTrophyPenalty": 10,
    "entryType": 0,
    "rewardType": 0,
    "hardBotCount": 3,
    "liarsDevilCard": false,
    "liarsJokerCount": 2,
    "liarsHandSize": 5,
    "liarsChamberCount": 6,
    "liarsTurnSeconds": 20
  }
```

عددهای ورودی و پاداش پیشنهادی‌اند. این مود **یک برنده از چهار نفر** دارد (حکم دو برنده دارد)، پس پاداش برد بیشتر و جریمه باخت کمتر گذاشته شده؛ تصمیم نهایی با تو.

### سوییچ‌های قابل تست از سرور

| فیلد | پیش‌فرض | محدوده | اثر |
|---|---|---|---|
| `liarsDevilCard` | `false` | `true`/`false` | افزونه شیطان |
| `liarsJokerCount` | `2` | ۰ تا ۴ | تعداد جوکر |
| `liarsHandSize` | `5` | ۱ تا (اندازه دسته ÷ ۴) | کارت هر نفر؛ اگر دسته کم باشد خودکار کم می‌شود |
| `liarsChamberCount` | `6` | ۲ تا ۱۲ | خانه‌های هفت‌تیر |
| `liarsTurnSeconds` | `20` | ۵ تا ۱۲۰ | زمان هر نوبت |

مقدار خارج از محدوده به نزدیک‌ترین مقدار مجاز تبدیل می‌شود. تغییرها فقط روی بازی‌های جدید اثر دارند. همه کلاینت‌های یک میز مقدار بازیکنی را می‌گیرند که میز را ساخته، پس وسط بازی هیچ اختلافی پیش نمی‌آید. لاگ `[Liars] Devil=..., Jokers=...` در شروع بازی مقدارهای واقعی را نشان می‌دهد.

## ۳. Match

یک Match کپی از `match_tarneeb`:

| Match | `Session time out` | `matchData.Key` | `GetEntryCost` |
|---|---|---|---|
| `match_liars` | `60` | `match_liars` | `"Liars"` |

تنظیمات فرم مثل بقیه: `Teams 4`، `Team players 1`، `TurnBase_deterministic`، `MMR BY Trophy`، `Match timeout 5`، `Has bot` روشن.

```csharp
// GetEntryCost
case "Liars":
    return 100;

// OnUserStartMatching
matchData.Key              = "match_liars";
```

عدد `GetEntryCost` باید با `entryCost` در `TablesData` یکی باشد.

## ۴. `ClaimMatchReward` (Entity `Economy`)

قبل از `default`:

```csharp
            case "Liars":
                baseRewardAmount  = 300;
                baseXpReward      = 15;
                baseWinTrophy     = 30;
                loseTrophyPenalty = 10;
                break;
```

`MyPoints` برای برنده `1` و برای بازنده `0` است. اگر `RecordRewardedMatch` لیست مودها دارد، `"Liars"` را هم اضافه کن. **قبل از اولین بازی اعمال کن**؛ مود ناشناخته `IsCheater` می‌شود.

## ۵. فایل‌های کد

| بخش | فایل |
|---|---|
| قوانین و state کامل (بدون Unity) | `Core/LiarsGame.cs` |
| بات | `Core/LiarsBotPolicy.cs` |
| شبکه، نوبت، تایم‌اوت، بات، دوئل، شلیک | `HokmGameSession/HokmGameSession.Liars.cs` |
| اتصال به سشن | `Rounds.cs` (شروع، `EndMatch`)، `Timer.cs`، `Bot.cs`، `Desync.cs`، `HokmGameSession.cs` (چت روح) |
| فاز و تایمر | `GamePhase.LiarsPlaying/LiarsShowdown`، `TimerType.LiarsTurn` (آخر enum) |
| سوییچ‌ها | `GameModeConfig.cs`، `HokmMatchConfig.cs`، `MatchmakingManager.cs` |
| صفحه نتیجه (یک برنده) | `MatchResultUILogic.cs` |
| UI دو بعدی | `Liars/LiarsTableUI.cs`، `Liars/Editor/LiarsUIBuilder.cs` |
| قلاب‌های کارت حکم | `Visuals/CardView.cs`، `Visuals/CardInteraction.cs`، `Visuals/CardDealAnimator.cs`، `HokmUIManager/DealAndTurnUILogic.cs` |
| تست | `Tests/HokmRules/LiarsTests.cs` |

پیام‌های شبکه: `Net_LiarsPlay(player, seq, c0, c1, c2)` و `Net_LiarsCallLiar(player, seq)`. `seq` شمارنده حرکت‌های پذیرفته‌شده است تا پیام دیر رسیده یا تکراری هرگز دو بار اعمال نشود.

## ۶. تست قبل از انتشار

```bash
powershell -ExecutionPolicy Bypass -File Tests/HokmRules/Run.ps1
```

| تست | نتیجه درست |
|---|---|
| یک بازی کامل با ۳ بات | تا صفحه نتیجه؛ فقط یک برنده؛ پاداش یک بار |
| `liarsDevilCard: true` | کارت شیطان دیده شود؛ با بقیه کارت‌ها انتخاب نشود |
| `liarsChamberCount: 2` | بازی سریع تمام شود؛ متن شانس `1/2` و `1/1` |
| مردن خودم | جای گلوله روی آواتار؛ بنر روح؛ دست بقیه دیده شود؛ چت سریع کار نکند |
| reconnect وسط نوبت و وسط شلیک | همان state؛ بدون انیمیشن تکراری |
| AFK | کارت خودکار؛ بعد از ۳ بار بات |
| دو کلاینت با `desyncSamplePercent = 100` | لاگ `[Desync]` نیاید |
| انتخاب ۳ کارت و کشیدن یکی روی میز | هر ۳ با هم بازی شوند |
| کارت شیطان + کارت دیگر | کارت دیگر خودکار پایین برود |
| یک بازی حکم | مثل قبل؛ ضربه دوم روی کارت انتخاب‌شده آن را بازی کند |

## ۷. موارد باز

| مورد | توضیح |
|---|---|
| صدای شلیک | فعلاً صدای کارت پخش می‌شود (`LiarsTableUI.HandleShot`)؛ صدای شلیک و تق را به `HokmAudioManager` اضافه کن |
| چت صوتی روح | بسته نشده؛ فقط چت سریع، استیکر و پرتاب آیتم بسته‌اند |
| آموزش مود (`ModeTutorials`) | ساخته نشده |
| تصویر میز | پیش‌فرض؛ در صورت نیاز در `TableBackgroundManager` |
