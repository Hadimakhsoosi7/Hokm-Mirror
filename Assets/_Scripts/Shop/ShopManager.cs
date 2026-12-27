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

    // Null when file logging is off (release builds) or the file could not be written.
    private static string logPath;

    static ShopManager()
    {
#if !HOKMBAZ_DIAGNOSTICS
        if (!Debug.isDebugBuild) return;
#endif
        try
        {
            logPath = Path.Combine(Application.persistentDataPath, "shop_debug.txt");
            File.WriteAllText(logPath, $"=== ShopManager Log Started {DateTime.Now} ===\n");
        }
        catch (Exception e)
        {
            // A throwing static constructor would break every ShopManager call for the whole session.
            logPath = null;
            Debug.LogWarning("[ShopManager] File log disabled: " + e.Message);
        }
    }

    private static void LogToFile(string message)
    {
        GameLog.Log($"[ShopManager] {message}");
        if (logPath == null) return;
        try
        {
            File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch (Exception e)
        {
            logPath = null;
            Debug.LogWarning("[ShopManager] File log disabled: " + e.Message);
        }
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

    // Analytics must not initialize a billing bridge just to label an impression.
    private const string DefaultStore = "bazaar";
    internal static string ActiveStore => _cachedBridge == null ? DefaultStore : StoreName(_cachedBridge);

    internal static string StoreName(IStoreBridge bridge) => bridge?.GetType().Name switch
    {
        "MyketStoreBridge" => "myket",
        "BazaarStoreBridge" => "bazaar",
        "WebStoreBridge" => "web",
        _ => "unknown"
    };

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
                double priceInToman = tetraProduct.IRR_Price / 10;

                Products.Add(new ShopProduct
                {
                    productId = tetraProduct.ProductId,
                    isPurchased = false,
                    localizedPrice = priceInToman.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " تومان"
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

    public static void PurchaseProduct(string productId, string specialOfferId, Action<PurchaseResult> onComplete = null)
    {
        LogToFile($"=== PurchaseProduct: {productId} ===");

        if (IsOneTimeProductOwned(productId))
        {
            LogToFile($"Purchase blocked: {productId} is already owned");
            onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = "Product already purchased" });
            return;
        }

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
            LogToFile("ERROR: Store bridge not found");
            onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = "Store bridge not available" });
            return;
        }

        LogToFile("1. Calling TetraServer PreOrder...");
        string origin = string.IsNullOrWhiteSpace(specialOfferId) ? "shop" : "offer";
        string campaign = AnalyticsManager.CatalogOffer(specialOfferId);
        string store = StoreName(bridge);
        PlayerEngagementAnalytics.PurchaseStarted(origin);
        AnalyticsManager.Track("purchase_started", new { schema_v = 2, product = productId, offer = origin == "offer",
            offer_id = campaign, origin, store });

        FlexData orderFlexData = new FlexData();
        if (!string.IsNullOrWhiteSpace(specialOfferId))
            orderFlexData["SpecialOfferId"].asString = specialOfferId;

        TetraServer.Market.PreOrder(tetraProduct, orderFlexData,
            (TetraServer.Market.Purchase preOrderPurchase) =>
            {
                LogToFile($"PreOrder Success. OrderId: {preOrderPurchase.OrderId}. Opening store...");

                Func<decimal> orderPrice = () => Convert.ToDecimal(tetraProduct.IRR_Price);
                AnalyticsManager.ReportOrder(preOrderPurchase.OrderId, productId, orderPrice, purchased: false);
                bridge.PurchaseProduct(productId, preOrderPurchase.OrderId, (transaction) =>
                {
                    LogToFile($"Store callback - Status: {transaction.status}");

                    if (transaction.status == PurchaseStatus.Purchased)
                    {
                        LogToFile("Store purchase successful. Validating with server...");

                        ValidateOnServer(preOrderPurchase.OrderId, transaction.receipt, productId, onComplete, orderPrice, origin, campaign, store);
                    }
                    else
                    {
                        LogToFile($"Purchase failed or cancelled: {transaction.errorMessage}");
                        if (transaction.status == PurchaseStatus.Cancelled || transaction.status == PurchaseStatus.Failed)
                            AnalyticsManager.Track("purchase_failed", new { schema_v = 2, product = productId, stage = "store_or_cancel",
                                origin, offer_id = campaign, store, failure = transaction.status == PurchaseStatus.Cancelled ? "cancelled" : "unknown" });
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
                AnalyticsManager.Track("purchase_failed", new { schema_v = 2, origin, offer_id = campaign, store, failure = "unknown", product = productId, stage = "preorder" });
                onComplete?.Invoke(new PurchaseResult { success = false, productId = productId, errorMessage = preOrderError });
            });
    }

    private static void ValidateOnServer(string orderId, string receiptToken, string productId, Action<PurchaseResult> onComplete,
        Func<decimal> orderPrice = null, string origin = "unknown", string campaign = null, string store = "unknown")
    {
        LogToFile($"=== ValidateOnServer: OrderId {orderId} ===");

        TetraServer.Market.ValidPurchase(orderId, receiptToken,
            (TetraServer.Market.Purchase validPurchase) =>
            {
                LogToFile("SUCCESS: Purchase Validated on Server. Executing Consume...");

                TetraServer.Market.TransActConsume(orderId, () =>
                {
                    LogToFile("SUCCESS: Transaction Consumed on Server.");
                    string offerId = null;
                    try { offerId = validPurchase.ProductFlexData?["SpecialOfferId"].asStringDef(""); }
                    catch (Exception) { Debug.LogWarning("Purchase offer metadata unavailable."); }
                    if (!string.IsNullOrWhiteSpace(offerId)) campaign = AnalyticsManager.CatalogOffer(offerId);
                    if (orderPrice == null && campaign != null) origin = "offer";
                    AnalyticsManager.ReportOrder(orderId, productId, orderPrice ??
                        (() => Convert.ToDecimal(TetraServer.Market.ShopProducts?.Find(p => p.ProductId == productId)?.IRR_Price)),
                        purchased: true, recovered: orderPrice == null, origin: origin, offerId: campaign, store: store);

                    IStoreBridge bridge = GetStoreBridge();
                    if (bridge != null)
                    {
                        bridge.ConsumeProduct(productId, orderId, (consumeResult) =>
                        {
                            LogToFile($"Store client consume result: {consumeResult.status}");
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

                    if (!string.IsNullOrWhiteSpace(offerId))
                        SpecialOfferManager.MarkPurchasedLocally(offerId);

                    OnPurchaseCompleted?.Invoke(purchaseResult);
                    onComplete?.Invoke(purchaseResult);
                });
            },
            (string validationError) =>
            {
                LogToFile($"Validation Failed: {validationError}");
                AnalyticsManager.Track("purchase_failed", new { schema_v = 2, origin, offer_id = campaign, store, failure = "unknown", product = productId, stage = "validation" });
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
        return (product?.isPurchased ?? false) || IsOneTimeProductOwned(productId);
    }

    public static bool IsOneTimeProductOwned(string productId)
    {
        if (productId != "bundle2")
            return false;

        try
        {
            return TetraServer.ClientFlexData["Inventory"]["AghazinBought"].asIntDef(0) == 1;
        }
        catch (Exception exception)
        {
            GameLog.LogWarning("[ShopManager] Could not verify bundle2 ownership; blocking purchase: " + exception.Message);
            return true;
        }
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
                        }, store: StoreName(bridge));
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
