# هدیهٔ کلن برای خرید اشتراک طلایی (Golden Pass)

- هر زمان یکی از اعضای فعال اتحاد (Clan) اشتراک طلایی (`goldenpath2`) خریداری کند، یک پیام طلایی در چت اتحاد ارسال می‌شود که دارای دکمهٔ **«دریافت جایزه (۵۰۰ سکه)»** است.
- تمام اعضای فعال همان اتحاد (به‌جز خودِ خریدار) می‌توانند یک بار روی دکمه بزنند و جایزه را دریافت کنند.
- مقدار جایزه از سمت سرور تعیین می‌شود (پیش‌فرض: `500` سکه) و از طریق پراپرتی `GoldenPassGiftCoin` روی Entity `Manager > ClanAccess` در پنل سرور بدون نیاز به تغییر کد قابل تنظیم است.
- شناسهٔ هدیه (`HokmGiftId`) روی سرور با امضای HMAC ساخته و اعتبارسنجی می‌شود تا امکان جعل شناسه یا دریافت دوباره وجود نداشته باشد.
- مهلت دریافت هر هدیه به‌طور پیش‌فرض ۷۲ ساعت است و از طریق پراپرتی اختیاری `GoldenPassGiftExpiryHours` (نوع `Int`، حداکثر ۷۲۰) روی همان Entity قابل تغییر است. تغییر این مقدار فقط روی هدیه‌های جدید اثر دارد.

## مراحل نصب روی پنل تترا سرور

1. **به‌روزرسانی Entity `Manager > ClanAccess`:**
   - در پنل سرور به بخش Entities بروید و `ClanAccess` (گروه `Manager`) را باز کنید.
   - کل محتوای فایل `Manager_ClanAccess.cs` را جایگزین اسکریپت فعلی آن کنید.
   - *(اختیاری)* اگر در آینده خواستید مقدار سکهٔ جایزه را تغییر دهید، یک Property از نوع `Int` با نام `GoldenPassGiftCoin` روی همین Entity تعریف کنید (اگر تعریف نشود، سرور به‌صورت خودکار مقدار `500` را در نظر می‌گیرد).

2. **افزودن قلاب در `StoreManager.PaymentActivity` (خرید درگاه/مارکت):**
   - در اسکریپت `StoreManager.PaymentActivity` داخل متد `OnValidPurchase` بخش `case "goldenpath2":` را پیدا کنید:
     ```csharp
     case "goldenpath2":
         string currentSeason = GetGoldenPathSeasonId(DateTime.UtcNow);
         string savedSeason = user.ClientFlexData["GoldenPath"]["SeasonId"].asString;

         if (savedSeason != currentSeason)
         {
             user.ClientFlexData["GoldenPath"]["SeasonId"].asString = currentSeason;
             user.ClientFlexData["GoldenPath"]["HandsWon"].asInt = 0;
             user.ClientFlexData["GoldenPath"]["ClaimedFree"].asString = ",";
             user.ClientFlexData["GoldenPath"]["ClaimedPremium"].asString = ",";
         }

         user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 1;
         // <-- خط داخل PaymentActivity_Hook.cs را دقیقاً اینجا قرار دهید
         break;
     ```
   - خط موجود در `PaymentActivity_Hook.cs` را درست قبل از `break;` قرار دهید.

3. **افزودن قلاب در `Manager > GoldenPath` (متد `BuyGoldenPass`):**
   - در اسکریپت Entity `GoldenPath` (گروه `Manager`) داخل متد `BuyGoldenPass` بعد از خط `user.ProfileFlexData["GoldenPath"]["IsPremium"].asInt = 1;` خط موجود در `Manager_GoldenPath_Hook.cs` را قرار دهید.

## نسخهٔ کلاینت

هدیه به‌صورت پیام چت ارسال نمی‌شود و در `ClientFlexData` کلن قرار می‌گیرد. فقط نسخه‌های ۱٫۷۸ و بالاتر آن را می‌خوانند و نسخه‌های قدیمی هیچ پیامی نمی‌بینند.

## ظاهر پیام

ظاهر پیام در پریفب `Assets/_Assets/Resources/HokmClanGoldenPassGiftMessage.prefab` است. عکس پس‌زمینه روی Image فرزند `Background` قرار می‌گیرد و ارتفاع پیام از `LayoutElement` روی ریشهٔ پریفب تنظیم می‌شود.

## تست از داخل Editor

1. روی Entity `Manager > ClanAccess` یک Property از نوع `String` با نام `GoldenPassGiftTestAccounts` بسازید و Unique ID اکانت‌های مجاز را با کاما جدا کنید. اگر خالی یا تعریف‌نشده باشد، تست برای همه غیرفعال است.
2. در Unity منوی `Tools > Hokm > Clan > Golden Pass Gift Test` را باز کنید، وارد Play Mode شوید و دکمهٔ `Send Test Gift` را بزنید.
3. این تست پیام واقعی با جایزهٔ واقعی می‌فرستد، هر بار پیام جدید می‌سازد و `IsPremium` را تغییر نمی‌دهد.
