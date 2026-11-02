# ویرایش رابط حساب و شماره در Unity

## محل پیدا کردن

- در سین **Menu**، مسیر **Canvas > PhoneAccountUI** را باز کن. این مجموعه به صورت Prefab Instance در سین قرار دارد.
- دکمهٔ **Open Prefab** در Inspector، مجموعهٔ کامل را باز می‌کند. یا در پنجرهٔ Project کلمهٔ **PhoneAccountUI** را جست‌وجو کن.
- پریفب اصلی: `Assets/Resources/PhoneAccountUI.prefab`
- هر پنل جداگانه: `Assets/Resources/PhoneAccountUI/Panels/`

مجموعه در سین به صورت غیرفعال قرار دارد تا روی منو نیفتد. برای پیش‌نمایش در ادیتور می‌توانی آن را فعال کنی؛ پنل‌های دیگر را یکی‌یکی فعال کن. کد در شروع بازی پنل‌ها را می‌بندد و فقط صفحهٔ لازم را باز می‌کند. تغییرات را خارج از Play Mode انجام بده.

## اسم پنل‌ها

1. `01_AccountOptionsPanel`: انتخاب ذخیره یا بازیابی
2. `02_SaveAccountIntroPanel`: توضیح ذخیره حساب
3. `03_RecoverAccountIntroPanel`: توضیح بازیابی
4. `04_RecoverySmsWaitingPanel`: انتظار پیامک بازیابی
5. `05_RecoveryAccountsPanel`: لیست حساب‌ها
6. `06_ConfirmAccountLoginPanel`: تایید ورود به حساب
7. `07_UnlinkPhoneConfirmPanel`: تایید قطع اتصال شماره
8. `08_UnlinkPhoneWaitingPanel`: انتظار قطع اتصال
9. `09_UnlinkPhoneDonePanel`: قطع اتصال موفق
10. `10_UnlinkPhoneErrorPanel`: خطای قطع اتصال
11. `11_RecoveryErrorPanel`: خطای بازیابی
12. `12_AccountLoginWaitingPanel`: انتظار ورود
13. `13_SaveAccountSmsPanel`: انتظار پیامک ثبت شماره

## متن، اندازه و جای دکمه‌ها

زیر `PanelFrame` این آبجکت‌ها را پیدا می‌کنی:

- `TitleTXT`: عنوان پنل
- `MessageTXT`: توضیح پنل
- `ValueTXT`: شماره یا تایمر؛ مقدار این بخش در اجرا از داده پر می‌شود
- `PrimaryButton`: دکمهٔ اصلی؛ متن داخل فرزند `OkTXT` است
- `SecondaryButton`: دکمهٔ دوم یا بازگشت؛ متن داخل فرزند `OkTXT` است
- `CloseButton`: ضربدر

جای عناصر با **Rect Transform**، اندازهٔ نوشته با **Font Size / Auto Size Min / Max** و ظاهر دکمه با **Image** قابل تغییر است. کد موقع اجرا این تنظیمات را بازنویسی نمی‌کند.

متن توضیح تایید ورود شامل نام و آیدی است. قالب آن در کامپوننت **PhoneAccountPanelView > Dynamic Message Template** قابل ویرایش است. `{name}`، `{id}` و `{warning}` جای اطلاعات متغیر هستند.

## ردیف حساب‌ها

پریفب `PhoneAccountRow.prefab` در همین پوشه است. نام، آیدی، سطح و کاپ فرزندهای جداگانه دارند. ارتفاع کارت از **Layout Element > Preferred Height** و فاصلهٔ کارت‌ها از **Vertical Layout Group > Spacing** روی `Accounts` در پنل شمارهٔ ۵ تنظیم می‌شود.

سه کارت داخل پنل شمارهٔ ۵ نمونهٔ پیش‌نمایش هستند؛ در اجرا با اطلاعات واقعی جایگزین می‌شوند.

## پیام‌های متغیر و خطاها

فایل **PhoneAccountTexts.asset** را انتخاب کن. در Inspector، داخل `Messages`، فیلد **Text** را تغییر بده؛ **Key** را تغییر نده. پیام‌های شبکه، ذخیرهٔ موفق، هشدار حساب ذخیره‌نشده و متن پیامک از اینجا قابل تغییر هستند.

فونت متن‌ها **Lalezar-Underlay SDF** و فونت برچسب‌های عددی **FarsiNumbersLalezar SDF** است.

## بررسی

از منوی `Tools > Account Recovery > Validate and Render Preview` می‌توانی صحت اتصال اجزا و حفظ تغییرات اندازه/موقعیت را بررسی کنی. خروجی تصاویر در پوشهٔ `RecoveryPreview` پروژه است.
