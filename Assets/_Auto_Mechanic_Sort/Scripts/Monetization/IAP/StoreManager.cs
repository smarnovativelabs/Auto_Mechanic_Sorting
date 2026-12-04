using System;
using System.Collections;
using System.Collections.Generic;
using IAPProject;
using UnityEngine;
using UnityEngine.Purchasing;

public partial class StoreManager : MonoBehaviour
{
    public static StoreManager Instance { get; private set; }
    public static event Action<InAppProduct> PurchaseSucceeded;
    public static event Action<string> PurchaseFailed;
    public static event Action<string> PurchaseStatusChanged;
    static void NotifyPurchaseSuccess(InAppProduct product) => PurchaseSucceeded?.Invoke(product);
    static void NotifyPurchaseFailed(string reason) => PurchaseFailed?.Invoke(reason);
    Purchaser purchaserScript;
    public List<InAppProduct> inAppProducts = new List<InAppProduct>();
    public bool isIAPInitialized;
    // Kept for existing serialized scenes; pending orders now belong to Unity IAP.
    public List<InAppProduct> pendingPurchasedProducts = new List<InAppProduct>();
    PluginInitializationStatus initializationStatus;
    public bool PurchaseBusy => purchaserScript && purchaserScript.Busy;
    public bool CanClosePurchaseUI => !purchaserScript || purchaserScript.CanClosePurchaseUI;
    public string PurchaseStatus { get; private set; } = "";
    public bool ReceiptValidationConfigured => purchaserScript && purchaserScript.ReceiptValidationConfigured;

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (CommerceEntitlements.RemoveAds) { PlayerPrefs.SetInt("RemoveAds", 1); PlayerPrefs.Save(); }
        DontDestroyOnLoad(gameObject);
        purchaserScript = GetComponent<Purchaser>();
        initializationStatus = PluginInitializationStatus.Loading;
    }
    void OnDestroy() { if (Instance == this) Instance = null; }
    public void InitializeStore()
    {
        if (!purchaserScript) purchaserScript = GetComponent<Purchaser>();
        if (purchaserScript) purchaserScript.InitializAllProducts(inAppProducts);
        else OnInitializationFailed();
    }
    public void OnInitializationComplete(List<Product> products)
    {
        foreach (var entry in inAppProducts)
        {
            var product = products.Find(p => p.definition.id == entry.productID);
            entry.localizedPriceString = product != null && product.availableToPurchase ? product.metadata.localizedPriceString : null;
            entry.localizedPrice = product?.metadata?.localizedPrice ?? 0;
        }
        isIAPInitialized = true;
        initializationStatus = PluginInitializationStatus.Loaded;
    }
    public void OnInitializationFailed() { isIAPInitialized = false; initializationStatus = PluginInitializationStatus.Failed; }
    public bool GetInitializationResponse() => initializationStatus != PluginInitializationStatus.Loading;
    public void OnUpdateRVCashPrice(int value) { /* Rewarded cash is configured by SupplyCommerce, independently of IAP. */ }
    public int GetCashRVAmount() => 50;
    public void OnRequestRestore() { InitializeStore(); if (purchaserScript) purchaserScript.RestorePurchases(); }
    public void OnRequestPurchase(int index)
    {
        if (index < 0 || index >= inAppProducts.Count) { OnPurchaseFailed("Unknown product."); return; }
        OnRequestPurchase(inAppProducts[index]);
    }
    public void OnRequestPurchase(InAppProduct product)
    {
        if (!IsSortingProduct(product) || FindProduct(product.productID) != product)
        { OnPurchaseFailed("Unknown product."); return; }
        if (!purchaserScript) { OnPurchaseFailed("Store unavailable. Please try later."); return; }
        purchaserScript.OnPurchaseItem(product.productID);
    }
    // Called only by Purchaser after receipt validation. True means the reward is durable.
    public bool OnSuccessPurchase(string productId, string transactionId = null)
    {
        var product = FindProduct(productId);
        return IsSortingProduct(product) && DeliverSortingPurchase(product, transactionId);
    }
    public void OnPurchaseConfirmed(string productId)
    {
        var product = FindProduct(productId);
        if (product != null) NotifyPurchaseSuccess(product);
    }
    public void OnPurchaseFailed(string reason) { ReportPurchaseStatus(reason); NotifyPurchaseFailed(reason); }
    public void ReportPurchaseStatus(string status) { PurchaseStatus = status; PurchaseStatusChanged?.Invoke(status); }
    public IEnumerator CheckForPendingPurchases() { if (purchaserScript) purchaserScript.RetryPendingPurchases(); yield break; }
    public void OnApplyPendingPurchase(InAppProduct product) { if (purchaserScript) purchaserScript.RetryPendingPurchases(); }
}

public enum PurchaseType { InAppPurchase, RewardedVideo }
public enum RewardType { Blitz = 5, RemoveAds = 6, Currency = 7, SortingCash = 8, SortingSearch = 9, SortingMagnet = 10, SortingSlots = 11 }
[Serializable] public class RewardItem { public RewardType rewardType; public Sprite rewardImg; public string rewardDesc; public int amount; }
[Serializable] public enum IAPCategory { Package = 0, SingleItem = 2, Blitz = 4 }
[Serializable] public class InAppProduct
{
    public string productID, productName;
    [HideInInspector] public float price;
    [HideInInspector] public decimal localizedPrice;
    public string localizedPriceString;
    public ProductType type;
    public PurchaseType purchaseMethod;
    public IAPCategory inAppCategory;
    [HideInInspector] public GameObject displayBtnRef;
    public GameObject iapBtnRef;
    public Sprite icon, bgImg;
    public List<RewardItem> rewards;
}
