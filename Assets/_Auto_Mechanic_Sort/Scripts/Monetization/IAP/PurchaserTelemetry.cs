using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Purchasing;

namespace IAPProject
{
    public partial class Purchaser
    {
        [Serializable] sealed class RevenueEntry
        {
            public string transaction, product, currency, receipt;
            public double price;
            public bool sent;
        }
        [Serializable] sealed class RevenueJournal { public List<RevenueEntry> entries = new List<RevenueEntry>(); }
        RevenueJournal revenue;
        string RevenuePath => Path.Combine(Application.persistentDataPath, "auto-mechanic-iap-revenue.json");
        void LoadRevenue()
        {
            if (revenue != null) return;
            if (!File.Exists(RevenuePath)) { revenue = new RevenueJournal(); return; }
            try { revenue = JsonUtility.FromJson<RevenueJournal>(File.ReadAllText(RevenuePath)); }
            catch { revenue = JsonUtility.FromJson<RevenueJournal>(File.ReadAllText(RevenuePath + ".bak")); }
            if (revenue?.entries == null) throw new IOException("Invalid purchase revenue journal");
        }
        void SaveRevenue()
        {
            string temporary = RevenuePath + ".tmp";
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(revenue));
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
            if (File.Exists(RevenuePath)) File.Replace(temporary, RevenuePath, RevenuePath + ".bak");
            else File.Move(temporary, RevenuePath);
        }
        bool JournalRevenue(Order order, Product product)
        {
#if UNITY_EDITOR
            return true; // Fake-store orders never become real revenue.
#else
            try
            {
                LoadRevenue();
                if (!revenue.entries.Exists(e => e.transaction == order.Info.TransactionID))
                    revenue.entries.Add(new RevenueEntry { transaction = order.Info.TransactionID, product = product.definition.id,
                        currency = product.metadata.isoCurrencyCode, price = (double)product.metadata.localizedPrice, receipt = order.Info.Receipt });
                SaveRevenue();
                return true;
            }
            catch { return false; }
#endif
        }
        void FlushRevenue()
        {
#if !UNITY_EDITOR
            if (!TenjinManager.instance) return;
            try
            {
                LoadRevenue();
                foreach (var entry in revenue.entries)
                {
                    if (entry.sent) continue;
                    var envelope = JsonUtility.FromJson<ReceiptEnvelope>(entry.receipt);
                    if (envelope.Store == "GooglePlay")
                    {
                        var payload = JsonUtility.FromJson<GooglePayload>(envelope.Payload);
                        TenjinManager.instance.OnAndroidPurcahaseTransaction(entry.product, entry.currency, 1, entry.price, payload.json, payload.signature);
                    }
                    else if (envelope.Store == "AppleAppStore")
                        TenjinManager.instance.OnIOSPurcahseTransaction(entry.product, entry.currency, 1, entry.price, entry.transaction, envelope.Payload);
                    else continue;
                    entry.sent = true;
                    SaveRevenue();
                }
            }
            catch (Exception error) { Debug.LogWarning("Purchase analytics will retry: " + error.GetType().Name); }
#endif
        }
    }
}