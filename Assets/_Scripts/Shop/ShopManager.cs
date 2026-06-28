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

    private static IStoreBridge _cachedBridge;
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

    public static IStoreBridge GetStoreBridge()
    {
        if (_cachedBridge != null) return _cachedBridge;

        var allBehaviours = GameObject.FindObjectsOfType<MonoBehaviour>();
        foreach (var behaviour in allBehaviours)
        {
            if (behaviour is IStoreBridge bridge)
            {
                _cachedBridge = bridge;
                return _cachedBridge;
            }
        }

        LogToFile("IStoreBridge not found in scene. Creating a new BazaarStoreBridge automatically...");

        GameObject bridgeObj = new GameObject("BazaarIABEventListener");
        _cachedBridge = bridgeObj.AddComponent<BazaarStoreBridge>();
        GameObject.DontDestroyOnLoad(bridgeObj);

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
                double priceInHezarToman = tetraProduct.IRR_Price / 10000;

                Products.Add(new ShopProduct
                {
                    productId = tetraProduct.ProductId,
                    isPurchased = false,
                    localizedPrice = priceInHezarToman.ToString("0.##") + " هزار تومان"
                });
            }

            IsInitialized = true;
            OnProductsLoaded?.Invoke(Products);
            LogToFile($"SUCCESS: Loaded {Products.Count} products from TetraServer.Market");
            onComplete?.Invoke(true, null);

            RecoverPendingPurchases();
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

        IStoreBridge bridge = GetStoreBridge();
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

                bridge.PurchaseProduct(productId, preOrderPurchase.OrderId, (transaction) =>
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

                    IStoreBridge bridge = GetStoreBridge();
                    if (bridge != null)
                    {
                        bridge.ConsumeProduct(productId, orderId, (consumeResult) =>
                        {
                            LogToFile($"Myket Client Consume Result: {consumeResult.status}");
                        });
                    }

                    UpdateLocalBoosterHistory(productId);

                    if (CurrencyManager.IsInitialized)
                    {
                        CurrencyManager.Refresh();
                    }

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

    private static void UpdateLocalBoosterHistory(string productId)
    {
        if (productId == "booster_bronze")
        {
            TetraServer.ClientFlexData["BoosterHistory"]["Last_Bronze"].asDatetime = DateTime.UtcNow;
        }
        else if (productId == "booster_silver")
        {
            TetraServer.ClientFlexData["BoosterHistory"]["Last_Silver"].asDatetime = DateTime.UtcNow;
        }
        else if (productId == "booster_gold")
        {
            TetraServer.ClientFlexData["BoosterHistory"]["Last_Gold"].asDatetime = DateTime.UtcNow;
        }

    }

    public static string GetLocalizedPrice(string productId)
    {
        ShopProduct product = Products.Find(p => p.productId == productId);
        return product?.localizedPrice ?? "???";
    }

    public static bool IsProductPurchased(string productId)
    {
        ShopProduct product = Products.Find(p => p.productId == productId);
        return product?.isPurchased ?? false;
    }

    public static void RecoverPendingPurchases()
    {
        LogToFile("=== Checking for Pending/Stuck Purchases ===");
        IStoreBridge bridge = GetStoreBridge();

        if (bridge != null)
        {
            bridge.RestorePurchases((transactions, error) =>
            {
                if (transactions != null && transactions.Count > 0)
                {
                    LogToFile($"Found {transactions.Count} stuck items. Validating them with server...");

                    foreach (var tx in transactions)
                    {
                        LogToFile($"Recovering Product: {tx.productId}, Payload: {tx.payload}");

                        string serverOrderId = string.IsNullOrEmpty(tx.payload) ? tx.transactionId : tx.payload;

                        ValidateOnServer(serverOrderId, tx.receipt, tx.productId, (result) =>
                        {
                            if (result.success)
                            {
                                LogToFile($"Successfully recovered and rewarded stuck item: {tx.productId}");
                            }
                            else
                            {
                                LogToFile($"Failed to recover stuck item {tx.productId} on server: {result.errorMessage}");
                            }
                        });
                    }
                }
                else
                {
                    LogToFile("No pending purchases found to recover.");
                }
            });
        }
    }
}