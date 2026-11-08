# قیمت نسخه Direct_Android از LiveScript به نام Webshop

در این نسخه قیمت نمایشی و مبلغ سفارش هر دو از `Webshop` خوانده می‌شوند. نسخه‌های مایکت و بازار و قیمت‌های `IRR_Price` پنل تغییری نمی‌کنند.

قیمت‌های `Webshop` به تومان هستند. سرور هنگام ساخت سفارش آن‌ها را به ریال تبدیل می‌کند.

## ترتیب نصب

اول سرور را نصب کنید، بعد کلاینت را بیلد بگیرید. کلاینت جدید بدون این دو مرحله قیمت و خرید ندارد.

### ۱. افزودن به LiveScript به نام Webshop

این کد را داخل کلاس `Webshop`، مثلاً بعد از لیست `shopItems`، اضافه کنید. قیمت محصولات غیر الماس را همین‌جا تعیین کنید. این محصولات در سایت نمایش داده نمی‌شوند.

```csharp
    // Products sold only inside the Direct_Android game; prices are in Toman.
    public static Dictionary<string, int> directOnlyPrices = new Dictionary<string, int>()
    {
        { "bundle2", 25000 },
        { "goldenpath2", 50000 },
        { "Specialoffer", 25000 },
    };

    // Called by Manager/DirectStore through LiveScript.Invoke.
    public JObject GetDirectPrices()
    {
        var prices = new JObject();
        foreach (var item in shopItems)
            prices[item.sku] = item.price;
        foreach (var pair in directOnlyPrices)
            prices[pair.Key] = pair.Value;
        return prices;
    }
```

### ۲. ساخت Entity جدید

در پنل Tetra یک Entity با نام `DirectStore` و گروه `Manager` بسازید و این کد را به‌عنوان EntityCode آن قرار دهید:

```csharp
public class EntityCode
{
    private const string DirectBuild = "Direct_Android";
    private const string PaymentBaseUrl = "https://sv1.hokmbaz.ir";

    private Newtonsoft.Json.Linq.JObject ReadPrices()
    {
        var script = TetraEngine.Runtime.LiveScript.FindScript("Webshop");
        return script == null ? null : script.Invoke("GetDirectPrices") as Newtonsoft.Json.Linq.JObject;
    }

    private void Fail(RPCResponse response, string error)
    {
        var result = new Newtonsoft.Json.Linq.JObject();
        result["Success"] = false;
        result["Error"] = error;
        response.Echo(result);
    }

    [RPC]
    public void GetPrices(RPCResponse response, User user, FlexData request)
    {
        try
        {
            var prices = ReadPrices();
            if (prices == null)
            {
                Fail(response, "قیمت‌ها در دسترس نیست.");
                return;
            }

            var result = new Newtonsoft.Json.Linq.JObject();
            result["Success"] = true;
            result["Prices"] = prices;
            response.Echo(result);
        }
        catch (Exception e)
        {
            Debug.Error(e);
            Fail(response, "قیمت‌ها در دسترس نیست.");
        }
    }

    [RPC]
    public async void PreOrder(RPCResponse response, User user, FlexData request)
    {
        try
        {
            if (user.BuildName != DirectBuild)
            {
                Fail(response, "این خرید فقط برای نسخه مستقیم فعال است.");
                return;
            }

            string productId = request["ProductId"].asStringDef("");
            var prices = ReadPrices();
            if (prices == null || prices[productId] == null)
            {
                Fail(response, "این محصول در حال حاضر قابل خرید نیست.");
                return;
            }

            int priceToman = (int)prices[productId];
            var productFlexData = new FlexData();
            string specialOfferId = request["SpecialOfferId"].asStringDef("");
            if (specialOfferId.Length > 0)
                productFlexData["SpecialOfferId"].asString = specialOfferId;

            var purchase = await TetraEngine.Runtime.Purchase.BeginPurchase(
                user.Id, productId, productFlexData, priceToman * 10, 1, "NONE");

            var order = new Newtonsoft.Json.Linq.JObject();
            order["OrderId"] = purchase.OrderId;
            order["ProductId"] = purchase.ProductId;
            order["ProductFlexData"] = purchase.FlexData.ToJObject().ToString();
            order["Payment_link"] = PaymentBaseUrl + "/v1/services/" + TetraEngine.TetraSystem.ServiceName +
                                    "/payment-portal/start?orderId=" + purchase.OrderId;

            var result = new Newtonsoft.Json.Linq.JObject();
            result["Success"] = true;
            result["Order"] = order;
            response.Echo(result);
        }
        catch (Exception e)
        {
            Debug.Error(e);
            Fail(response, "ثبت سفارش انجام نشد. دوباره تلاش کنید.");
        }
    }
}
```

### ۳. تست قبل از انتشار

1. قیمت‌ها در فروشگاه بیلد دایرکت با `Webshop` یکی باشند.
2. یک خرید واقعی با ارزان‌ترین محصول انجام دهید و مبلغ صفحه پرداخت را با `Webshop` مقایسه کنید.
3. بعد از پرداخت، جایزه محصول باید فقط یک بار داده شود.
4. خرید با پیشنهاد ویژه و Golden Pass را هم تست کنید.

## نکته‌ها

- هر محصولی که در `Webshop` قیمت نداشته باشد در فروشگاه «ناموجود» نمایش داده می‌شود و سرور سفارشش را رد می‌کند. اگر `bundle1`، `bundle3` یا بوسترها فروخته می‌شوند، باید به `directOnlyPrices` اضافه شوند.
- بعد از تأیید پرداخت، خود Tetra مقدار `Cost` سفارش را با `IRR_Price` پنل بازنویسی می‌کند. پس پنل مالی و رویداد `IRRPurchase` برای خرید دایرکت قیمت کامل را نشان می‌دهند، نه مبلغ پرداختی.
