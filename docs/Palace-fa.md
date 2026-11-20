# سیستم چیدمان قصر

- کد: `Assets/_Scripts/Palace/`
- دارایی‌ها، کانفیگ و Prefab: `Assets/_Assets/Palace/`

## راه‌اندازی
منوی `Tools > Palace > Setup Test Scene` را بزنید. این منو آیتم‌های نمونه، `PalaceConfig`، `PalaceRoot.prefab` و صحنه Test را می‌سازد.

## بردن به سین دیگر
`PalaceRoot.prefab` را زیر یک Canvas بکشید. صحنه باید EventSystem داشته باشد و Canvas بهتر است Scale With Screen Size با مرجع 1080×1920 باشد.

## آیتم جدید
از `Tools > Palace > Item Creator` این‌ها را تنظیم کنید: اسپرایت، اندازه گرید، فرش بودن و انیمیشن (Flipbook یا Animator).
- کلیپ‌های Animator باید `Image.sprite` را روی آبجکت `Visual` انیمیت کنند.
- اگر چینش پیش‌فرض را تغییر دادید، `Tools > Palace > Clear Saved Data` را بزنید تا ذخیره‌ی قبلی پاک شود.

## اتصال‌های بعدی
- کار تپ روی وسیله: `PalaceController.ItemTapped`
- ذخیره روی سرور: یک `IPalaceStorage` بسازید و پیش از لود صحنه در `PalaceController.StorageOverride` بگذارید.
- تنظیمات صدا و ویبره بازی: `PalaceFeedback.SoundEnabled` و `PalaceHaptics.Enabled`

## صندوق و ارتقای آیتم (Menu)
- کد: `Assets/_Scripts/Gacha/` — `MenuChestFlow` (پنل `ChestInfoAndOpenPanel`)، `PalaceInventoryView` (روی `CosmeticsPanel`)، `ItemUpgradePanel` (روی `ItemInfoAndUpgradePanel`)، `ItemUpgradeEffect` (پریفب `ItemUpgradeEffect`).
- ساخت/وصل همه‌ی آیتم‌های قصر: `Tools > Palace > Create All Palace Items` (لیست در `Gacha/Editor/PalaceItemsSetup.cs`، شماره‌ها = `ItemNames` سرور).
- آیتم جدید قصر: روی پریفبش `PalaceUpgradeItem` بگذارید، `itemId` سرور، `itemImage`، `upgradeBadge` (= `Upgrade_BTN`) و `icon` (آیکون کارت در صندوق و پنل ارتقا) را ست کنید.
- `Upgrade_BTN` فقط وقتی دیده می‌شود که کارت کافی برای ارتقا باشد.
- بعد از تغییر پنل‌ها: `Tools > Gacha > Setup Menu Scene` (نام‌گذاری + وصل کردن رفرنس‌ها؛ چندبار زدن مشکلی ندارد).
- تست در Play Mode: `Tools > Hokmbaz > Gacha Chest Test` (روی سرور: `TestChestEnabled = true` و Account ID تست در `TestChestAccountIds`).

## تنظیم حس بازی
در `PalaceConfig` این‌ها قابل تغییرند: زمان Hold، حساسیت جابجایی، ارتفاع و مقیاس بلند شدن، لرزش خطا و آستانه Alpha Picking.
