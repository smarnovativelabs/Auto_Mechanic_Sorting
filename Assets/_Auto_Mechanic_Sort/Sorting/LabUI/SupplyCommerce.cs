using System;
using UnityEngine;
using LabSorting.Sorting;
namespace LabSorting.Services
{
    // Lab Sort shop flow, using Auto Mechanic's persistent purchase and rewarded-ad owners.
    public sealed class SupplyCommerce : MonoBehaviour
    {
        public SortingSession session;
        public WorkshopSupplySettings settings;
        public event Action<string> StatusChanged;
        public string Status { get; private set; } = "";
        bool adBusy, rewardEarned;
        string rewardToken;
        SupplyKind rewardKind;
        int rewardAmount;
        float retryRewardAt;
        StoreManager Store => StoreManager.Instance;
        public bool Busy => adBusy || PurchaseBusy;
        public bool PurchaseBusy => Store && Store.PurchaseBusy;
        public bool CanClosePurchaseUI => !adBusy && (!Store || Store.CanClosePurchaseUI);
        public bool RewardCountdown => false;
        public float AdCountdownSeconds => 0;
        public bool AdsRemoved => PlayerPrefs.GetInt("RemoveAds", 0) == 1;
        public string RemoveAdsPrice => Store ? Store.StorePrice(StoreManager.SortingRemoveAds) : null;
        bool Ready => !Busy && session && session.Initialized && session.persistence;
        public bool CanBuyLargeCash => Ready && LargeCashPrice() != null;
        public bool RewardReady => Ready && AdsMediation.AdsMediationManager.instance && AdsMediation.AdsMediationManager.instance.IsAdsInitialized();
        public string LargeCashPrice() => Store ? Store.StorePrice(StoreManager.SortingLargeCash) : null;
        public string ProductId(SupplyKind kind) => kind == SupplyKind.Search ? StoreManager.SortingSearch : kind == SupplyKind.Magnet ? StoreManager.SortingMagnet : kind == SupplyKind.Slot ? StoreManager.SortingSlots : StoreManager.SortingSmallCash;
        public int PackAmount(SupplyKind kind) => kind == SupplyKind.Cash ? settings.smallCashAmount : kind == SupplyKind.Search ? settings.searchPackAmount : kind == SupplyKind.Magnet ? settings.magnetPackAmount : settings.slotPackAmount;
        public string Price(SupplyKind kind) => Store ? Store.StorePrice(ProductId(kind)) : null;
        public bool CanBuy(SupplyKind kind) => Ready && Price(kind) != null && (kind != SupplyKind.Slot || session.capacity + session.SlotCredits + PackAmount(kind) <= session.maxCapacity);
        void Awake() { if (!settings) settings = ScriptableObject.CreateInstance<WorkshopSupplySettings>(); }
        void Start()
        {
            // The imported settings button was disabled before real IAP was connected.
            foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (button.name == "RestorePurchases" && button.gameObject.scene == gameObject.scene)
                {
                    button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                    button.onClick.AddListener(RestorePurchases);
                    button.gameObject.SetActive(true);
                }
            if (Store && !string.IsNullOrEmpty(Store.PurchaseStatus)) Report(Store.PurchaseStatus);
        }
        void Report(string text) { Status = text; StatusChanged?.Invoke(text); }
        void OnEnable() { StoreManager.PurchaseStatusChanged += Report; }
        void OnDisable() { StoreManager.PurchaseStatusChanged -= Report; }
        void Purchase(string id)
        {
            if (Busy || !Store || Store.StorePrice(id) == null) { Report("Store unavailable. Please try later."); return; }
            Store.OnRequestPurchase(Store.FindProduct(id));
        }
        public void Buy(SupplyKind kind) { if (CanBuy(kind)) Purchase(ProductId(kind)); else Report("Store unavailable or capacity full."); }
        public void BuyLargeCash() { if (CanBuyLargeCash) Purchase(StoreManager.SortingLargeCash); else Report("Store unavailable. Please try later."); }
        public void BuyRemoveAds() { if (!Busy && !AdsRemoved) Purchase(StoreManager.SortingRemoveAds); }
        public void RestorePurchases() { if (Store && !Busy) Store.OnRequestRestore(); else Report("Store unavailable or busy."); }
        public int AdAmount(SupplyKind kind) => kind == SupplyKind.Search ? 3 : kind == SupplyKind.Magnet ? 2 : kind == SupplyKind.Slot ? 2 : 50;
        public void Watch(SupplyKind kind)
        {
            if (!RewardReady) { Report("Reward video unavailable."); return; }
            int amount = AdAmount(kind);
            if (kind == SupplyKind.Slot && session.capacity + session.SlotCredits + amount > session.maxCapacity) { Report("Maximum capacity reached."); return; }
            adBusy = true; rewardEarned = false; rewardKind = kind; rewardAmount = amount;
            rewardToken = "mechanic-ad-" + Guid.NewGuid().ToString("N");
            var token = rewardToken;
            Report("Preparing video...");
            AdsMediation.AdsMediationManager.instance.ShowRewardedVideo(_ =>
            {
                if (!this || token != rewardToken || rewardEarned) return;
                rewardEarned = true; SaveAdReward();
            }, _ =>
            {
                if (!this || token != rewardToken || rewardEarned) return;
                adBusy = false; rewardToken = null; Report("Reward video unavailable.");
            });
        }
        void SaveAdReward()
        {
            if (session && session.Initialized && session.persistence && session.GrantSupply(rewardKind, rewardAmount, rewardToken))
            { rewardToken = null; rewardEarned = false; adBusy = false; Report("Reward received."); }
            else { retryRewardAt = Time.unscaledTime + 2; Report("Reward saving. Please wait."); }
        }
        void Update() { if (rewardEarned && rewardToken != null && Time.unscaledTime >= retryRewardAt) SaveAdReward(); }
    }
    public sealed class WorkshopSupplySettings : ScriptableObject
    { public int smallCashAmount = 500, largeCashAmount = 1500, magnetPackAmount = 10, searchPackAmount = 25, slotPackAmount = 5; }
}