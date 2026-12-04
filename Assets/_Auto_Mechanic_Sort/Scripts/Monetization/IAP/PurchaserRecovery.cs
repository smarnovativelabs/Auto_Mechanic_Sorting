using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Security;

namespace IAPProject
{
    public partial class Purchaser
    {
        [Serializable] internal class ReceiptEnvelope { public string Store, Payload; }
        [Serializable] internal class GooglePayload { public string json, signature; }
        [Serializable] internal class GooglePurchase
        {
            public string packageName, productId, purchaseToken, token;
            public int purchaseState = -1;
            public int quantity = 1;
        }
        bool ReceiptMatches(Order order, string id)
        {
            if (order?.Info == null) return false;
            var items = order.CartOrdered.Items().ToList();
            if (items.Count != 1 || items[0].Quantity != 1 || items[0].Product?.definition.id != id) return false;
#if UNITY_EDITOR
            return editorTestPurchases;
#else
            if (string.IsNullOrWhiteSpace(order.Info.TransactionID)) return false;
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                var apple = order.Info.Apple;
                return apple != null && apple.StoreName == "AppleAppStore" && ApplePurchaseBinding.Matches(apple.jwsRepresentation, Application.identifier, id, order.Info.TransactionID);
            }
            if (Application.platform != RuntimePlatform.Android) return false;
            if (!string.IsNullOrWhiteSpace(googlePlayPublicKey))
            {
                var receipts = new CrossPlatformValidator(Convert.FromBase64String(googlePlayPublicKey), Application.identifier).Validate(order.Info.Receipt);
                return receipts.OfType<GooglePlayReceipt>().Any(r => r.productID == id && r.purchaseToken == order.Info.TransactionID && r.purchaseState == GooglePurchaseState.Purchased);
            }
            // Motel-compatible native callback path: bind package/product/token/state.
            // This is NOT independent cryptographic signature verification.
            return NativeGoogleReceiptMatches(order.Info.Receipt, Application.identifier, id, order.Info.TransactionID);
#endif
        }
        public static bool NativeGoogleReceiptMatches(string receipt, string packageName, string id, string transaction)
        {
            if (string.IsNullOrWhiteSpace(transaction)) return false;
            try
            {
                var envelope = JsonUtility.FromJson<ReceiptEnvelope>(receipt);
                if (envelope == null || envelope.Store != "GooglePlay") return false;
                var payload = JsonUtility.FromJson<GooglePayload>(envelope.Payload);
                if (payload == null || string.IsNullOrWhiteSpace(payload.signature)) return false;
                var data = JsonUtility.FromJson<GooglePurchase>(payload.json);
                return data != null && data.packageName == packageName && data.productId == id && data.purchaseState == 0 && data.quantity == 1 &&
                    (string.IsNullOrEmpty(data.purchaseToken) ? data.token : data.purchaseToken) == transaction;
            }
            catch { return false; }
        }
        enum Recovery { None, Connect, Products, Purchases }
        Recovery recovery;
        int retryAttempt;
        double retryAt;
        public static double RetryDelay(int attempt) => Math.Min(60, 5 * Math.Pow(2, Math.Min(Math.Max(0, attempt), 4)));
        void Schedule(Recovery stage)
        {
            if (recovery != Recovery.None && recovery < stage) return;
            recovery = stage;
            retryAt = Time.realtimeSinceStartupAsDouble + RetryDelay(retryAttempt++);
        }
        void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            foreach (var pair in confirming.ToArray())
            {
                if (now < pair.Value) continue;
                // IAP 5.6 retains internal confirmation requests. Release the expired request
                // through its failure callback before re-fetching; never grant another reward.
                if (pending.TryGetValue(pair.Key, out var order))
                {
                    try
                    {
                        var callback = FindConfirmationCallback(store);
                        if (callback != null) callback.OnConfirmOrderFailed(new FailedOrder(order, PurchaseFailureReason.Unknown, "Confirmation timed out; retrying."));
                        else Debug.LogWarning("IAP confirmation recovery binding unavailable.");
                    }
                    catch (Exception error) { Debug.LogWarning("IAP confirmation recovery: " + error.GetType().Name); }
                }
                confirming.Remove(pair.Key);
                Schedule(Recovery.Purchases);
            }
            if (store != null && !connecting && now >= retryAt && Application.internetReachability != NetworkReachability.NotReachable)
            {
                var stage = recovery; recovery = Recovery.None;
                if (stage == Recovery.Connect || stage != Recovery.None && !connected) Reconnect();
                else if (stage == Recovery.Products) FetchProducts();
                else if (stage == Recovery.Purchases) FetchPurchases();
            }
            if (now >= nextDelivery)
            {
                nextDelivery = now + 5;
                if (connected) RetryPendingPurchases();
                FlushRevenue();
            }
        }
        internal static IStorePurchaseConfirmCallback FindConfirmationCallback(object owner)
        {
            if (owner == null) return null;
            if (owner is IStorePurchaseConfirmCallback callback) return callback;
            for (var type = owner.GetType(); type != null; type = type.BaseType)
                foreach (var name in new[] { "m_PurchaseService", "m_BaseInternalPurchaseService", "m_ConfirmOrderUseCase" })
                {
                    var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (field != null) return FindConfirmationCallback(field.GetValue(owner));
                }
            return null;
        }
    }
}
