# گزارش به‌روزشده ممیزی بازی حکم و TetraSDK

## به‌روزرسانی اجرایی — 2026-09-04

این بخش وضعیت فعلی کد را نشان می‌دهد و در صورت اختلاف، بر وضعیت‌های تاریخی پایین‌تر اولویت دارد.
تمرکز فعلی روی باگ‌های قابل مشاهده برای بازیکن است. مسائل صرفاً امنیتی در اولویت بعدی‌اند،
`TetraSDK` نباید ویرایش شود و تا پایان کار هم‌زمان روی UI، فایل‌های `HokmUIManager` نباید تغییر کنند.

### آمار فعلی ۲۱ یافته اصلی

| وضعیت | تعداد | کدها |
|---|---:|---|
| ✅ کامل حل‌شده | 11 | HOKM-001، 002، 003، 004، 006، 007، 008، 009، 012، 014، 020 |
| ⚠️ بخشی حل‌شده | 5 | HOKM-005، 010، 011، 013، 015 |
| ⏳ باز | 4 | HOKM-016، 017، 018، 019 |
| ➖ خارج از دامنه این برنچ | 1 | HOKM-021 (فروشگاه در این برنچ وجود ندارد) |

### تغییر وضعیت‌ها

| کد | وضعیت فعلی | نتیجه |
|---|---|---|
| HOKM-005 | ⚠️ بخشی حل‌شده | range check کارت/بازیکن/حکم، بررسی مالکیت، follow-suit و سقف Redeal اضافه شد؛ احراز caller همچنان به backend یا قابلیت Tetra نیاز دارد. |
| HOKM-006 | ✅ حل‌شده | کارت optimistic دارای retry، timeout، rollback و reconcile پس از Catch-up است. |
| HOKM-007 | ✅ حل‌شده | bind دوم حذف شده و مالک bind فقط `GameSessionBase.Start()` است. |
| HOKM-008 | ✅ حل‌شده | فقط یک proxy قطعی بات را کنترل می‌کند؛ تخصیص Difficulty deterministic شده و با تغییر اعضا authority دوباره انتخاب می‌شود. |
| HOKM-009 | ✅ حل‌شده | transition و timer از ساعت deterministic سشن استفاده می‌کنند و Catch-up deadline را از نو شروع نمی‌کند. |
| HOKM-010 | ⚠️ بخشی حل‌شده | race انیمیشن و کارت قدیمی وسط میز حل شده و در پایان Catch-up نما از state معتبر بازسازی می‌شود؛ هزینه replay تاریخی هنوز کاملاً حذف نشده است. |
| HOKM-011 | ⚠️ بخشی حل‌شده | اتصال Socket دیگر به‌اشتباه موفقیت Login محسوب نمی‌شود و timeout تا `OnLoginSuccess` فعال می‌ماند؛ readiness کامل Session هنوز باز است. |
| HOKM-012 | ✅ حل‌شده | flush دیسک از هر ۲ ثانیه به هر ۳۰ ثانیه کاهش یافت و روی Pause/Quit اجباری است. |
| HOKM-013 | ⚠️ بخشی حل‌شده | انتظار Chat پایان مسابقه timeout دارد؛ `WaitAndSetupFriends` به علت قفل موقت فایل‌های `HokmUIManager` فعلاً دست‌نخورده مانده است. |
| HOKM-014 | ✅ حل‌شده | محاسبه Level فرمول بسته و overflow-safe دارد و دیگر حلقه بی‌نهایت ندارد. |
| HOKM-015 | ⚠️ بخشی حل‌شده | mode و WinsNeeded از Session بازیابی می‌شوند؛ MatchContext کامل هنوز یکپارچه نشده است. |
| HOKM-020 | ✅ حل عملکردی | پیام‌های Friendly فقط از Host پذیرفته می‌شوند و hands/swap با `TryParse` و allowlist بررسی می‌شوند. |
| HOKM-021 | ➖ خارج از دامنه | طبق وضعیت این برنچ، فروشگاه بررسی و اصلاح نمی‌شود. |

### موارد جدید گزارش‌شده توسط کاربر

| مورد | وضعیت | نتیجه |
|---|---|---|
| کارت پشت‌ورو یا قدیمی پس از Catch-up | ✅ حل‌شده | animation/coroutineهای قدیمی باطل، میز در ورود Catch-up پاک و در پایان از `CurrentTrick` بازسازی می‌شود. |
| بات جایگزین AFK/Disconnect/Give Up | ✅ حل‌شده | هر باتی که جای انسان را می‌گیرد همیشه `Hard` است؛ Difficulty بات‌های اصلی مود تغییر نمی‌کند. |
| Debugهای افشاکننده اطلاعات بازی | ✅ حل‌شده | در commit `1415d563` جمع‌آوری شده است. ابزارهای admin/test جداگانه ذیل HOKM-018 همچنان باز هستند. |

### اولویت بعدی

1. HOKM-019 — watchdog برای stateهای گیرکرده و recovery/resync.
2. HOKM-011 — تکمیل state machine آمادگی Session پس از Login.
3. HOKM-016 — حذف Giveup خام Login و جلوگیری از Session شبح‌گونه.
4. HOKM-010 — جلوگیری از ساخت UI برای eventهای تاریخی هنگام replay.
5. HOKM-013 — افزودن timeout به انتظار باقی‌مانده پس از آزاد شدن `HokmUIManager`.

---

تاریخ بازبینی: 2026-09-02  
نسخه گزارش: دور دوم، منطبق با آخرین فایل‌های ارسالی

## دامنه و محدودیت بررسی

- `_Scripts (1).zip`: تعداد 175 فایل C# مربوط به بازی
- `TetraSDK(2).zip`: تعداد 110 فایل C# مربوط به SDK
- مجموع فایل‌های استخراج‌شده: 689 فایل
- سلامت هر دو ZIP بررسی شد و خطای آرشیو وجود نداشت.
- نسخه فعلی TetraSDK از نظر بایت با SDK قبلی یکسان است؛ تغییری در SDK دیده نشد.
- نسخه فعلی `_Scripts` شامل اصلاحات HOKM-001، HOKM-002 Hotfix/SmoothCatchUp، HOKM-003 و HOKM-004 است.
- طبق محدودیت پروژه، TetraSDK فقط برای فهم رفتار بررسی شده و نباید تغییر کند. همه اصلاحات پیشنهادی باید در `_Scripts` یا در backend اختصاصی انجام شوند.

این گزارش تحلیل ایستای کد است. Sceneها، Prefabها، ProjectSettings، build واقعی Android/iOS، لاگ دستگاه و کد backend مربوط به Entity/RPCها در ورودی حاضر نیستند. بنابراین موارد وابسته به فعال بودن Component در Scene یا اعتبارسنجی backend با برچسب «نیازمند تأیید» مشخص شده‌اند.

## راهنمای وضعیت‌ها

- ✅ رفع شده: اصلاح داخل نسخه فعلی دیده شد.
- ⚠️ رفع عملکردی: باگ گزارش‌شده حل شده، ولی ریسک معماری مرتبط جداگانه باقی مانده است.
- ⏳ باز: هنوز در کد فعلی وجود دارد.
- 🔎 مشروط: ریسک سمت کلاینت قطعی است، اما سوءاستفاده نهایی به رفتار backend یا Scene بستگی دارد.

## نتیجه مدیریتی

- هر چهار اصلاح قبلی در آخرین نسخه موجود هستند.
- HOKM-002 با Hotfix فعلی بودجه پردازش دارد و طبق تأیید عملی، تکرار پنل Catch-Up و خطای قبلی برطرف شده است.
- HOKM-004 برای مشکل پایان نیافتن میز یک‌دست رفع شده و توسط تست عملی تأیید شده است.
- 17 کار باز باقی مانده است: 6 مورد P0، هفت مورد P1، سه مورد P2 و یک مورد P3.
- مهم‌ترین ریسک پایداری فعلی، ترکیب double bind، زمان‌بندی gameplay وابسته به catch-up محلی، نبود ACK برای کارت و bot authority چندگانه است.
- مهم‌ترین ریسک امنیتی، نبود هویت caller در `Net_*`، ارسال مقادیر اقتصادی از کلاینت و باقی ماندن ابزارهای test/admin در کد انتشار است.

## وضعیت خلاصه همه یافته‌ها

| کد | وضعیت | اولویت | خلاصه اثر |
|---|---|---:|---|
| HOKM-001 | ✅ رفع شده | بسته | exception رابط کاربری دیگر نباید transition هسته بازی را نیمه‌کاره بگذارد. |
| HOKM-002 | ✅ رفع و تأیید شده | بسته | catch-up دیگر نباید هزاران tick را در یک فریم اجرا یا برای backlog کوتاه پنل نشان دهد. |
| HOKM-003 | ✅ رفع شده | بسته؛ تست نهایی | callback تایمر قبلی با generation token روی نوبت جدید اجرا نمی‌شود. |
| HOKM-004 | ⚠️ رفع عملکردی و تأیید شده | بسته برای باگ اصلی | میز یک‌دست پس از reconnect تمام می‌شود؛ سخت‌سازی context در HOKM-015 و HOKM-020 پیگیری می‌شود. |
| HOKM-005 | ⏳ باز | P0 | جعل playerIndex/caller، حرکت یا suspend/redeal غیرمجاز و desync ممکن است. |
| HOKM-006 | ⏳ باز | P0 | گم یا رد شدن packet کارت می‌تواند UI و نوبت را در pending قفل کند. |
| HOKM-007 | ⏳ باز، وابسته به Scene | P0 | session می‌تواند دو بار bind و backlog دو بار replay شود. |
| HOKM-008 | ⏳ باز | P1 | چند کلاینت هم‌زمان برای bot تصمیم می‌گیرند و packetهای رقیب می‌فرستند. |
| HOKM-009 | ⏳ باز | P0 | catch-up محلی هنوز زمان transition gameplay و timer را تغییر می‌دهد. |
| HOKM-010 | ⏳ باز | P1 | replay تاریخی همچنان GameObject و UI زیادی می‌سازد و GC/hitch ایجاد می‌کند. |
| HOKM-011 | ⏳ باز | P1 | اتصال socket با آماده بودن login/session/catch-up اشتباه گرفته می‌شود. |
| HOKM-012 | ⏳ باز | P2 | `PlayerPrefs.Save()` هر دو ثانیه می‌تواند روی Android مکث کوتاه بسازد. |
| HOKM-013 | ⏳ باز | P3 | انتظار اتصال chat در پایان بازی timeout ندارد. |
| HOKM-014 | ⏳ باز | P2 | XP بسیار بزرگ می‌تواند محاسبه level را به حلقه بی‌پایان ببرد. |
| HOKM-015 | 🆕 ⏳ باز | P1 | پس از restart، نوع میز و context پاداش بازیابی نمی‌شود. |
| HOKM-016 | 🆕 ⏳ باز | P1 | Login یک Giveup خام می‌فرستد و قبل از ACK سشن را محلی پاک می‌کند. |
| HOKM-017 | 🆕 🔎 باز/مشروط به backend | P0 | مبلغ پاداش و XP/جام از کلاینت ارسال می‌شود؛ در صورت اعتماد backend قابل جعل است. |
| HOKM-018 | 🆕 🔎 باز/مانع انتشار | P0 | ابزارهای AddCoin، Dev leaderboard، تغییر FlexData و NukeAllRooms در کد انتشار هستند. |
| HOKM-019 | 🆕 ⏳ باز | P1 | watchdog، state hash و snapshot/resync برای خروج از توقف منطقی وجود ندارد. |
| HOKM-020 | 🆕 ⏳ باز | P1 | پیام‌های لابی دوستانه بدون احراز host و با `int.Parse` پردازش می‌شوند. |
| HOKM-021 | 🆕 ⏳ باز | P2 | راه‌اندازی Shop با I/O بدون try/catch و کشف اشتباه StoreBridge شکننده است. |

## اصلاحات تأییدشده در نسخه فعلی

### HOKM-001 — جداسازی خطای UI از state machine

وضعیت: ✅ رفع شده در کد  
اعتماد: بالا

شواهد نسخه فعلی:

- `_Scripts/HokmGameSession/HokmGameSession.cs` همه subscriberهای رویداد بازی را جداگانه داخل `InvokeGameEventSafely` اجرا می‌کند.
- `RunPresentationSafely` برای صدا، افکت و presentation مرز خطا ایجاد کرده است.
- `_Scripts/HokmGameSession/HokmGameSession.Play.cs` ابتدا card/trick/winner/turn را commit و سپس eventهای UI را ارسال می‌کند.
- رویدادهای `TurnTimerManager` نیز subscriberها را جداگانه محافظت می‌کنند.

تست باقی‌مانده:

- در build آزمایشی، داخل handlerهای `OnCardPlayed`، `OnTrickWon`، `OnDealBatch` و `OnTurnChanged` عمداً exception تولید شود و state چهار کلاینت مقایسه شود.

### HOKM-002 — بودجه‌دار شدن catch-up بدون تغییر SDK

وضعیت: ✅ رفع شده و طبق گزارش عملی کاربر تأیید شده  
اعتماد: بالا

شواهد نسخه فعلی:

- `_Scripts/HokmGameSession/TetraGameSessionCatchUpBudget.cs` از partial بودن `GameSessionBase` استفاده و حلقه‌های SDK را بدون ویرایش فایل SDK محدود می‌کند.
- `_Scripts/HokmGameSession/HokmGameSession.CatchUp.cs` سقف پیش‌فرض 8 fixed step و 8 simulation tick در هر render frame دارد.
- شمارش tick از تعداد واقعی `NetUpdate` استفاده می‌کند و خطای rounding نسخه قبلی را ندارد.
- warning فقط در Editor/Development Build و با throttle ثبت می‌شود.
- `_Scripts/UI/HokmUIManager.cs` پنل reconnect را برای catch-up کوتاه نشان نمی‌دهد و نمایش آن را 1.25 ثانیه به تأخیر می‌اندازد.

مرز این اصلاح:

- backlog هنوز replay می‌شود و snapshot واقعی وجود ندارد؛ هزینه ساخت UI در HOKM-010 باقی است.
- `IsCatchingUp` هنوز در دو نقطه روی زمان gameplay اثر می‌گذارد؛ این مسئله مستقل در HOKM-009 باز است.

### HOKM-003 — جلوگیری از callback قدیمی تایمر

وضعیت: ✅ رفع شده در کد  
اعتماد: بالا

شواهد نسخه فعلی:

- `_Scripts/Timer/TurnTimerManager.cs` برای هر timer یک `_timerGeneration` می‌سازد.
- type و callback داخل coroutine capture می‌شوند.
- `Stop()` حتی coroutine داخل grace period را invalid و متوقف می‌کند.
- callback فقط در صورت برابر بودن generation اجرا می‌شود.

تست باقی‌مانده:

- packet حرکت دقیقاً قبل، داخل و بعد از grace period برسد و ثابت شود callback قبلی روی نوبت جدید اجرا نمی‌شود.

### HOKM-004 — بازیابی تعداد دست و پایان صحیح میز یک‌دست

وضعیت: ⚠️ باگ عملکردی رفع و توسط کاربر تأیید شده  
اعتماد: بالا برای میزهای استاندارد

شواهد نسخه فعلی:

- `MatchmakingManager` مقدار `WinsNeeded` را در `InputFlexData` مسابقه قرار می‌دهد.
- `RestoreMatchRulesFromSession()` قبل از شروع state machine، `ModeName` و `WinsNeeded/HandsCount` را بازیابی می‌کند.
- mapping میزهای استاندارد 1، 3، 5 و 7 دستی و fallback محلی موجود است.
- کاربر تأیید کرده سناریوی «خروج و ورود مجدد در میز یک‌دست و پایان مسابقه» اکنون درست کار می‌کند.

ریسک باقیمانده:

- منبع قوانین هنوز داده اعلام‌شده توسط اعضای کلاینت است و هنگام اختلاف، کوچک‌ترین `PlayerId` انتخاب می‌شود؛ این منبع server-authoritative نیست.
- نوع Friendly و تنظیمات اقتصادی بعد از restart بازیابی نمی‌شوند؛ HOKM-015.
- پیام تغییر قوانین لابی احراز host ندارد؛ HOKM-020.

## کارهای باز P0

### HOKM-005 — نبود caller authorization و اعتبارسنجی ناقص Net receiverها

وضعیت: ⏳ باز  
شدت: بحرانی امنیتی و منطقی  
اعتماد: قطعی از روی SDK و اسکریپت

شواهد:

- SDK در `NetworkGameSessionObject.OnRecievedPacket(SessionMember caller, ...)` هویت caller را دریافت می‌کند، اما هنگام `method.Invoke` آن را به `Net_*` تحویل نمی‌دهد.
- `Net_PlayCard(playerIndex, cardId)` فقط تطابق payload با `currentTurnIndex` و مالکیت کارت را می‌سنجد؛ caller و الزام follow-suit را دوباره بررسی نمی‌کند.
- `Net_ChooseTrump(int)` بازه 0 تا 3 و حاکم بودن فرستنده را بررسی نمی‌کند.
- `Net_ReDeal()` حاکم، سقف سه بار و transaction تأییدشده را در receiver بررسی نمی‌کند.
- `Net_PlayerSuspended`، `Net_ForceGiveUp`، quick chat، throwable و voice extension به هویت payload اعتماد می‌کنند.
- `Net_ForceGiveUp` قبل از کنترل بازه مستقیماً `hasGivenUp[playerIndex]` و `isBot[playerIndex]` را index می‌کند؛ payload خارج بازه exception تولید می‌کند.

اثر:

- تقلب، کارت زدن به جای بازیکن جاری، شکستن follow-suit، حکم نامعتبر، redeal رایگان، suspend/giveup بازیکن دیگر و desync ممکن است.

قید اصلاح:

- چون SDK قابل تغییر نیست و caller را به receiver نمی‌دهد، احراز هویت کامل direct `NetCall` فقط با تغییر `_Scripts` ممکن نیست.
- actionهای حساس باید از یک RPC/backend authoritative عبور کنند که account/session/turn را می‌شناسد و سپس نتیجه معتبر را به session منتشر کند؛ یا Tetra Server باید یک مسیر امضاشده/authoritative فراهم کند.
- validation همه invariantها، rangeها و idempotency همچنان باید در `_Scripts` نیز افزوده شود.

فایل لازم برای طراحی نهایی: کد backend مربوط به match/action relay یا مستندات قابلیت server-authoritative تترا.

### HOKM-006 — حرکت optimistic بدون ACK، timeout و rollback

وضعیت: ⏳ باز  
شدت: بحرانی برای پایداری نوبت  
اعتماد: قطعی

- `RequestPlayCard` ابتدا `isActionPending = true` می‌کند و کارت را به‌صورت تصویری روی میز می‌برد، سپس `NetCall` می‌فرستد.
- pending فقط با دریافت موفق `Net_PlayCard` برای بازیکن محلی پاک می‌شود.
- packet loss، reject، disconnect یا mismatch هیچ timeout، reject event، retry امن یا rollback ندارد.
- تایمر هم‌زمان ادامه دارد؛ در timeout ممکن است کارت دوم auto-play و در UI پیش‌بینی شود.

اثر: «کارت زدم ولی بازی گیر کرد»، حذف ظاهری کارت از دست، دو کارت تصویری یا قفل تعامل.

اصلاح موردنیاز:

- `actionId + turnId + expectedStateHash`
- ACK/Reject صریح و idempotent
- timeout کوتاه با درخواست resync
- یا عدم حذف قطعی کارت تا ACK، یا rollback کامل presentation

### HOKM-007 — double bind و replay دوباره backlog

وضعیت: ⏳ باز؛ وقوع نیازمند تأیید فعال بودن `GameSceneBootstrap` در Scene  
شدت: بحرانی برای deterministic replay

- `GameSessionBase.Start()` در SDK خودش `TetraServer.BindSession(this)` را اجرا می‌کند.
- `_Scripts/Core/GameSceneBootstrap.cs` دوباره همان `HokmGameSession` را bind می‌کند.
- `TetraServer.BindSession` guard idempotency ندارد و در هر بار bind تمام `CurrentSession.PacketBuffer` را replay می‌کند.
- `UnBuindSession` در SDK نیز بدون بررسی مالک فعال، `CurrentSession` را با `new Match()` جایگزین می‌کند.

اثر: packet/event تاریخی دوبار، catch-up سنگین‌تر، redeal/suspend/timer تکراری و پاک شدن اشتباه session در lifecycleهای چندگانه.

اصلاح قابل انجام بدون تغییر SDK:

- فقط `GameSessionBase.Start()` مالک bind باشد.
- bind دستی از `GameSceneBootstrap` حذف شود یا Bootstrap فقط پیش‌شرط‌ها و diagnostics را بررسی کند.
- وجود دقیق Component و تعداد `HokmGameSession` در Scene/Prefab قبل از patch تأیید شود.

فایل لازم برای قطعیت: `GameScene - Copy` یا تصویر Hierarchy/Inspector آن.

### HOKM-009 — وابستگی زمان gameplay به catch-up محلی

وضعیت: ⏳ باز  
شدت: بحرانی deterministic

- `IE_CompleteTrick_VisualsOnly` در حالت عادی 1.5 ثانیه `IEWait` دارد، ولی هنگام catch-up فقط یک tick صبر می‌کند و سپس round/turn را تغییر می‌دهد.
- `OnCatchupFinished()` تایمر phase جاری را با مدت کامل از نو شروع می‌کند.
- `IsCatchingUp` به backlog و سرعت همان دستگاه وابسته است؛ بنابراین زمان transition و timer بین کلاینت‌ها یکسان نیست.

اثر: race بین packetهای نوبت بعد، timer متفاوت، proxy action زود/دیر و اختلاف state.

اصلاح:

- `IsCatchingUp` فقط presentation را کنترل کند.
- transition پایان trick/round زمان deterministic ثابت داشته باشد.
- timer gameplay دارای deadline/turnId مشترک باشد و بعد از catch-up با remaining واقعی بازسازی شود، نه مدت کامل.

### HOKM-017 — اعتماد احتمالی backend به نتیجه و مقدار پاداش کلاینت

وضعیت: 🔎 باز و مشروط به backend؛ مانع امنیتی انتشار تا زمان تأیید  
شدت: بحرانی اقتصادی

- `RequestMatchReward` از کلاینت `ModeName`, `IsWinner`, `MyPoints`, `RewardAmount`, `XpReward`, `WinTrophy` و `LoseTrophyPenalty` را به `ClaimMatchReward` می‌فرستد.
- همه این مقادیر در build قابل دستکاری‌اند.
- `PayForReDeal` نیز `ModeName` و `CurrentRedealCount` اعلام‌شده توسط کلاینت را دریافت می‌کند.

اگر backend مبلغ، نتیجه، session و claim قبلی را خودش محاسبه و اعتبارسنجی نکند، کاربر می‌تواند سکه/XP/جام جعل یا پاداش را چند بار claim کند.

الزام backend:

- نتیجه از match/session authoritative خوانده شود.
- مبلغ‌ها از config سرور خوانده شوند و ورودی کلاینت نادیده گرفته شود.
- claim با `matchId + accountId` idempotent و فقط یک بار باشد.
- redeal price/count و پرداخت نیز server-side محاسبه شود.

فایل لازم برای تأیید: پیاده‌سازی backend متدهای `ClaimMatchReward` و `PayForReDeal`.

### HOKM-018 — باقی ماندن ابزارهای test/admin و تغییر اقتصاد در کد انتشار

وضعیت: 🔎 باز؛ مانع انتشار تا زمان تأیید مجوزهای backend  
شدت: بحرانی امنیتی

فایل‌های بدون guard مربوط به Editor/Development:

- `_Scripts/EconomyTester.cs`: فراخوانی `AddCoin`, `AddCash`, `DeductCoin`, `DeductCash`
- `_Scripts/FlexDataSyncTester.cs`: تغییر مستقیم `ClientFlexData["Resource"]` و sync کردن آن
- `_Scripts/LeaderBoard/LeaderboardDevTools.cs`: فراخوانی `Dev_TestLeaderboard`
- `_Scripts/VoiceChat/VoiceLobbyMenu.cs`: فراخوانی `NukeAllRooms`

حتی اگر Componentها در Scene نباشند، نام endpointها داخل build قابل استخراج است. حذف UI تست به‌تنهایی کافی نیست؛ backend باید این endpointها را در production حذف یا با نقش admin غیرقابل جعل محافظت کند و تغییر کلیدهای اقتصادی از FlexData کلاینت را رد کند.

## کارهای باز P1

### HOKM-008 — bot authority چندگانه و random غیر deterministic

وضعیت: ⏳ باز  
شدت: بالا

- هر کلاینت در `TryBotAction()` برای bot جاری coroutine می‌سازد.
- difficulty pool، delay و بعضی انتخاب‌ها از `UnityEngine.Random` محلی استفاده می‌کنند.
- پس از restart، `CurrentMode` null است و difficulty bot می‌تواند به default تغییر کند.

اثر: چند `Net_PlayCard/Net_ChooseTrump` رقیب، انتخاب وابسته به latency و افزایش race.

اصلاح: یک bot authority مشخص و deterministic، action دارای turnId و پذیرش idempotent.

### HOKM-010 — ساخت و نابودی UI در replay تاریخی

وضعیت: ⏳ باز  
شدت: بالا روی دستگاه ضعیف

- در catch-up برای هر batch کارت، `DealCardsToPlayer` هنوز CardView و برای دست محلی CardInteraction می‌سازد.
- `ClearAll` و `ClearTableInstant` از `Destroy` deferred استفاده می‌کنند.
- replay چند round می‌تواند allocation و GC زیادی تولید کند، هرچند بودجه CPU هسته اکنون محدود شده است.

اصلاح: suppress رویدادهای presentation تاریخی، بازسازی یک‌باره state نهایی و object pool کارت.

### HOKM-011 — نبود state machine اتصال و آماده‌شدن session

وضعیت: ⏳ باز  
شدت: بالا

- `ConnectionMonitor` reconnect را فقط با `TetraServer.IsConnected` موفق می‌داند.
- lifecycle نیز پس از socket connection فوراً suspend=false می‌فرستد.
- socket، login، session attach، bind و catch-up stateهای جداگانه ندارند.

اثر: بسته شدن زودهنگام UI reconnect و ارسال فرمان پیش از آماده بودن session.

اصلاح: مراحل `Disconnected → SocketConnected → Authenticated → SessionBound → CaughtUp → Ready` و timeout/fallback برای هر مرحله.

### HOKM-015 — از بین رفتن mode/friendly/reward context پس از restart

وضعیت: 🆕 ⏳ باز  
شدت: بالا

- `MatchmakingManager.CurrentMode` و `IsFriendlyMatch` فقط static هستند.
- بعد از بسته‌شدن کامل برنامه، `RestoreMatchRulesFromSession` فقط `HokmMatchConfig` را بازسازی می‌کند و این دو مقدار را برنمی‌گرداند.
- `EndMatch` فقط وقتی `CurrentMode != null` است پاداش درخواست می‌کند.
- `MatchResultUILogic` از `IsFriendlyMatch` استفاده می‌کند؛ پس Friendly پس از restart می‌تواند عادی تشخیص داده و UI پاداش اشتباه نشان داده شود.

اثر: نگرفتن پاداش پس از reconnect، UI پاداش نادرست یا رفتار اشتباه surrender در Friendly.

اصلاح: یک `ResolvedMatchContext` immutable از داده session بسازید که mode، friendly، wins و شناسه config اقتصادی را بازسازی کند؛ UI و reward فقط از همان استفاده کنند.

### HOKM-016 — Giveup خام در Login بدون ACK

وضعیت: 🆕 ⏳ باز  
شدت: بالا

- پس از بیش از 60 ثانیه دور بودن، `LoginManager.ForceGiveUpFromLogin()` با `LastSessionIdHash` packet پروتکل را دستی می‌سازد.
- بلافاصله و بدون پاسخ سرور، `TetraServer.HasGameSession = false` می‌شود و Menu باز می‌شود.
- `Send()` موفق به معنی پذیرش Giveup نیست و hash ذخیره‌شده می‌تواند stale باشد.

اثر: session شبح‌گونه روی سرور، باز شدن matchmaking در حالی که session قبلی هنوز فعال است، یا عدم ثبت صحیح باخت/خروج.

اصلاح: استفاده از API رسمی/authoritative با ACK و timeout؛ فقط بعد از تأیید سرور state محلی پاک شود. در شکست، reconnect به session یا retry کنترل‌شده انجام شود.

### HOKM-019 — نبود watchdog و recovery برای توقف منطقی

وضعیت: 🆕 ⏳ باز  
شدت: بالا برای پشتیبانی production

- برای ماندن غیرعادی در `currentTurnIndex == -1`، `RoundOver`، `ChoosingTrump` یا pending action هیچ watchdog وجود ندارد.
- action sequence، turn sequence و state hash ثبت نمی‌شوند.
- کلاینت snapshot/resync درخواست نمی‌کند و diagnostic bundle متصل به matchId وجود ندارد.

اثر: هر خطای پیش‌بینی‌نشده به «همه چیز متوقف شد و باید بازی را بست» تبدیل می‌شود و قابل بازسازی نیست.

اصلاح: state deadline، stuck detector، hash پس از هر action، ring buffer آخرین eventها و مسیر snapshot/resync.

### HOKM-020 — پیام لابی دوستانه بدون احراز host و parse امن

وضعیت: 🆕 ⏳ باز  
شدت: بالا برای یکپارچگی Friendly

- `OnLobbyMessageReceived(member, message)` پارامتر `member` را برای authorization استفاده نمی‌کند.
- هر عضو می‌تواند `SYNC_HANDS_*` یا `SWAP_PLAYERS_*` بفرستد.
- مقدارها با `int.Parse` و بدون range check خوانده می‌شوند.

اثر: تغییر غیرمجاز تعداد دست/چیدمان یا exception با پیام malformed.

اصلاح: فقط host معتبر، `TryParse`، allowlist مقدارها، sequence/version پیام و نادیده گرفتن پیام stale.

## کارهای باز P2 و P3

### HOKM-012 — flush دیسک هر دو ثانیه

وضعیت: ⏳ باز، P2

`HokmGameplayLifecycleHandler.HeartbeatRoutine()` هر دو ثانیه `PlayerPrefs.Save()` را روی main thread اجرا می‌کند. روی بعضی دستگاه‌های Android این کار hitch ایجاد می‌کند.

اصلاح: مقدار را در حافظه update و فقط در pause/quit یا فاصله بسیار بیشتر flush کنید؛ مدت Save telemetry شود.

### HOKM-013 — انتظار بی‌نهایت chat پایان بازی

وضعیت: ⏳ باز، P3

`IE_BotGoodbyeChatSequence` تا ساخته و متصل شدن `ChatRoomManager` timeout ندارد. همچنین `WaitAndSetupFriends` تا وجود member بدون timeout منتظر می‌ماند.

اثر اصلی leak منطقی coroutine و completion غیرقابل اتکا است؛ main thread مستقیماً block نمی‌شود.

### HOKM-014 — overflow و حلقه نامحدود level

وضعیت: ⏳ باز، P2

`GetLevelFromTotalXP` حلقه `while(true)` دارد و `50 * L * (L + 1)` با `int` محاسبه می‌شود. برای `totalXP == int.MaxValue` شرط خروج هرگز برقرار نمی‌شود.

اصلاح: فرمول بسته با `long/double`، clamp سطح و validation داده سرور.

### HOKM-021 — شکنندگی راه‌اندازی و کشف StoreBridge

وضعیت: 🆕 ⏳ باز، P2

- static constructor در `ShopManager` بدون try/catch فایل log را با `File.WriteAllText` می‌نویسد؛ خطای storage می‌تواند `TypeInitializationException` دائمی برای همان process بسازد.
- `GetStoreBridge()` فقط اولین `MonoBehaviour` پیدا شده را می‌گیرد و روی همان GameObject دنبال `IStoreBridge` می‌گردد؛ ممکن است Bridge موجود در Scene را پیدا نکند.
- logging خرید synchronous است.

اثر: از کار افتادن restore/purchase روی بعضی دستگاه‌ها و مکث I/O.

اصلاح: logging امن و اختیاری، تزریق reference یا جست‌وجوی دقیق component و تست lifecycle فروشگاه.

## اولویت اجرایی دقیق

این ترتیب هم ریسک production را در نظر می‌گیرد و هم وابستگی فنی تسک‌ها را:

1. **HOKM-018 — بستن مسیرهای test/admin در production**  
   اقدام فوری: تأیید کنید endpointهای `AddCoin`, `AddCash`, `Dev_TestLeaderboard`, `NukeAllRooms` و sync منابع در backend برای کاربر عادی بسته‌اند. سپس فایل‌های تست از build انتشار حذف شوند.
2. **HOKM-017 — server-authoritative و idempotent کردن اقتصاد مسابقه**  
   قبل از هر تغییر کلاینت باید کد backend پاداش و redeal بررسی شود.
3. **HOKM-005 — طراحی authorization برای actionهای match**  
   چون SDK تغییر نمی‌کند، مسیر RPC/server relay یا قابلیت رسمی تترا باید مشخص شود.
4. **HOKM-007 — حذف bind دوم**  
   سریع‌ترین اصلاح کاملاً قابل انجام در `_Scripts`؛ ابتدا Hierarchy صحنه تأیید شود.
5. **HOKM-009 — حذف اثر catch-up از زمان gameplay**  
   پیش‌نیاز پایدار شدن timer و transitionهای deterministic است.
6. **HOKM-006 — ACK/Reject/Resync برای کارت**  
   پس از تعریف action authority و turnId انجام شود.
7. **HOKM-008 — authority واحد bot**
8. **HOKM-015 — بازیابی کامل MatchContext پس از restart**
9. **HOKM-016 — Giveup تأییدشده و حذف packet خام Login**
10. **HOKM-011 — state machine اتصال و readiness**
11. **HOKM-019 — stuck watchdog، state hash و snapshot/resync**
12. **HOKM-010 — کاهش allocation و rebuild یک‌باره UI catch-up**
13. **HOKM-020 — سخت‌سازی پیام‌های لابی Friendly**
14. **HOKM-012 — کاهش PlayerPrefs.Save**
15. **HOKM-014 — اصلاح محاسبه level**
16. **HOKM-021 — اصلاح Shop bootstrap و logging**
17. **HOKM-013 — timeout coroutineهای انتظار**

اگر کد backend اکنون در دسترس نیست، اولین تسک قابل اجرا فقط با فایل‌های فعلی **HOKM-007** است. اما HOKM-017 و HOKM-018 باید به‌عنوان بررسی امنیتی فوری production باز بمانند.

## فایل‌های لازم برای مراحل بعدی

| تسک | فایل/اطلاعات لازم |
|---|---|
| HOKM-018 | backend مجوزهای Economy، Leaderboard، LiveKit و FlexData؛ همچنین Sceneهای build برای مشخص شدن Tester componentها |
| HOKM-017 | کد Entityهای `Economy/Manager.ClaimMatchReward` و `MatchEconomy/Manager.PayForReDeal` |
| HOKM-005 | کد یا مستندات مسیر server-authoritative action در Tetra؛ backend match relay در صورت وجود |
| HOKM-007 | فایل Scene یا Prefab بازی و تصویر Hierarchy/Inspector؛ `GameSceneBootstrap.cs` موجود است |
| HOKM-006 | پس از تصمیم HOKM-005، قرارداد ACK/Reject یا backend action handler |
| تست runtime | نسخه Unity، Scene/Prefabها و یک log کامل از شروع login تا پایان/reconnect |

## تست رگرسیون الزامی

1. exception مصنوعی در همه eventهای اصلی UI؛ چهار کلاینت باید state یکسان داشته باشند.
2. background برای 5، 30، 60 و 300 ثانیه وسط انتخاب حکم و وسط هر seat.
3. packet loss قبل و بعد از کلیک کارت، duplicate، out-of-order و reject.
4. رسیدن حرکت داخل grace period تایمر.
5. restart کامل اپ در میزهای 1، 3، 5 و 7 دستی و Friendly.
6. پایان مسابقه پس از restart و بررسی دقیق سکه، XP، جام و UI نتیجه.
7. reconnect پس از چند round و سه redeal روی دستگاه ضعیف.
8. تلاش برای payload خارج بازه و جعل `playerIndex`, `Net_ReDeal`, `Net_ForceGiveUp` و follow-suit.
9. اثبات اینکه فقط یک بار `BindSession` اجرا و backlog فقط یک بار replay می‌شود.
10. مقایسه `stateHash` چهار کلاینت پس از هر action و بعد از catch-up.
11. آزمون endpointهای test/admin با حساب عادی production؛ همه باید server-side رد شوند.
12. تست PlayerPrefs و Shop روی storage کم/خطای I/O و lifecycle خرید ناقص.

## شکاف observability

موارد زیر هنوز برای تبدیل گزارش مبهم کاربران به باگ قابل بازسازی لازم‌اند:

- `matchId`, نسخه client/server و mode resolved
- `turnId`, `actionId`, sender و نتیجه ACK/Reject
- state hash پس از هر action
- آخرین transition و مدت ماندن در state
- backlog، تعداد tick، مدت catch-up و allocation/GC
- reconnect stage و علت timeout
- ring buffer آخرین 100 تا 200 event بدون داده حساس
- stuck detector و snapshot/resync
- replay runner با seed و ordered inputs

## نتیجه نهایی دور دوم

Hotfixهای قبلی واقعاً در آخرین سورس وجود دارند و مشکل پایان میز یک‌دست نیز رفع شده است. با این حال پروژه هنوز دو دسته ریسک جدی دارد:

1. **پایداری deterministic:** double bind، زمان gameplay وابسته به catch-up، bot چندمنبعی و حرکت بدون ACK.
2. **مرز اعتماد و اقتصاد:** caller نامشخص در NetCall، نتیجه و مبلغ پاداش ارسالی از کلاینت و endpointهای test/admin داخل کد انتشار.

برای شروع اصلاح فنی با فایل‌های فعلی، HOKM-007 منطقی‌ترین قدم بعدی است. برای بستن فوری ریسک امنیتی production، ابتدا کد backend HOKM-017 و HOKM-018 باید ارسال و بررسی شود.
