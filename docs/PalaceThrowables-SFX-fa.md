# پیشنهاد SFX برای پرتاب‌کردنی‌های قصر

تاریخ بررسی لینک‌ها و مشخصات: ۲۱ دسامبر ۲۰۲۶.

انتخاب پیشنهادی برای این مجموعه، استفاده از فایل‌های آمادهٔ کوتاه و یکدست کردن بلندی صدا در مرحلهٔ آماده‌سازی است. برای ظرف، پارچه، سکه و غرش، منبع آماده انتخاب مناسبی است؛ برای شوخی کاکتوس و حس محافظت اسپند نیز افکت‌های کارتونی و جادویی آماده پیشنهاد شده‌اند.

این فهرست بر اساس توضیحات، مدت و مجوز ثبت‌شدهٔ منابع انتخاب شده است. امکان شنیدن صداها در محیط بررسی فراهم نبود؛ انتخاب شنیداری و تست بلندی صدا داخل بازی انجام نشده است. فایل صوتی جدیدی دانلود، تولید یا به دیتابیس متصل نشده است.

## ساختار فعلی پروژه

- صداهای قدیمی در `Assets/_Assets/Audio/Gifts/` قرار دارند و MP3 هستند؛ از جمله `Cola_SFX.mp3`، `EggCrack_SFX.mp3`، `Hammer_SFX.mp3` و `FlowerSFX.mp3`.
- هر آیتم در `Assets/_Scripts/Throwable/ThrowableDatabase.asset` یک فیلد `hitSound` دارد. اتصال صدا در این دیتابیس است.
- `ThrowableAnimator.HitTarget` تریگر `Hit` را اجرا می‌کند و صدا را یک‌بار با `HokmAudioManager.PlayCustomSound` پخش می‌کند. فیلد `hitSoundDelay` در دیتابیس تأخیر صدا از شروع `Hit` را بر حسب ثانیه تعیین می‌کند؛ پیش‌فرض صفر است. [راهنمای اتصال و تنظیمات](PalaceThrowables-Integration-fa.md).
- برای آیتم‌های جدید نیز یک کلیپ نهایی برای هر آیتم در همان پوشهٔ Audio/Gifts مناسب است. ساعت در منبع WAV است و می‌تواند با همین پسوند نگهداری شود.

## لینک‌های انتخاب اولیه

مدت‌ها مطابق نمایش منبع و تقریبی‌اند؛ زمان دقیق فایل پس از دریافت باید بررسی شود.

| آیتم | نام پیشنهادی فایل | منبع و لینک مستقیم صفحه | مدت منبع | کاربرد پیشنهادی |
| --- | --- | --- | --- | --- |
| چای | `Tea_SFX.mp3` | [TeaCup Clink - SFX — UISoundBay](https://pixabay.com/sound-effects/film-special-effects-teacup-clink-sfx-156224/) | حدود ۱ ثانیه | کلینک استکان و نعلبکی هنگام نشستن روی میز |
| باران سکه | `GoldRain_SFX.mp3` | [Coins Drop 1 — u_xg7ssi08yr](https://pixabay.com/sound-effects/film-special-effects-coins-drop-1-404409/) | حدود ۲ ثانیه | صدای افتادن و به هم خوردن سکه‌ها |
| گرامافون / نت‌ها | `Gramophone_SFX.mp3` | [1920s Style Cartoon Motif](https://pixabay.com/sound-effects/musical-080214-1920s-style-cartoon-motif-40399/) | حدود ۲ ثانیه | موتیف موسیقی کوتاه با حال‌وهوای کارتونی قدیمی؛ گزینهٔ اصلی برای درخواست ۲–۳ ثانیه‌ای |
| کاکتوس | `Cactus_SFX.mp3` | [Cartoon Spring Boing — Universfield](https://pixabay.com/sound-effects/film-special-effects-cartoon-spring-boing-140378/) | حدود ۲ ثانیه | تأکید بامزه روی برخورد و عقب‌جهش کاکتوس |
| ساعت | `AlarmClock_SFX.wav` | [old alarm clock ringing — tuberatanka](https://freesound.org/people/tuberatanka/sounds/102435/) | ۳٫۱۴۴ ثانیه | زنگ ساعت مکانیکی قدیمی، متناسب با ساعت دو زنگ |
| کوسن | `VelvetCushion_SFX.mp3` | [Big Pillow Hit — saturdaysoundguy / Freesound Community](https://pixabay.com/sound-effects/film-special-effects-big-pillow-hit-101877/) | حدود ۱ ثانیه | برخورد نرم کوسن |
| اسپند | `EsfandSmoke_SFX.mp3` | [Magic Twinkle — Universfield](https://pixabay.com/sound-effects/film-special-effects-magic-twinkle-244951/) | حدود ۲–۳ ثانیه | نشانهٔ صوتی جادویی برای حس «چشم نخوری»؛ با بلندی کم پیشنهاد می‌شود |
| شیر طلایی | `GoldenLion_SFX.mp3` | [Cartoon Lion Roar — DRAGON-STUDIO](https://pixabay.com/sound-effects/film-special-effects-cartoon-lion-roar-487672/) | حدود ۲ ثانیه | غرش کارتونی هماهنگ با حالت چهرهٔ شیر |
| فرش قرمز | `RedCarpet_SFX.mp3` | [Whoosh (Clothing Drag) — JonasTisell / Freesound Community](https://pixabay.com/sound-effects/film-special-effects-whoosh-clothing-drag-42291/) | حدود ۱ ثانیه | حرکت و کشیده شدن پارچه هنگام پهن شدن فرش |

## مجوزها

منابع Pixabay در صفحهٔ خود استفاده تحت Pixabay Content License را اعلام کرده‌اند. این مجوز استفادهٔ رایگان، ویرایش و عدم الزام به ذکر نام سازنده را با رعایت محدودیت‌های مجوز مجاز می‌داند. [خلاصهٔ رسمی مجوز](https://pixabay.com/service/license-summary/).

فایل ساعت در صفحهٔ اصلی Freesound با CC0 منتشر شده و استفادهٔ تجاری و ویرایش آن مجاز اعلام شده است. دریافت فایل از Freesound نیاز به ورود به حساب دارد. هنگام دریافت، صفحه و مجوز همان فایل همراه پروژه ثبت شود.

## زمان‌بندی پیشنهادی نسبت به Hit

چون ساختار فعلی صدا را از لحظهٔ Hit پخش می‌کند، تأخیر لازم می‌تواند به‌صورت سکوت در ابتدای فایل نهایی قرار بگیرد. زمان‌های زیر از انیمیشن‌های موجود گرفته شده‌اند و زمان برشِ تأییدشدهٔ فایل‌های صوتی نیستند:

- چای: کلینک حدود ۰٫۲ تا ۰٫۲۷ ثانیه بعد از Hit.
- سکه: نخستین برخورد حدود ۰٫۵ ثانیه بعد از Hit؛ بخش برخورد سکه‌ها از آن زمان شروع شود.
- گرامافون: موسیقی از ابتدای ظاهر شدن نت‌ها، حدود ۰٫۱ ثانیه بعد از Hit.
- کاکتوس: ضربهٔ اصلی حدود ۰٫۱۴ ثانیه بعد از Hit.
- ساعت: شروع زنگ در ابتدای لرزش، حدود ۰ تا ۰٫۱۵ ثانیه بعد از Hit.
- کوسن: ضربه حدود ۰٫۱۲ ثانیه بعد از Hit.
- اسپند: افکت ملایم هم‌زمان با شکل گرفتن دود و ظاهر شدن حباب، حدود ۰٫۵ ثانیه بعد از Hit.
- شیر: شروع غرش حدود ۰٫۴۵ تا ۰٫۵ ثانیه بعد از Hit، هم‌زمان با باز شدن دهان.
- فرش: شروع خش‌خش حدود ۰٫۱۶ ثانیه بعد از Hit، هم‌زمان با آغاز باز شدن لوله.

برای نسخهٔ نهایی، بلندی ادراکی صداها با SFXهای قدیمی سنجیده شود و اگر نیاز بود انتهای برش با Fade کوتاه بسته شود.
