# راه‌اندازی AppMetrica برای حکم

این راهنما به تغییرات کد نسخه ۲ مربوط است. هنوز ورود به پنل، دریافت داده اندروید و ثبت درآمد عملیاتی تأیید نشده است. [چک‌لیست قراردادها و شماره ردیف‌ها](AppMetrica-Pending-fa.md) مرجع مسیرهای ناقص است.

## ۱. ابتدا داده آزمایشی را جدا کنید

در Release اندروید کلید تولید فعال است. Development فقط با فایل محلی `Assets/Resources/AppMetricaDevelopmentKey.txt` شامل کلید معتبر و متفاوت برنامه آزمایشی فعال می‌شود. در نبود آن، ارسال و گزارش خطای این SDK غیرفعال است. فایل و متای آن را کامیت نکنید و پیش از بسته‌بندی Release از Resources خارج کنید. برنامه آزمایشی و کلید آن در این تغییر ساخته نشده‌اند.

در پنل، App version و پارامتر build_type رویداد android_environment را بررسی کنید. APPMETRICA_DIAGNOSTICS در Editor و Development نام درخواست‌ها را لاگ می‌کند. این لاگ دریافت در پنل را اثبات نمی‌کند. پرداخت واقعی برای تست انجام ندهید.

## ۲. ویژگی‌های پروفایل

مطابق [راهنمای ویژگی‌های پروفایل](https://appmetrica.yandex.com/docs/en/data-collection/profile-attributes) در Settings → Profile attributes نام و نوع را دقیق وارد کنید و Add را بزنید. ویژگی موجود با همان نام و نوع را دوباره نسازید.

| نوع | نام |
|---|---|
| String | last_mode، favorite_mode، balance_group، paid_balance_group |
| Number | player_level، active_days، foreground_minutes، current_lose_streak، observed_losses، purchase_count |
| Counter | matches_finished، matches_won |
| Boolean | has_purchased، has_friends، has_clan، has_played_friendly، tutorial_completed، has_used_gacha، has_opened_chest، has_free_table، can_afford_paid_table |

شمارنده‌های مشاهده بر اساس نصب هستند. purchase_count از شروع جمع‌آوری جدید است و خرید بازیابی‌شده به آن اضافه نمی‌شود. سطح و وضعیت مالی را پس از تغییر واقعی بررسی کنید. گروه no_paid یعنی میز پولی قابل بررسی نداریم، نه موجودی صفر. وضعیت قبلی can_afford_paid_table برای این گروه مبنای تحلیل نیست.

## ۳. کنترل رویداد

در [گزارش رویدادها](https://appmetrica.yandex.com/docs/en/data-collection/about-events) نسخه آزمایشی را محدود کنید. یک بار ورود، مشاهده میز، شروع و اتمام بازی و رفتن به پس‌زمینه را انجام دهید. به ترتیب app_open، login_success، table_entry_attempt، match_context، match_score_summary و app_backgrounded را جست‌وجو کنید. schema_v برابر ۲ فقط برای مسیرهای جدید یا تکمیل‌شده انتظار می‌رود. برای رویدادهای قدیمی این فیلتر را اجباری نکنید.

- جدول‌ها را در leaderboard_open با kind برابر main، rich و popular_palaces مقایسه کنید.
- برای هزینه ارز مجازی، منبع گزارش فقط currency_earned و currency_spent با currency یکسان است. confirmed تطبیق محلی محدود و unattributed تغییر بدون انتساب است. گزارش پوشش هر دو را کنار هم قرار دهید. مبالغ رویدادهای رفتاری را به آن‌ها اضافه نکنید.
- فروش ریالی را از درآمد SDK بخوانید. purchase_success شمار سفارش است. قیمت نامعتبر در purchase_price_missing بررسی شود. recovered=true را از قیف خرید جدید حذف کنید. store مربوط به مسیر پرداخت است و با محل نصب فرق دارد.
- برای وضعیت مالی از paid_group و basis=ready در balance_snapshot استفاده کنید. none صفر، low یک یا دو، medium سه تا پنج، high شش تا ده و 11_plus حداقل یازده بازی است.
- برای زمان تصمیم جمع decision_ms را بر جمع turns و برای FPS جمع frames را بر جمع active_s تقسیم کنید. مخرج صفر داده ناموجود است. برای قطعی، شکست دریافت پاسخ با تشخیص قطعی اختلاف بازی فرق دارد.
- برای interaction_summary به تفکیک kind و item جمع sent و blocked را ببینید. other مجموع موارد بعد از پنج مورد پرتکرار همان نوع است. خرید پرتابی به معنی دیده شدن انیمیشن نزد گیرنده نیست.

## ۴. قیف‌های پیشنهادی

طبق [راهنمای قیف‌ها](https://appmetrica.yandex.com/docs/en/mobile-reports/funnels-report) در گزارش Funnels برای هر ردیف مسیر مرتب بسازید. نخستین گام مخرج است. فقط اگر نسخه پنل امکان تطبیق همان محصول، مود و بازه را می‌دهد نرخ دقیق گزارش کنید. در غیر این صورت از خروجی داده مجاز برای تطبیق استفاده کنید. اطلاعات شخصی یا شناسه سفارش به رویداد اضافه نشود.

| هدف | مراحل و فیلتر | پنجره پیشنهادی |
|---|---|---|
| تجربه اول | login_success ← tutorial_finished ← match_context با first_start ← second_match_started | ۲۴ ساعت |
| میز | table_entry_attempt ← matchmaking_started ← matchmaking_ready ← match_started ← match_finished | همان نشست |
| باخت | match_score_summary با loss ← match_started ← روز فعال بعدی | روز بعد UTC |
| کمبود | table_entry_shortage ← shop_open ← purchase_success | ۳۰ دقیقه |
| محصول | product_interaction با view و سپس click ← purchase_started ← purchase_success | ۳۰ دقیقه |
| پیشنهاد | offer_shown ← popup_action با buy ← purchase_success با همان offer_id | حداکثر یک روز |
| صندوق | chest_view ← chest_opened ← gacha_success با UpgradeItem | یک روز |
| کاخ | palace_visit با enter و self ← palace_action با save موفق ← room_upgrade | هفت روز |
| گذر | golden_path_open ← golden_interaction با benefits ← golden_pass_activated | همان فصل |
| دوستانه | friendly_room_entered ← match_context با friendly | ۳۰ دقیقه، پذیرش دعوت مستقل هنوز ناقص است |
| حساب | account_flow با bind و open تا تأیید | فعلاً ناقص، دسترسی بازیابی جای تأیید ثبت نیست |
| اعلان | notification_open ← match_started یا purchase_success | بازی ۳۰ دقیقه، خرید یک روز |
| اتصال | match_disconnected ← match_reconnected ← ادامه دست یا پایان بازی | پنج دقیقه |
| اسکین | skin_bought ← skin_equipped با همان item | یک روز، پیش‌نمایش مستقل فعلاً موجود نیست |
| کلن | clan_action عضویت موفق ← اقدام بعدی ← بازگشت | هفت روز |

## ۵. برنامه بازبینی

روزانه خطاهای پرداخت و اتصال، قیمت ناقص، افت عملکرد و نسبت تغییرات بدون انتساب را کنترل کنید. هفتگی نگهداشت D1، D3 و D7، قیف ورود و تکرار مودها را بررسی کنید. ماهانه D14 و D30، درآمد و گردش ارز را به تفکیک نسخه و مسیر خرید مقایسه کنید. روزهای هنوز نرسیده وارد مخرج نشوند و نصب قدیمی با نصب تازه مخلوط نشود. قطع برنامه و علت ترک از روی توقف به‌تنهایی قابل اثبات نیست.

منبع فنی تشخیص لمس اعلان محلی در [مستندات AndroidNotificationCenter یونیتی](https://docs.unity3d.com/ja/Packages/com.unity.mobile.notifications%402.1/api/Unity.Notifications.Android.AndroidNotificationCenter.html) آمده است. آزمون سرد و گرم روی نسخه نصب‌شده ۲.۴.۳ لازم است.

## ۶. آزمون رگرسیون و تفسیر نسخه اصلاحی

از ریشه مخزن با PowerShell 7 اجرا کنید.

```powershell
pwsh -NoProfile -File Tests/AppMetrica/Run.ps1
pwsh -NoProfile -File Tests/AppMetrica/Run.ps1 -Development
pwsh -NoProfile -File Tests/AppMetrica/Shop.ps1
```

دو دستور اول فایل‌های واقعی AnalyticsManager و PlayerEngagementAnalytics را با جایگزین‌های آزمایشی Unity و AppMetrica اجرا می‌کنند. دستور سوم انتخاب Viewport و فروشگاه را از کد همان نسخه بررسی می‌کند. برای بررسی اتصال پنل‌ها و SDK مراحل زیر را روی دستگاه هم اجرا کنید.

| سناریو | معیار پذیرش |
|---|---|
| ورود اولیه به منو | تا آماده شدن Canvas و انتخاب فروشگاه، shop_open و shop_visit ارسال نشوند. بدون Viewport صریح از محدوده خود ScrollRect استفاده می‌شود. |
| فروشگاه، خانه، سوایپ به فروشگاه و خروج | دو shop_open و دو shop_visit بدون زمان خانه. سوایپ نیمه‌کاره بازدید نسازد. |
| اسکرول و بازگشت | هر محصول در هر بازدید یک view پس از یک ثانیه نمایش حداقل نصف اسلات یا هنگام کلیک. کلیک‌ها مستقل‌اند. تب مخفی view ندارد. |
| توقف برنامه هنگام مشاهده فروشگاه یا کاخ پروفایل | بخش فعال قبلی بسته شود. هنگام بازگشت فقط نمای باز بخش جدید بسازد. مدت پس‌زمینه وارد جمع نشود. |
| رسید سکه و کش، همگام‌سازی بی‌تغییر و سپس تغییر | رسید هر ارز مستقل است. رسیدهای هم‌پوشان، منقضی یا ناسازگار به منبع قطعی منتسب نشوند. |
| اتصال سوکت، سپس شکست ورود | فقط reconnect_failed. اگر مسابقه در قطعی تمام شد reason=session_ended را از timeout جدا کنید. موفقیت پس از ورود و بارگذاری مجدد سشن ثبت می‌شود. مدت CatchUp جداست. |
| تسلیم، منو، شکست بازیابی و اتمام عادی | در صورت وجود نمونه echo، یک network_quality با complete=false برای خروج ناتمام و true برای اتمام عادی. بارگذاری مجدد بازی حین بازیابی پایان نیست. |
| سفارش بازیابی‌شده | store از پل، offer_id از اطلاعات سفارش. اگر ابتدا قیمت صفر بود، بازگشت همان سفارش با قیمت معتبر امکان ثبت درآمد بدون تکرار موفقیت را دارد. تاریخچه محلی محدود به ۶۴ سفارش اخیر است. |
| ویس دوستانه، دروغگو، کلن و لابی | scope به ترتیب friendly، match، clan و lobby. نام اتاق ارسال نشود. |
| رد اعلان | blocked فقط وقتی callback مخصوص رد دائمی اجرا شود. |
| خلاصه مود و تسلیم | مزایده فقط برای Shelem و Tarneeb. فاز از مجموعه play، bid، trump، kitty، deal، waiting، result، unknown. |
| تغییر حساب و بازپخش | اولین موجودی پس از ورود مبناست. شروع و پایان تکراری همان سشن شمرده نشوند. پروفایل و شمارنده‌های طولانی‌مدت در سطح نصب‌اند. |

شناسه محصول را در کاتالوگ ثابت نگه دارید. خریدهای بازیابی‌شده را از قیف خرید تازه حذف کنید. درآمد را تنها از گزارش Revenue بخوانید. توقف اجباری سیستم‌عامل ممکن است مانع اجرای OnApplicationQuit و ارسال آخرین خلاصه شود.

در product_interaction، پل فعال اولویت دارد. پیش از آماده شدن آن، مقدار پیش‌فرض در مایکت myket، در بازار bazaar و در نسخه مستقیم و گوگل‌پلی web است. در main بدون پل فعال unknown می‌ماند. این برچسب نشان‌دهنده مسیر پرداخت است و منبع نصب را تعیین نمی‌کند.
