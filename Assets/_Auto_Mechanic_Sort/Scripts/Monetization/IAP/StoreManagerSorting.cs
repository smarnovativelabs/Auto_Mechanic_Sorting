using IAPProject;
using LabSorting.Sorting;
using UnityEngine;

public partial class StoreManager
{
    public const string SortingRemoveAds = "auto_mechanic_sort_remove_ads";
    public const string SortingSmallCash = "auto_mechanic_sort_cash_500";
    public const string SortingLargeCash = "auto_mechanic_sort_cash_1500";
    public const string SortingSearch = "auto_mechanic_sort_searches_25";
    public const string SortingMagnet = "auto_mechanic_sort_magnets_10";
    public const string SortingSlots = "auto_mechanic_sort_slots_5";

    public InAppProduct FindProduct(string id) => inAppProducts?.Find(p => p.productID == id);
    public string StorePrice(string id) => isIAPInitialized && purchaserScript && purchaserScript.ProductAvailable(id)
        ? FindProduct(id)?.localizedPriceString : null;
    public static bool IsSortingProduct(InAppProduct product) => product != null &&
        (product.productID == SortingRemoveAds || product.productID == SortingSmallCash ||
         product.productID == SortingLargeCash || product.productID == SortingSearch ||
         product.productID == SortingMagnet || product.productID == SortingSlots);

    static bool GrantRemoveAds()
    {
        if (!CommerceEntitlements.GrantRemoveAds()) return false;
        PlayerPrefs.SetInt("RemoveAds", 1);
        PlayerPrefs.Save();
        if (AdsMediation.AdsMediationManager.instance) AdsMediation.AdsMediationManager.instance.OnRemoveAds();
        return true;
    }

    bool DeliverSortingPurchase(InAppProduct product, string transaction)
    {
        if (product.productID == SortingRemoveAds)
        {
            return GrantRemoveAds();
        }
        // Never fabricate an ID: replayed callbacks must use the same persisted receipt key.
        if (string.IsNullOrWhiteSpace(transaction)) return false;

        var session = FindFirstObjectByType<SortingSession>();
        if (!session || !session.Initialized || !session.persistence) return false;
        for (int i = 0; i < product.rewards.Count; i++)
        {
            var reward = product.rewards[i];
            SupplyKind kind;
            switch (reward.rewardType)
            {
                case RewardType.SortingCash: kind = SupplyKind.Cash; break;
                case RewardType.SortingSearch: kind = SupplyKind.Search; break;
                case RewardType.SortingMagnet: kind = SupplyKind.Magnet; break;
                case RewardType.SortingSlots: kind = SupplyKind.Slot; break;
                default: return false;
            }
            if (!session.GrantSupply(kind, reward.amount, "iap:" + product.productID + ":" + transaction + ":" + i)) return false;
        }

        return true;
    }

}
