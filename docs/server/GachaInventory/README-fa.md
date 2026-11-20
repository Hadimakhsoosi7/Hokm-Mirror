# اصلاحیه سرور: Manager > GachaInventory

پایه: همان کد ۲۸۶ خطی فعلی سرور (`GachaAdditive/EntityCode.cs.txt`). فقط دو تغییر:

1. **حذف ذخیره‌سازی قدیمی:** دیگر از `ServerFlexData/Gacha` (سیستم قدیمی GachaRuntime) چیزی خوانده نمی‌شود. تنها محل ذخیره `ServerFlexData/GachaSafe` است.
2. **قفل نشدن گاچا بعد از تغییر تنظیمات:** اگر `MaxLevel` یا `Start_level` آیتمی، یا `ChestSlots` تغییر کند، داده‌ی بازیکن هنگام خواندن به محدوده‌ی جدید برگردانده می‌شود (مثلاً سطح ۷ با سقف ۶ ← سطح ۶) و دیگر خطای `InvalidState` نمی‌آید.

3. **فقط برای حساب‌های مجاز:** تا وقتی برای همه باز نشده، فقط حساب‌های `GachaAccountIds` به گاچا دسترسی دارند. بقیه خطای `GachaLocked` می‌گیرند، صندوق بعد از بازی برایشان ثبت نمی‌شود و کلاینت اسلات‌های صندوق را مخفی می‌کند.

با DLLهای واقعی تترا کامپایل شده است؛ روی سرور زنده تست نشده.

## Propertyهای جدید در `Manager > GachaInventory`
| نام | نوع | مقدار |
|---|---|---|
| `GachaOpenToAll` | Bool | `false` = فقط حساب‌های مجاز، `true` = باز برای همه |
| `GachaAccountIds` | String | Account IDهای مجاز، با کاما جدا |

اگر این دو Property ساخته نشوند، گاچا برای **همه** بسته است (حتی خودت).

## نصب
1. در پنل: `Manager > GachaInventory` ← CODE را با کل محتوای `EntityCode.cs.txt` همین پوشه جایگزین کنید و ذخیره کنید.
2. دو Property جدید بالا را بسازید (`GachaOpenToAll = false`، `GachaAccountIds` = Account ID خودتان). `TestChestEnabled` و `TestChestAccountIds` مثل قبل می‌مانند.
3. سرور را مثل همیشه ری‌استارت کنید.

## تمیزکاری اختیاری
بخش `Gacha` در ServerFlexData بازیکنان (`InventoryJson`، `JournalJson`، `PendingMatchesJson`، `LeaderboardBaselines`) باقی‌مانده‌ی سیستم قدیمی است و هیچ کدی دیگر آن را نمی‌خواند. پاک کردنش ضرری ندارد.

---

# به‌روزرسانی لیست آیتم‌های قصر (۱۴ آیتم)

لیست آیتم‌ها در کد سرور ثابت است (`ItemNames` خط ۷ در `EntityCode.cs.txt`؛ شماره‌ی هر اسم = `ItemId`). بقیه‌ی چیزها (نایابی، سقف سطح، اسم فارسی، تروفی باز شدن) فقط در پنل است و برای تغییرشان کد لازم نیست.

| ItemId | اسم Entity در پنل (`GachaItem`) | قبلاً | Title | Type (نایابی) |
|---|---|---|---|---|
| 1 | `Table` | — | میز | Common |
| 2 | `Room` | — | اتاق | Common (`MaxLevel = 6`) |
| 3 | `Carpet` | — | فرش | Common |
| 4 | `Plant` | جدید (قبلاً `Vase`) | گیاه | Common |
| 5 | `Vase` | قبلاً `Lamp` | گلدان | Common |
| 6 | `Throne` | جدید (جای `Sofa`) | تخت پادشاهی | Legendary |
| 7 | `DecorativeChest` | — | صندوقچه | Rare |
| 8 | `Lion` | — | شیر | Epic |
| 9 | `Gramophone` | جدید (جای `Santur`) | گرامافون | Rare |
| 10 | `Clock` | جدید (جای `Simorgh`) | ساعت | Rare |
| 11 | `BookShelf` | جدید | کتابخانه | Common |
| 12 | `Brazier` | جدید | آتشدان | Epic |
| 13 | `Chairs` | جدید | صندلی‌های میز | Common |
| 14 | `TeaCart` | جدید | چرخ چایی | Rare |

## مراحل در پنل (به همین ترتیب)
(اسم Entity در پنل قابل تغییر نیست، پس Entityهای با اسم جدید ساخته می‌شوند.)
1. Entity موجود `Vase` ← فقط `ItemId = 5` و Title = `گلدان`، Type = `Common`.
2. Entityهای جدید `GachaItem` بساز (Duplicate یکی از آیتم‌ها) با همان Propertyها (`ItemId`، `Title`، `Type`، `MaxLevel`، `UnlockTrophies`، `InitialOwned`) و مقادیر جدول بالا:
   `Plant` (۴)، `Throne` (۶)، `Gramophone` (۹)، `Clock` (۱۰)، `BookShelf` (۱۱)، `Brazier` (۱۲)، `Chairs` (۱۳)، `TeaCart` (۱۴).
3. `Lamp`، `Sofa`، `Santur`، `Simorgh` دیگر استفاده نمی‌شوند؛ بعد از مرحله‌ی ۵ می‌توانی پاکشان کنی یا بمانند.
4. `Room` ← `MaxLevel = 6`. بقیه: `MaxLevel` نباید از تعداد عکس‌های سطح آن آیتم بیشتر باشد (فرش ۱۲ عکس دارد، بیشتر بقیه ۱۵).
5. ارجاع‌ها را چک کن (مهم: Entityهای قدیمی هنوز ItemId قدیمی دارند):
   - `GachaMonthly > LegendaryBonus` ← Property `Item` باید به یک آیتم Legendary اشاره کند (احتمالاً قبلاً `Simorgh` بود) ← `Throne`.
   - `GachaRoad`ها ← در `UnlockItems` هر `GachaItem>Lamp|Sofa|Santur|Simorgh|Vase` را با اسم جدید عوض کن.
6. در `Manager > GachaInventory` فقط خط ۷ (`ItemNames`) را با خط ۷ فایل `EntityCode.cs.txt` جایگزین کن و سرور را ری‌استارت کن.

⚠️ مرحله‌ی ۶ را فقط بعد از ۱ تا ۵ انجام بده؛ اگر کد قبل از ساخت Entityها برود، گاچا خطای `MissingItemConfig` می‌دهد.
ℹ️ چون شماره‌های ۵، ۶، ۹، ۱۰ دوباره استفاده شده‌اند، حساب‌های تستی که قبلاً مثلاً چراغ داشتند حالا گلدان دارند (سطح خودکار در بازه‌ی جدید قرار می‌گیرد).

## تغییرات بعدی (فقط پنل، بدون کد)
- عوض کردن نایابی: Property `Type` آن آیتم. سطح بازیکن‌ها خودکار در بازه‌ی جدید قرار می‌گیرد.
- سقف سطح / اسم / تروفی / شروع با آیتم: `MaxLevel` / `Title` / `UnlockTrophies` / `InitialOwned`.
- آیتم کاملاً جدید: اسم را آخر آرایه‌ی `ItemNames` اضافه کن + Entity با ItemId بعدی + پریفب کلاینت (`Tools > Palace > Create All Palace Items` بعد از اضافه کردن به لیست `Items` در `PalaceItemsSetup.cs`). هیچ‌وقت ترتیب آرایه را عوض نکن.
