using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// Represents the status of a purchase
/// </summary>
public enum PurchaseStatus
{
    Pending,
    Purchased,
    Failed,
    Cancelled,
    Refunded,
    Restored
}
/// <summary>
/// Represents a product in the store
/// </summary>
[System.Serializable]
public class StoreProduct
{
    public string productId;
    public string title;
    public string description;
    public string price;
    public string priceCurrencyCode;
    public decimal priceAmount;
    public bool isConsumable;
    public bool isOwned;
}

/// <summary>
/// Represents a purchase transaction
/// </summary>
[System.Serializable]
public class PurchaseTransaction
{
    public string transactionId;
    public string productId;
    public string receipt;
    public string payload;
    public PurchaseStatus status;
    public DateTime purchaseDate;
    public string errorMessage;
}

/// <summary>
/// Callback for store initialization
/// </summary>
public delegate void StoreInitializationCallback(bool success, string errorMessage);

/// <summary>
/// Callback for product retrieval
/// </summary>
public delegate void ProductsRetrievedCallback(List<StoreProduct> products, string errorMessage);

/// <summary>
/// Callback for purchase completion
/// </summary>
public delegate void PurchaseCallback(PurchaseTransaction transaction);

/// <summary>
/// Callback for purchase restoration
/// </summary>
public delegate void RestorePurchasesCallback(List<PurchaseTransaction> restoredTransactions, string errorMessage);

/// <summary>
/// Interface for bridging different app stores
/// </summary>
public interface IStoreBridge
{
    /// <summary>
    /// Gets whether the store is initialized
    /// </summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Gets whether the store is available on this device
    /// </summary>
    bool IsAvailable { get; }
    void Init();
    /// <summary>
    /// Purchases a product with additional payload (for Google Play)
    /// </summary>
    /// <param name="productId">The product ID to purchase</param>
    /// <param name="payload">Additional payload for the purchase</param>
    /// <param name="callback">Callback when purchase is complete</param>
    void PurchaseProduct(string productId, string payload, PurchaseCallback callback);

    /// <summary>
    /// Consumes a consumable product
    /// </summary>
    /// <param name="productId">The product ID to consume</param>
    /// <param name="transactionId">The transaction ID to consume</param>
    /// <param name="callback">Callback when consumption is complete</param>
    void ConsumeProduct(string productId, string transactionId, PurchaseCallback callback);

    /// <summary>
    /// Restores previous purchases (mainly for App Store)
    /// </summary>
    /// <param name="callback">Callback when restoration is complete</param>
    void RestorePurchases(RestorePurchasesCallback callback);

    /// <summary>
    /// Gets the localized price for a product
    /// </summary>
    /// <param name="productId">The product ID</param>
    /// <returns>The localized price string</returns>
    string GetLocalizedPrice(string productId);

    /// <summary>
    /// Opens the store page for the app
    /// </summary>
    void OpenStorePage();
    void OpenUpdateStorePage();
    void OpenRateStorePage();
    string GatewayName();
    /// <summary>
    /// Disconnects from the store
    /// </summary>
    void Disconnect();
}
