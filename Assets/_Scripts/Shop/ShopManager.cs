using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Tetra;
using Newtonsoft.Json.Linq;

public static class ShopManager
{
    private const string ENTITY_GROUP = "Manager";
    private const string ENTITY_NAME = "Shop";

    public static event Action<List<ShopProduct>> OnProductsLoaded;
    public static event Action<PurchaseResult> OnPurchaseCompleted;

    public static bool IsInitialized { get; private set; }
    public static List<ShopProduct> Products { get; private set; } = new List<ShopProduct>();

    private static Entity shopEntity;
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
        public int newCoinBalance;
        public int newCashBalance;
    }

    private static Entity GetShopEntity()
    {
        LogToFile($"GetShopEntity - TetraServer.IsOnline: {TetraServer.IsOnline}");

        if (!TetraServer.IsOnline)
        {
            LogToFile("ERROR: Not connected to Tetra server");
            return null;
        }

        if (shopEntity == null)
        {
            // ترتیب درست: اول name، دوم group
            shopEntity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);
            LogToFile($"Entity lookup: {(shopEntity != null ? "Found" : "NULL")}");
        }

        if (shopEntity == null)
        {
            LogToFile($"ERROR: Shop Entity not found (Name: {ENTITY_NAME}, Group: {ENTITY_GROUP})");
        }

        return shopEntity;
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

        Entity entity = GetShopEntity();
        if (entity == null)
        {
            LogToFile("FAILED: GetShopEntity returned null");
            onComplete?.Invoke(false, "Shop entity not found");
            return;
        }

        LogToFile("Calling RPC: GetProducts");

        entity.RPC("GetProducts", (RPCCallBack cb) =>
        {
            LogToFile($"RPC Callback - Success: {cb.Success}");
            LogToFile($"RPC Error: {(cb.Error ?? "null")}");

            if (cb.Success)
            {
                LogToFile($"RPC Value length: {(cb.Value != null ? cb.Value.Length : 0)}");
                ParseProducts(cb.Value);
                IsInitialized = true;
                OnProductsLoaded?.Invoke(Products);
                LogToFile($"SUCCESS: Loaded {Products.Count} products");
                onComplete?.Invoke(true, null);
            }
            else
            {
                LogToFile($"FAILED: {cb.Error}");
                onComplete?.Invoke(false, cb.Error ?? "Unknown RPC error");
            }
        });
    }

    private static void ParseProducts(string json)
    {
        try
        {
            JObject data = JObject.Parse(json);
            Products.Clear();

            foreach (var item in data)
            {
                string productId = item.Key;
                JObject productData = item.Value as JObject;

                Products.Add(new ShopProduct
                {
                    productId = productId,
                    coinAmount = productData["coin"]?.Value<int>() ?? 0,
                    cashAmount = productData["cash"]?.Value<int>() ?? 0,
                    isPurchased = productData["isPurchased"]?.Value<bool>() ?? false
                });
            }
        }
        catch (Exception e)
        {
            LogToFile($"Parse error: {e.Message}");
        }
    }

    public static void PurchaseProduct(string productId, string payload, Action<PurchaseResult> onComplete = null)
    {
        LogToFile($"=== PurchaseProduct: {productId} ===");

        ShopProduct product = Products.Find(p => p.productId == productId);
        if (product == null)
        {
            LogToFile($"ERROR: Product {productId} not found");
            onComplete?.Invoke(new PurchaseResult
            {
                success = false,
                productId = productId,
                errorMessage = "Product not found"
            });
            return;
        }

        MyketStoreBridge bridge = GetMyketBridge();
        if (bridge == null)
        {
            LogToFile("ERROR: MyketStoreBridge not found");
            onComplete?.Invoke(new PurchaseResult
            {
                success = false,
                productId = productId,
                errorMessage = "Store bridge not available"
            });
            return;
        }

        LogToFile("Calling bridge.PurchaseProduct...");

        bridge.PurchaseProduct(productId, payload, (transaction) =>
        {
            LogToFile($"Purchase callback - Status: {transaction.status}");

            if (transaction.status == PurchaseStatus.Purchased)
            {
                LogToFile("Purchase successful, validating with server...");
                ValidateOnServer(productId, transaction.receipt, payload, onComplete);
            }
            else if (transaction.status == PurchaseStatus.Cancelled)
            {
                LogToFile("Purchase cancelled by user");
                onComplete?.Invoke(new PurchaseResult
                {
                    success = false,
                    productId = productId,
                    errorMessage = "Purchase cancelled by user"
                });
            }
            else
            {
                LogToFile($"Purchase failed: {transaction.errorMessage}");
                onComplete?.Invoke(new PurchaseResult
                {
                    success = false,
                    productId = productId,
                    errorMessage = transaction.errorMessage ?? "Purchase failed"
                });
            }
        });
    }

    private static void ValidateOnServer(string productId, string receipt, string payload, Action<PurchaseResult> onComplete)
    {
        LogToFile($"=== ValidateOnServer: {productId} ===");

        Entity entity = GetShopEntity();
        if (entity == null)
        {
            LogToFile("ERROR: Cannot validate - server connection lost");
            onComplete?.Invoke(new PurchaseResult
            {
                success = false,
                productId = productId,
                errorMessage = "Server connection lost"
            });
            return;
        }

        LogToFile("Calling RPC: ValidatePurchase");

        entity.RPC("ValidatePurchase", (RPCCallBack cb) =>
        {
            LogToFile($"Validate RPC - Success: {cb.Success}, Error: {cb.Error}");

            if (cb.Success)
            {
                try
                {
                    JObject result = JObject.Parse(cb.Value);

                    var purchaseResult = new PurchaseResult
                    {
                        success = true,
                        productId = productId,
                        newCoinBalance = result["Coin"]?.Value<int>() ?? 0,
                        newCashBalance = result["Cash"]?.Value<int>() ?? 0
                    };

                    ShopProduct product = Products.Find(p => p.productId == productId);
                    if (product != null)
                    {
                        product.isPurchased = true;
                    }

                    OnPurchaseCompleted?.Invoke(purchaseResult);
                    onComplete?.Invoke(purchaseResult);

                    LogToFile($"SUCCESS: Purchase validated. New balance - Coin: {purchaseResult.newCoinBalance}, Cash: {purchaseResult.newCashBalance}");
                }
                catch (Exception e)
                {
                    LogToFile($"Parse error in validation: {e.Message}");
                    onComplete?.Invoke(new PurchaseResult
                    {
                        success = false,
                        productId = productId,
                        errorMessage = "Failed to parse server response"
                    });
                }
            }
            else
            {
                LogToFile($"Validation failed: {cb.Error}");
                onComplete?.Invoke(new PurchaseResult
                {
                    success = false,
                    productId = productId,
                    errorMessage = cb.Error ?? "Server validation failed"
                });
            }
        }, productId, receipt, payload);
    }

    public static void RestorePurchases(Action<bool, string> onComplete = null)
    {
        LogToFile("=== RestorePurchases Started ===");

        Entity entity = GetShopEntity();
        if (entity == null)
        {
            LogToFile("ERROR: Server connection lost");
            onComplete?.Invoke(false, "Server connection lost");
            return;
        }

        entity.RPC("RestorePurchases", (RPCCallBack cb) =>
        {
            LogToFile($"Restore RPC - Success: {cb.Success}");

            if (cb.Success)
            {
                try
                {
                    JObject result = JObject.Parse(cb.Value);
                    string purchasedList = result["purchasedProducts"]?.Value<string>() ?? "";

                    if (!string.IsNullOrEmpty(purchasedList))
                    {
                        string[] ids = purchasedList.Split(',');
                        foreach (string id in ids)
                        {
                            ShopProduct product = Products.Find(p => p.productId == id);
                            if (product != null)
                            {
                                product.isPurchased = true;
                            }
                        }
                        LogToFile($"Restored {ids.Length} purchases: {purchasedList}");
                    }

                    OnProductsLoaded?.Invoke(Products);
                    onComplete?.Invoke(true, null);
                }
                catch (Exception e)
                {
                    LogToFile($"Parse error in restore: {e.Message}");
                    onComplete?.Invoke(false, e.Message);
                }
            }
            else
            {
                LogToFile($"Restore failed: {cb.Error}");
                onComplete?.Invoke(false, cb.Error ?? "Restore failed");
            }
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

    public static string GetLogPath()
    {
        return logPath;
    }

    public static string ReadLogFile()
    {
        try
        {
            return File.ReadAllText(logPath);
        }
        catch
        {
            return "Cannot read log file";
        }
    }

    public static void Example()
    {
        //TetraServer.Market.ShopProducts
    }
}