using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Tetra;
using Tetra.Data; // اضافه شده برای FlexData

public static class ShopManager
{
    public static event Action<List<ShopProduct>> OnProductsLoaded;
    public static event Action<PurchaseResult> OnPurchaseCompleted;

    public static bool IsInitialized { get; private set; }
    public static List<ShopProduct> Products { get; private set; } = new List<ShopProduct>();

    private static string logPath;

    static ShopManager()
    {
        logPath = Path.Combine(Application.persistentDataPath, "shop_debug.txt");
        File.WriteAllText(logPath, $"=== ShopManager Log Started {DateTime.Now} ===\n");
    }

    private static void LogToFile(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}\n";
        File.AppendAllText(logPath, line);
        Debug.Log($"[ShopManager] {message}");
    }

    public class ShopProduct
    {
        public string productId;
        // در صورت نیاز مقادیر سکه و کش را باید از طریق KeyEntitys دیتای محصول استخراج کنید
        // فعلا برای سادگی نگه داشته شده است
        public int coinAmount; 
        public int cashAmount;
        public bool isPurchased;
        public string localizedPrice;
    }

    public class PurchaseResult
    {
        public bool success;
        public string productId;
        public string errorMessage;
    }

    private static MyketStoreBridge GetMyketBridge()
    {
        GameObject listener = GameObject.Find("MyketIABEventListener");
        if (listener != null)
        {
            return listener.GetComponent<MyketStoreBridge>();
        }
        return GameObject.FindObjectOfType<MyketStoreBridge>();
    }

    public static void LoadProducts(Action<bool, string> onComplete = null)
    {
        LogToFile("=== LoadProducts Started ===");

        if (!TetraServer.IsOnline)
        {
            LogToFile("ERROR: Not connected to Tetra server");
            onComplete?.Invoke(false, "Not connected to Tetra server");
            return;
        }

        // بررسی می‌کنیم که آیا محصولات توسط خود TetraServer دریافت شده‌اند یا خیر
        if (TetraServer.Market.ShopProducts != null)
        {
            Products.Clear();
            foreach (var tetraProduct in TetraServer.Market.ShopProducts)
            {
                Products.Add(new ShopProduct
                {
                    productId = tetraProduct.ProductId,
                    // اگر قیمت تومانی یا دلاری مهم است، می‌توانید اینجا ست کنید:
                    // localizedPrice = tetraProduct.IRR_Price.ToString(), 
                    isPurchased = false // وضعیت خرید باید از موجودی کاربر چک شود
                });
            }

            IsInitialized = true;
            OnProductsLoaded?.Invoke(Products);
            LogToFile($"SUCCESS: Loaded {Products.Count} products from TetraServer.Market");
            onComplete?.Invoke(true, null);
        }
        else
        {
            LogToFile("ERROR: TetraServer.Market.ProductsShop is null. Make sure user is logged in properly.");
            onComplete?.Invoke(false, "Products not found on server.");
        }
    }

    public static void PurchaseProduct(string productId, string payload, Action<PurchaseResult> onComplete = null)
    {
        LogToFile($"=== PurchaseProduct: {productId} ===");

        // 1. پیدا کردن محصول در لیست محصولات فریم‌ورک
        var tetraProduct = TetraServer.Market.ShopProducts?.Find(p => p.ProductId == productId);
        if (tetraProduct == null)
        {
            LogToFile($"ERROR: Product {productId} not found in TetraServer.Market");
            onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = "Product not found" });
            return;
        }

        MyketStoreBridge bridge = GetMyketBridge();
        if (bridge == null)
        {
            LogToFile("ERROR: MyketStoreBridge not found");
            onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = "Store bridge not available" });
            return;
        }

        LogToFile("1. Calling TetraServer PreOrder...");

        // 2. ایجاد پیش‌فاکتور (PreOrder) در سرور
        FlexData emptyFlexData = new FlexData(); // دیتای اضافه (در صورت نیاز)
        
        TetraServer.Market.PreOrder(tetraProduct, emptyFlexData, 
            (TetraServer.Market.Purchase preOrderPurchase) =>
            {
                LogToFile($"PreOrder Success. OrderId: {preOrderPurchase.OrderId}. Opening Myket...");

                // 3. باز کردن درگاه پرداخت مایکت
                bridge.PurchaseProduct(productId, payload, (transaction) =>
                {
                    LogToFile($"Myket callback - Status: {transaction.status}");

                    if (transaction.status == PurchaseStatus.Purchased)
                    {
                        LogToFile("Myket Purchase successful. Validating with server...");
                        
                        // 4. اعتبارسنجی رسید با سرور (ValidPurchase)
                        ValidateOnServer(preOrderPurchase.OrderId, transaction.receipt, productId, onComplete);
                    }
                    else
                    {
                        LogToFile($"Purchase failed or cancelled: {transaction.errorMessage}");
                        onComplete?.Invoke(new PurchaseResult
                        {
                            success = false,
                            productId = productId,
                            errorMessage = transaction.errorMessage ?? "Purchase failed or cancelled"
                        });
                    }
                });
            },
            (string preOrderError) =>
            {
                LogToFile($"PreOrder Failed: {preOrderError}");
                onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = preOrderError });
            });
    }

    private static void ValidateOnServer(string orderId, string receiptToken, string productId, Action<PurchaseResult> onComplete)
    {
        LogToFile($"=== ValidateOnServer: OrderId {orderId} ===");

        // فراخوانی متد داخلی فریم‌ورک برای اعتبارسنجی
        TetraServer.Market.ValidPurchase(orderId, receiptToken,
            (TetraServer.Market.Purchase validPurchase) =>
            {
                LogToFile("SUCCESS: Purchase Validated on Server. Executing Consume...");

                // اگر محصول مصرفی است (سکه، جم)، در سرور متد Consume آن را صدا می‌زنیم
                TetraServer.Market.TransActConsume(orderId, () =>
                {
                    LogToFile("SUCCESS: Transaction Consumed on Server.");

                    var purchaseResult = new PurchaseResult
                    {
                        success = true,
                        productId = productId
                    };

                    ShopProduct product = Products.Find(p => p.productId == productId);
                    if (product != null) product.isPurchased = true;

                    OnPurchaseCompleted?.Invoke(purchaseResult);
                    onComplete?.Invoke(purchaseResult);
                });
            },
            (string validationError) =>
            {
                LogToFile($"Validation Failed: {validationError}");
                onComplete?.Invoke(new PurchaseResult
                {
                    success = false,
                    productId = productId,
                    errorMessage = validationError
                });
            });
    }

    public static string GetLocalizedPrice(string productId)
    {
        MyketStoreBridge bridge = GetMyketBridge();
        return bridge?.GetLocalizedPrice(productId) ?? "???";
    }

    public static bool IsProductPurchased(string productId)
    {
        ShopProduct product = Products.Find(p => p.productId == productId);
        return product?.isPurchased ?? false;
    }
}
