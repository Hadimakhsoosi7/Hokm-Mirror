using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Tetra;
using Tetra.Data;

/// <summary>
/// Store bridge for the Direct_Android build. Payment happens in the browser through the
/// Tetra ZarinPal link; rewards are granted only by the server after ValidPurchase.
/// </summary>
public class WebStoreBridge : MonoBehaviour, IStoreBridge
{
    private const string StoreEntityName = "DirectStore";
    private const string StoreEntityGroup = "Manager";
    private const string PendingOrdersKey = "WebStore_PendingOrders";
    private const string ReturnScheme = "hokmbaz://";
    private const string ReturnUrl = "hokmbaz://gamelink";
    private const double PendingOrderLifetimeHours = 24;
    private const float DeepLinkWaitSeconds = 3f;
    private const double RetryCooldownSeconds = 15;

    public const string NotConfirmedMessage =
        "پرداخت هنوز تأیید نشده است. اگر پرداخت را انجام داده‌اید کمی صبر کنید و فروشگاه را دوباره باز کنید.";

    public class WebOrder
    {
        public string OrderId;
        public string ProductId;
        public string Zarinpal_link;
        public string Payment_link;
        public FlexData ProductFlexData;

        public static WebOrder Parse(JObject order)
        {
            string flexJson = order["ProductFlexData"]?.Value<string>();
            return new WebOrder
            {
                OrderId = order["OrderId"]?.Value<string>(),
                ProductId = order["ProductId"]?.Value<string>(),
                Zarinpal_link = order["Zarinpal_link"]?.Value<string>(),
                Payment_link = order["Payment_link"]?.Value<string>(),
                ProductFlexData = string.IsNullOrEmpty(flexJson) ? null : FlexData.Parse(JObject.Parse(flexJson))
            };
        }
    }

    [Serializable]
    private class PendingOrder
    {
        public string accountId;
        public string orderId;
        public string productId;
        public long createdUtcTicks;
    }

    [Serializable]
    private class PendingOrderList
    {
        public List<PendingOrder> orders = new List<PendingOrder>();
    }

    private readonly Dictionary<string, DateTime> lastValidationAttempts = new Dictionary<string, DateTime>();

    private PendingOrder activeOrder;
    private PurchaseCallback activeCallback;
    private bool leftAppForPayment;
    private Coroutine returnRoutine;

    public bool IsInitialized => true;
    public bool IsAvailable => true;

    private void Awake()
    {
        Application.deepLinkActivated += OnDeepLinkActivated;
    }

    private void OnDestroy()
    {
        Application.deepLinkActivated -= OnDeepLinkActivated;
    }

    public void Init()
    {
    }

    public static void RequestPrices(Action<Dictionary<string, int>> onSuccess, Action<string> onError)
    {
        CallStoreRpc("GetPrices", new FlexData(),
            result => onSuccess?.Invoke(((JObject)result["Prices"]).ToObject<Dictionary<string, int>>()),
            onError);
    }

    // Orders go through Manager/DirectStore so the amount comes from the Webshop LiveScript.
    public static void RequestPreOrder(string productId, FlexData productFlexData, Action<WebOrder> onSuccess, Action<string> onError)
    {
        var request = new FlexData();
        request["ProductId"].asString = productId;
        request["SpecialOfferId"].asString = productFlexData["SpecialOfferId"].asStringDef("");

        CallStoreRpc("PreOrder", request,
            result => onSuccess?.Invoke(WebOrder.Parse((JObject)result["Order"])),
            onError);
    }

    private static void CallStoreRpc(string method, FlexData request, Action<JObject> onSuccess, Action<string> onError)
    {
        Entity store = TetraServer.EntityManager.GetEntity(StoreEntityName, StoreEntityGroup) ??
                       new Entity { name = StoreEntityName, group = StoreEntityGroup, properties = Array.Empty<Property>() };

        store.RPC(method, (Action<RPCCallBack>)(callback =>
        {
            if (!callback.Success)
            {
                onError?.Invoke(callback.Error);
                return;
            }

            JObject result = JObject.Parse(callback.Value);
            if (result["Success"]?.Value<bool>() != true)
            {
                onError?.Invoke(result["Error"]?.Value<string>());
                return;
            }

            onSuccess?.Invoke(result);
        }), request);
    }

    public static void RequestValidPurchase(string orderId, string marketPurchaseToken, Action<WebOrder> onSuccess, Action<string> onError)
    {
        var input = new JObject
        {
            ["OrderId"] = orderId,
            ["MarketPurchaseToken"] = marketPurchaseToken
        };
        SendOrderRequest("Purchase.ValidPurchase", input, onSuccess, onError);
    }

    private static void SendOrderRequest(string requestName, JObject input, Action<WebOrder> onSuccess, Action<string> onError)
    {
        TetraServer.Request(requestName, input, response =>
        {
            JObject result = response.result;
            if (result?["Success"]?.Value<bool>() != true)
            {
                onError?.Invoke(result?["Error"]?.Value<string>());
                return;
            }

            onSuccess?.Invoke(WebOrder.Parse((JObject)result["Order"]));
        });
    }

    public void BeginPayment(WebOrder order, PurchaseCallback callback)
    {
        string paymentLink = !string.IsNullOrEmpty(order.Payment_link)
            ? NormalizeLink(order.Payment_link) + "&callbackUrl=" + Uri.EscapeDataString(ReturnUrl)
            : NormalizeLink(order.Zarinpal_link);
        if (string.IsNullOrEmpty(paymentLink))
        {
            callback?.Invoke(new PurchaseTransaction
            {
                transactionId = order.OrderId,
                productId = order.ProductId,
                payload = order.OrderId,
                status = PurchaseStatus.Failed,
                errorMessage = "لینک پرداخت از سرور دریافت نشد."
            });
            return;
        }

        activeOrder = new PendingOrder
        {
            accountId = TetraServer.AccountId,
            orderId = order.OrderId,
            productId = order.ProductId,
            createdUtcTicks = DateTime.UtcNow.Ticks
        };
        activeCallback = callback;
        leftAppForPayment = false;

        SavePendingOrder(activeOrder);
        Application.OpenURL(paymentLink);
    }

    public void PurchaseProduct(string productId, string payload, PurchaseCallback callback)
    {
        callback?.Invoke(new PurchaseTransaction
        {
            productId = productId,
            payload = payload,
            status = PurchaseStatus.Failed,
            errorMessage = "Use BeginPayment for web purchases."
        });
    }

    public void ConsumeProduct(string productId, string transactionId, PurchaseCallback callback)
    {
        RemovePendingOrder(transactionId);
        lastValidationAttempts.Remove(transactionId);

        callback?.Invoke(new PurchaseTransaction
        {
            transactionId = transactionId,
            productId = productId,
            payload = transactionId,
            status = PurchaseStatus.Purchased
        });
    }

    public void RestorePurchases(RestorePurchasesCallback callback)
    {
        var list = LoadPendingOrders();
        var transactions = new List<PurchaseTransaction>();
        DateTime now = DateTime.UtcNow;
        bool removedExpired = list.orders.RemoveAll(IsExpired) > 0;

        if (removedExpired)
            SavePendingOrders(list);

        foreach (var order in list.orders)
        {
            if (order.accountId != TetraServer.AccountId)
                continue;
            if (activeOrder != null && activeOrder.orderId == order.orderId)
                continue;
            if (lastValidationAttempts.TryGetValue(order.orderId, out DateTime lastAttempt) &&
                (now - lastAttempt).TotalSeconds < RetryCooldownSeconds)
                continue;

            lastValidationAttempts[order.orderId] = now;
            transactions.Add(new PurchaseTransaction
            {
                transactionId = order.orderId,
                productId = order.productId,
                payload = order.orderId,
                status = PurchaseStatus.Restored
            });
        }

        callback?.Invoke(transactions, null);
    }

    public string GetLocalizedPrice(string productId)
    {
        return ShopManager.GetLocalizedPrice(productId);
    }

    public void OpenStorePage()
    {
    }

    public void OpenUpdateStorePage()
    {
    }

    public void OpenRateStorePage()
    {
    }

    public string GatewayName()
    {
        return "ZarinPal";
    }

    public void Disconnect()
    {
    }

    private void OnApplicationPause(bool paused)
    {
        HandleAppStateChanged(!paused);
    }

    private void OnApplicationFocus(bool focused)
    {
        HandleAppStateChanged(focused);
    }

    private void HandleAppStateChanged(bool isInApp)
    {
        if (activeOrder == null)
            return;

        if (!isInApp)
        {
            leftAppForPayment = true;
            return;
        }

        if (leftAppForPayment && returnRoutine == null)
            returnRoutine = StartCoroutine(FinishWithoutDeepLink());
    }

    // The player may have paid even without the deep link, so the server decides. An unpaid order
    // only gets "not confirmed" and stays pending for the next check on shop open or login.
    private IEnumerator FinishWithoutDeepLink()
    {
        yield return new WaitForSecondsRealtime(DeepLinkWaitSeconds);
        returnRoutine = null;

        if (activeOrder == null)
            yield break;

        lastValidationAttempts[activeOrder.orderId] = DateTime.UtcNow;
        CompleteActivePayment(PurchaseStatus.Purchased, null);
    }

    private void OnDeepLinkActivated(string url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith(ReturnScheme, StringComparison.OrdinalIgnoreCase))
            return;

        if (activeOrder != null)
        {
            lastValidationAttempts[activeOrder.orderId] = DateTime.UtcNow;
            CompleteActivePayment(PurchaseStatus.Purchased, null);
        }
        else if (TetraServer.IsOnline)
        {
            ShopManager.RecoverPendingPurchases();
        }
    }

    private void CompleteActivePayment(PurchaseStatus status, string errorMessage)
    {
        if (returnRoutine != null)
        {
            StopCoroutine(returnRoutine);
            returnRoutine = null;
        }

        PendingOrder order = activeOrder;
        PurchaseCallback callback = activeCallback;
        activeOrder = null;
        activeCallback = null;
        leftAppForPayment = false;

        callback?.Invoke(new PurchaseTransaction
        {
            transactionId = order.orderId,
            productId = order.productId,
            payload = order.orderId,
            status = status,
            purchaseDate = DateTime.UtcNow,
            errorMessage = errorMessage
        });
    }

    private static string NormalizeLink(string link)
    {
        if (string.IsNullOrWhiteSpace(link))
            return null;

        link = link.Trim();
        return link.Contains("://") ? link : "https://" + link;
    }

    private static bool IsExpired(PendingOrder order)
    {
        return (DateTime.UtcNow - new DateTime(order.createdUtcTicks, DateTimeKind.Utc)).TotalHours > PendingOrderLifetimeHours;
    }

    private static PendingOrderList LoadPendingOrders()
    {
        string json = PlayerPrefs.GetString(PendingOrdersKey, "");
        if (string.IsNullOrEmpty(json))
            return new PendingOrderList();

        try
        {
            return JsonUtility.FromJson<PendingOrderList>(json) ?? new PendingOrderList();
        }
        catch (ArgumentException exception)
        {
            Debug.LogWarning("[WebStore] Could not read pending orders: " + exception.Message);
            return new PendingOrderList();
        }
    }

    private static void SavePendingOrders(PendingOrderList list)
    {
        PlayerPrefs.SetString(PendingOrdersKey, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }

    private static void SavePendingOrder(PendingOrder order)
    {
        var list = LoadPendingOrders();
        list.orders.RemoveAll(existing => existing.orderId == order.orderId);
        list.orders.Add(order);
        SavePendingOrders(list);
    }

    private static void RemovePendingOrder(string orderId)
    {
        var list = LoadPendingOrders();
        if (list.orders.RemoveAll(order => order.orderId == orderId) > 0)
            SavePendingOrders(list);
    }
}
