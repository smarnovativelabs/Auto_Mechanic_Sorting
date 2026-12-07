using UnityEngine;
using LabSorting.Sorting;
using LabSorting.Services;
namespace LabSorting.UI
{
    public sealed class SupplyPanel : MonoBehaviour
    {
        public SortingSession session;
        public SupplyCommerce commerce;
        public GameObject root;
        public UnityEngine.UI.Text title,description,owned,cashLabel,adLabel,storeLabel,useLabel,status;
        public UnityEngine.UI.Button cashButton,adButton,storeButton,useButton,closeButton;
        public bool designerQuickUse;
        public bool twoOfferLayout;
        public UnityEngine.UI.Text cashOfferDetails,adOfferDetails;
        public UnityEngine.UI.Image cashRewardIcon,adRewardIcon;
        public Sprite searchSprite,magnetSprite,slotSprite;
        public RectTransform offerArtwork;
        SupplyKind kind;bool previousBlocked;CursorLockMode cursor;bool cursorVisible;
        public bool IsOpen=>root&&root.activeSelf;
        public void OpenSearch(){if(session.player.blocked)return;if(designerQuickUse&&session.SearchCredits>0)session.TrySearch();else Open(SupplyKind.Search);}
        public void OpenMagnet(){if(session.player.blocked)return;if(designerQuickUse&&session.MagnetCredits>0)session.TryMagnet();else Open(SupplyKind.Magnet);}
        public void SearchOffers()=>Open(SupplyKind.Search);
        public void MagnetOffers()=>Open(SupplyKind.Magnet);
        public void OpenSlots()=>Open(SupplyKind.Slot);
        public void OpenCash(){var menus=GetComponent<DesignerMenus>();if(twoOfferLayout&&menus)menus.OpenStore();else Open(SupplyKind.Cash);}
        public void Open(SupplyKind value)
        {
            if(IsOpen||session.player.blocked)return;
            // Keep the authored layout. The title can be nested under the header artwork,
            // so its parent must not be treated as the movable panel card.
            
            kind=value;previousBlocked=session.player.blocked;cursor=Cursor.lockState;cursorVisible=Cursor.visible;session.CancelHold();session.player.SetBlocked(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;root.SetActive(true);root.transform.SetAsLastSibling();status.text="";Refresh();
        }
        public void Close(){if(!IsOpen||(commerce.Busy&&!commerce.CanClosePurchaseUI))return;root.SetActive(false);session.player.SetBlocked(previousBlocked);Cursor.lockState=cursor;Cursor.visible=cursorVisible;}
        // Results go to the toast (with its tick / "!" badge); the panel's own line only shows work in progress.
        ServicePresentation presentation;
        void Result(string text){if(!presentation)presentation=FindFirstObjectByType<ServicePresentation>();if(presentation)presentation.ShowToast(text);else status.text=text;}
        public void BuyCash()
        {
            if(!IsOpen||commerce.Busy)return;
            status.text="";
            if(kind==SupplyKind.Cash){commerce.BuyLargeCash();Refresh();return;}
            int amount=twoOfferLayout?session.OfferAmount(kind):1;
            if(kind==SupplyKind.Slot&&session.capacity+session.SlotCredits+amount>session.maxCapacity){Result(CapacityMessage(amount));return;}
            int price=twoOfferLayout?session.OfferPrice(kind):session.SupplyPrice(kind);
            if(session.Cash<price)
            {
                Close();
                var menus=GetComponent<DesignerMenus>();
                if(menus)menus.OpenStore();else Open(SupplyKind.Cash);
                return;
            }
            if(!(twoOfferLayout?session.BuyOffer(kind):session.BuySupply(kind)))Result("Purchase unavailable");
            Refresh();
        }
        public void Watch()
        {
            if (!IsOpen || commerce.Busy) return;
            if (kind == SupplyKind.Slot && session.capacity + session.SlotCredits + commerce.AdAmount(kind) > session.maxCapacity)
            { Result(CapacityMessage(commerce.AdAmount(kind))); return; }
            commerce.Watch(kind);
            // Unavailable videos must produce feedback instead of a silent disabled button.
            if (!commerce.Busy) Result(commerce.Status);
            Refresh();
        }
        public void BuyStore(){if(IsOpen){commerce.Buy(kind);status.text="";Refresh();}}
        public void Use(){if(!IsOpen||commerce.Busy)return;Close();if(kind==SupplyKind.Search)session.TrySearch();else if(kind==SupplyKind.Magnet)session.TryMagnet();else if(kind==SupplyKind.Slot)session.TryUpgradeCapacity();}
        float nextRefresh;
        string CapacityMessage(int amount)
        {
            int remaining = Mathf.Max(0, session.maxCapacity - session.capacity - session.SlotCredits);
            return remaining == 0 ? "Maximum carry capacity reached." : "Only " + remaining + " slot remaining. This offer adds " + amount + " slots (maximum " + session.maxCapacity + ").";
        }
        void Update(){if(IsOpen&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.15f;Refresh();}}
        void Refresh()
        {
            if(twoOfferLayout&&kind!=SupplyKind.Cash){RefreshOffers();return;}
            title.text=kind==SupplyKind.Slot?"CARRY CAPACITY":kind.ToString().ToUpperInvariant();
            description.text=kind==SupplyKind.Search?"Highlight the selected item type anywhere in the lab.":kind==SupplyKind.Magnet?"Bring matching loose items into your hands.":kind==SupplyKind.Slot?"Add one permanent carry slot.":"Use cash for search, magnet and extra carry slots.";
            owned.text=kind==SupplyKind.Slot?"Capacity "+session.capacity+" / "+session.maxCapacity+"   |   Slot tokens "+session.SlotCredits:kind==SupplyKind.Cash?"Cash "+session.Cash:"Uses owned: "+session.Owned(kind)+"   |   Cash "+session.Cash;
            bool cap=kind==SupplyKind.Slot&&session.capacity>=session.maxCapacity;
            cashButton.gameObject.SetActive(true);cashLabel.text="BUY 1\n$"+session.SupplyPrice(kind);cashButton.interactable=!commerce.Busy&&!cap&&(kind!=SupplyKind.Slot||session.capacity+session.SlotCredits<session.maxCapacity);
            if(kind==SupplyKind.Cash){cashLabel.text="BIG PACK +"+(commerce.settings?commerce.settings.largeCashAmount:0)+"\n"+(commerce.LargeCashPrice()??"Unavailable");cashButton.interactable=commerce.CanBuyLargeCash;}
            adLabel.text="WATCH AD\n+"+commerce.AdAmount(kind)+" "+kind;adButton.interactable=!commerce.Busy&&!cap&&(kind!=SupplyKind.Slot||session.capacity+session.SlotCredits+commerce.AdAmount(kind)<=session.maxCapacity);
            storeLabel.text="PACK +"+commerce.PackAmount(kind)+"\n"+(commerce.Price(kind)??"Unavailable");storeButton.interactable=!cap&&commerce.CanBuy(kind);
            useButton.gameObject.SetActive(kind!=SupplyKind.Cash);useLabel.text=cap?"MAX CAPACITY":session.Owned(kind)>0?"USE 1":"USE FOR $"+session.SupplyPrice(kind);
            bool usable=kind==SupplyKind.Slot||session.Active&&!session.Active.Moving;
            if(kind==SupplyKind.Magnet)usable&=session.carried.Count<session.capacity&&session.MagnetSeconds<=0;
            if(kind==SupplyKind.Search)usable&=!session.SearchType;
            useButton.interactable=!commerce.Busy&&!cap&&usable&&(session.Owned(kind)>0||session.Cash>=session.SupplyPrice(kind));closeButton.interactable=!commerce.Busy||commerce.CanClosePurchaseUI;
            status.text=commerce.Busy?commerce.Status:!commerce.RewardReady?"Video and store offers are currently unavailable.":"";
        }
        void RefreshOffers()
        {
            string noun=kind==SupplyKind.Slot?"permanent slots":kind==SupplyKind.Search?"search uses":"magnet uses";
            title.text=kind==SupplyKind.Slot?"CARRY CAPACITY":kind==SupplyKind.Search?"SEARCH COUNT":"MAGNET COUNT";
            description.text=kind==SupplyKind.Slot?"Increase your permanent carry capacity.":"Choose how to get more "+noun+".";
            owned.text=kind==SupplyKind.Slot?"Capacity "+session.capacity+" / "+session.maxCapacity:"Uses owned: "+session.Owned(kind)+"   |   Cash "+session.Cash;
            cashOfferDetails.text="Cash Offer\n$"+session.OfferPrice(kind)+"  →  +"+session.OfferAmount(kind)+"\n"+noun;
            adOfferDetails.text="Ad Offer\n1 video  →  +"+commerce.AdAmount(kind)+"\n"+noun;
            var sprite=kind==SupplyKind.Search?searchSprite:kind==SupplyKind.Magnet?magnetSprite:slotSprite;cashRewardIcon.sprite=adRewardIcon.sprite=sprite;
            cashLabel.text="USE CASH";adLabel.text="WATCH AD";
            cashButton.gameObject.SetActive(true);cashButton.interactable=!commerce.Busy;
            adButton.interactable=!commerce.Busy;
            storeButton.gameObject.SetActive(false);useButton.gameObject.SetActive(false);closeButton.interactable=!commerce.Busy||commerce.CanClosePurchaseUI;
            status.text=commerce.Busy?commerce.Status:!commerce.RewardReady?"Reward video unavailable. Please try again shortly.":"";
        }
        void OnDisable(){if(IsOpen){root.SetActive(false);session.player.SetBlocked(previousBlocked);Cursor.lockState=cursor;Cursor.visible=cursorVisible;}}
    }
}
