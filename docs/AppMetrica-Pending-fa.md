# کارهای باقی‌مانده AppMetrica پس از ادغام

این فهرست با شناسه‌های سند AppMetrica-Event-Schema-fa.md نسخه ۲ و شماره‌های ممیزی ۱۸۰ موردی هماهنگ است. سند طراحی و ممیزی خارج از مخزن‌اند. نام واقعی رویداد و ردیف‌های مرتبط در همین فایل آمده تا وابستگی به مسیر محلی وجود نداشته باشد.

## پیش از استفاده از گزارش‌ها

- ۳۸ نام از ۴۱ نام جدید در کد مسیر ثبت دارند. دریافت واقعی در پنل هنوز بررسی نشده است. سه نام بدون اتصال `skin_preview`، `season_summary` و `desync_confirmed` هستند.
- **گردش مالی** فقط اختلاف‌های منطبق با رسید برای تبدیل، بسته سکه، هدیه دریافتی، کد و جایزه رایگان با برچسب confirmed محاسبه می‌شوند. این تطبیق زمانی و مبلغی جای دفتر سرور را نمی‌گیرد. سایر اختلاف‌ها unattributed هستند. درآمد واقعی فقط ReportRevenue است.
- **توان پرداخت** در schema_v=2 از paid_group استفاده کنید. group قدیمی برای حفظ مقایسه تاریخی میزهای رایگان را لحاظ می‌کند. در basis=no_paid گزارش توان پرداخت و هشدار مالی معتبر نیست. تا زمان تأیید پروفایل، can_afford_paid_table را فقط در کنار گروه معتبر تفسیر کنید.
- **حساب و نصب** شمارنده‌های قبلی محلی و مبتنی بر نصب‌اند. تفکیک ایمن تغییر حساب، پاک کردن وضعیت قبلی و تازگی ویژگی‌ها پیش از تحلیل حساب‌محور لازم است. برای شماره، کد، نام، متن، صدا، رسید، نشانی و شناسه شخصی هیچ مقدار خامی ثبت نشود.
- مسیرهای جدید پارامتر schema_v=2 دارند. رویدادهای قبلی که توسعه نیافته‌اند ممکن است این پارامتر را نداشته باشند. فیلتر نسخه را روی تمام قیف اعمال نکنید.

## پس از ادغام و اصلاح شمارش

1. [سناریوهای تست نسخه اصلاحی](AppMetrica-Setup-fa.md) را برای هر فروشگاه در محیط آزمایشی اجرا کنید.
2. **کاخ** ورود، خروج، نوع مالک، افزایش مرحله و نتیجه لایک وصل شدند. قانون جدید لایک دائمی است و حذف ندارد.
3. **محبوب‌ترین کاخ‌ها** مسیر popular_palaces اضافه شد. رتبه شخصی و منطق دو صفحه حفظ شده‌اند.
4. **پرتابی‌ها** گزارش از پنل و تأیید خرید می‌آید. ۲۷۵ آزمون کد گذشت. آزمون مستقل فونت فارسی در بررسی تعداد جفت‌های کرنینگ خطا دارد.
5. **پروفایل، هدیه و صدا** پس از ادغام اتصال پنل‌های GiftPanel، PopularPalacesLeaderboardPanel، VoiceRoomPanel، EditProfilePanel و ProfilePanel را آزمایش کنید. تغییر پریفب یا صحنه برای ثبت رویداد پیش‌فرض نیست. به مسیرهای C# موجود تکیه کنید.
6. ردیف ۱۴۰ به مشاهده و اعطای نشان تغییر تعریف داده، ردیف ۱۴۲ به وضعیت مستقل ویژگی‌ها منتقل شده و ردیف ۱۵۵ تا احراز برداشت مستقل اینباکس عمومی خارج از اجراست. GiftInbox ردیف ۱۱۸ است.

## چک‌لیست قراردادها

هر ردیف باز به معنای نیاز به تکمیل یا آزمایش است. «گزارش» به داده پیشین وابسته است. «اتصال» یعنی حداقل یک مسیر ثبت افزوده شده و «توسعه» به تغییر رویداد قبلی اشاره می‌کند. مسیرهای کد نسبت به Assets/_Scripts هستند، به‌جز ServerUpdates. نام فایل، محل بررسی پیشنهادی است.


### موج 1

| شناسه | رویدادها | ردیف ممیزی | مسیر بررسی | مرحله | اقدام بعدی |
|---|---|---|---|---|---|
| E01 | `table_interaction` | 15، 39، 40، 41، 42، 43، 45، 46 | MatchmakingManager، PlayerEngagementAnalytics، TableUIItem | اتصال | نمایش واقعی و انتخاب مستقل میز و اطلاعات دارای شناسه کامل شود. فعلاً کلیک بازی، اطلاعات و دسترسی رقابت آزاد ثبت می‌شود. |
| E02 | `table_entry_attempt`، `table_entry_shortage` | 14، 15، 39، 40، 44، 45، 46 | PlayerEngagementAnalytics، MatchmakingManager، TableUIItem | بررسی | موجودی و بازه کسری اضافه شد. شناسه پایدار کاتالوگ و صحت baseline اولیه کنترل شود. |
| E03 | `balance_snapshot` | 14، 15، 18 | PlayerEngagementAnalytics، MatchmakingManager | توسعه | میز رایگان جدا شده است. دسترسی واقعی میزهای دارای محدودیت خارج LoadedModes و حالت partial بررسی شود. |
| E04 | `low_balance`، `no_affordable_table`، `balance_recovered` | 14، 15، 18 | PlayerEngagementAnalytics، MatchmakingManager | توسعه | آزمون گذار روی دستگاه، تغییر حساب و جدول خالی. گروه قدیمی با paid_group متفاوت است. |
| E05 | `currency_earned`، `currency_spent` | 11، 12، 13، 14، 16، 17، 19، 20، 21، 22، 23، 24، 25، 35، 36، 83، 86، 90، 107، 117، 118 | PlayerEngagementAnalytics، CurrencyManager، MatchEconomyManager | بررسی | تطبیق فقط وقتی رسید معتبر پیش از تغییر بعدی، با مبلغ و جهت یکسان در سه ثانیه و بدون هم‌پوشانی دیده شود. همگام‌سازی بی‌تغییر رسید را پاک نمی‌کند. تغییر قبل از رسید یا ابهام منبع نیاز به تطبیق قطعی سمت سرور دارد. |
| E06 | `currency_exchange`، `coin_package_bought` | 11، 13، 17، 37 | PlayerEngagementAnalytics، CurrencyManager | توسعه | مبدأ واقعی تبدیل و تفکیک پیشنهاد از دستی به‌جای unknown، تعیین پیوند دو سمت ارز. |
| E07 | `match_consumable` | 19، 20، 21، 22، 67 | MatchEconomyManager، PartnerPeekApi، ThrowablePanelUI | بررسی | بر زدن، دید یار و پنل پرتابی ثبت شده‌اند. مبلغ قطعی سرور برای هزینه پرتابی با قیمت کاتالوگ جایگزین نشود. |
| E08 | `promo_result` | 23 | PromoManager | اتصال | آزمون Redeem برای ظرفیت، انقضا، تکرار و حالت نامعلوم. کد نباید در داده باشد. |
| E09 | `free_prize` | 24 | FreePrizesUI | اتصال | برداشت موفق و نمایش کلی ثبت شده‌اند. تفکیک نمایش هر کارت، شکست و timeout. |
| E10 | `daily_reward_status`، `daily_reward_claimed` | 25، 11، 15 | DailyRewardManager، PlayerEngagementAnalytics، CurrencyManager | گزارش | گزارش روزهای دریافت با روز UTC و حذف تکرار. |
| E11 | `product_interaction` | 26، 27، 33، 37 | ProductSlotUI، ShopUIManager، ShopManager | اتصال | نمایش فقط در تب فعال، یک بار برای هر محصول در بازدید، با ثبت پل فروشگاه فعال. اسلات خارج ScrollRect، پوشش پنجره و نمایش پشت پنل تست شود. |
| E12 | `shop_visit` | 33، 26 | AnalyticsManager، ProductSlotUI، ShopUIManager | اتصال | کلیک و سوایپ، وقفه، بستن و تفکیک خرید پیشنهاد اصلاح شد. منشأ دقیق و تکمیل دیرهنگام بررسی شود. |
| E13 | `purchase_started`، `purchase_failed`، `purchase_success` | 27، 28، 29، 30، 31، 32، 34، 37، 38 | ShopManager، AnalyticsManager، IStoreBridge | بررسی | پل فروشگاه به web، bazaar، myket یا unknown نگاشت شد. در بازیابی، پل و شناسه پیشنهاد پیش از گزارش خوانده می‌شوند. آزمون پرداخت لغو، خطای نامعلوم، تأیید و بازیابی هر فروشگاه باقی است. |
| E14 | `purchase_context` | 30، 31، 32، 38 | PlayerEngagementAnalytics، AnalyticsManager، ShopManager | بررسی | فاصله خریدهای تازه و شمار مشاهده‌شده ثبت شد. بازیابی از اولین خرید تازه جداست. تاریخچه پیش از این نسخه کامل نیست. |
| E15 | `purchase_price_missing` | 29، 38 | ShopManager، AnalyticsManager | گزارش | قیمت معتبر در تکرار همان سفارش بدون تکرار موفقیت قابل ثبت است. تطبیق با دفتر مالی سرور باقی است. |
| E16 | `offer_shown` | 34 | SpecialOfferUI | توسعه | شناسه کمپین کاتالوگ اضافه شد. other برای کلید نامعتبر، کنترل فهرست مجاز واقعی. |
| E17 | `popup_action` | 34، 145 | SpecialOfferUI، PlayerEngagementAnalytics | توسعه | خرید، بستن و انقضا پیاده شده‌اند. بستن سیستمی و تغییر کمپین در حین نمایش بررسی شود. |
| E18 | `skin_preview` | 35 | SkinManager | معوق | مسیر مستقل پیش‌نمایش اسکین پیدا نشد. نمایش کارت را پیش‌نمایش فرض نکنید. |
| E19 | `skin_bought`، `skin_equipped` | 35 | SkinManager | توسعه | شناسه و قیمت تنظیمات UI آمده است. اعتبار قیمت سرور و تفکیک دسته‌های واقعی اسکین. |
| E20 | `booster_bought`، `booster_state` | 36 | BoosterEconomyManager، BoosterStatusUI | توسعه | بسته بوستر خرید با کش ثبت می‌شود. اسلات، زمان مصرف و دلیل پایان مشخص شود. |
| E21 | `level_up` | 100، 101 | ProgressManager، PlayerEngagementAnalytics | اتصال | افزایش سطح و پروفایل ثبت می‌شود. فاصله از سطح قبلی با سابقه معتبر. |
| E22 | `leaderboard_open` | 151، 152، 153 | LeaderboardUI، RichLeaderboardUI، PopularPalacesLeaderboardUI | بررسی | هر سه نوع main و rich و popular_palaces متصل شدند. فیلتر kind و نمایش رتبه شخصی روی دستگاه آزموده شود. |

### موج 2

| شناسه | رویدادها | ردیف ممیزی | مسیر بررسی | مرحله | اقدام بعدی |
|---|---|---|---|---|---|
| E23 | `app_open`، `app_resumed`، `daily_engagement`، `login_success` | 1، 3، 8، 10 | PlayerEngagementAnalytics، LoginManager | گزارش | آزمون تغییر روز UTC، نصب قدیمی، مسیر ورود چند حساب. |
| E24 | `app_backgrounded` | 4، 5، 6، 7، 9، 58 | PlayerEngagementAnalytics | توسعه | مدت فعال، تعداد و آخرین مود اضافه شده‌اند. تفکیک آخرین فاز و تست توقف ناگهانی. |
| E25 | `menu_without_match`، `menu_to_match_time` | 7، 147، 148 | PlayerEngagementAnalytics | گزارش | گزارش منوی بدون مسابقه را با مدت بی‌ورودی یکی نکنید. |
| E26 | `matchmaking_started`، `matchmaking_ready`، `matchmaking_cancelled`، `matchmaking_failed` | 43، 47، 48، 49، 50، 114 | FreeCompetitionPanel، MatchmakingManager، PlayerEngagementAnalytics | توسعه | wait_ms افزوده شد. شناسه میز، دلیل لغو، تفکیک نوع صف و یک پایان قطعی برای هر نسل جست‌وجو. |
| E27 | `match_started`، `match_finished`، `first_match_finished`، `second_match_started`، `play_again_requested` | 1، 2، 5، 6، 7، 46، 50، 81، 82، 114، 160 | PlayerEngagementAnalytics، LoginManager، MatchmakingManager | گزارش | گزارش‌های توالی را روی نصب مشاهده‌شده و با حذف replay بسازید. |
| E28 | `match_context` | 1، 2، 39، 40، 43، 45، 46، 50، 63، 65، 66، 114 | PlayerEngagementAnalytics، LoginManager، TableUIItem | توسعه | سیاست اولیه بات و بیشترین اختلاف سطح حریف معتبر اضافه شد. سیاست جست‌وجو، مبدأ، سطح محلی و table_id. |
| E29 | `match_score_summary` | 2، 5، 6، 50، 51، 52، 57، 59، 60، 61، 63، 64، 65، 66، 82، 166 | PlayerEngagementAnalytics، HokmGameSession.Rounds، SystemAndChatUILogic | بررسی | تجمیع کسری امتیاز، تعداد راند و جایگزینی انجام شد. پس از ورود وسط مچ اندازه‌گیری ناقص را مشخص کنید. |
| E30 | `match_surrender`، `match_return_unfinished`، `match_abandoned` | 2، 4، 57، 58 | PlayerEngagementAnalytics، SystemAndChatUILogic | توسعه | مود و زمینه ترک افزوده شده. تأیید تسلیم، مالکیت پایان، اتصال و امتیاز هر دو طرف. |
| E31 | `hand_started`، `hand_finished` | 52 | PlayerEngagementAnalytics، HokmGameSession.Rounds | بررسی | زمان فعال دست اضافه شد. راند مستقل فقط در صورت وجود شمارنده معتبر. |
| E32 | `turn_summary` | 53، 54، 55، 56 | HokmGameSession.Play، PlayerEngagementAnalytics، HokmGameSession.Timer | اتصال | زمان تصمیم و تلاش نامعتبر و AFK ثبت شد. اجرای خودکار معتبر و علت آن، بازی‌های غیرکارتی و وقفه‌ها تکمیل شوند. |
| E33 | `match_afk`، `match_afk_return`، `match_timeout` | 55، 56 | HokmGameSession.Timer، HokmGameSession.Bot، HokmGameSession | گزارش | کنترل صحت تایمر، جداسازی timeout از حرکت خودکار. |
| E34 | `result_visit` | 5، 50، 62 | PlayerEngagementAnalytics، MatchResultUILogic | اتصال | نمایش تا خروج نتیجه ثبت شد. تفکیک چت و بازگشت از تلاش ناموفق بازی مجدد. |
| E35 | `tutorial_started`، `tutorial_finished`، `tutorial_interrupted`، `tutorial_trick` | 75، 78، 79، 80، 81، 82 | ModeTutorialDirector، PlayerEngagementAnalytics | توسعه | شماره آخرین گام، علت skip صریح و تشخیص اجرای مجدد لازم است. |
| E36 | `tutorial_step` | 75، 76، 77، 78، 79، 96 | ModeTutorialDirector، PalaceTutorialGuide | اتصال | گام‌های دست اسکریپت‌شده و خطای کارت ثبت شدند. آموزش کاخ، مزایده، حکم، مکث و مرحله‌های دیگر باقی‌اند. |
| E37 | `network_quality` | 166، 167، 168 | PlayerEngagementAnalytics، ConnectionMonitor، HokmGameSession.Play | توسعه | نمونه‌های معتبر echo موجودند. خلاصه خروج ناتمام با complete=false اضافه شد. نوع اتصال باقی است. |
| E38 | `match_disconnected`، `match_reconnected`، `reconnect_duration`، `menu_disconnected` | 58، 168، 169 | PlayerEngagementAnalytics، ConnectionMonitor، InGameReconnect | توسعه | موفقیت فقط در InGameReconnect ثبت می‌شود. بازگشت سوکت را از تکمیل بازیابی نشست جدا تست کنید. |
| E39 | `reconnect_failed` | 168، 169 | ConnectionMonitor، InGameReconnect، PlayerEngagementAnalytics | اتصال | مهلت نهایی InGameReconnect ثبت می‌شود. سایر شکست‌های قطعی و لغو صریح بررسی شود. |
| E40 | `catchup_started`، `catchup_completed`، `catchup_interrupted`، `catchup_duration` | 170 | HokmGameSession.Rounds، PlayerEngagementAnalytics | توسعه | شروع دارای مود شد. علت قطع همگام‌سازی و خروج قبل از پایان با زمینه مود لازم است. |
| E41 | `desync_report_failed` | 173 | HokmGameSession.Desync | توسعه | شکست گزارش با دست و مود ذخیره‌شده اضافه شده. دسته علت مشخص نشده و معادل تشخیص اختلاف نیست. |
| E42 | `service_summary` | 174، 175 | MatchmakingManager، DailyRewardManager، PlayerEngagementAnalytics | اتصال | فعلاً فقط درخواست‌های گچا، به ازای تلاش RPC. سایر سرویس‌ها، علت غالب، تجمیع تلاش مجدد و سقف ده ترکیب لازم است. |
| E43 | `scene_load_duration` | 177 | PlayerEngagementAnalytics، LoginManager، MatchmakingManager | توسعه | بارگذاری صحنه با origin نامشخص. اندازه‌گیری پنل‌های کند و مسیرهای فاقد Loading. |
| E44 | `load_stalled` | 176 | PlayerEngagementAnalytics | اتصال | آستانه ۱۵ ثانیه فعال. حلقه کاملاً منجمد هشدار صادر نمی‌کند. تست دستگاه. |
| E45 | `performance_summary` | 178، 179، 180 | PlayerEngagementAnalytics، AnalyticsManager | اتصال | پایان بازه با فریم و هشدار حافظه ثبت شد. پنجره ناقص افت فریم و بازه زیر یک ثانیه کنترل شود. |
| E46 | `low_fps_detected`، `android_environment`، `previous_anr_exit` | 179، 180 | PlayerEngagementAnalytics، AnalyticsManager | گزارش | تحلیل ANR، فروشگاه نصب و مدل در پنل مقصد. |

### موج 3

| شناسه | رویدادها | ردیف ممیزی | مسیر بررسی | مرحله | اقدام بعدی |
|---|---|---|---|---|---|
| E47 | `gacha_attempt`، `gacha_success` | 83، 86، 89، 90، 94 | MenuChestFlow، GachaService، ItemUpgradePanel | توسعه | شناسه عددی آیتم اضافه شد. قیمت پرداخت‌شده، نوع صندوق و سطح قبل و بعد تکمیل شود. |
| E48 | `gacha_failed` | 89، 91 | GachaService، ItemUpgradePanel | اتصال | خطای نهایی از retry جدا شد. علت‌های محدود دامنه‌ای به جای دسته عمومی server. |
| E49 | `chest_view`، `chest_opened` | 83، 87 | MenuChestFlow، GachaService، GachaRewardView | توسعه | نمایش و بازشدن مسیر منو ثبت می‌شود. نوع واقعی در تمام مسیرها و مبدأ خرید مستقیم لازم است. |
| E50 | `chest_interaction` | 84، 85 | ChestPaymentConfirmationView، MenuChestSlots | اتصال | تأیید، لغو و گذار به ظرفیت کامل ثبت شد. نمایش واقعی، ظرفیت اولیه و همه تغییرات اسلات بررسی شوند. |
| E51 | `reward_summary` | 87، 88 | GachaRewardView، MatchResultUILogic | اتصال | خلاصه کلاس کمیابی و شمار نسخه‌های اضافه ثبت شد. تعریف تکراری با موجودی قبلی و مقادیر کاتالوگ تطبیق داده شود. |
| E52 | `upgrade_interaction` | 90، 91 | GachaService، ItemUpgradePanel | اتصال | نمایش آیتم اضافه شد. منع پیش از درخواست و هزینه قطعی و سطح لازم است. |
| E53 | `palace_visit` | 92، 97 | PalaceController، PalaceLayoutEditor، PalaceLikesClient | بررسی | نمایش تب کاخ خود و بازشدن کامل کشوی پروفایل به تفکیک self و other ثبت می‌شوند. مدت با توقف و تعویض صاحب پروفایل کنترل شود. |
| E54 | `palace_action` | 93، 95، 98 | PalaceLayoutEditor، GachaService، PalaceLevelPanelView | بررسی | شروع ویرایش، نتیجه ذخیره، افزایش مرحله و لایک دائمی متصل شدند. AlreadyLiked نباید پرداخت یا لایک موفق تازه باشد. |
| E55 | `trophy_path` | 99 | TrophyPathView | اتصال | نمایش مسیر و اعطای مثبت ثبت شده. تفسیر grant صفر و خطای سرور لازم است. |
| E56 | `progress_delta` | 102، 103 | ProgressManager، MatchResultUILogic | اتصال | تغییر علامت‌دار XP و جام بر اساس وضعیت مشاهده‌شده ثبت می‌شود. منبع واقعی فعلاً unknown است. |
| E57 | `golden_path_open` | 104 | GoldenPathUI | توسعه | مبدأ منو به‌صورت پیش‌فرض. مسیرهای ورودی دیگر بررسی شود. |
| E58 | `golden_interaction` | 104، 105 | GoldenPathUI | اتصال | نمایش مزایا موجود است. اقدام روی جایزه قفل‌شده و سطح لازم باقی است. |
| E59 | `golden_pass_activated`، `golden_reward_claimed`، `golden_progress` | 106، 107، 108، 109 | GoldenPathManager | گزارش | کنترل برداشت رایگان و ویژه در پنل. |
| E60 | `friend_requested`، `friend_accepted`، `friendly_room_entered`، `clan_action`، `social_status` | 110، 112، 114، 115، 116، 121 | SearchResultItemUI، RequestItemUI، FriendlyMatchUIManager | گزارش | گزارش عضویت، وضعیت اجتماعی و پذیرش دوست با تفکیک دوره زمانی. |
| E61 | `friend_action` | 110، 111 | SearchResultItemUI، RequestItemUI، FriendlyMatchUIManager | اتصال | رد موفق درخواست ثبت شد. ارسال، پذیرش و رد دعوت و وضعیت اشتراک‌گذاری بررسی شود. |
| E62 | `friendly_room` | 112، 113، 114 | FriendlyMatchUIManager، MatchmakingManager، PlayerEngagementAnalytics | اتصال | ساخت موفق و ترک صریح با زمان انتظار ثبت شد. شروع قطعی، شکست و بازگشت مجدد تکمیل شود. |
| E63 | `gift_action` | 117، 118 | DonationManager، GiftInboxPanelUI | اتصال | ارسال و برداشت موفق سکه و نمایش هدایا موجود است. شکست، مقدار ارسال و نوع‌های دیگر بعد از ادغام. |
| E64 | `report_action` | 119، 120 | ReportReasonPopup، ReportService | اتصال | باز شدن و نتیجه ثبت می‌شود. دسته‌های مجاز دلیل و تفکیک هدف چت بدون متن آزاد. |
| E65 | `sticker_sent`، `chat_sent` | 122، 124 | ChatRoomManager، StickerItemUI | بررسی | لابی قبلی حفظ شد. شناسه ثابت استیکر مجاز و تفکیک محیط لازم است. |
| E66 | `interaction_summary` | 21، 22، 123، 124، 125 | ThrowablePanelUI، HafezFortuneView، RedCarpetView | بررسی | پنج مورد پرتکرار و other برای پیام، استیکر، پرتابی، فال و فرش. تأیید پرداخت سمت فرستنده معیار پرتابی است. علت دقیق منع و ورود مجدد آزمایش شود. |
| E67 | `permission_result` | 126، 158 | VoiceChatManager، NotificationManager | اتصال | نتیجه مجوز اعلان و میکروفون لابی ثبت شد. callback مسدود دائمی اعلان اضافه شد. رفتار دستگاه و مسیرهای دیگر بررسی شوند. |
| E68 | `voice_connected` | 127، 128، 131 | MatchVoiceController، VoiceRoomPanel | توسعه | مالک اتصال به VoiceChatManager منتقل شد. تشخیص دامنه اتاق و حفظ قیف قبلی بعد از تغییر پوشش تست شود. |
| E69 | `voice_session` | 127، 128، 129، 130، 131 | MatchVoiceController، VoiceRoomPanel، VoiceChatManager | اتصال | مدت اتصال و خطای ورود ثبت شد. دروغگو match و اتاق دوستانه friendly است. زمان میکروفون، تغییرات کاربر و تفکیک reconnect از خروج واقعی لازم است. |
| E70 | `account_flow` | 132، 133، 134، 135، 136، 137 | ChatPhoneRegistrationPopup، AccountRecoveryUI، AccountRecoveryClient | اتصال | نمایش درخواست چت و مراحل بازیابی ثبت شد. ارسال مجدد، تأیید، باز شدن دسترسی و ورود نهایی کامل شود. |
| E71 | `profile_action` | 138، 139، 140، 141، 142 | EditProfilePanelUI، AvatarItem، ProfileBadgeSlot | اتصال | مشاهده نشان و کلیک شبکه‌ها ثبت شده. تغییر نام، آواتار، دریافت معتبر نشان و ویژگی‌های مستقل پروفایل لازم‌اند. |
| E72 | `menu_tab` | 143 | PlayerEngagementAnalytics | توسعه | مدت تب قبلی و حذف تکرار اضافه شد. تعیین تب اولیه و پوشش بازگشت به منو. |
| E73 | `menu_summary` | 143، 144، 147، 148 | PlayerEngagementAnalytics | اتصال | بازه فعال و بیشینه پنجره هم‌زمان ثبت می‌شود. idle_s فقط با ورودی قدیمی. تعریف زنجیره متوالی باید بازبینی شود. |
| E74 | `popup_shown`، `popup_closed` | 144، 145، 146، 147 | PlayerEngagementAnalytics، SpecialOfferUI | توسعه | زمان و عمق پنجره‌ها اضافه شد. علت بستن و دسته‌بندی other، ترتیب بستن غیرپشته‌ای بررسی شود. |
| E75 | `setting_changed` | 149، 150 | LanguagePanel، SettingsPanel | اتصال | تغییر زبان و موسیقی و افکت ثبت شد. گزینه‌های فعال زبان و بازراه‌اندازی بررسی شوند. |
| E76 | `inbox_open` | 154 | InboxUIManager، InboxManager | بررسی | تعداد پیام خوانده‌نشده پیش از بازکردن اضافه نشده است. |
| E77 | `content_action` | 154، 156، 157 | InboxUIManager، InboxManager، NewsPanelUI | اتصال | مشاهده اخبار و اطلاعیه و کلیک اطلاعیه آمده است. خواندن پیام منفرد و کلیک خبر مستقل لازم است. |
| E78 | `prompt_action` | 162، 163، 164، 165 | RateManager، UpdateManager، PlayerEngagementAnalytics | اتصال | درخواست امتیاز و نمایش آپدیت ثبت شد. رد صریح، کلیک بروزرسانی و اولین اجرای نسخه بعدی اضافه شود. |

### موج 4

| شناسه | رویدادها | ردیف ممیزی | مسیر بررسی | مرحله | اقدام بعدی |
|---|---|---|---|---|---|
| E79 | `mode_summary` | 67، 68، 69، 70، 71، 72، 73، 74 | HokmGameSession.Play، HokmGameSession.Rounds، HokmGameSession.Bidding | اتصال | خلاصه پایه تیمی، خال، حاکم و پیشنهاد محلی ثبت شده. کوت، کیتی، دروغگو، کودتا، گنج، تندر، وارونه تکمیل شوند. پارامترهای مزایده فقط در شلم و طرنیب ارسال می‌شوند و فیلد خال در دروغگو حذف می‌شود. |
| E80 | `season_summary` | 108، 109 | GoldenPathManager | معوق | سرور باید استحقاق و دریافت نهایی هر فصل را حتی برای کاربر غایب اعلام کند. |
| E81 | `desync_confirmed` | 171، 172 | HokmGameSession.Desync، MatchEconomy | معوق | فقط سرور مقایسه‌کننده پس از احراز اختلاف. از ارسال هش یا شناسه خام خودداری شود. |
| E82 | `notification_open` | 159، 160، 161 | NotificationManager، PlayerEngagementAnalytics، AnalyticsManager | بررسی | لمس اعلان محلی دارای برچسب جدید در شروع یا بازگشت خوانده می‌شود. شناسه فقط برای حذف تکرار روی دستگاه است. ارسال push خارجی پیاده نشده است. |

## آزمون‌های لازم قبل از انتشار

- [ ] در Editor و Android خود پروژه با وابستگی‌های واقعی کامپایل شود. بررسی نحوی با Roslyn و آزمون حافظه‌ای با وابستگی‌های شبیه‌سازی‌شده برای انتشار کافی نیستند.
- [ ] در محیط آزمایش مستقل، مجوز ارسال، سهمیه نام‌ها، سقف پارامتر و نوع ویژگی‌های پروفایل بررسی شود. نماد اختیاری APPMETRICA_DIAGNOSTICS در Editor یا Development فقط نام درخواست را لاگ می‌کند و گواه ارسال موفق نیست. این نماد ارسال واقعی بیلد اندروید را قطع نمی‌کند.
- [ ] روی دستگاه آزمایشی، ورود تازه، تغییر حساب، رفتن به پس‌زمینه، قطع اتصال، برگشت، catch-up و شروع راند دوم اجرا شوند. برای یک عملیات، یک نتیجه منطقی و بدون مصرف دوباره انتظار می‌رود.
- [ ] میز رایگان تنها، میز پولی بدون پول، موجودی دقیقاً برابر ورودی، ورود ارز دوم، تغییر کاتالوگ و گذار از none به low بررسی شوند.
- [ ] سفارش sandbox موفق، لغو، Pending، خطا، اعتبارسنجی، بازیابی، قیمت صفر و سفارش تکراری برای هر فروشگاه جدا آزموده شوند. در خرید تکراری یک درآمد و در قیمت صفر هیچ درآمد تخمینی ثبت نشود.
- [ ] در یک مسابقه آزمایشی، تجمیع زمان تصمیم، AFK، پنج آیتم برتر و other، نتیجه ناتمام و تغییر بات کنترل شوند. شمار رویدادها و اثر بر FPS قبل و بعد با جلسه یکسان مقایسه شود.
- [ ] راهنمای AppMetrica-Setup-fa.md با داده واقعی پنل و نتایج آزمون دستگاه تکمیل شود.
