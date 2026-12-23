using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Tetra;
using Tetra.Data;

// فضاهای نام دقیق بازار بر اساس دمو
using Bazaar.Data;
using Bazaar.Poolakey;
using Bazaar.Poolakey.Data;

// حل خطای CS0104: ایجاد یک نام مستعار برای Status بازار تا با Tetra.Status تداخل نکند
using BZStatus = Bazaar.Data.Status;

public class BazaarStoreBridge : MonoBehaviour, IStoreBridge
{
    public static BazaarStoreBridge Instance { get; private set; }

    [Header("Bazaar Configuration")]
    [Tooltip("کلید RSA مربوط به برنامه شما در پیشخان بازار")]
    public string RSA_KEY = "MIHNMA0GCSqGSIb3DQEBAQUAA4G7ADCBtwKBrwCjfV8AwLJWGPFcj2speMKm1Di2UfEmZ7OlzZDRs5xH2ktXwz4V7mjBCMLJyxDPp6HZQwcdtjY2HKCP5DwaEJSY3WOI6KRGoT0vlaAfpOniKMXcqxAKExMRUoresl+8YH2nSiJ2aanx4EFwzzdUtjd1qyIvN9pPOP04DsJbVc/NPCseYdq4hw4PI9Z/+zsNHz6w0qtdFJR97c0Gw1gej3zaBqCJm4wYiAVbGFRZCVcCAwEAAQ==";

    private static string logPath;
    private Payment payment;

    private bool _isInitialized = false;
    private bool _isAvailable = false;
    private bool _isInitializing = false;
    private string error;

    public bool IsInitialized => _isInitialized;
    public bool IsAvailable => _isAvailable;

    private List<SKUDetails> bazaarSkuInfos = new List<SKUDetails>();

    // دیکشنری برای نگهداری توکن‌ها؛ چون بازار برای مصرف (Consume) به توکن نیاز دارد اما معماری ما بر اساس OrderId است
    private Dictionary<string, string> orderIdToTokenMap = new Dictionary<string, string>();

    static BazaarStoreBridge()
    {
        logPath = Path.Combine(Application.persistentDataPath, "bazaar_debug.txt");
        File.WriteAllText(logPath, $"=== BazaarStoreBridge Log Started {DateTime.UtcNow} ===\n");
    }

    private static void LogToFile(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}\n";
        File.AppendAllText(logPath, line);
        Debug.Log($"[Bazaar] {message}");
    }

    private FlexData flexData
    {
        get
        {
            try { return TetraServer.ClientFlexData["bazaar"]; }
            catch { return null; }
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            LogToFile("Duplicate BazaarStoreBridge detected! Destroying it.");
            Destroy(this.gameObject);
            return;
        }

        Instance = this;
        this.gameObject.name = "BazaarIABEventListener";
        DontDestroyOnLoad(this.gameObject);
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus && _isInitialized)
        {
            LogToFile("App resumed. Waiting 2 seconds before recovering pending purchases...");
            StartCoroutine(DelayedRecoveryRoutine());
        }
    }

    private IEnumerator DelayedRecoveryRoutine()
    {
        yield return new WaitForSeconds(2f);
        try { ShopManager.RecoverPendingPurchases(); }
        catch (Exception e) { LogToFile($"Failed to RecoverPendingPurchases on resume: {e.Message}"); }
    }

    // تغییر متد به async void برای استفاده از معماری Task-based پولکی
    public async void Init()
    {
        LogToFile("=== Init Started ===");

        if (_isInitializing || _isInitialized) return;

        _isInitializing = true;
        _isInitialized = false;
        _isAvailable = false;

        try
        {
            var securityCheck = SecurityCheck.Enable(RSA_KEY);
            var paymentConfiguration = new PaymentConfiguration(securityCheck);
            payment = new Payment(paymentConfiguration);

            LogToFile("Calling payment.Connect...");

            // استفاده از await به جای Callback (مانند دمو)
            var connectResult = await payment.Connect();

            if (connectResult.status == BZStatus.Success)
            {
                LogToFile("=== Billing SUPPORTED - Connected to Bazaar ===");
                error = "";
                _isInitialized = true;
                _isAvailable = true;
                _isInitializing = false;

                // دریافت اطلاعات محصولات
                string skusJoined = string.Join(",", GetProductIdsForInventory());
                var skuResult = await payment.GetSkuDetails(skusJoined);
                if (skuResult.status == BZStatus.Success)
                {
                    bazaarSkuInfos = skuResult.data;
                    LogToFile($"QueryInventory SUCCESS: {bazaarSkuInfos.Count} SKUs loaded.");
                }

                // واکشی خریدهای قبلی برای نقشه توکن‌ها
                var purchasesResult = await payment.GetPurchases();
                if (purchasesResult.status == BZStatus.Success)
                {
                    foreach (var p in purchasesResult.data)
                    {
                        // ذخیره توکن‌ها برای زمان Consume
                        orderIdToTokenMap[p.payload ?? p.productId] = p.purchaseToken;
                    }
                }

                SaveStateWithServer();
            }
            else
            {
                LogToFile($"=== Billing NOT SUPPORTED: {connectResult.message} ===");
                error = "Billing not supported - " + connectResult.message;
                _isInitialized = true;
                _isAvailable = false;
                _isInitializing = false;
                SaveStateWithServer();
            }
        }
        catch (Exception e)
        {
            LogToFile($"ERROR in Bazaar Init: {e.Message}");
            _isInitializing = false;
        }
    }

    private async Task<bool> EnsureInitializedAsync()
    {
        // اگر قبلا متصل شده، وضعیت در دسترس بودن را برگردان
        if (_isInitialized) return _isAvailable;

        // اگر اصلا پروسه راه‌اندازی شروع نشده، آن را شروع کن
        if (!_isInitializing) Init();

        // حداکثر ۱۰ ثانیه منتظر می‌مانیم تا پروسه Init تمام شود
        float elapsed = 0f;
        while (_isInitializing && elapsed < 10f)
        {
            await Task.Delay(100);
            elapsed += 0.1f;
        }

        return _isInitialized && _isAvailable;
    }
    public async void PurchaseProduct(string productId, string payload, PurchaseCallback callback)
    {
        LogToFile($"=== PurchaseProduct: {productId} ===");

        // 🔥 تغییر مهم اینجاست: منتظر می‌مانیم تا درگاه وصل شود
        bool isReady = await EnsureInitializedAsync();
        if (!isReady)
        {
            callback?.Invoke(new PurchaseTransaction { productId = productId, errorMessage = "Billing is not available or not initialized", status = PurchaseStatus.Failed });
            return;
        }

        LogToFile("Calling payment.Purchase...");

        var result = await payment.Purchase(productId, payload: payload);

        if (result.status == BZStatus.Success)
        {
            var purchase = result.data;
            LogToFile($"Purchase SUCCESS: {purchase.productId}, Token: {purchase.purchaseToken}");

            orderIdToTokenMap[payload] = purchase.purchaseToken;

            callback?.Invoke(new PurchaseTransaction()
            {
                productId = purchase.productId,
                receipt = purchase.purchaseToken,
                payload = purchase.payload,
                status = PurchaseStatus.Purchased,
                transactionId = payload,
                purchaseDate = DateTime.UtcNow
            });
        }
        else
        {
            LogToFile($"Purchase FAILED/CANCELLED: {result.message}");

            // Bazaar can report a failure without a message.
            string failure = (result.message ?? "").ToLowerInvariant();

            if (result.status == BZStatus.Canceled || failure.Contains("cancel"))
            {
                callback?.Invoke(new PurchaseTransaction() { status = PurchaseStatus.Cancelled });
            }
            else if (failure.Contains("owned"))
            {
                LogToFile("Item already owned detected! Triggering RecoverPendingPurchases...");
                try { ShopManager.RecoverPendingPurchases(); } catch { }
                callback?.Invoke(new PurchaseTransaction() { errorMessage = "در حال بازگردانی خرید قبلی... لطفا چند ثانیه دیگر صبر کنید.", status = PurchaseStatus.Failed });
            }
            else
            {
                callback?.Invoke(new PurchaseTransaction() { errorMessage = result.message, status = PurchaseStatus.Failed });
            }
        }
    }

    public async void ConsumeProduct(string productId, string transactionId, PurchaseCallback callback)
    {
        LogToFile($"ConsumeProduct called: {productId} with transactionId: {transactionId}");

        // 🔥 تغییر مهم اینجاست
        bool isReady = await EnsureInitializedAsync();
        if (!isReady)
        {
            callback?.Invoke(new PurchaseTransaction { productId = productId, errorMessage = "Billing not available", status = PurchaseStatus.Failed });
            return;
        }

        if (orderIdToTokenMap.TryGetValue(transactionId, out string tokenToConsume))
        {
            var result = await payment.Consume(tokenToConsume);

            if (result.status == BZStatus.Success)
            {
                LogToFile($"Consume SUCCESS: {productId}");
                callback?.Invoke(new PurchaseTransaction()
                {
                    productId = productId,
                    transactionId = transactionId,
                    status = PurchaseStatus.Purchased,
                    receipt = tokenToConsume,
                    purchaseDate = DateTime.UtcNow,
                });
            }
            else
            {
                LogToFile($"Consume FAILED: {result.message}");
                callback?.Invoke(new PurchaseTransaction { errorMessage = result.message, status = PurchaseStatus.Failed });
            }
        }
        else
        {
            LogToFile($"Token for OrderId {transactionId} not mapped. Cannot consume!");
            callback?.Invoke(new PurchaseTransaction { errorMessage = "Purchase token missing locally", status = PurchaseStatus.Failed });
        }
    }

    public async void RestorePurchases(RestorePurchasesCallback callback)
    {
        LogToFile("=== RestorePurchases called ===");

        // 🔥 تغییر مهم اینجاست
        bool isReady = await EnsureInitializedAsync();
        if (!isReady)
        {
            callback?.Invoke(null, "Billing is not available");
            return;
        }

        var result = await payment.GetPurchases();

        if (result.status == BZStatus.Success)
        {
            var restoredTxs = new List<PurchaseTransaction>();
            foreach (var p in result.data)
            {
                string safeOrderId = !string.IsNullOrEmpty(p.payload) ? p.payload : p.productId;
                orderIdToTokenMap[safeOrderId] = p.purchaseToken;

                restoredTxs.Add(new PurchaseTransaction()
                {
                    productId = p.productId,
                    receipt = p.purchaseToken,
                    payload = p.payload,
                    status = PurchaseStatus.Purchased,
                    purchaseDate = DateTime.UtcNow,
                    transactionId = safeOrderId,
                });
            }
            callback?.Invoke(restoredTxs, null);
        }
        else
        {
            callback?.Invoke(null, result.message);
        }
    }

    public string GetLocalizedPrice(string productId)
    {
        // حل خطای CS1061: متغیر شناسه محصول در کلاس SKUDetails پولکی با نام sku تعریف شده است
        var item = bazaarSkuInfos.FirstOrDefault(i => i.sku == productId);
        if (item != null)
        {
            return item.price;
        }
        return "???";
    }

    private static string[] GetProductIdsForInventory()
    {
        List<string> productIds = new List<string>
        {
            "gem1", "gem2", "gem3", "gem4", "gem5", "gem6",
            "bundle1", "bundle2", "bundle3", "goldenpath2",
            "booster_bronze", "booster_silver", "booster_gold"
        };

        string offerProductId = SpecialOfferManager.ProductId;
        if (!string.IsNullOrWhiteSpace(offerProductId) && !productIds.Contains(offerProductId))
            productIds.Add(offerProductId);

        return productIds.ToArray();
    }

    public void Disconnect()
    {
        if (payment != null)
        {
            payment.Disconnect();
            _isInitialized = false;
            LogToFile("Disconnected from Bazaar.");
        }
    }

    void OnApplicationQuit()
    {
        Disconnect();
    }

    public string GatewayName() => "bazaar";

    public void OpenStorePage()
    {
        string packageName = Application.identifier;
        string url = "bazaar://details?id=" + packageName;
        try { Application.OpenURL(url); } catch { Application.OpenURL("https://cafebazaar.ir/app/" + packageName); }
    }

    public void OpenUpdateStorePage()
    {
        BazaarUpdateBridge.OpenUpdate();
    }

    public void OpenRateStorePage()
    {
        string packageName = Application.identifier;
        string url = "bazaar://details?id=" + packageName;
        try { Application.OpenURL(url); } catch { Application.OpenURL("https://cafebazaar.ir/app/" + packageName); }
    }

    private void SaveStateWithServer()
    {
        try
        {
            var data = flexData;
            if (data == null) return;

            data["initialized"].asBool = _isInitialized;
            data["error"].asString = error;
            data["time"].asDatetime = DateTime.UtcNow;
        }
        catch (Exception e)
        {
            LogToFile($"WARNING: Failed to save state: {e.Message}");
        }
    }
}
