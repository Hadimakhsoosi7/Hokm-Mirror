# تصاویر و انیمیشن فال حبابی حافظ

نسخهٔ جدید از همان مسیر `Assets/DownloadedUI/Gifts/HafezFortune/`، شناسهٔ آیتم، مجموعهٔ ۲۰ فال و کنترلر Idle/Hit استفاده می‌کند. جایگزینی سرور برای این بازطراحی لازم نیست.

## خروجی‌ها

| فایل پروژه | اندازهٔ PNG | کاربرد |
| --- | --- | --- |
| `Assets/DownloadedUI/Gifts/HafezFortune/HafezBookClosed_01.png` | ۱۲۵۶×۱۲۵۶ | جلد کتاب با نوشتهٔ «حافظ»؛ جایگزین تصویر قبلی با حفظ GUID و تنظیمات Import |
| `Assets/DownloadedUI/Gifts/HafezFortune/FortuneSlip_01.png` | ۱۰۶۴×۱۴۸۰ | برگهٔ کاغذی که از کتاب بیرون می‌آید |
| `Assets/DownloadedUI/Gifts/HafezFortune/FortuneBubble_01.png` | ۱۹۴۴×۸۱۲ | حباب کاغذی با حاشیهٔ طلایی و مرکز خالی برای شعر |

هر سه PNG با ابزار داخلی **imagegen** ساخته شده‌اند و آلفای واقعی دارند. برای مضرب ۴ شدن ابعاد، تنها حاشیهٔ شفاف کوچک اضافه شده است؛ پیکسل‌های خروجی تولیدشده تغییر نکرده‌اند. متن شعر یک کامپوننت RTL/TMP جدا در Unity است و در تصویر حباب نوشته نشده است.

## حرکت و نمایش

- Idle کتاب، حلقهٔ ۰٫۶ ثانیه‌ای شناوری و تپش ملایم را حفظ می‌کند. اندازهٔ کتاب هنگام پرواز همان ۲۲۸×۲۶۴ واحد قبلی است.
- پس از Hit، کتاب واکنش فشردگی و چرخش کوتاه دارد؛ برگه از پشت جلد بالا می‌آید، تاب می‌خورد و بزرگ می‌شود.
- حباب با یک تپش نرم ظاهر می‌شود و برگه در آن محو می‌شود. در ثانیهٔ ۱، شعر کامل دیده می‌شود؛ کلیپ اصلی در ۱٫۴ ثانیه به حالت ثابت می‌رسد.
- فقط شعر نمایش داده می‌شود. کامپوننت‌های عنوان فال، تعبیر، تیتر تعبیر و شمارهٔ غزل در پریفب وجود ندارند. داده‌های قبلی Title و Interpretation در مجموعه حفظ شده‌اند.
- کتاب در اندازهٔ کوچک‌تر زیر حباب می‌ماند. قاب شامل همهٔ اجزا نزدیک لبه‌های Canvas طی ۰٫۲۸ ثانیه به داخل حرکت می‌کند.
- زمان مطالعه و صفحه‌بندی شعر همچنان از مجموعهٔ فال تنظیم می‌شوند. انتخاب تصادفی و هماهنگی فال بین کلاینت‌ها تغییر نکرده است.
- ۲۰۸ بررسی کد، بررسی فونت و مجموعه، ارجاع‌های پریفب و تطابق ۲۸ منحنی native/editor در هر کلیپ گذشتند. اولین و آخرین فریم Idle با اولین فریم Hit برابرند. این بررسی‌ها جای Play Mode واقعی Unity را نمی‌گیرند.

بکاپ نسخهٔ قبلی: `ArtBackups/HafezFortune/2026-12-24_124700_before-bubble-fortune-reveal/`؛ شامل پریفب، کلیپ‌ها، کنترلر، جلد، متادیتا، مجموعه و کد نمایش، همراه manifest و هش‌ها.

## پرامپت جلد

```text
Use case: text-localization. Edit target: the referenced transparent emerald-green Persian book game sprite. Preserve the same upright closed book silhouette, angle, leather, golden spine, gold page edges, red ribbon, transparent alpha and ornamental gold floral border. Make one precise change on the front cover: add the exact Persian word "حافظ" in large, beautifully legible gold Persian calligraphy, properly connected right-to-left (letters ح ا ف ظ), centered on a clean dark emerald medallion. Simplify the central flower ornament only where needed to make space for the title; preserve the surrounding border and overall book identity. The title must be readable at small mobile-game icon scale. No other words, no English, no added objects, no backdrop, no cast shadow outside the silhouette. Deliver a single isolated sprite with transparent background.
```

ورودی ویرایش: تصویر قبلی `HafezBookClosed_01.png` در پروژه.

## پرامپت حباب

```text
Use case: stylized-concept. A single isolated speech-bubble sprite for a polished Persian palace mobile game. Wide horizontal rounded rectangle, approximately 2.4:1 width-to-height including a small downward-pointing centered speech tail. Warm ivory parchment surface with extremely subtle paper grain, soft cream highlights, thin embossed gold double outline, very restrained small Persian floral flourishes confined to the corners. The central 80 percent must be plain, bright, spacious, blank and highly readable, with no ornament behind future dark Persian poetry text. Front-facing, flat symmetrical UI shape, clean silhouette, delicate soft edge shadow only. Match an emerald-and-gold ornamental Persian book, but do not draw any book. Completely blank: no text, no writing, no symbols, no watermarks, no characters. Tight transparent margins, actual transparent background, one sprite only. Render landscape, long edge about 1024 pixels, with alpha.
```

## پرامپت برگه

```text
Use case: stylized-concept. A single isolated small fortune-paper sprite for a polished Persian palace mobile game. A loose warm-ivory rectangular parchment sheet seen almost front-on, slight graceful curl at its upper-right edge and gently rolled lower-left corner, a fine embossed gold border and one tiny emerald-and-gold floral corner accent. Portrait paper proportion about 0.72 width to 1 height. Large blank center with very faint parchment texture. This sheet will fly out of a green-and-gold Hafez poetry book and transform into a speech bubble. No text, no letters, no pseudo-writing, no book, no hands, no seals, no objects, no scene, no hard external shadow. Clean painterly high-end mobile game sprite with transparent background and tight margins.
```

