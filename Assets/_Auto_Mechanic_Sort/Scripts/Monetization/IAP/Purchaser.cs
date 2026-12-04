using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Security;

namespace IAPProject
{
    // Lab Sort's IAP 5 order lifecycle, adapted to Auto Mechanic's StoreManager and SDK owners.
    public partial class Purchaser : MonoBehaviour
    {
        public static Purchaser purchaser;
        [Tooltip("Optional Auto Mechanic Google Play licensing key. Empty uses native billing callbacks, as in Motel Simulator.")]
        [TextArea] public string googlePlayPublicKey;
        public bool editorTestPurchases = true;
        StoreController store;
        List<ProductDefinition> products;
        readonly Dictionary<string, PendingOrder> pending = new Dictionary<string, PendingOrder>();
        readonly Dictionary<string, double> confirming = new Dictionary<string, double>();
        readonly HashSet<string> confirmed = new HashSet<string>();
        bool connected, connecting, restoring;
        string purchasingId;
        double purchaseBegan, nextDelivery;
        StoreManager Owner => StoreManager.Instance;
        public bool Busy => purchasingId != null || restoring;
        public bool CanClosePurchaseUI => !Busy || Time.realtimeSinceStartupAsDouble - purchaseBegan >= 30;
        public bool ReceiptValidationConfigured => Application.isEditor ? editorTestPurchases :
            Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
        void Status(string message) { if (Owner) Owner.ReportPurchaseStatus(message); }
        void Fail(string message) { purchasingId = null; restoring = false; if (Owner) Owner.OnPurchaseFailed(message); }
        void Awake()
        {
            if (purchaser && purchaser != this) { Destroy(gameObject); return; }
            purchaser = this;
            DontDestroyOnLoad(gameObject);
        }
        public void InitializAllProducts(List<InAppProduct> catalog)
        {
            if (store != null) return;
            products = catalog.Where(p => p.purchaseMethod == PurchaseType.InAppPurchase && StoreManager.IsSortingProduct(p))
                .Select(p => new ProductDefinition(p.productID, p.type)).ToList();
            if (products.Count == 0) { if (Owner) Owner.OnInitializationFailed(); return; }
            store = UnityIAPServices.StoreController();
            store.OnStoreConnected += Connected;
            store.OnStoreDisconnected += Disconnected;
            store.OnProductsFetched += ProductsFetched;
            store.OnProductsFetchFailed += ProductsFailed;
            store.OnPurchasePending += Pending;
            store.OnPurchaseFailed += PurchaseFailed;
            store.OnPurchaseDeferred += Deferred;
            store.OnPurchaseConfirmed += Confirmed;
            store.OnPurchasesFetched += PurchasesFetched;
            store.OnPurchasesFetchFailed += PurchasesFailed;
            store.OnAuthAccountChanged += AccountChanged;
            Reconnect();
        }
        async void Reconnect()
        {
            if (store == null || connecting) return;
            if (connected) { FetchProducts(); return; }
            connecting = true;
            retryAt = Time.realtimeSinceStartupAsDouble + 30;
            recovery = Recovery.Connect;
            try { await store.Connect(); }
            catch { if (this) { Fail("Store unavailable. Retrying..."); Schedule(Recovery.Connect); if (Owner) Owner.OnInitializationFailed(); } }
            finally { connecting = false; }
        }
        void Connected() { connected = true; FetchProducts(); }
        void Disconnected(StoreConnectionFailureDescription error)
        { connected = false; if (Owner) Owner.OnInitializationFailed(); Fail("Store disconnected. Retrying..."); Schedule(Recovery.Connect); }
        void FetchProducts()
        { recovery = Recovery.Products; retryAt = Time.realtimeSinceStartupAsDouble + 30; try { store.FetchProducts(products); } catch { Schedule(Recovery.Products); } }
        void ProductsFetched(List<Product> list)
        {
            if (Owner) Owner.OnInitializationComplete(list ?? new List<Product>());
            if (list == null || products.Any(d => !list.Any(p => p.definition.id == d.id && p.availableToPurchase))) Schedule(Recovery.Products);
            else { recovery = Recovery.None; retryAttempt = 0; }
            if (restoring) RestoreConnected(); else FetchPurchases();
        }
        void ProductsFailed(ProductFetchFailed error)
        { if (Owner) Owner.OnInitializationFailed(); Fail("Store products unavailable. Retrying..."); Schedule(Recovery.Products); }
        public bool ProductAvailable(string id) => connected && ReceiptValidationConfigured && store?.GetProductById(id)?.availableToPurchase == true;
        public void OnPurchaseItem(string id)
        {
            if (Busy) { Status("A store request is already in progress."); return; }
            if (!ProductAvailable(id) || !Owner || !StoreManager.IsSortingProduct(Owner.FindProduct(id))) { Fail("Store unavailable. Please try later."); return; }
            if (id == StoreManager.SortingRemoveAds && PlayerPrefs.GetInt("RemoveAds", 0) == 1) { Status("Ads already removed."); return; }
            var session = FindFirstObjectByType<LabSorting.Sorting.SortingSession>();
            if (id == StoreManager.SortingSlots && session && session.capacity + session.SlotCredits + Owner.FindProduct(id).rewards[0].amount > session.maxCapacity)
            { Fail("Maximum capacity reached."); return; }
            purchasingId = id; purchaseBegan = Time.realtimeSinceStartupAsDouble; Status("Opening store...");
            try { store.PurchaseProduct(id); } catch { Fail("Could not open store. Please try again."); }
        }
        void PurchaseFailed(FailedOrder order) { Fail("Purchase cancelled or unsuccessful."); Schedule(Recovery.Purchases); }
        void Deferred(DeferredOrder order) { purchasingId = null; Status("Purchase awaiting approval."); }
        void Pending(PendingOrder order) { purchasingId = null; Deliver(order); }
        void Deliver(PendingOrder order)
        {
            if (order?.Info == null || string.IsNullOrWhiteSpace(order.Info.TransactionID)) return;
            string transaction = order.Info.TransactionID;
            if (confirmed.Contains(transaction) || confirming.ContainsKey(transaction)) return;
            pending[transaction] = order;
            try
            {
                var cart = order.CartOrdered.Items().ToList();
                if (cart.Count != 1 || cart[0].Quantity != 1 || cart[0].Product == null) return;
                string id = cart[0].Product.definition.id;
                if (!Owner || !StoreManager.IsSortingProduct(Owner.FindProduct(id)) || !ReceiptMatches(order, id))
                { Status("Purchase verification pending."); return; }
                if (!Owner.OnSuccessPurchase(id, transaction)) { Status("Purchase delivery pending. It will retry in gameplay."); return; }
                // Retain a durable revenue record before consuming the order, as in Lab Sort.
                if (!JournalRevenue(order, cart[0].Product)) { Status("Saving purchase. Please wait."); return; }
                confirming[transaction] = Time.realtimeSinceStartupAsDouble + 30;
                try { store.ConfirmPurchase(order); }
                catch { confirming.Remove(transaction); Schedule(Recovery.Purchases); }
            }
            catch (Exception error) { Status("Purchase delivery pending. Retrying..."); Debug.LogWarning("IAP delivery retry: " + error.GetType().Name); }
        }
        void Confirmed(Order order)
        {
            if (order?.Info == null) return;
            string transaction = order.Info.TransactionID;
            confirming.Remove(transaction);
            if (order is ConfirmedOrder)
            {
                pending.Remove(transaction);
                if (confirmed.Add(transaction))
                {
                    var product = order.CartOrdered.Items().FirstOrDefault()?.Product;
                    if (product != null && Owner) Owner.OnPurchaseConfirmed(product.definition.id);
                }
                Status("Purchase delivered.");
            }
            else { Schedule(Recovery.Purchases); Status("Purchase confirmation pending."); }
        }
        void FetchPurchases()
        {
            if (recovery != Recovery.Products) { recovery = Recovery.Purchases; retryAt = Time.realtimeSinceStartupAsDouble + 30; }
            try { store.FetchPurchases(); } catch { Schedule(Recovery.Purchases); }
        }
        void PurchasesFetched(Orders orders)
        {
            if (recovery == Recovery.Purchases) { recovery = Recovery.None; retryAttempt = 0; }
            foreach (var order in orders.PendingOrders) Pending(order);
            bool restored = false, unverified = false;
            foreach (var order in orders.ConfirmedOrders)
            {
                if (!order.CartOrdered.Items().Any(i => i.Product?.definition.id == StoreManager.SortingRemoveAds)) continue;
                try
                {
                    if (ReceiptMatches(order, StoreManager.SortingRemoveAds) && Owner && Owner.OnSuccessPurchase(StoreManager.SortingRemoveAds, order.Info.TransactionID)) restored = true;
                    else unverified = true;
                }
                catch { unverified = true; }
            }
            if (unverified) { Status("Restore verification pending."); Schedule(Recovery.Purchases); }
            if (!restoring) return;
            restoring = false;
            if (!unverified) Status(restored ? "Purchases restored. Ads removed." : orders.PendingOrders.Any() ? "Purchase delivery pending." : "No purchases to restore.");
        }
        void PurchasesFailed(PurchasesFetchFailureDescription error) { Fail("Could not restore purchases. Retrying..."); Schedule(Recovery.Purchases); }
        public void RestorePurchases()
        {
            if (Busy) { Status("A store request is already in progress."); return; }
            if (store == null) { Fail("Store unavailable."); return; }
            restoring = true; purchaseBegan = Time.realtimeSinceStartupAsDouble;
            if (!connected) Reconnect(); else RestoreConnected();
        }
        void RestoreConnected()
        {
            Status("Restoring purchases...");
            try { store.RestoreTransactions((success, error) => { if (success) return; if (Application.isEditor) FetchPurchases(); else Fail("Restore cancelled or unsuccessful."); }); }
            catch { Fail("Restore unavailable. Please try again."); }
        }
        void AccountChanged() { confirmed.Clear(); FetchProducts(); }
        public void RetryPendingPurchases() { foreach (var order in pending.Values.ToArray()) Deliver(order); }
        void OnApplicationFocus(bool focused) { if (focused && store != null) { if (!connected) Reconnect(); else FetchPurchases(); } }
        void OnDestroy()
        {
            if (purchaser == this) purchaser = null;
            if (store == null) return;
            store.OnStoreConnected -= Connected; store.OnStoreDisconnected -= Disconnected;
            store.OnProductsFetched -= ProductsFetched; store.OnProductsFetchFailed -= ProductsFailed;
            store.OnPurchasePending -= Pending; store.OnPurchaseFailed -= PurchaseFailed;
            store.OnPurchaseDeferred -= Deferred; store.OnPurchaseConfirmed -= Confirmed;
            store.OnPurchasesFetched -= PurchasesFetched; store.OnPurchasesFetchFailed -= PurchasesFailed;
            store.OnAuthAccountChanged -= AccountChanged;
        }
    }
}