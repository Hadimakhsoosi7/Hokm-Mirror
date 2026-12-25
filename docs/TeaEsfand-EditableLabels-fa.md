# متن قابل‌ویرایش چای و اسپند

در پریفب چای، مسیر `Befarma/BefarmaText` متن «بفرما» و در پریفب اسپند، مسیر `Blessing/CheshmNakhoriText` متن «چشم نخوری» را نمایش می‌دهد. هر دو کامپوننت `RTLTextMeshPro` هستند؛ متن معمولی فارسی را در فیلد متن Inspector بنویسید. فونت و متریال هر دو به `Vazir-Fixed SDF` متصل‌اند؛ شکل‌دهی فارسی، وسط‌چین، حالت تک‌خطی و Auto Size فعال‌اند. رنگ قهوه‌ای و حالت Bold با زمینهٔ کرم هماهنگ شده‌اند.

متن فرزند همان آبجکت متحرک قبلی است و از Scale و CanvasGroup حباب تبعیت می‌کند؛ کلیپ‌های Idle و اصلی تغییر نکرده‌اند. Anchorهای متن به داخل حباب متصل‌اند و Offset صفر است تا با تغییر ابعاد پریفب هماهنگ بماند. حداکثر اندازهٔ فونت چای ۴۶ و اسپند ۳۶ است؛ Auto Size تا ۱۸ می‌تواند کوچک کند. مقیاس فعلی حباب‌ها حفظ شده است.

پس‌زمینهٔ بدون نوشته با ابزار داخلی `image_gen` از تصویر چای ویرایش شد؛ حاشیهٔ طلایی، فرم حباب، دنبالهٔ پایین و شفافیت حفظ شده‌اند. هر دو پریفب اکنون دقیقاً از یک Sprite مشترک استفاده می‌کنند:

- [GoldSpeechBubble_01.png](../Assets/DownloadedUI/Gifts/Shared/GoldSpeechBubble_01.png): پس‌زمینهٔ مشترک، ۱۷۷۴×۸۸۷؛ همان فایل قبلی چای بدون تغییر پیکسل‌ها با حفظ GUID به پوشهٔ `Shared` منتقل شده است. در حباب اسپند `Preserve Aspect` خاموش است تا تصویر مشترک تمام Rect عریض قبلی را بپوشاند؛ ابعاد حباب، متن و Anchorها تغییر نکرده‌اند.

فایل جداگانهٔ حباب خالی اسپند و متادیتای آن پس از بررسی نبود ارجاع دیگر، از Assets حذف شدند؛ نسخهٔ قبلی در [بکاپ پیش از مشترک‌سازی](../ArtBackups/TeaEsfandLabels/2026-12-24_181631_before-shared-bubble/) حفظ شده است. کلیپ‌ها، متن‌ها و اندازهٔ فعلی هر دو پریفب حفظ شده‌اند.

تصاویر اصلی حاوی نوشته برای برگشت حفظ شده‌اند. پریفب‌ها اکنون تصویر خالی و متن مستقل را مصرف می‌کنند. دیتابیس، قیمت، صدا، منطق پرتاب و سرور تغییری ندارند.

بکاپ کامل پریفب‌ها، تصاویر، کلیپ‌ها، کنترلرها و متادیتا پیش از تغییر، با manifest و هش‌ها در [نسخهٔ قبل](../ArtBackups/TeaEsfandLabels/2026-12-24_180735_before-editable-labels/) است. اتصال‌های داخلی، تفاوت محدود با بکاپ، ارجاع فونت و متریال، وجود تمام گلیف‌ها، وراثت حرکت/شفافیت و شکل‌دهی متن با کد واقعی RTLTMPro بررسی شدند. آزمون موجود `Tests/Throwable/CheckPersianFonts.ps1` نیز پاس شد. Preview و Play Mode یونیتی در این محیط اجرا نشده‌اند.

## پرامپت‌های نهایی تصویر

چای، ابزار داخلی `image_gen`، مرجع `Assets/DownloadedUI/Gifts/Tea/Befarma.png`، خروجی اصلی `C:/Users/10/.codex/generated_images/01a298e7-9681-7c42-90d5-0da4b7c53666/exec-a60d90e7-2b15-47b5-9a4c-255d5a02e35b.png`:

```text
Use case: precise-object-edit. Edit target: the attached existing Unity UI tea speech bubble sprite. Remove ONLY the brown Persian lettering from inside this bubble, filling the removed text with a seamless continuation of the existing ivory/cream softly shaded interior. The resulting bubble must be completely blank, with NO letters, NO symbols, NO text. Preserve the SAME original silhouette, wide aspect ratio, exact gold rim shape/thickness, shiny gold highlights, rounded corners, small bottom-centered downward pointing tail, off-white interior shading, transparent surrounding pixels, orientation, and composition. This is a minimal text-removal restoration of the existing asset, not a redesign. Output a single isolated blank speech bubble on genuinely transparent background. No additional objects, watermark, or shadows outside existing silhouette.
```

اسپند، نسخهٔ اولیهٔ جداگانه که اکنون در پریفب استفاده نمی‌شود و در بکاپ نگه داشته شده است؛ ابزار داخلی `image_gen`، مرجع `Assets/DownloadedUI/Gifts/EsfandSmoke/CheshmNakhori.png`، خروجی اصلی `C:/Users/10/.codex/generated_images/01a298e7-9681-7c42-90d5-0da4b7c53666/exec-e47ede75-16af-4fa0-8967-b8050e80f2a6.png`:

```text
Use case: precise-object-edit. Edit target: the attached existing Unity UI Esfand blessing speech bubble sprite. Remove ONLY all dark brown Persian lettering from the bubble's interior and fill the removed lettering with a seamless continuation of its existing warm ivory/cream interior, preserving the soft lighting. Absolutely NO text, glyphs, symbols or marks left inside. Preserve the SAME original very wide aspect ratio and shape, glossy thin gold rim, rounded capsule corners, small bottom-centered downward pointing tail, existing cream shading, transparent surroundings, exact layout, and orientation. This is minimal text removal, not redesign. Output just the original-style blank gold and cream speech bubble on a truly transparent background. No added objects, decorations or watermark.
```
