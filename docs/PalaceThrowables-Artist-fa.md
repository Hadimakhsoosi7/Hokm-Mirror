# انیمیشن‌های پرتاب‌کردنی قصر

این راهنما دارایی‌های تصویری، Prefab، Animation Clip و Animator Controller را توضیح می‌دهد. اتصال ۱۰ آیتم قصر به دیتابیس، آنلاک و پرداخت سرور نیز اضافه شده است؛ تنظیمات و روش انتشار در [راهنمای اتصال](PalaceThrowables-Integration-fa.md) آمده است. کتاب فال حافظ و متن‌های قابل ویرایش آن در [راهنمای فال حافظ](HafezFortune-fa.md) توضیح داده شده‌اند؛ در نسخهٔ جدید، برگه از کتاب بیرون می‌آید و فقط شعر در حباب نمایش داده می‌شود؛ تصویر باز کتاب در این پریفب استفاده نمی‌شود.

| پوشه | Prefab | کلیپ اصلی | مدت |
| --- | --- | --- | --- |
| `Assets/DownloadedUI/Gifts/Tea/` | `TeaPrefab.prefab` | `TeaAnim.anim` | ۲٫۸ ثانیه |
| `Assets/DownloadedUI/Gifts/GoldRain/` | `GoldRainPrefab.prefab` | `GoldRainAnim.anim` | ۲٫۵ ثانیه |
| `Assets/DownloadedUI/Gifts/Gramophone/` | `GramophonePrefab.prefab` | `GramophoneAnim.anim` | ۵٫۴ ثانیه |
| `Assets/DownloadedUI/Gifts/Cactus/` | `CactusPrefab.prefab` | `CactusAnim.anim` | ۲٫۲ ثانیه |
| `Assets/DownloadedUI/Gifts/AlarmClock/` | `AlarmClockPrefab.prefab` | `AlarmClockAnim.anim` | ۳ ثانیه |
| `Assets/DownloadedUI/Gifts/VelvetCushion/` | `VelvetCushionPrefab.prefab` | `VelvetCushionAnim.anim` | ۳٫۶ ثانیه |
| `Assets/DownloadedUI/Gifts/EsfandSmoke/` | `EsfandSmokePrefab.prefab` | `EsfandSmokeAnim.anim` | ۳٫۸ ثانیه |
| `Assets/DownloadedUI/Gifts/GoldenLion/` | `GoldenLionPrefab.prefab` | `GoldenLionAnim.anim` | ۳٫۱ ثانیه |
| `Assets/DownloadedUI/Gifts/RedCarpet/` | `RedCarpetPrefab.prefab` | `RedCarpetAnim.anim` | ۴٫۴ ثانیه |
| `Assets/DownloadedUI/Gifts/HafezFortune/` | `HafezFortunePrefab.prefab` | `HafezFortuneAnim.anim` | ۱٫۴ ثانیه + زمان مطالعهٔ حباب |

- **چای:** استکان چای و قند روی نعلبکی، پایین مرکز گیرنده می‌نشیند. حباب «بفرما» با بزرگ شدن کوتاه ظاهر می‌شود، مکث می‌کند و آرام محو می‌شود.
- **باران سکه:** در Idle، همان سه سکهٔ مرکزیِ ابتدای افکت به‌صورت یک مشت سکهٔ کوچک و قابل‌مشاهده با تپش و نوسان ملایم حرکت می‌کنند. حلقهٔ Idle ۰٫۶ ثانیه است و ابتدا و انتهای آن با نخستین فریم کلیپ اصلی برابرند. خود کلیپ اصلی در این ویرایش تغییر نکرده است: ۱۶ سکه با تأخیر، شتاب سقوط، سرعت چرخش و شدت جهش متفاوت از بالا می‌ریزند. هنگام برخورد با بالای پروفایل کمی فشرده می‌شوند و با چرخش و باریک شدن وجه سکه به طرفین پخش و محو می‌شوند. سرعت منحنی‌های سقوط و جهش پیوسته است؛ سکه‌ها بین نقطه‌های مسیر مکث نمی‌کنند. سه سکهٔ مرکزی در ابتدای افکت کمی باز و سپس محو می‌شوند. عرض و ارتفاع هر ۱۹ جزء دو برابر شده است؛ تصویر مربع سکه، مسیر مرکز اجزا و زمان‌بندی انیمیشن حفظ شده‌اند.
- **گرامافون:** نت اصلی `MaiNote_ICON` با اندازهٔ قبلی در مرکز پریفب هنگام پرتاب دیده می‌شود. Idle حلقهٔ ۰٫۶ ثانیه‌ای با تپش کشسان، تاب‌خوردن و شناوری ملایم دارد؛ ابتدا و انتهای حلقه با اولین فریم کلیپ اصلی یکسان‌اند. پس از `Hit`، نت اصلی از مرکز آواتار به بالا پرتاب و محو می‌شود. شش نت کوچک در دو نوبت، مجموعاً ۱۲ بار، با تأخیرهای متفاوت از اطراف مرکز آواتار بیرون می‌آیند و در مسیرهای رو به بالا و طرفین حرکت می‌کنند؛ در نوبت دوم جهت پخش افقی عوض می‌شود. تغییر اندازهٔ کشسان و چرخش کوتاه حالت کارتونی می‌دهند و نت‌ها در بالای مسیر آرام محو می‌شوند. مماس‌های مسیر پیوسته‌اند تا حرکت بین کلیدها مکث نکند. مدت افکت ۵٫۴ ثانیه است. حرکت‌ها داخل Prefab هستند و ریشه جابه‌جا نمی‌شود.
- **کاکتوس:** گلدان از فاصلهٔ کوتاه به مرکز گیرنده برخورد می‌کند، با فشرده شدن و عقب‌جهش کنار می‌رود. ۱۲ تیغ کارتونی به پیرامون آواتار فرو می‌روند، کمی می‌مانند و سپس می‌افتند و محو می‌شوند؛ چهار درخشش کوچک لحظهٔ برخورد را نشان می‌دهند.
- **ساعت:** ساعت دو زنگ با لرزش سریع بدنه، حرکت کوتاه بالا و پایین و شش خط طلایی تپنده در اطراف زنگ‌ها نمایش داده می‌شود. در انتها لرزش آرام می‌گیرد و بدنه به حالت اولیه برمی‌گردد.
- **کوسن مخمل:** کوسن بنفش با حاشیهٔ طلایی هنگام برخورد فشرده می‌شود و کنار می‌رود. ۱۲ پر روشن در هوا پخش می‌شوند و با چرخش، تا خوردن و نوسان آرام چند لحظه شناور می‌مانند، سپس محو می‌شوند.
- **اسپند:** در Idle، سه پیچ دود نیمه‌شفاف به شکل یک تودهٔ کوچک نزدیک مرکز جمع شده‌اند و با تنفس و شناوری بسیار ملایم در حلقهٔ ۰٫۶ ثانیه‌ای حرکت می‌کنند. ابتدای حلقه و انتهای آن با اولین فریم کلیپ اصلی یکسان‌اند. پس از `Hit`، این سه پیچ در ۰٫۴ ثانیه از تودهٔ مرکزی به مسیر دود دور آواتار باز می‌شوند؛ از آن نقطه مسیر و زمان‌بندی قبلی ادامه دارد. در افکت اصلی ۱۰ پیچ دود نیمه‌شفاف روی مدار بیضی پیرامون آواتار می‌گردند و آرام بالا می‌روند. اندازه و شفافیت در جلو و پشت مدار متفاوت است تا مرکز آواتار خوانا بماند. حباب «چشم نخوری» با مکث کوتاه در پایین ظاهر می‌شود و همراه دود محو می‌شود.
- **شیر طلایی:** سر شیر در مرکز ریشهٔ پریفب قرار دارد. در `Idle`، حالت دهان‌بسته با اندازهٔ عادی و شفافیت کامل دیده می‌شود تا هنگام پرتاب قابل‌مشاهده باشد. تمام کلیدهای Idle، از جمله آخرین فریم، دقیقاً با اولین فریم کلیپ اصلی برابرند؛ با تریگر `Hit` بدون تغییر ناگهانی حالت وارد حرکت غرش می‌شود. دو تصویر هم‌اندازه برای دهان بسته و غرش، با موقعیت و حرکت یکسان، حالت چهره را عوض می‌کنند. حرکت سر و دو موج طلایی غرش را نشان می‌دهند و در پایان افکت محو می‌شود. مدت کلیپ اصلی همچنان ۳٫۱ ثانیه است.
- **فرش قرمز:** بازشدن از مرکز ریشه و محل آواتار گیرنده شروع می‌شود. سطح فرش در ۱٫۲ ثانیه نمایان می‌شود و لولهٔ جلویی دقیقاً روی لبهٔ بازشونده حرکت می‌کند. مجموعهٔ کامل `Profile_IMG`، شامل قاب و تمام فرزندان پروفایل صحنه، جلوی فرش قرار دارد؛ هنگام اجرا فقط عکس `AvatarImage` آن از گیرنده گرفته می‌شود. این مجموعه از ثانیهٔ ۱٫۲ تا ۳٫۶ با شش قدم کارتونی از ابتدای فرش تا انتهای آن می‌رود و تا ۴٫۰۵ محو می‌شود؛ فرش تا ۴٫۴ ثانیه محو می‌شود. در Idle فقط لولهٔ مرکزی با نوسان ملایم دیده می‌شود. `RedCarpetView` فرش را به سمت مرکز Canvas می‌چرخاند و قاب پروفایل را رو به بالا نگه می‌دارد؛ این رفتار با `Face Table Center` قابل خاموش‌کردن است. تصویر آواتار اصلی فقط هنگام نمایش نسخهٔ نمایشی مخفی و با پایان یا قطع افکت بازیابی می‌شود. برای دیده شدن کامل، پریفب زیر Mask محدودکننده قرار نگیرد. [جزئیات پروفایل و راه‌رفتن](RedCarpet-ProfileWalk-fa.md).
- هر کنترلر مطابق هدیه‌های قبلی، حالت اولیهٔ `Idle` و پارامتر Trigger به نام `Hit` دارد. انتقال به کلیپ اصلی بدون Blend انجام می‌شود تا شروع انیمیشن عقب نیفتد. کلیپ‌های اصلی Loop ندارند؛ Idle گرامافون، اسپند و سکه حلقهٔ کوتاه دارند. هیچ‌کدام Animation Event ندارند.
- فایل‌های `Idle` در هر پوشه حالت اولیه را مشخص می‌کنند. حباب چای، ۱۶ سکهٔ باران، نت‌های جهنده، تیغ‌ها، خطوط زنگ، پرها، نوشتهٔ اسپند و سطح بازشدهٔ فرش تا قبل از تریگر `Hit` مخفی هستند. سه سکهٔ مرکزی، تودهٔ سه‌پیچ دود، نت اصلی گرامافون و سر شیر با دهان بسته در Idle دیده می‌شوند؛ تصویر غرش شیر و موج‌ها تا `Hit` مخفی‌اند.
- تصاویر PNG پس‌زمینهٔ شفاف دارند و به‌صورت Sprite تکی، بدون Mipmap و با سقف اندازهٔ واردشدهٔ ۵۱۲ پیکسل تنظیم شده‌اند. اجزای UI جلوی کلیک را نمی‌گیرند.
- موقعیت و اندازهٔ اجزا و همهٔ Keyframeها در Unity قابل ویرایش‌اند. ریشهٔ Prefab اندازهٔ ۲۰۰×۲۰۰ دارد؛ محل آن مرکز پروفایل گیرنده فرض شده است. افکت می‌تواند بیرون این محدوده رسم شود و نباید زیر Mask محدودکننده قرار بگیرد.
- Anchorهای هر جزء روی گوشه‌های Rect خودش تنظیم شده‌اند و Offsetها صفر هستند. با تغییر Width و Height ریشه، اندازه و فاصلهٔ اجزا متناسب تغییر می‌کند؛ Keyframeهای جابه‌جایی نیز روی `Anchor Min/Max` هستند تا مسیر حرکت همراه اندازهٔ Prefab تغییر کند.

«بفرما» و «چشم نخوری» اکنون متن قابل‌ویرایش `RTLTextMeshPro` با فونت `Vazir-Fixed SDF` هستند؛ تصویر حباب طلایی بدون نوشته، پشت متن قرار دارد. مسیر ویرایش در پریفب چای `Befarma/BefarmaText` و در پریفب اسپند `Blessing/CheshmNakhoriText` است. متن فرزند حباب است و اندازه، حرکت و محوشدن آن را دنبال می‌کند؛ Anchorهای نسبی و Auto Size با تغییر ابعاد پریفب هماهنگ‌اند. [جزئیات، منابع تصویر و بکاپ](TeaEsfand-EditableLabels-fa.md).

برای دیدن حرکت، Prefab را زیر یک Canvas در صحنهٔ آزمایشی بگذارید، آن را انتخاب کنید و در پنجرهٔ Animation کلیپ اصلی را انتخاب و Preview کنید. در Play Mode نیز می‌توان در پنجرهٔ Animator تریگر `Hit` را فعال کرد. حالت پرواز و چرخش هر آیتم در `ThrowableDatabase` قابل تنظیم است؛ [راهنمای اتصال](PalaceThrowables-Integration-fa.md).

ساختار و ارجاع‌های فایل‌ها، اتصال منحنی‌ها به اجزای Prefab، محدودهٔ شفافیت و اندازهٔ متناسب اجزا در چند اندازهٔ ریشه به‌صورت ایستا بررسی شده‌اند. اجرای Preview در Unity در محیط ساخت این تحویل انجام نشده است.

## هماهنگ‌سازی اندازه با پرتاب‌کردنی‌های قدیمی

هر ۹ مورد با بدنهٔ پرتاب‌کردنی‌های قدیمی و اندازهٔ اجزا در ریشهٔ ۲۰۰×۲۰۰ بررسی شدند. افزایش یکسان روی کل پریفب اعمال نشده است؛ اجزای کوچک‌تر بزرگ شده‌اند و اندازه‌های مناسب حفظ شده‌اند. تغییرها روی Anchorهای گوشه‌های هر جزء و منحنی‌های همان Anchor در هر دو کلیپ Idle و اصلی اعمال شده‌اند؛ زمان‌بندی، چرخش، شفافیت و حرکت‌های Scale قبلی حفظ شده‌اند.

| آیتم | تغییر اندازه | هماهنگی حرکت و چیدمان |
| --- | --- | --- |
| چای | سرویس چای در تنظیم تکمیلی ۰٫۹ برابر نسخهٔ بزرگ‌شده شد؛ ضریب نهایی نسبت به پایه ۱٫۶۲ است. حباب «بفرما» ۱٫۳۵ برابر پایه است. | حباب همراه کوچک‌شدن سرویس کمی پایین آمده و فاصلهٔ روشن خود را حفظ کرده است. سرویس در ریشهٔ ۲۰۰×۲۰۰ اکنون ۲۴۳×۲۵۱٫۱ است. |
| کاکتوس | بدنه ۱٫۸ برابر پایه؛ تیغ‌ها در تنظیم تکمیلی ۱٫۲ برابر نسخهٔ بزرگ‌شده و در مجموع ۲٫۴ برابر پایه‌اند؛ درخشش‌های برخورد ۱٫۸ برابر | فاصلهٔ مسیر تیغ‌ها در تنظیم تکمیلی ۴٪ دیگر بازتر شده است؛ ضریب نهایی فاصله از مرکز ۱٫۱۹۶ است. بدنه حدود ۲۰۲×۲۴۷ باقی مانده است. |
| گرامافون | شش نت جهنده ۱٫۹ برابر پایه؛ `MaiNote_ICON` در اندازهٔ ۷۸×۱۱۴ حفظ شده است | اندازهٔ نت‌های کوچک حدود ۴۹–۵۷×۷۲–۸۲ است؛ حرکت مداری با مسیرهای جهشی رو به بالا جایگزین شده و ابعاد اجزا همچنان متناسب با ریشه تغییر می‌کنند. |
| کوسن | پرها ۱٫۹ برابر؛ بدنهٔ کوسن حفظ شده است | مسیر پرها ۵٪ از مرکز بازتر شده تا پرهای درشت‌تر فضای کافی داشته باشند. |
| ساعت | بدنه ۱٫۳ برابر؛ خطوط زنگ ۱٫۹ برابر | فاصلهٔ خطوط از مرکز همراه بدنه ۳۰٪ بیشتر شده است؛ بدنه حدود ۱۶۰×۱۸۹ است. |
| شیر | دو تصویر سر شیر ۱٫۳ برابر؛ موج‌ها ۱٫۸ برابر | مرکز شیر حفظ شده و موج‌ها با سر بزرگ‌تر، ۳۰٪ از مرکز دورتر شده‌اند. سر شیر حدود ۱۵۹×۱۶۴ است. |
| اسپند | هر ۱۰ پیچ دود در تنظیم تکمیلی ۱٫۲۵ برابر شدند؛ نوشتهٔ «چشم نخوری» حفظ شده است. | مرکز مسیر دودها ۵٪ بازتر شده و بزرگ‌شدن در پریفب، Idle و کلیپ اصلی هماهنگ شده است. |
| سکه | اندازهٔ فعلی حفظ شده است | تغییر اندازهٔ تازه‌ای در اصلاح اخیر نداشته است. |
| فرش | در نسخهٔ حرکت پروفایل، سطح فرش ۲۰۰×۳۰۰ و کادر پروفایل ۱۴۰×۱۴۰ است | بازشدن از مرکز ریشه و حرکت پروفایل تا انتهای فرش با Anchorهای نسبی هماهنگ شده‌اند؛ فایل تصاویر قبلی حفظ شده است. |

اندازه‌های جدول، ابعاد Rect قبل از ضرب در Scale متحرک هستند. Native Curve و Editor Curve با هم به‌روز شده‌اند؛ عرض، ارتفاع، مرکز مستطیل‌ها و اتصال حالت‌هایی که پیش‌تر در مرز Idle/Hit هم‌پوز بودند، به‌صورت ایستا در نمونه‌های ۶۰ فریم بر ثانیه بررسی شدند. کنترلرها و GUIDها حفظ شده‌اند. نسخهٔ قبل از این اصلاح در [بکاپ اندازه‌ها](../ArtBackups/PalaceThrowableSizing/README.md) نگه داشته شده است. پیش‌نمایش بصری داخل Unity در این مرحله اجرا نشده است.

## اصلاح ابعاد تصاویر به مضرب ۴

ملاک، ابعاد نهایی با تنظیمات فعلی Import است. Max Size این هشت تصویر ۵۱۲ و Non Power of Two روی None است. فایل‌های زیر به نزدیک‌ترین ابعادِ مضرب ۴ در همین سقف رسانده شده‌اند تا Unity دوباره آن‌ها را کوچک نکند:

| تصویر | عرض × ارتفاع فایل و خروجی مورد انتظار Import |
| --- | --- |
| `RedCarpet/RedCarpet_01.png` | ۳۴۰×۵۱۲ |
| `RedCarpet/RedCarpetRoll_01.png` | ۵۱۲×۱۷۲ |
| `VelvetCushion/Feather_01.png` | ۵۱۲×۳۴۰ |
| `GoldenLion/RoarWave_01.png` | ۵۱۲×۳۴۰ |
| `EsfandSmoke/SmokeWisp_01.png` | ۳۴۰×۵۱۲ |
| `EsfandSmoke/CheshmNakhori.png` | ۵۱۲×۱۸۰ |
| `AlarmClock/AlarmClock_01.png` | ۵۱۲×۵۰۴ |
| `Cactus/Thorn_01.png` | ۵۱۲×۱۷۲ |

کوچک‌سازی یکنواخت با کیفیت بالا و حاشیهٔ شفاف بسیار کم انجام شده است؛ برش، کشیدگی یا تولید مجدد تصویر انجام نشده است. فایل‌های meta، GUIDها، اندازهٔ اجزا در Prefab و منحنی‌های انیمیشن حفظ شده‌اند. [نسخه‌های پُروضوح قبل از اصلاح](../ArtBackups/TextureDimensions/2026-12-21_171543_before-import-safe/README.md) برای بازیابی نگهداری شده‌اند.

[نسخهٔ پُروضوح تیغ کاکتوس](../ArtBackups/TextureDimensions/2026-12-21_172529_thorn-before-import-safe/README.md) نیز جداگانه همراه meta و manifest ذخیره شده است.

ابعاد PNG، مضرب ۴ بودن، سقف اندازه و تنظیمات Import بررسی شده‌اند؛ Reimport داخل Unity در محیط این کار اجرا نشده است. اگر Max Size در آینده کاهش پیدا کند، ابعاد واردشده باید دوباره بررسی شوند. [مرجع Unity 6000.3](https://docs.unity.cn/6000.3/Documentation/Manual/class-TextureImporter-type-specific.html)

## نسخهٔ بازگشت سکه

نسخهٔ موردپسند کاربر، پیش از دو برابر کردن اندازهٔ اجزا، همراه با تمام فایل‌های اصلی و meta در [نسخهٔ قبل از تغییر اندازه](../ArtBackups/GoldRain/2026-12-21_154317_before-size-x2/README.md) ذخیره شده است. این نسخه خارج از Assets قرار دارد و برای بازگشت کامل انیمیشن سکه قابل استفاده است.

## تصاویر و پرامپت‌های ساخت

پیشنهاد صدا، لینک‌های دریافت و زمان‌بندی نسبت به Hit در [راهنمای SFX پرتاب‌کردنی‌های قصر](PalaceThrowables-SFX-fa.md) ثبت شده است.

تصاویر با ابزار داخلی `imagegen` ساخته شده‌اند و نسخهٔ نهایی داخل پوشه‌های پروژه قرار دارد. هیچ فایل اجرایی یا اسکریپت ساختی به پروژه اضافه نشده است.

### Tea/Tea_01.png

Use case: stylized-concept. Asset type: single transparent PNG game UI sprite for a Persian mobile card game's tea hospitality gift. A clear traditional Persian waist-shaped tea glass (estekan) filled with amber-red black tea, standing on an ornate small gold-rimmed porcelain saucer, with three white sugar cubes on the saucer beside the glass. Glossy polished casual mobile game icon, hand-painted 3D illustration, clean crisp shapes readable at 128px, soft bevels and bright highlights, three-quarter front view, centered, entire object visible, tight composition with small padding. No steam (animated separately), no background, no cast shadow outside saucer, no letters or words or watermark. Real transparent background.

### GoldRain/GoldCoin_01.png

Use case: stylized-concept. Asset type: a single gold coin transparent PNG sprite, to be repeated as animated coin rain above a player in a Persian casual mobile card game. One chunky round gold coin, front face angled slightly in three-quarter view with visible thick embossed edge, simple embossed five-point star in center, concentric circular rim. Polished hand-painted 3D casual mobile game icon, warm rich gold, bright specular highlights, crisp bold silhouette, readable at 32px. Centered entire object fully visible with small transparent padding. Only ONE coin. No lettering, no numbers, no currency symbol, no hands, no pile, no glow outside silhouette, no shadows outside coin, no backdrop, no watermark. Real transparent background.

### اصلاح نسبت تصویر سکه

نسخهٔ مربع با ابزار داخلی `imagegen` و با تصویر قبلی به‌عنوان مرجع ساخته شد و در همان مسیر `GoldRain/GoldCoin_01.png` جایگزین شد. اندازهٔ نهایی ۱۲۵۴×۱۲۵۴ پیکسل، نسبت تصویر دقیقاً ۱:۱ و پس‌زمینه شفاف است. فایل `.meta` و GUID تصویر حفظ شده‌اند.

پرامپت ویرایش:

Edit target: the referenced existing GoldCoin_01.png. This is a STRICT CANVAS-SIZE-ONLY edit for a Unity sprite. The current PNG is 1278 pixels wide by 1230 pixels high. Make the final PNG EXACTLY 1278 x 1278 pixels, square aspect ratio 1:1, by adding exactly 24 transparent pixels above and 24 transparent pixels below. Preserve every original coin pixel, its exact design, star, gold colors, angle, edge, lighting, scale and location relative to its original image. Do not redraw, regenerate, reinterpret, stretch, crop, rotate or change the artwork. Retain true transparent alpha. Do not trim the square canvas after export. If output size requires a different resolution, use a square output with equal final width and height and preserve the original artwork proportions centered inside it. Final canvas dimensions MUST have width equal to height; this is the only requested change.

### Gramophone/MusicNote_01.png

Use case: stylized-concept. Asset type: a single transparent PNG musical eighth note sprite for a Persian casual mobile card game, to orbit around a player avatar as a gramophone gift animation. ONE isolated musical eighth note with one plump oval note head, a thick smooth stem and one flowing flag. Rich polished amber gold, soft 3D bevels, bright small specular highlights, subtle warm brown edge definition. Playful elegant mobile game collectible icon matching glossy gold coin gifts, clean bold shape readable at 32 pixels. Upright front view, centered entire note fully visible with transparent padding. No letters, no watermark, no sound waves, no particles, no extra notes, no scene, no shadow outside silhouette. Real transparent background.

### Cactus/Cactus_01.png

Use case: stylized-concept. Asset type: single transparent PNG cactus sprite for a playful negative gift in a Persian casual mobile card game. One cute squat barrel cactus with two small upward curved side arms, plump rich emerald green ribs, clearly visible short cream-colored spines, standing in a compact warm terracotta flowerpot with a gold lip. The cactus should look prickly but comical. Glossy hand-painted 3D casual mobile game icon, bold readable shapes at 128px, bright soft highlights, light from upper left, three-quarter front view. No face or eyes, no flowers, no detached thorns, no flying particles, no pain symbols, no people, no blood. Centered entire cactus and pot visible with small transparent padding. No letters, no watermark, no backdrop, no shadow outside object. Real transparent background.

### Cactus/Thorn_01.png

Use case: stylized-concept. Asset type: single transparent PNG cactus thorn sprite for a cartoon impact animation in a Persian mobile game. ONE small ivory pale cream cactus spine, a slender slightly curved tapered needle, thick rounded green-brown base on the LEFT, very fine pointed tip on the RIGHT. Horizontal side view, elegant simple bold silhouette, subtle polished hand-painted 3D shading and thin warm brown edge definition. Readable at 24px wide. Entire thorn centered and fully visible with transparent padding. No cactus, no flowerpot, no other needles, no particles, no people, no lettering or watermark, no background, no cast shadow. Real transparent background.

### AlarmClock/AlarmClock_01.png

Use case: stylized-concept. Asset type: single transparent PNG alarm clock sprite for a ringing clock gift animation in a Persian casual mobile card game. One charming classic twin-bell mechanical alarm clock, glossy ruby red round case, chunky polished gold twin bells and gold handle and feet, warm ivory dial, simple dark brown clock hands at ten past ten. Minimal twelve gold hour tick marks, NO numerals or text. Front view with a very slight three-quarter depth, friendly thick shapes, glossy polished hand-painted 3D mobile game collectible icon matching gold coin and tea gifts, soft bright highlights, readable at 128px. Clock alone, centered entire clock including both bells and feet fully visible with transparent padding. Bells in neutral resting position. No motion lines (animated separately), no sound waves, no particles, no people, no letters, no logos or watermark, no backdrop or shadow outside object. Real transparent background.

### VelvetCushion/Cushion_01.png

Use case: stylized-concept. Asset type: single transparent PNG velvet cushion sprite for a Persian casual mobile card game gift animation. One plump square royal plum-purple velvet throw cushion, soft deep velvet nap with broad soft fabric highlights, elegant thick twisted gold cord edging and four small gold corner tassels, a single subtle tuft in the middle. Slightly tilted three-quarter front view, entire pillow and tassels visible, compact bold silhouette readable at 128px. Luxurious playful polished hand-painted 3D casual mobile game icon, matching gold coin and Persian tea gifts. No loose feathers (animated separately), no chair, no floor, no people, no letters or watermark. Centered with small transparent padding. Real transparent background; no shadow outside object.

### VelvetCushion/Feather_01.png

Use case: stylized-concept. Asset type: ONE transparent PNG soft feather sprite for a burst of cushion feathers floating in a Persian casual mobile card game. One fluffy ivory-white down feather, a slender softly curved pale gold quill, rounded delicate feather barbs with a few tiny separated wisps at edges, airy gentle silhouette, tilted from lower left to upper right. Elegant polished hand-painted 3D casual mobile game illustration, warm ivory shading, readable at 32px. Entire feather fully visible, centered with transparent padding. No pillow, no other feathers, no particles, no letters or watermark, no backdrop, no shadow. Real transparent background.

### EsfandSmoke/SmokeWisp_01.png

Use case: stylized-concept. Asset type: single transparent PNG semi-transparent smoke wisp sprite for Persian esfand incense smoke swirling around a player avatar in a casual mobile card game. One graceful airy S-shaped curling wisp of pale warm ivory-silver incense smoke, thin curling ends, soft feathered translucent edges, delicate tendrils, open negative spaces. Elegant soft painterly volumetric smoke, warm subtle gold undertone, light enough to leave the player avatar readable. Tall vertical shape, entire curl visible, centered with transparent padding. Preserve partial alpha INSIDE the smoke; actual translucent smoke on real transparent background. No pot or brazier, no flame, no dense cloud, no face, no objects, no letters or watermark, no background or cast shadow.

### EsfandSmoke/CheshmNakhori.png

Use case: stylized-concept. Asset type: one transparent PNG Persian speech bubble sprite for an esfand incense blessing gift in a Persian casual mobile card game. Compact wide ivory porcelain-white speech bubble with rounded corners, a single small tail centered at bottom, elegant polished gold rim, very subtle bevel. Large correctly connected Persian text EXACTLY "چشم نخوری" on ONE line, bold readable dark warm brown Persian typography, correct right-to-left lettering. The two words must be exact and correctly spaced: چشم نخوری. Text dominates the bubble with clean padding. Glossy tasteful casual mobile game UI matching a gold-rimmed Persian tea hospitality bubble. Front-facing flat plaque, roughly 2.8:1 width to height. Whole bubble visible. Only this bubble and text, no eye icon, no extra letters, no watermark. Real transparent background outside bubble.

### GoldenLion/LionHead_Closed.png

Use case: stylized-concept. Asset type: single transparent PNG golden lion head sprite for a palace statue gift animation in a Persian casual mobile card game. ONLY one majestic friendly-serious male lion head facing directly forward, sculpted warm rich gold, layered stylized flowing mane forming a roughly round silhouette, rounded ears, deep amber eye recesses with small bright eyes, expressive broad muzzle. Mouth CLOSED in a calm proud expression. Polished hand-painted 3D mobile game collectible icon matching chunky gold coin gifts, elegant clear simplified sculpture with strong highlights, readable at 128px. No body, no pedestal, no crown, no jewelry, no text, no sound waves or particles, no watermark, no background or cast shadow. Entire head and mane centered and fully visible with transparent padding. Keep roughly square overall proportions. Real transparent background.

### GoldenLion/RoarWave_01.png

Use case: stylized-concept. Asset type: single transparent PNG stylized roar/sound wave sprite for a golden lion gift in a Persian casual mobile card game. Three separate concentric slender curved golden crescent arcs opening toward the LEFT and radiating toward the RIGHT, like three elegant parenthesis marks ))) increasing in height from left to right. Smooth tapered rounded tips, bright polished warm gold with a small soft ivory highlight, crisp bold silhouette readable at 48px. One cohesive simple sound-wave icon, entire arcs visible, centered with transparent padding. No lion, no mouth, no letters, no extra particles, no background, no watermark, no shadow outside arcs. Real transparent background.

### RedCarpet/RedCarpet_01.png

Use case: stylized-concept. Asset type: single transparent PNG fully UNROLLED royal red welcome carpet sprite for a Persian casual mobile card game gift. One long rectangular deep crimson red velvet runner, rich soft velvet nap, elegant thick gold border and subtle Persian gold corner flourishes, one restrained central gold ornamental medallion. Short delicate gold fringe along the near bottom edge. View from above with slight perspective: carpet runs vertically from the far top edge to the near bottom edge, top edge about 65 percent of bottom width, both long edges straight, entirely flat with NO rolled portion. The entire carpet including all four corners and fringe must be visible, centered with transparent padding. Luxurious polished hand-painted casual 3D mobile game item, clear readable design at 128px wide. No floor, no stairs, no people, no shadow outside carpet, no text or watermark. Real transparent background.

### GoldenLion/LionHead_Roaring.png

Edit target: the referenced golden lion head sprite. Make a SECOND ANIMATION FRAME of this EXACT SAME golden lion head. Preserve the exact mane silhouette, every mane curl, ears, eyes and eye position, face proportions, gold material, lighting, camera, scale and canvas composition. Change ONLY the mouth and immediate muzzle expression: open the mouth wide in a proud CARTOON ROAR, with a dark warm mouth cavity, clean small ivory-gold upper and lower teeth and visible lower jaw, no gore. Slightly lift the upper lip to show the roar, while keeping eyes and nose at their original coordinates and the rest of the sculpture identical. Do not add a body, a pedestal, text, particles, sound waves or background. Real transparent background, preserve existing alpha transparency. Keep the same overall outer silhouette and approximately square framing so it aligns with the closed-mouth frame inside a Unity UI Image.

### RedCarpet/RedCarpetRoll_01.png

Reference image role: color and ornament reference ONLY, not an edit target. Generate a NEW separate transparent PNG sprite of the FRONT ROLL of this exact crimson velvet and gold welcome carpet, to rig a carpet-unrolling animation. A single horizontal cylindrical roll of thick royal red velvet carpet, width about four times its height, viewed from slightly above and in front. The top outer surface has the same crimson velvet and narrow gold border. At the two round ends show tightly wound red and gold concentric fabric layers. Small subtle gold flourish matching the reference. No unrolled carpet extension, no floor, no gold background, no cast shadow, no glow, no letters or watermark. Center the ENTIRE horizontal roll with transparent padding. Preserve the reference's hand-painted polished mobile game art and color palette. Real transparent background outside the roll.

### Tea/Befarma.png

Use case: stylized-concept. Asset type: one transparent PNG UI speech bubble sprite for the tea-serving gift in a Persian mobile game. A compact wide ivory porcelain-white speech bubble with rounded corners, a single small tail centered at bottom pointing down, elegant thick gold rim, very subtle bevel. Large, perfectly readable Persian text EXACTLY "بفرما" in the center in bold connected Persian typography, dark warm brown. Correct right-to-left Persian lettering with correctly connected letters, just these five letters: ب ف ر م ا, composing بفرما. The word must dominate the bubble with generous clean padding. Glossy polished casual mobile game icon, tasteful hospitality feel, simple and readable at 128px wide. Front-facing flat UI plaque, approximately 2:1 width to height. Transparent space outside bubble. No other objects, no tea glass, no characters, no Latin text, no watermark, no background. Real transparent background.
