# فال حافظ؛ پرتاب‌کردنی کتابخانهٔ قصر

این آیتم با شناسهٔ `HafezFortune` به همان `ThrowableDatabase` و پنل هدیهٔ بازی اضافه شده است. بازیکن باید مالک کتابخانهٔ قصر (`BookShelf`، شناسهٔ ۱۱) با حداقل سطح ۳ باشد؛ هر پرتاب ۱۵۰ سکه هزینه دارد. لول، مالکیت و مبلغ پرداخت در سرور بررسی می‌شوند. فال صرفاً نمایشی است و پاداش یا انتقال موجودی ندارد.

## دارایی‌ها و انیمیشن

همهٔ فایل‌های هنری در [HafezFortune](../Assets/DownloadedUI/Gifts/HafezFortune/) هستند:

- [HafezFortunePrefab.prefab](../Assets/DownloadedUI/Gifts/HafezFortune/HafezFortunePrefab.prefab): ریشهٔ ۲۰۰×۲۰۰ با Anchorهای متناسب و Offset صفر؛ بزرگ‌کردن ریشه اجزای کتاب و نوشته‌ها را همراه خود بزرگ می‌کند.
- `HafezFortuneIdle.anim`: کتاب بستهٔ سبز و طلایی، شناوری و تپش ملایم در حلقهٔ ۰٫۶ ثانیه‌ای. شروع و پایان Idle با اولین فریم کلیپ اصلی برابرند.
- `HafezFortuneAnim.anim`: واکنش کوتاه کتاب به برخورد، بیرون‌آمدن یک برگهٔ کاغذی از پشت جلد، تاب‌خوردن و چرخش برگه و ظاهرشدن حباب شعر. کتاب کوچک‌تر زیر حباب می‌نشیند. شعر تا ثانیهٔ ۱ کامل دیده می‌شود؛ کلیپ ۱٫۴ ثانیه است و آخرین حالت تا پایان زمان مطالعه نگه داشته می‌شود.
- کنترلر مطابق هدیه‌های قبلی، حالت اولیهٔ `Idle` و Trigger به نام `Hit` دارد. انتقال بدون Exit Time و بدون Blend انجام می‌شود.
- [HafezBookClosed_01.png](../Assets/DownloadedUI/Gifts/HafezFortune/HafezBookClosed_01.png)، ۱۲۵۶×۱۲۵۶، همان کتاب سبز و طلایی با نوشتهٔ بزرگ «حافظ» روی جلد است. تصویر در همان مسیر و با GUID قبلی جایگزین شده؛ آیکون دیتابیس نیز همین تصویر را می‌گیرد و تنظیمات Import دستی کتاب حفظ شده‌اند.
- [FortuneBubble_01.png](../Assets/DownloadedUI/Gifts/HafezFortune/FortuneBubble_01.png)، ۱۹۴۴×۸۱۲، حباب کاغذی روشن با قاب طلایی است؛ سقف Import آن ۱۰۲۴ است. [FortuneSlip_01.png](../Assets/DownloadedUI/Gifts/HafezFortune/FortuneSlip_01.png)، ۱۰۶۴×۱۴۸۰، برگهٔ کاغذی بدون متن با سقف Import ۲۵۶ است. پس‌زمینهٔ هر سه تصویر شفاف است و هر دو ضلع مضرب ۴ هستند. متن شعر داخل PNG نیست. [پرامپت‌ها و مشخصات تصاویر تازه](HafezFortuneBubble-Art-fa.md).
- تصویر باز قبلی `HafezBookOpen_01.png` در پوشه باقی مانده، ولی در پریفب جدید استفاده نمی‌شود. نسخهٔ قبلیِ پریفب، انیمیشن‌ها و جلد، پیش از این تغییر در `ArtBackups/HafezFortune/2026-12-24_124700_before-bubble-fortune-reveal` بکاپ شده‌اند.

ردیف آیتم در [ThrowableDatabase.asset](../Assets/_Scripts/Throwable/ThrowableDatabase.asset) از قبل به آیکون، Prefab و مجموعهٔ فال متصل است. کتاب از فرستنده به گیرنده پرواز می‌کند. حالت پرواز، چرخش، لرزش و تنظیمات SFX فعلی دیتابیس در این بازطراحی تغییر نکرده‌اند؛ صدای انتخابی و تأخیر دلخواه را می‌توانید در همان ردیف تعیین کنید.

## نوشتن و افزودن فال

[HafezFortunes.asset](../Assets/DownloadedUI/Gifts/HafezFortune/HafezFortunes.asset) را در Inspector انتخاب کنید. در آرایهٔ `Fortunes`، هر ردیف این فیلدها را دارد:

| فیلد | کاربرد |
| --- | --- |
| `Id` | کلید ثابت فال برای هماهنگی همهٔ کلاینت‌ها؛ پس از انتشار تغییرش ندهید. |
| `Title` | عنوان مدیریتی فال در مجموعه؛ در حباب نمایش داده نمی‌شود |
| `Verse` | متن شعر، با امکان چند خط |
| `Interpretation` | متن تعبیرهای قبلی در داده‌ها حفظ شده، ولی در حباب نمایش داده نمی‌شود |
| `Source Url` | لینک مرجع برای ویرایشگر؛ روی صفحهٔ بازی نمایش داده نمی‌شود |

برای ساخت مجموعهٔ دیگر: `Create > Hokm > Throwable > Hafez Fortune Collection`، سپس آن را در فیلد `Fortunes` ردیف دیتابیس قرار دهید. همین فیلد در Prefab هم به مجموعهٔ پیش‌فرض متصل است؛ مقدار دیتابیس در زمان اجرا اولویت دارد.

کلید جدید باید حداکثر ۶۴ کاراکتر و شامل حروف انگلیسی، عدد، خط تیره یا زیرخط باشد. Inspector کلید خالی، نامعتبر یا تکراری را با شناسهٔ تازه اصلاح می‌کند. جابه‌جایی ردیف‌ها شناسه را تغییر نمی‌دهد. ردیف بدون شعر وارد انتخاب تصادفی نمی‌شود؛ مجموعهٔ خالی پیش از درخواست خرید خطا می‌دهد و هزینه‌ای بابت آن ارسال نمی‌شود.

`Reading Seconds` حداقل زمان مطالعه پس از آشکارشدن حباب است (پیش‌فرض ۸ ثانیه). `Seconds Per Page` زمان نمایش هر صفحهٔ شعر است (پیش‌فرض ۴ ثانیه). فقط `Verse` با فونت وزیر اصلاح‌شده و `RTLTextMeshPro` داخل حباب نوشته می‌شود؛ عنوان، تعبیر، عنوان «تعبیر فال» و شمارهٔ غزل در پریفب و نمایش اجرا وجود ندارند. شعرهای طولانی با حالت Page در TMP صفحه‌بندی می‌شوند و عمر افکت برای خواندن همهٔ صفحات افزایش می‌یابد. تغییر Width/Height ریشه اندازه و فاصلهٔ اجزای افکت را متناسب تغییر می‌دهد.

`HafezFortuneView` هنگام برخورد، قاب `Presentation` را که شامل کتاب، برگه و حباب است با Canvas اندازه می‌کند و طی ۰٫۲۸ ثانیه از لبه‌های صفحه به داخل می‌برد؛ اولین فریم برخورد در محل گیرنده می‌ماند و جابه‌جایی ناگهانی ندارد. اجزا Raycast نمی‌گیرند و جلوی کلیک روی بازی را نمی‌بندند. Prefab را زیر Mask محدودکننده قرار ندهید.

## فونت وزیر و جای حروف فارسی

متن شعر به `Assets/_Assets/Fonts/Vazir-Fixed SDF.asset` و متریال داخلی همان فونت متصل است. نسخهٔ قبلی در جدول کرنینگ، XPlacement بعضی ترکیب‌های حروف را با واحد خام فونت ذخیره کرده بود؛ مثلاً برای «ر» و «ص» در «فرصت»، مقدار ‎−۱۷۸ به جای ‎−۷٫۸۲ در اندازهٔ ۹۰ ثبت شده بود. در نسخهٔ اصلاح‌شده، ۵۴۵ جابه‌جایی افقی با نسبت `PointSize / UnitsPerEM` تبدیل شده‌اند. شکل حروف، متریک‌ها، Atlas، اتصال حروف و جابه‌جایی قلم عوض نشده‌اند.

نسخهٔ اصلاح‌شده در پوشهٔ متعلق به پروژه ساخته شده و اصل وزیر و افزونه‌های TMP/RTLTMPro دست‌کاری نشده‌اند. چهار فونت پروژهٔ `Lalezar-Fixed SDF`، `Lalezar-Gold`، `Lalezar-Outline` و `Lalezar-Underlay SDF` نیز برای Fallback وزیر به همین نسخه متصل شده‌اند. `Get Font Features` خاموش است تا افزودن پویای حروف، مقادیر خراب را دوباره از موتور فونت نگیرد؛ دادهٔ پویای موجود هنگام Build پاک نمی‌شود. فونت همچنان Dynamic است تا حروف تازه به Atlas اضافه شوند.

آزمایش مستقل با `pwsh -NoProfile -File Tests/Throwable/CheckPersianFonts.ps1`، ترکیب «ر/ص»، تبدیل همهٔ جابه‌جایی‌ها، حفظ Atlas و متریک‌ها، شکل‌دهی واقعی «فرصت»، «درخت» و «آرامش»، اتصال متریال‌ها و ۲۰ ورودی یکتا را بررسی می‌کند. این آزمایش جای Preview واقعی Unity را نمی‌گیرد. بکاپ پیش از تغییر در `ArtBackups/HafezFortune/2026-12-22_192032_before-vazir-fix-and-20-fortunes` قرار دارد.

## نمونه‌ها و مرجع شعر

۲۰ فال با یک بیت و تعبیر کوتاه قابل ویرایش قرار داده شده‌اند. شش ورودی نخست و شناسه‌های قبلی حفظ شده‌اند؛ ورودی‌های ۷ تا ۲۰ اضافه شده‌اند. ابیات از حافظ هستند؛ تعبیرها متن نوشته‌شده برای بازی‌اند و نقل از گنجور یا تفسیر ادبی نیستند:

- [غزل ۲۵۵: یوسف گم‌گشته](https://ganjoor.net/hafez/ghazal/sh255/)
- [غزل ۱۷۹: رسید مژده](https://ganjoor.net/hafez/ghazal/sh179/)
- [غزل ۱۴۳: سال‌ها دل طلب جام جم](https://ganjoor.net/hafez/ghazal/sh143/)
- [غزل ۱۱۵: درخت دوستی](https://ganjoor.net/hafez/ghazal/sh115/)
- [غزل ۱۸۴: دوش دیدم که ملائک](https://ganjoor.net/hafez/ghazal/sh184/)
- [غزل ۱: الا یا ایها الساقی](https://ganjoor.net/hafez/ghazal/sh1/)
- [غزل ۲۳۲: بر سر آنم](https://ganjoor.net/hafez/ghazal/sh232/)
- [غزل ۱۳۰: سحر بلبل حکایت با صبا کرد](https://ganjoor.net/hafez/ghazal/sh130/)
- [غزل ۱۸۳: دوش وقت سحر](https://ganjoor.net/hafez/ghazal/sh183/)
- [غزل ۱۶۴: نفس باد صبا](https://ganjoor.net/hafez/ghazal/sh164/)
- [غزل ۲۳۳: دست از طلب ندارم](https://ganjoor.net/hafez/ghazal/sh233/)
- [غزل ۲۳۱: گفتم غم تو دارم](https://ganjoor.net/hafez/ghazal/sh231/)
- [غزل ۱۱: هرگز نمیرد آن‌که دلش زنده شد به عشق](https://ganjoor.net/hafez/ghazal/sh11/)
- [غزل ۵: آسایش دو گیتی](https://ganjoor.net/hafez/ghazal/sh5/)
- [غزل ۳۷: غلام همت آنم](https://ganjoor.net/hafez/ghazal/sh37/)
- [غزل ۱۵۴: راهی بزن](https://ganjoor.net/hafez/ghazal/sh154/)
- [غزل ۴۸۷: ای بی‌خبر بکوش](https://ganjoor.net/hafez/ghazal/sh487/)
- [غزل ۲۲۰: ما در درون سینه هوایی نهفته‌ایم](https://ganjoor.net/hafez/ghazal/sh220/)
- [غزل ۱۰۸: خسروا گوی فلک](https://ganjoor.net/hafez/ghazal/sh108/)
- [غزل ۴۷۰: آدمی در عالم خاکی](https://ganjoor.net/hafez/ghazal/sh470/)

## هماهنگی فال در شبکه

فرستنده برای هر درخواست تازه، یک کلید تصادفی از مجموعه انتخاب می‌کند. `ContentId` همراه درخواست پرداخت فرستاده می‌شود؛ سرور قالب کلید را کنترل می‌کند و همان کلید را در رسید پرداخت نگه می‌دارد. انتخاب تصادفی و محتوای شعر سمت کلاینت‌اند؛ سرور فهرست اشعار را نگه نمی‌دارد و عضویت کلید در کاتالوگ را بررسی نمی‌کند، چون اثر صرفاً نمایشی است.

تکرار درخواست پس از قطع ارتباط باید همان RequestId و ContentId را داشته باشد؛ هزینه دوباره کم نمی‌شود و فال عوض نمی‌شود. هر دریافت‌کننده کلید فال را از پاسخ `VerifyThrowable` سرور می‌گیرد. بستهٔ شبکه فقط شناسهٔ رسید را حمل می‌کند؛ امضای قبلی `Net_ThrowApprovedItem` تغییر نکرده است. بستهٔ تکراری نیز افکت را دوباره اجرا نمی‌کند.

مجموعهٔ فال‌ها با شناسه و متن یکسان باید در بیلد همهٔ بازیکن‌ها باشد. اگر یک نسخه کلید فال دریافتی را نداشته باشد، پیام به‌روزرسانی نشان می‌دهد و فال تصادفی دیگری انتخاب نمی‌کند. اضافه‌کردن یا تغییر شعر، انتشار کلاینت لازم دارد. کلاینتی که هنوز خود آیتم حافظ را ندارد، آن را نمایش نمی‌دهد؛ مسیر هفت هدیهٔ عمومی قدیمی حفظ شده است.

## تغییر و انتشار سرور

در این مرحله فقط [ServerUpdates/Entities/Manager/ThrowableManager/ThrowableManager.cs](../ServerUpdates/Entities/Manager/ThrowableManager/ThrowableManager.cs) تغییر سروری دارد:

```csharp
{ "HafezFortune", new int[] { 150, 0, 11, 3 } }
// Coin, Cash, PalaceItemId, RequiredLevel
```

این ردیف قیمت و شرط کتابخانه را تعیین می‌کند. ذخیره و بازگرداندن ContentId و جلوگیری از تغییر آن در درخواست تکراری هم در همین اسکریپت اضافه شده‌اند. کد با نحو C# 5 سازگار نگه داشته شده است.

با توجه به اینکه نسخهٔ قبلی پرتاب‌کردنی‌های قصر و متد `GachaInventory.GetThrowableUnlockItems` را قبلاً اعمال کرده‌اید، **فقط کد کامل Manager / ThrowableManager را در پنل تترا جایگزین و Apply/Compile کنید**. برای فال حافظ نیازی به جایگزینی دوبارهٔ GachaInventory نیست. سپس بیلد کلاینت جدید را منتشر کنید. تغییر schema، Entity جدید، فایل دیتابیس یا دادهٔ کاربران لازم نیست و تصاویر/Prefab روی سرور کپی نمی‌شوند.

رسیدهای قدیمی بدون ContentId برای آیتم‌های قبلی همچنان قابل تأیید و تکرارند. اگر اسکریپت زنده پس از آخرین نسخهٔ محلی تغییر مستقلی داشته، پیش از Apply اختلاف همان اسکریپت را تطبیق دهید.

## بررسی و محدودیت اجرا

`pwsh -NoProfile -File Tests/Throwable/Run.ps1` شامل ۲۰۸ بررسی با کد واقعی کلاینت/سرور و جایگزین‌های درون‌حافظه‌ای API تترا و Unity است. شروط لول/قیمت، پرداخت، سازگاری رسید قدیمی، ContentId نامعتبر، تغییر فال در تکرار درخواست، پاسخ گم‌شده، تأیید دریافت‌کننده، بستهٔ تکراری، انتخاب مجموعه، متن RTL، صفحه‌بندی، زمان مطالعه و جابه‌جایی قاب کنار لبه بررسی می‌شوند. ارجاع‌های دیتابیس و Prefab نیز بررسی شده‌اند. کل اسکریپت سرور با `/langversion:5` کامپایل شده است.

فایل‌های هنری جداگانه از نظر ارجاع داخلی، Anchor، تطابق منحنی‌های native/editor و ابعاد PNG بررسی شدند. اجرای تصویری در Play Mode یونیتی یا ارتباط با سرور زنده در این محیط انجام نشده است. در Unity، Idle و تریگر Hit را Preview کنید؛ سپس با دو کلاینت یک فال، کتابخانهٔ سطح ۲/۳، کسر یک‌بارهٔ ۱۵۰ سکه و یک متن بلند چندصفحه‌ای را بررسی کنید.

## اصلاح اسفند همراه این تحویل

دود نسبت به نسخهٔ قبل ۲۰٪ بزرگ‌تر و فاصلهٔ مسیرها ۴٪ بازتر شد. در آن تحویل، همان عکس `CheshmNakhori.png` و کامپوننت Image قبلی حفظ شدند؛ نوشته ۲۵٪ بزرگ‌تر و کمی پایین‌تر رفت. Keyframeهای Anchor در Idle و انیمیشن اصلی هماهنگ شدند. نسخهٔ پیش از تغییر در [ArtBackups/EsfandSmoke/2026-12-22_173126_before-larger-smoke-and-label](../ArtBackups/EsfandSmoke/2026-12-22_173126_before-larger-smoke-and-label/) با manifest و هش‌ها نگه داشته شده است. در تغییر جدید به درخواست مالک پروژه، نوشته از تصویر جدا شده و به متن قابل‌ویرایش روی همان طرح حباب تبدیل شده است؛ اندازهٔ حباب و کلیپ‌ها حفظ شده‌اند. [جزئیات متن چای و اسپند](TeaEsfand-EditableLabels-fa.md).

## پرامپت‌های تصاویر نسخهٔ اولیه

در نسخهٔ پیشین، اندازهٔ کتاب بسته و باز پس از بازبینی، نسبت به تحویل اولیه ۱٫۲ برابر شد؛ فونت‌ها نیز متناسب بزرگ شدند. نسخهٔ حبابی، اندازهٔ همان کتاب بسته را در پرواز حفظ می‌کند. Anchorهای کتاب و Keyframeهای Idle/بازشدن با این اندازه هماهنگ‌اند و ریشه همچنان ۲۰۰×۲۰۰ است. عکس «چشم نخوری» نیز نسبت به اصلاح قبلی، دوباره ۱٫۲۵ برابر شده است. نسخه‌های قبل از این تغییر در `ArtBackups/HafezFortune/2026-12-22_175033_before-book-size-1p2` و `ArtBackups/EsfandSmoke/2026-12-22_175033_before-label-size-1p25` نگه داشته شده‌اند.

تصاویر توسط ابزار imagegen با پس‌زمینهٔ شفاف ساخته شدند؛ پرامپت‌ها برای بازتولید نگه داشته شده‌اند.

### کتاب بسته

```text
Use case: stylized-concept. A single isolated CLOSED Persian poetry book gift sprite for a polished casual mobile card game, front three-quarter view with a very shallow angle, upright and centered. Match glossy richly shaded 3D collectible gift art: deep emerald green leather cover, tasteful embossed gold Persian arabesque and floral ornament, gold page edges, small ruby-red ribbon bookmark, soft bevel highlights. The closed book should look like a treasured classical poetry divan, no readable writing or lettering anywhere. Entire book visible with modest transparent padding, silhouette readable at 128px, no other objects, no pedestal, no external ground shadow, no scene, no watermark. Square canvas with true transparent alpha.
```

مسیر ذخیره: `Assets/DownloadedUI/Gifts/HafezFortune/HafezBookClosed_01.png`

### کتاب باز

```text
Use case: stylized-concept. A single isolated OPEN Persian poetry book gift sprite for a polished casual mobile card game. Deep emerald green leather cover and gilt edges, matching a precious classical poetry divan with fine restrained gold Persian arabesque decoration at page corners. Symmetrical wide open book, almost front-on with only a slight top-down angle, straight-on horizontal alignment, centered, broad ivory pages. BOTH pages must be entirely BLANK, clean, flat and bright with large rectangular interior spaces for adding dynamic Persian text in Unity. Only a narrow understated illuminated border at the outer edges; no writing, symbols, page numbers or musical notes in the text areas. Clear center binding and soft page curvature confined to the edges, easy readable blank interiors. Width about 1.65 times height. Entire book visible with modest transparent padding; no hands, desk, pedestal, external shadow, backdrop, watermark or other objects. True transparent alpha. Warm glossy softly shaded 3D collectible art.
```

مسیر ذخیره: `Assets/DownloadedUI/Gifts/HafezFortune/HafezBookOpen_01.png`

