# مسیر واحد کار سرور

از این پس تمام خروجی‌ها و ابزارهای سرور در همین پوشه HokmbazServer هستند.

- `Data/Setup.db`: دیتابیس اصلاح‌شده گاچا بر پایه بکاپ سالم کاربر؛ نسخه فعال نمونه.
- `GachaDevelopment/ServerScripts/GachaAdditive`: کد معتبر فعلی، تعریف انتیتی‌ها، ابزار نصب و اعتبارسنجی و بسته تحویل.
- `GachaDevelopment/Archive`: دیتابیس خراب قبل از تجمیع، فقط برای مقایسه.
- `GachaDevelopment/ServerScripts/GachaRuntime`: پیاده‌سازی قدیمی نامعتبر، فقط برای بررسی سابقه؛ نصب نشود.
- `GachaDevelopment/ServerScripts/GachaInventory` و `TrophyMigrationV2`: فایل‌های قدیمی منتقل‌شده بدون حذف محتوا.
- `GachaDevelopment/Design/gacha/tetra-entities`: ابزارها و مستندات اولیه ساخت انتیتی‌ها، منتقل‌شده از Design.
- `GachaDevelopment/LocalTest`: کپی محیط تست محلی و راهنمای پیش‌نیازهای Hub و MongoDB؛ هنوز اجرا نشده است.
- `GachaDevelopment/Editor`: ابزار جلوگیری از واردشدن DLLهای سرور به بیلد کلاینت Unity.

مسیرهای قبلی ServerScripts، LocalTest و Design/gacha/tetra-entities از ریشه پروژه منتقل شده‌اند و دیگر آنجا وجود ندارند. بکاپ اصلی G:\Tetra\Setup.db دست‌نخورده است. کد کلاینت Unity در مسیر اصلی Assets/_Scripts باقی می‌ماند.

اعتبارسنجی پس از انتقال: ۳۸۴ حالت مقایسه جایزه با بکاپ، ۲۱۲۴ بررسی رفتاری و کامپایل ۳۶۳ فایل کلاینت موفق بودند. هش Data/Setup.db با خروجی تأییدشده تطبیق داده شد.
