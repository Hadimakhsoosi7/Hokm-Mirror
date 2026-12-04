# حداقل موجودی بعد از ارتقای آیتم قصر

تغییر را روی نسخهٔ فعلی Entity `Manager / GachaInventory` اعمال کنید تا اصلاحات دیگر سرور حفظ شوند.

1. متدها و ثابت داخل [GachaInventory_CoinReserve.cs.txt](GachaInventory_CoinReserve.cs.txt) را داخل کلاس `EntityCode` اضافه کنید.
2. در `Quote`، شرط سکهٔ فیلد `CanUpgrade` را از `I(Wallet(u),"Coin")>=coin` به `CanPayPalaceUpgrade(Wallet(u), coin)` تغییر دهید. شرط کارت‌ها را هم نگه دارید.
3. در `UpgradeAction` که از `Execute` فراخوانی می‌شود، به‌جای `Delta(wallet,"Coin",-(int)q["CoinCost"])` از `SpendPalaceUpgradeCoins(wallet, (int)q["CoinCost"])` استفاده کنید.
4. در RPC قدیمی `UpgradeItem` هم به‌جای `Delta(after,"Coin",-(int)q["CoinCost"])` از `SpendPalaceUpgradeCoins(after, (int)q["CoinCost"])` استفاده کنید. این بررسی را در همان محل کسر سکه و پس از مسیر بازپخش درخواست قبلاً ثبت‌شده نگه دارید.

برای آیتمی با هزینهٔ ۱۲۰ سکه و تعداد کارت کافی، موجودی ۶۰۰ یا ۶۱۹ باید کد `PalaceCoinReserve` برگرداند و موجودی، کارت‌ها و سطح آیتم را حفظ کند. موجودی ۶۲۰ باید ارتقا را ثبت کند و دقیقاً ۵۰۰ سکه باقی بگذارد. بازپخش درخواست ثبت‌شده باید همان رسید را بدهد.
