# آفر ویژه نسخه جدید: تنظیمات از Properties

این راهنما جایگزین ساختار قبلی `Images`/`Offers` JSON است. آن دو Property در نسخه جدید دیگر خوانده نمی‌شوند.
Entity قدیمی `Manager / SpecialOffer` را دست نزنید؛ خروجی Legacy همچنان همان رفتار قبلی را دارد.

## ۱. Entity اصلی

Name: `SpecialOffersV2` — Group: `Manager` — Private: خاموش

| Property | Type | مقدار نمونه |
|---|---|---|
| `IsPanelActive` | Bool | `true` |
| `OfferEntities` | String | `StarterOffer,CoinsOffer` |

`OfferEntities` فقط نام Entityهای آفر است، نه JSON. با کاما، سمی‌کالن یا سطر جدید جدا کنید.
برای شروع با یک آفر، فقط `StarterOffer` بنویسید. حداکثر ۳۲ آفر پشتیبانی می‌شود.
در اولویت یکسان، ترتیب این فهرست تعیین‌کننده است.

## ۲. Entity هر آفر

Name: `StarterOffer` — Group: `SpecialOffersV2` — Private: خاموش

| Property | Type | مقدار نمونه | کاربرد |
|---|---|---|---|
| `IsPanelActive` | Bool | `true` | روشن/خاموش کردن همین آفر |
| `OfferId` | String | `offer_007` | شناسه خرید ثابت؛ اگر همان آفر قبلی است، همین شناسه را حفظ کنید |
| `SKU` | String | `bundle2` | محصول واقعی فروشگاه |
| `Image` | String | `https://abrehamrahi.ir/o/public/tBCpD7lo/` | لینک تصویر همین آفر |
| `btnText` | **LString** | متن چندزبانه پایین | همان نوع قبلی؛ به String تبدیل نشود |
| `RewardCoins` | Int | `10000` | متادیتا مثل مدل قبلی؛ مقدار واقعی پرداخت از سرور محصول می‌آید |
| `RewardCash` | Int | `20` | متادیتا مثل مدل قبلی |
| `IsOneTimePurchase` | Bool | `true` | بعد از خرید، این OfferId در دوره‌های بعد هم مخفی می‌شود |
| `Priority` | Int | `100` | عدد بزرگ‌تر زودتر نمایش داده می‌شود |
| `ScheduleMode` | String | `Cycle` | `Cycle` یا `Fixed` |
| `StartTime` | String | `2026-10-24T00:00:00Z` | شروع برنامه با منطقه زمانی صریح |
| `EndTime` | String | خالی | سقف نهایی تکرارها؛ در Fixed اجباری |
| `ActiveHours` | Int | `48` | مدت فعال در Cycle |
| `InactiveHours` | Int | `48` | مدت غیرفعال در Cycle |
| `RepeatCount` | Int | `0` | صفر: نامحدود؛ یک: یک دوره فعال؛ دو: دو دوره فعال |

### مقدار btnText با Type=LString

```json
{
  "Fa": "29000 تومان",
  "En": "",
  "Ar": "",
  "Ru": "",
  "De": "",
  "Fr": "",
  "Es": ""
}
```

تمام کلیدهای ترجمه حفظ می‌شوند. متن طبق `TetraServer.language` و مکانیزم LString تترا خوانده می‌شود؛
اگر ترجمه منتخب و fallback خود تترا خالی باشد، فارسی نمایش داده می‌شود.
متن قیمت باید با قیمت همان SKU هماهنگ باشد؛ این متن قیمت پرداخت را تغییر نمی‌دهد.

## ۳. اضافه کردن آفر دیگر

Entity `StarterOffer` را Duplicate کنید، Name را مثلاً `CoinsOffer` بگذارید و Group را `SpecialOffersV2` نگه دارید.
`OfferId` را برای آفر واقعاً جدید یکتا انتخاب کنید؛ SKU، Image، btnText و زمان‌بندی را از همان Properties تغییر دهید.
نام `CoinsOffer` را به Property `OfferEntities` در Entity اصلی اضافه کنید.
تغییر روزمره زمان‌بندی، قیمت نمایشی، عکس یا پاداش هیچ JSON جدیدی لازم ندارد؛ فقط ویرایش معمول LString متن‌ها باقی می‌ماند.

## نمونه زمان‌بندی

- دو روز روشن / دو روز خاموش: `ScheduleMode=Cycle`، `ActiveHours=48`، `InactiveHours=48`، `RepeatCount=0`، EndTime خالی.
- تاریخ ثابت: `ScheduleMode=Fixed`، StartTime و EndTime مشخص؛ سه فیلد مدت/تکرار در این حالت نادیده گرفته می‌شوند.
- چرخش A و B: هر دو ۴۸ ساعت روشن / ۴۸ ساعت خاموش؛ StartTime آفر B را ۴۸ ساعت بعد از A بگذارید.
- زمان‌ها UTC با Z یا دارای offset صریح مانند `2026-10-24T03:30:00+03:30` باشند. ساعت دستگاه مبنای چرخه نیست.

## رفتار نمایش و خرید

- هر ورود به منو: نمایش آفر فعال، دارای SKU موجود و خریداری‌نشده، با بالاترین Priority.
- بستن دستی پنل در همان حضور در منو حفظ می‌شود؛ ورود بعدی دوباره نمایش می‌دهد.
- در منو، Properties هر ۳۰ ثانیه بررسی می‌شوند؛ فعال شدن بازه یا تغییرات سرور تا ۳۰ ثانیه تأخیر نمایش دارد.
- پنل در پایان بازه فعال بسته می‌شود؛ شمارش معکوس مربوط به همان دوره است.
- با `IsOneTimePurchase=true` خرید همان OfferId برای همیشه مخفی می‌شود؛ تکرار چرخه آن را دوباره قابل خرید نمی‌کند.
- برای همان آفر قبلی OfferId قبلی را حفظ کنید تا سابقه خرید قبلی هم رعایت شود.
- شرط فعلی بسته آغازین `bundle2` و `Inventory/AghazinBought` حفظ شده است، حتی با OfferId جدید.
- اگر IsOneTimePurchase=false باشد، خرید مجدد آفر اجازه داده می‌شود، اما محدودیت مستقل خود SKU مثل bundle2 همچنان برقرار است.
- گالری، مخاطب‌بندی جدید، کش دیسک، تصویر جایگزین، پیش‌نمایش و آمار اضافه نشده‌اند.

## انتخاب خروجی Unity

`Tools > Hokmbaz > Special Offers`

- `Legacy entity (current release)`: Entity قبلی `Manager/SpecialOffer`؛ حالت پیش‌فرض فعلی.
- `V2 campaigns (new release)`: Entity اصلی `Manager/SpecialOffersV2` و Entityهای آفر در Group `SpecialOffersV2`.

این گزینه define اندروید `HOKMBAZ_SPECIAL_OFFERS_V2` را تغییر می‌دهد؛ بعد از انتخاب، بیلد جدید بگیرید.
شماره نسخه خودکار عوض نمی‌شود. اگر Build Profile شما همین define را جداگانه دارد، برای خروجی Legacy آن را هم حذف کنید.
هیچ تنظیمی روی تترا مستقر یا ساخته نشده است؛ Entityها را طبق جدول‌ها بسازید.

## پرداخت

خرید با SKU و مسیر فعلی پرداخت انجام می‌شود؛ OfferId مثل قبل در SpecialOfferId سفارش می‌رود.
RewardCoins و RewardCash به‌تنهایی پاداش واقعی SKU یا کد پرداخت را عوض نمی‌کنند.
تغییر کد یا استقرار سرور انجام نشده است. اعتبارسنجی محدودیت خرید و بازه آفر در برابر کلاینت دستکاری‌شده باید در کد واقعی پرداخت سرور هم انجام شود.

## تست

کامپایل Legacy و V2 و تست هسته زمان‌بندی باید پاس شود. سپس روی گوشی دو آفر با Image و btnText متفاوت،
تغییر Priority/مدت از Properties، زبان منتخب، شرط bundle2، خرید و بازگشت دوباره به منو را بررسی کنید.
