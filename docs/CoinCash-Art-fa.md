# سکه و اسکناس جدید

تصویرهای جدید در `Assets/DownloadedUI/Currencies/` هستند (سکه با نماد تاج، اسکناس بدون نماد) و در منو، فروشگاه، پنل‌ها و صحنهٔ بازی جایگزین شده‌اند. سه اطلس با جمینای ساخته شد، پس‌زمینهٔ آبی حذف و هر آیتم جدا برش خورد.

- `Coin_Icon` و `Cash_Icon`: کنار قیمت‌ها و مقدارها.
- `Coin_Pack_1..6` و `Cash_Pack_1..6`: جایزه‌ها و بسته‌های فروشگاه.
- `Coin_Bar` و `Cash_Bar`: نوارهای هدر؛ از نوار قبلی با آیکون جدید ساخته شده‌اند.
- بنر `StarterPsecialOfferPackPanelBanner` در همان فایل قبلی ویرایش شده است.
- آیتم‌های فروشگاه از پریفب کیت می‌آیند؛ تغییرشان Override در `Menu.unity` است و خود پوشهٔ کیت دست نخورده.

## صحنهٔ بازی و پرتابی‌ها

- `HokmUIManager` و `Throwable` در صحنهٔ بازی به `Coin_Icon` و `Cash_Icon` وصل‌اند.
- «باران طلا» (`GoldRainPrefab` و آیکونش در `ThrowableDatabase`) هم از `Coin_Icon` استفاده می‌کند.

## محل‌های استفاده (نام فایل‌های قبلی برای مرجع)

### آیکون سکه → `Coin_Icon`

فایل‌های فعلی: `currency128_Coin`، `currency256_Coin`، `currency512_Coin`

- میزهای بازی: ورودی و جایزهٔ هر پنج میز (`Menu` ← `GameTablesMenuUI`)
- رقابت آزاد: ورودی و جایزهٔ هر هفت حالت (`FreeCompetitionPanel`)
- فروشگاه: دکمهٔ `Store Card Pack 1` و `2`، بسته‌های متوسط ۱ و ۲، هر سه شتاب‌دهنده
- اهدای سکه: `DonateCoinPanel`، `AfterDonationPanel`، دکمهٔ `ProfilePanel`
- `RichLeaderbordListItem`، `TrophiePathReward`، `GiftPanelItem`
- صحنهٔ بازی: پنل برد، بُر زدن دوباره (`HokmUIManager`)، قیمت پرتابی‌ها (`Throwable`)
- انیمیشن پرواز سکه و جایزه‌های مسیر طلایی (`CurrencyManagerVFX`)

### آیکون اسکناس → `Cash_Icon`

فایل‌های فعلی: برش تکی `CashForSale_00_1` و `Cash`

- فروشگاه: دکمهٔ قیمت بسته‌های سکهٔ ۱ تا ۳، `Store Card Pack 3` تا `5`، صندوق‌های افسانه‌ای، غول‌آسا و شاهانه، هر سه شتاب‌دهنده، بسته‌های متوسط ۱ و ۲
- `BuyItemConfirmationPanel`، `ChestPaymentConfirmation`، `PayWithCashPanel` (منو و بازی)
- خرید آواتار (`AvatarSelectionPrefab`)
- هدیهٔ روز پنجم، جایزهٔ ماهانه، اسکناس هدیه از سایت
- مسیر طلایی: ردیف‌های اسکناس و `PassRoadRewardGroupPanel`
- صحنهٔ بازی: بُر زدن دوباره، خرید ایموجی و پیام کوتاه، قیمت پرتابی‌ها، نگاه به دست یار (`PartnerPeek`، از `HokmUIManager.cashSprite`)
- انیمیشن پرواز اسکناس (`CurrencyManagerVFX`)

### بسته‌های فروشگاه (صحنهٔ `Menu`)

| آیتم | عکس فعلی | عکس جدید |
|---|---|---|
| `Coin Pack 1` | `shop_CoinPack3` | `Coin_Pack_3` |
| `Coin Pack 2` | `shop_CoinPack4` | `Coin_Pack_4` |
| `Coin Pack 3` | `shop_CoinPack6` | `Coin_Pack_6` |
| `Gem Pack 1` تا `6` | `CashForSale_00_0`، `01`، `02`، `03`، `SafeBox_Cash`، `Mountain_Cash` | `Cash_Pack_1` تا `6` |

### بسته‌ها در جاهای دیگر

- هدیهٔ روزانه: روزهای ۱، ۲، ۳، ۴، ۶ و ۷ سکه؛ روز ۷ اسکناس هم دارد
- مسیر طلایی: `Coin_01` تا `Coin_06` در فهرست جایزه‌ها (`Menu` ← `GoldenPath`)
- `Coin_01`: جایزهٔ گچا، `ChestInfoAndOpenPanel`، `CoinGiftSenderPrefab`، `FreePrizeItem`، `ReferralRewardItem`، قلک، ساخت کلن، `PassRoadRewardGroupPanel`
- `Coin_02`: ارتقای آیتم (`ItemInfoAndUpgrade`، `MultiColorItemInfoAndUpgrade`)، تغییر رنگ قصر، هدیهٔ اشتراک طلایی کلن، `Coin_Donation_Pack`
- `Coin_03` و `CashForSale_01`: پنل دعوت دوستان

### نوارها

- `CoinBar`: بالای منو، جدول ثروتمندان (سه نفر اول)، تأیید خرید، صندوق طلایی
- `GemBar`: بالای منو
