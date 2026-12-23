using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyketPlugin;
using UnityEngine;
using Tetra;
using Tetra.Data;

public class MyketStoreBridge : MonoBehaviour, IStoreBridge
{
    public static MyketStoreBridge Instance { get; private set; } // اضافه شدن سینگلتون

    private static string logPath;

    static MyketStoreBridge()
    {
        logPath = Path.Combine(Application.persistentDataPath, "myket_debug.txt");
        File.WriteAllText(logPath, $"=== MyketStoreBridge Log Started {DateTime.Now} ===\n");
    }

    private static void LogToFile(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}\n";
        File.AppendAllText(logPath, line);
        Debug.Log($"[Myket] {message}");
    }

    private FlexData flexData
    {
        get
        {
            try
            {
                return TetraServer.ClientFlexData["myket"];
            }
            catch
            {
                LogToFile("WARNING: ClientFlexData not available yet");
                return null;
            }
        }
    }

    private bool _isInitialized = false;
    private bool _isAvailable = false;
    private bool _isInitializing = false;

    public bool IsInitialized => _isInitialized;
    public bool IsAvailable => _isAvailable;

    private string RSA = "MIGfMA0GCSqGSIb3DQEBAQUAA4GNADCBiQKBgQCd+u1nVl4TO276YXuMcwME8T9NNvTjHsAhjZN1jBJ5a2ERDTk1DR4cNZlE53iXcSLloAwxSs5txB7u7bpYM9WMtXmHrjeGfqIHwjuOjlsimh4b6ynefkNWFptFm7k76RAP9KCblZPXgzOPHQ0xEPXr10QezEshEWa4GufAqczqhQIDAQAB";

    private List<MyketSkuInfo> myketSkuInfos = new List<MyketSkuInfo>();

    private Queue<PendingPurchaseOperation> pendingPurchaseOperations = new Queue<PendingPurchaseOperation>();
    private Queue<PendingConsumeOperation> pendingConsumeOperations = new Queue<PendingConsumeOperation>();
    private Queue<PendingRestoreOperation> pendingRestoreOperations = new Queue<PendingRestoreOperation>();

    private Coroutine initializationTimeoutCoroutine = null;
    private const float INITIALIZATION_TIMEOUT = 10f;

    private string error;

    // Billing SDK 2.x consumes a purchase object, not just a product id.
    private readonly Dictionary<string, MyketPurchase> ownedPurchases = new Dictionary<string, MyketPurchase>();

    // The SDK rejects a query, purchase or consume while another one is running, so run them in turn.
    private enum NativeOperation { None, Query, Purchase, Consume }

    private const float NATIVE_OPERATION_TIMEOUT = 30f;
    private const float NATIVE_PURCHASE_TIMEOUT = 600f;

    private readonly Queue<KeyValuePair<NativeOperation, Action>> nativeOperations =
        new Queue<KeyValuePair<NativeOperation, Action>>();
    private NativeOperation activeOperation = NativeOperation.None;
    private float activeOperationDeadline;

    private void RunNative(NativeOperation operation, Action call)
    {
        nativeOperations.Enqueue(new KeyValuePair<NativeOperation, Action>(operation, call));
        RunNextNative();
    }

    private void RunNextNative()
    {
        while (activeOperation == NativeOperation.None && nativeOperations.Count > 0)
        {
            var next = nativeOperations.Dequeue();
            activeOperation = next.Key;
            activeOperationDeadline = Time.realtimeSinceStartup +
                (next.Key == NativeOperation.Purchase ? NATIVE_PURCHASE_TIMEOUT : NATIVE_OPERATION_TIMEOUT);
            try
            {
                next.Value();
            }
            catch (Exception e)
            {
                LogToFile($"ERROR in Myket {next.Key}: {e.Message}");
                FinishNative(next.Key, e.Message);
            }
        }
    }

    private void EndNative(NativeOperation operation)
    {
        if (activeOperation != operation) return;
        activeOperation = NativeOperation.None;
        RunNextNative();
    }

    // Reports a failure to whoever started the operation, then lets the next one run.
    private void FinishNative(NativeOperation operation, string message)
    {
        switch (operation)
        {
            case NativeOperation.Query: Myket_queryInventoryFailedEvent(message); break;
            case NativeOperation.Purchase: Myket_purchaseFailedEvent(message); break;
            case NativeOperation.Consume: Myket_consumePurchaseFailedEvent(message); break;
        }
    }

    void Update()
    {
        if (activeOperation == NativeOperation.None || Time.realtimeSinceStartup < activeOperationDeadline) return;
        LogToFile($"WARNING: Myket {activeOperation} did not answer in time");
        FinishNative(activeOperation, "Myket did not respond");
    }

    private void QueryInventory(RestorePurchasesCallback callback)
    {
        RunNative(NativeOperation.Query, () =>
        {
            restorePurchasesCallback = callback;
            MyketIAB.queryInventory(GetInventoryProductIds());
        });
    }

    private void RememberPurchase(MyketPurchase purchase)
    {
        if (!string.IsNullOrEmpty(purchase.ProductId)) ownedPurchases[purchase.ProductId] = purchase;
    }

    private class PendingPurchaseOperation
    {
        public string productId;
        public string payload;
        public PurchaseCallback callback;
    }

    private class PendingConsumeOperation
    {
        public string productId;
        public string transactionId;
        public PurchaseCallback callback;
    }

    private class PendingRestoreOperation
    {
        public RestorePurchasesCallback callback;
    }

    // 🔥 تغییر مهم: حذف آبجکت‌های تکراری هنگام لود مجدد سین
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            LogToFile("Duplicate MyketStoreBridge detected! Destroying it.");
            Destroy(this.gameObject);
            return;
        }

        Instance = this;
        this.gameObject.name = "MyketIABEventListener"; // نامگذاری دقیق برای دریافت پیام‌های مایکت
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
        try
        {
            ShopManager.RecoverPendingPurchases();
        }
        catch (Exception e)
        {
            LogToFile($"Failed to RecoverPendingPurchases on resume: {e.Message}");
        }
    }

    public void Init()
    {
        LogToFile("=== Init Started ===");

        if (_isInitializing || _isInitialized)
        {
            LogToFile("WARNING: Already initialized or initializing");
            return;
        }

        _isInitializing = true;
        _isInitialized = false;
        _isAvailable = false;

        IABEventManager.billingNotSupportedEvent -= Myket_billingNotSupportedEvent;
        IABEventManager.billingNotSupportedEvent += Myket_billingNotSupportedEvent;

        IABEventManager.billingSupportedEvent -= Myket_billingSupportedEvent;
        IABEventManager.billingSupportedEvent += Myket_billingSupportedEvent;

        IABEventManager.purchaseSucceededEvent -= Myket_purchaseSucceededEvent;
        IABEventManager.purchaseSucceededEvent += Myket_purchaseSucceededEvent;

        IABEventManager.purchaseFailedEvent -= Myket_purchaseFailedEvent;
        IABEventManager.purchaseFailedEvent += Myket_purchaseFailedEvent;

        IABEventManager.consumePurchaseSucceededEvent -= Myket_consumePurchaseSucceededEvent;
        IABEventManager.consumePurchaseSucceededEvent += Myket_consumePurchaseSucceededEvent;

        IABEventManager.consumePurchaseFailedEvent -= Myket_consumePurchaseFailedEvent;
        IABEventManager.consumePurchaseFailedEvent += Myket_consumePurchaseFailedEvent;

        IABEventManager.queryInventorySucceededEvent -= Myket_queryInventorySucceededEvent;
        IABEventManager.queryInventorySucceededEvent += Myket_queryInventorySucceededEvent;

        IABEventManager.queryInventoryFailedEvent -= Myket_queryInventoryFailedEvent;
        IABEventManager.queryInventoryFailedEvent += Myket_queryInventoryFailedEvent;

        LogToFile("Event handlers registered safely");

        try
        {
            LogToFile($"Calling MyketIAB.init with RSA key length: {RSA.Length}");
            MyketIAB.init(RSA);
            LogToFile("MyketIAB.init called successfully");
        }
        catch (Exception e)
        {
            LogToFile($"ERROR in MyketIAB.init: {e.Message}");
            _isInitializing = false;
            _isAvailable = false;
        }
    }

    private void Myket_queryInventoryFailedEvent(string obj)
    {
        LogToFile($"QueryInventory FAILED: {obj}");
        var callback = restorePurchasesCallback;
        restorePurchasesCallback = null;
        EndNative(NativeOperation.Query);
        callback?.Invoke(null, obj);
    }

    private void Myket_queryInventorySucceededEvent(List<MyketPurchase> list1, List<MyketSkuInfo> myketSkuInfos)
    {
        this.myketSkuInfos = myketSkuInfos;
        LogToFile($"QueryInventory SUCCESS: {list1.Count} purchases, {myketSkuInfos.Count} SKUs");
        foreach (var purchase in list1) RememberPurchase(purchase);

        var callback = restorePurchasesCallback;
        restorePurchasesCallback = null;
        EndNative(NativeOperation.Query);
        callback?.Invoke(list1.Select(i =>
        new PurchaseTransaction()
        {
            productId = i.ProductId,
            receipt = i.PurchaseToken,
            payload = i.DeveloperPayload,
            status = PurchaseStatus.Purchased,
            purchaseDate = DateTime.UtcNow,
            transactionId = i.OrderId,
        }).ToList(), null);
    }

    private void Myket_consumePurchaseFailedEvent(string obj)
    {
        LogToFile($"ConsumePurchase FAILED: {obj}");
        var callback = consumeProductPurchaseCallback;
        consumeProductPurchaseCallback = null;
        EndNative(NativeOperation.Consume);
        callback?.Invoke(new PurchaseTransaction
        {
            errorMessage = obj,
            status = PurchaseStatus.Failed
        });
    }

    private void Myket_consumePurchaseSucceededEvent(MyketPurchase purchase)
    {
        LogToFile($"ConsumePurchase SUCCESS: {purchase.ProductId}");
        ownedPurchases.Remove(purchase.ProductId);
        var callback = consumeProductPurchaseCallback;
        consumeProductPurchaseCallback = null;
        EndNative(NativeOperation.Consume);
        callback?.Invoke(new PurchaseTransaction()
        {
            productId = purchase.ProductId,
            transactionId = purchase.OrderId,
            payload = purchase.DeveloperPayload,
            status = PurchaseStatus.Purchased,
            receipt = purchase.PurchaseToken,
            purchaseDate = DateTime.UtcNow,
        });
    }

    private void Myket_purchaseFailedEvent(string obj)
    {
        LogToFile($"Purchase FAILED: {obj}");
        var callback = purchaseCallback;
        purchaseCallback = null;
        EndNative(NativeOperation.Purchase);

        if (obj != null && obj.Contains("User canceled"))
        {
            LogToFile("Purchase cancelled by user");
            callback?.Invoke(new PurchaseTransaction() { status = PurchaseStatus.Cancelled });
        }
        else if (obj != null && obj.ToLower().Contains("already owned"))
        {
            LogToFile("Item already owned detected! Triggering RecoverPendingPurchases...");
            try { ShopManager.RecoverPendingPurchases(); } catch { }
            callback?.Invoke(new PurchaseTransaction() { errorMessage = "در حال بازگردانی خرید قبلی... لطفا چند ثانیه دیگر صبر کنید.", status = PurchaseStatus.Failed });
        }
        else
        {
            callback?.Invoke(new PurchaseTransaction() { errorMessage = obj, status = PurchaseStatus.Failed });
        }
    }

    private void Myket_purchaseSucceededEvent(MyketPurchase purchase)
    {
        LogToFile($"Purchase SUCCESS: {purchase.ProductId}, Token: {(purchase.PurchaseToken != null ? "Yes" : "No")}");
        RememberPurchase(purchase);
        var callback = purchaseCallback;
        purchaseCallback = null;
        EndNative(NativeOperation.Purchase);
        callback?.Invoke(new PurchaseTransaction()
        {
            productId = purchase.ProductId,
            receipt = purchase.PurchaseToken,
            purchaseDate = DateTime.UtcNow,
            status = PurchaseStatus.Purchased,
            transactionId = purchase.OrderId,
        });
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

    private void Myket_billingSupportedEvent()
    {
        LogToFile("=== Billing SUPPORTED - Initialization complete ===");
        error = "";

        _isInitialized = true;
        _isAvailable = true;
        _isInitializing = false;

        if (initializationTimeoutCoroutine != null)
        {
            StopCoroutine(initializationTimeoutCoroutine);
            initializationTimeoutCoroutine = null;
        }

        LogToFile("Calling queryInventory to get SKU details...");
        QueryInventory(null);

        ProcessPendingOperations();
        SaveStateWithServer();
    }

    private void Myket_billingNotSupportedEvent(string obj)
    {
        LogToFile($"=== Billing NOT SUPPORTED: {obj} ===");
        error = "Billing not supported - " + obj;

        _isInitialized = true;
        _isAvailable = false;
        _isInitializing = false;

        if (initializationTimeoutCoroutine != null)
        {
            StopCoroutine(initializationTimeoutCoroutine);
            initializationTimeoutCoroutine = null;
        }

        FailPendingOperations("Billing not supported: " + obj);
        SaveStateWithServer();
    }

    PurchaseCallback consumeProductPurchaseCallback;
    public void ConsumeProduct(string productId, string transactionId, PurchaseCallback callback)
    {
        LogToFile($"ConsumeProduct called: {productId}");

        if (!_isInitialized)
        {
            if (!_isInitializing)
            {
                LogToFile("ConsumeProduct before Init - initializing now");
                Init();
            }

            pendingConsumeOperations.Enqueue(new PendingConsumeOperation
            {
                productId = productId,
                transactionId = transactionId,
                callback = callback
            });

            if (initializationTimeoutCoroutine == null)
            {
                initializationTimeoutCoroutine = StartCoroutine(InitializationTimeoutHandler());
            }
            return;
        }

        if (!_isAvailable)
        {
            LogToFile("ERROR: Billing not available");
            callback?.Invoke(new PurchaseTransaction
            {
                productId = productId,
                errorMessage = "Billing is not available",
                status = PurchaseStatus.Failed
            });
            return;
        }

        if (!ownedPurchases.TryGetValue(productId, out MyketPurchase purchase))
        {
            // Still owned in Myket, so the next recovery pass finds and consumes it.
            LogToFile($"ERROR: No Myket purchase known for {productId}");
            callback?.Invoke(new PurchaseTransaction
            {
                productId = productId,
                errorMessage = "Purchase not found",
                status = PurchaseStatus.Failed
            });
            return;
        }

        RunNative(NativeOperation.Consume, () =>
        {
            consumeProductPurchaseCallback = callback;
            MyketIAB.consumeProduct(productId, purchase);
        });
    }

    public void Disconnect() { }

    public string GetLocalizedPrice(string productId)
    {
        var item = myketSkuInfos.FirstOrDefault(i => i.ProductId == productId);
        if (item != null)
        {
            LogToFile($"GetLocalizedPrice for {productId}: {item.Price}");
            return item.Price;
        }

        LogToFile($"GetLocalizedPrice for {productId}: NOT FOUND");
        return "???";
    }

    public void OpenRateStorePage()
    {
        string packageName = Application.identifier;
        string url = "market://details?id=" + packageName;
        LogToFile($"OpenRateStorePage: {url}");
        try { Application.OpenURL(url); }
        catch { Application.OpenURL("https://myket.ir/app/" + packageName); }
    }

    public void OpenStorePage()
    {
        string packageName = Application.identifier;
        string url = "market://details?id=" + packageName;
        LogToFile($"OpenStorePage: {url}");
        try { Application.OpenURL(url); }
        catch { Application.OpenURL("https://myket.ir/app/" + packageName); }
    }

    public void OpenUpdateStorePage()
    {
        UpdateManager.OpenMyketUpdate();
    }

    public void OpenCommentStorePage()
    {
        string packageName = Application.identifier;
        string url = "myket://comment?id=" + packageName;
        LogToFile($"OpenCommentStorePage: {url}");
        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (AndroidJavaClass unityClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject currentActivity = unityClass.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
            using (AndroidJavaClass uriClass = new AndroidJavaClass("android.net.Uri"))
            {
                AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent");
                string action = intentClass.GetStatic<string>("ACTION_VIEW");
                intent.Call<AndroidJavaObject>("setAction", action);
                AndroidJavaObject uri = uriClass.CallStatic<AndroidJavaObject>("parse", url);
                intent.Call<AndroidJavaObject>("setData", uri);
                currentActivity.Call("startActivity", intent);
            }
#else
            Application.OpenURL(url);
#endif
        }
        catch (Exception e) { LogToFile($"ERROR opening comment page: {e.Message}"); }
    }

    PurchaseCallback purchaseCallback;
    public void PurchaseProduct(string productId, string payload, PurchaseCallback callback)
    {
        LogToFile($"=== PurchaseProduct: {productId} ===");

        if (!_isInitialized)
        {
            LogToFile($"Not initialized (Initializing: {_isInitializing})");
            if (!_isInitializing)
            {
                LogToFile("Calling Init() now");
                Init();
            }

            pendingPurchaseOperations.Enqueue(new PendingPurchaseOperation
            {
                productId = productId,
                payload = payload,
                callback = callback
            });
            LogToFile($"Queued purchase. Pending count: {pendingPurchaseOperations.Count}");

            if (initializationTimeoutCoroutine == null)
            {
                initializationTimeoutCoroutine = StartCoroutine(InitializationTimeoutHandler());
            }
            return;
        }

        if (!_isAvailable)
        {
            LogToFile("ERROR: Billing not available");
            callback?.Invoke(new PurchaseTransaction
            {
                productId = productId,
                errorMessage = "Billing is not available",
                status = PurchaseStatus.Failed
            });
            return;
        }

        RunNative(NativeOperation.Purchase, () =>
        {
            purchaseCallback = callback;
            LogToFile("Calling MyketIAB.purchaseProduct...");
            MyketIAB.purchaseProduct(productId, payload);
        });
    }

    RestorePurchasesCallback restorePurchasesCallback;
    public void RestorePurchases(RestorePurchasesCallback callback)
    {
        LogToFile("=== RestorePurchases called ===");

        if (!_isInitialized)
        {
            if (!_isInitializing)
            {
                LogToFile("RestorePurchases before Init - initializing now");
                Init();
            }

            pendingRestoreOperations.Enqueue(new PendingRestoreOperation { callback = callback });

            if (initializationTimeoutCoroutine == null)
            {
                initializationTimeoutCoroutine = StartCoroutine(InitializationTimeoutHandler());
            }
            return;
        }

        if (!_isAvailable)
        {
            LogToFile("ERROR: Billing not available");
            callback?.Invoke(null, "Billing is not available");
            return;
        }

        LogToFile("Calling MyketIAB.queryInventory...");
        QueryInventory(callback);
    }

    private static string[] GetInventoryProductIds()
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

    public string GatewayName() => "myket";

    private void ProcessPendingOperations()
    {
        LogToFile($"Processing pending operations - Purchases: {pendingPurchaseOperations.Count}, Consumes: {pendingConsumeOperations.Count}, Restores: {pendingRestoreOperations.Count}");

        while (pendingPurchaseOperations.Count > 0)
        {
            var op = pendingPurchaseOperations.Dequeue();
            PurchaseProduct(op.productId, op.payload, op.callback);
        }

        while (pendingConsumeOperations.Count > 0)
        {
            var op = pendingConsumeOperations.Dequeue();
            ConsumeProduct(op.productId, op.transactionId, op.callback);
        }

        while (pendingRestoreOperations.Count > 0)
        {
            var op = pendingRestoreOperations.Dequeue();
            RestorePurchases(op.callback);
        }
    }

    private void FailPendingOperations(string errorMessage)
    {
        LogToFile($"Failing all pending operations: {errorMessage}");

        while (pendingPurchaseOperations.Count > 0)
        {
            var op = pendingPurchaseOperations.Dequeue();
            op.callback?.Invoke(new PurchaseTransaction { errorMessage = errorMessage, status = PurchaseStatus.Failed });
        }

        while (pendingConsumeOperations.Count > 0)
        {
            var op = pendingConsumeOperations.Dequeue();
            op.callback?.Invoke(new PurchaseTransaction { productId = op.productId, errorMessage = errorMessage, status = PurchaseStatus.Failed });
        }

        while (pendingRestoreOperations.Count > 0)
        {
            var op = pendingRestoreOperations.Dequeue();
            op.callback?.Invoke(null, errorMessage);
        }
    }

    private IEnumerator InitializationTimeoutHandler()
    {
        LogToFile("Initialization timeout handler started");
        float elapsed = 0f;

        while (!_isInitialized && elapsed < INITIALIZATION_TIMEOUT)
        {
            yield return new WaitForSeconds(0.1f);
            elapsed += 0.1f;
        }

        if (!_isInitialized)
        {
            LogToFile($"ERROR: Initialization timeout after {INITIALIZATION_TIMEOUT}s");
            error = $"Initialization timeout after {INITIALIZATION_TIMEOUT} seconds";
            _isInitializing = false;
            initializationTimeoutCoroutine = null;
            FailPendingOperations("Initialization timeout");
        }
        else
        {
            LogToFile("Initialization completed before timeout");
            initializationTimeoutCoroutine = null;
        }
    }

    public static string GetLogPath() => logPath;
}
