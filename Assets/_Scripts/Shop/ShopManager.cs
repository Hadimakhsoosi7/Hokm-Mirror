using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Tetra;
using Tetra.Data;

public static class ShopManager
{
    public static event Action<List<ShopProduct>> OnProductsLoaded;
    public static event Action<PurchaseResult> OnPurchaseCompleted;

    private static MyketStoreBridge _cachedBridge;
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
        if (_cachedBridge != null) return _cachedBridge;

        _cachedBridge = GameObject.FindObjectOfType<MyketStoreBridge>();
        return _cachedBridge;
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

        if (TetraServer.Market.ShopProducts != null)
        {
            Products.Clear();
            foreach (var tetraProduct in TetraServer.Market.ShopProducts)
            {
                Products.Add(new ShopProduct
                {
                    productId = tetraProduct.ProductId,
                    isPurchased = false 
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

        FlexData emptyFlexData = new FlexData(); 
        
        TetraServer.Market.PreOrder(tetraProduct, emptyFlexData, 
            (TetraServer.Market.Purchase preOrderPurchase) =>
            {
                LogToFile($"PreOrder Success. OrderId: {preOrderPurchase.OrderId}. Opening Myket...");

                bridge.PurchaseProduct(productId, payload, (transaction) =>
                {
                    LogToFile($"Myket callback - Status: {transaction.status}");

                    if (transaction.status == PurchaseStatus.Purchased)
                    {
                        LogToFile("Myket Purchase successful. Validating with server...");
                        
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

        TetraServer.Market.ValidPurchase(orderId, receiptToken,
            (TetraServer.Market.Purchase validPurchase) =>
            {
                LogToFile("SUCCESS: Purchase Validated on Server. Executing Consume...");

                TetraServer.Market.TransActConsume(orderId, () =>
                {
                    LogToFile("SUCCESS: Transaction Consumed on Server.");

                    MyketStoreBridge bridge = GetMyketBridge();
                    if (bridge != null)
                    {
                        bridge.ConsumeProduct(productId, orderId, (consumeResult) =>
                        {
                            LogToFile($"Myket Client Consume Result: {consumeResult.status}");
                        });
                    }

                    // 🔥 === این سه خط را اینجا اضافه کنید === 🔥
                    // سرور پول را داده، حالا کلاینت را مجبور می‌کنیم آخرین موجودی را دانلود و UI را آپدیت کند
                    if (CurrencyManager.IsInitialized)
                    {
                        CurrencyManager.Refresh();
                    }
                    // ===========================================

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

    // این متد تمام خریدهای معلق مایکت را پیدا کرده و پاک (Consume) می‌کند
    public static void ForceClearStuckPurchases()
    {
        LogToFile("=== Force Clearing Stuck Purchases ===");
        MyketStoreBridge bridge = GetMyketBridge();
        if (bridge != null)
        {
            // ۱. لیست خریدهای قبلی را از مایکت می‌گیریم
            bridge.RestorePurchases((transactions, error) =>
            {
                if (transactions != null && transactions.Count > 0)
                {
                    LogToFile($"Found {transactions.Count} stuck items. Consuming them now...");
                    // ۲. دونه دونه پاکشون می‌کنیم
                    foreach (var tx in transactions)
                    {
                        bridge.ConsumeProduct(tx.productId, tx.transactionId, (result) =>
                        {
                            LogToFile($"Force consumed: {tx.productId}");
                        });
                    }
                }
                else
                {
                    LogToFile("No stuck purchases found or restore failed.");
                }
            });
        }
    }
}
