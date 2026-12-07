using UnityEngine;
using UnityEngine.UI;
using LabSorting.Sorting;
namespace LabSorting.UI
{
    public sealed class SortingHUD : MonoBehaviour
    {
        public SortingSession session;
        public Text progress,active,status,target;
        public Button[] inventoryButtons;
        public Text[] inventoryLabels;
        public Text[] inventoryCounts;
        public UnityEngine.UI.Image[] inventoryIcons;
        public UnityEngine.UI.Image activeIcon;
        public UnityEngine.UI.Image targetBackdrop;
        public bool compact;
        public bool designerSkin;
        [Tooltip("Optional fill inside the SORTED title plate; its anchorMax.x follows the sorted fraction.")]
        public RectTransform progressFill;
        public void SetProgressFill(float fraction)
        {
            if(!progressFill)return;
            fraction=Mathf.Clamp01(fraction);
            progressFill.anchorMin=new Vector2(0,0);
            progressFill.anchorMax=new Vector2(fraction,1);
            // Scale the horizontal inset with progress so small positive values
            // never produce a negative-width rectangle.
            progressFill.offsetMin=new Vector2(4,3);
            progressFill.offsetMax=new Vector2(4-8*fraction,-3);
            progressFill.gameObject.SetActive(fraction>0);
        }
        public Text inventorySummary;
        public GameObject inventoryPanel;
        public UnityEngine.UI.Button previousPage,nextPage; public UnityEngine.UI.Text pageLabel;
        [Tooltip("Selected item card: fades out when nothing is selected and pops when the selection changes.")]
        public CanvasGroup selectedCard;
        int revision=-1,page;bool wasBlocked;
        SortItem cardItem;float cardPop;
        void ResolveSelectedCard()
        {
            if(selectedCard||!active)return;var parent=active.transform.parent;
            if(!parent||parent.name!="SelectedItemCard")return;
            selectedCard=parent.GetComponent<CanvasGroup>();if(!selectedCard)selectedCard=parent.gameObject.AddComponent<CanvasGroup>();
        }
        void TickSelectedCard()
        {
            if(!selectedCard)return;
            selectedCard.interactable=false;selectedCard.blocksRaycasts=false;
            selectedCard.alpha=Mathf.MoveTowards(selectedCard.alpha,session.Active?1:.75f,Time.unscaledDeltaTime*6);
            if(session.Active&&session.Active!=cardItem&&selectedCard.alpha>.5f)cardPop=1;
            if(session.Active)cardItem=session.Active;
            // Pop the contents, not the card: CarryPresentation sizes the held item from the card's rect.
            cardPop=Mathf.MoveTowards(cardPop,0,Time.unscaledDeltaTime/.22f);
            var scale=Vector3.one*(1+.1f*Mathf.Sin(cardPop*Mathf.PI));
            active.transform.localScale=scale;if(activeIcon)activeIcon.transform.localScale=scale;
        }
        readonly int[] selectionIndices=new int[60];
        readonly ItemDefinition[] buttonTypes=new ItemDefinition[60];
        readonly int[] shownCounts=new int[60];
        readonly bool[] shownSelected=new bool[60];
        readonly float[] pulseRemaining=new float[60];
        public int ActiveInventoryPulses {get {int n=0;foreach(float t in pulseRemaining)if(t>0)n++;return n;}}
        void TickInventoryMotion()
        {
            for(int i=0;i<inventoryButtons.Length&&i<pulseRemaining.Length;i++)
            {
                if(pulseRemaining[i]<=0)continue;
                pulseRemaining[i]=Mathf.Max(0,pulseRemaining[i]-Time.unscaledDeltaTime);
                float pulse=Mathf.Sin((1-pulseRemaining[i]/.24f)*Mathf.PI);
                if(inventoryIcons!=null&&i<inventoryIcons.Length&&inventoryIcons[i])inventoryIcons[i].transform.localScale=Vector3.one*(1+.08f*pulse);
            }
        }
        void OnDisable(){if(inventorySummary){inventorySummary.transform.localScale=Vector3.one;if(fullColorReady)inventorySummary.color=fullBaseColor;}for(int i=0;i<pulseRemaining.Length;i++)pulseRemaining[i]=0;if(inventoryIcons!=null)foreach(var icon in inventoryIcons)if(icon)icon.transform.localScale=Vector3.one;}
                int fullNoticeSeen;float fullPulseUntil;Color fullBaseColor;bool fullColorReady;
        void TickFullFeedback()
        {
            if(!inventorySummary)return;
            if(!fullColorReady){fullBaseColor=inventorySummary.color;fullColorReady=true;}
            if(fullNoticeSeen!=session.FullNoticeVersion){fullNoticeSeen=session.FullNoticeVersion;fullPulseUntil=Time.unscaledTime+.55f;}
            float pulse=Time.unscaledTime<fullPulseUntil?Mathf.Sin(Mathf.Clamp01((fullPulseUntil-Time.unscaledTime)/.55f)*Mathf.PI):0;
            inventorySummary.transform.localScale=Vector3.one*(1+.035f*pulse);
            inventorySummary.color=Color.Lerp(fullBaseColor,new Color(1,.85f,.25f),pulse);
        }
        int pageCount=1;
        ItemDefinition lastSelectedType;
        InventoryAutoScroll autoScroll;
        SortedProgressFeedback sortedProgress;
        void SetupAutoScroll()
        {
            if(inventoryButtons.Length==0)return;var scroll=inventoryButtons[0].GetComponentInParent<ScrollRect>();if(!scroll)return;
            autoScroll=scroll.GetComponent<InventoryAutoScroll>();if(!autoScroll)autoScroll=scroll.gameObject.AddComponent<InventoryAutoScroll>();autoScroll.scroll=scroll;
            if(scroll.verticalScrollbar){var guard=scroll.verticalScrollbar.GetComponent<InventoryAutoScroll>();if(!guard)guard=scroll.verticalScrollbar.gameObject.AddComponent<InventoryAutoScroll>();guard.owner=autoScroll;}
        }
        public void ChangePage(int delta) {if(session.player.blocked)return;page=Mathf.Clamp(page+delta,0,pageCount-1);revision=-1;}
        void Start() { sortedProgress=GetComponent<SortedProgressFeedback>()??gameObject.AddComponent<SortedProgressFeedback>();sortedProgress.Bind(this);ResolveSelectedCard();if(selectedCard)selectedCard.alpha=session.Active?1:.75f; if(previousPage)previousPage.onClick.AddListener(()=>ChangePage(-1));if(nextPage)nextPage.onClick.AddListener(()=>ChangePage(1)); for(int i=0;i<inventoryButtons.Length;i++){int index=i;inventoryButtons[i].onClick.AddListener(()=>SelectType(buttonTypes[index]));} }
        public void RenderSortedProgress(int count)
        {
            progress.text="WORKSHOP SORTING\nSorted "+count+" / "+session.items.Length+"    Remaining "+(session.items.Length-count);
            if(compact)
            {
                float fraction=session.items.Length>0?(float)count/session.items.Length:0;
                progress.text="SORTED  "+UIFormat.Count(count)+" / "+UIFormat.Count(session.items.Length);
                // Counts remain meaningful at the start; avoid rewarding a successful sort with "0.0%".
                if(progressFill&&fraction>=.01f)progress.text+="   "+Mathf.FloorToInt(fraction*100)+"%";
            }
        }
        string TossText()
        {
            var rack=session.TossRack;float distance=Vector3.Distance(session.player.view.transform.position,rack.transform.position);
            return "TOSS into "+(rack.Type?rack.Type.displayName+" rack":"empty rack")+"   "+distance.ToString("0")+" m";
        }
        // Smart Place: the rack holds another carried type, so PLACE will switch to it. Say what will land there.
        ItemDefinition smartType;int smartCount=-1;string smartText;
        string SmartPlaceText(SortRack rack,ItemDefinition type)
        {
            int count=0;foreach(var held in session.carried)if(held.definition==type)count++;
            count=session.batchPlacement?Mathf.Min(count,rack.CapacityFor(type)-rack.Count):Mathf.Min(count,1);
            if(type!=smartType||count!=smartCount){smartType=type;smartCount=count;smartText="PLACE "+(count>1?count+" ":"")+type.displayName;}
            return smartText;
        }
        void SelectType(ItemDefinition type){if(!type)return;for(int i=session.carried.Count-1;i>=0;i--)if(session.carried[i].definition==type){session.Select(i);return;}}
        string fittedTarget;
        // The aim label is 380 wide but its backplate was a fixed 340, so long refusals ("IV Bag already
        // has a rack. Follow the marker") ran past the plate. Size the plate to the message and keep the
        // label inside it; a message too long for one line even at the smallest size wraps onto a taller plate.
        void FitTargetBackdrop()
        {
            if(target.text==fittedTarget)return;fittedTarget=target.text;
            const float padX=14,minPlate=120,maxPlate=400,oneLine=30,twoLines=48;
            float room=maxPlate-padX*2,full=TextFit.Width(target,fittedTarget,TextFit.MaxSize(target));
            float smallest=TextFit.Width(target,fittedTarget,target.resizeTextForBestFit?target.resizeTextMinSize:target.fontSize);
            float width=full<=room?Mathf.Max(minPlate,full+padX*2+2):maxPlate,height=smallest<=room?oneLine:twoLines;
            targetBackdrop.rectTransform.sizeDelta=new Vector2(width,height);
            target.rectTransform.sizeDelta=new Vector2(width-padX*2,height);
        }
        void Update()
        {
            TickInventoryMotion();TickFullFeedback();TickSelectedCard();
            if(!autoScroll&&designerSkin)SetupAutoScroll();
            if(autoScroll&&session.player.blocked)autoScroll.Cancel();
            var rack=session.TargetRack;
            target.text=session.player.blocked?"":rack&&session.Active&&rack.Type==session.Active.definition&&rack.AvailabilityHint.Length>0?rack.AvailabilityHint:session.TargetItem?session.TargetItem.definition.displayName:rack?(rack.BatchesComplete?"Rack complete":rack.Type?rack.Type.displayName:"Empty rack"):session.TossRack?TossText():"";
            target.color=session.TargetItem?SortItem.HoverLabelColor:Color.white;
            if(!session.player.blocked&&rack&&session.Active)
            {
                var type=session.Active.definition;
                var placeType=session.PlaceableType(rack);
                bool accepts=placeType;
                target.text=accepts?(placeType!=type?SmartPlaceText(rack,placeType):""):rack.Type&&rack.Type!=type?"This rack only accepts "+rack.Type.displayName:!rack.Type&&rack.HomeFor(type)?SortingSession.RackRefusal(rack,type):rack.CapacityFor(type)==0?"Too big for this rack":"Rack full";
                target.color=accepts?new Color(.35f,1,.55f):new Color(1,.45f,.4f);
            }
            if(targetBackdrop){targetBackdrop.enabled=target.text.Length>0;if(targetBackdrop.enabled)FitTargetBackdrop();}
            if(revision==session.Revision&&wasBlocked==session.player.blocked) return; revision=session.Revision;wasBlocked=session.player.blocked;
            if(!sortedProgress||!sortedProgress.isActiveAndEnabled)
            {
                RenderSortedProgress(session.SortedCount);
                float fraction=session.items.Length>0?(float)session.SortedCount/session.items.Length:0;
                SetProgressFill(fraction);
            }
            // Keep the held state explicit even when the floor is covered in similar items.
            if(activeIcon){activeIcon.sprite=session.Active?session.Active.definition.icon:null;activeIcon.enabled=activeIcon.sprite;}
            int heldCount=0;
            if(session.Active)foreach(var item in session.carried)if(item.definition==session.Active.definition)heldCount++;
            // No "HOLDING" heading: it took a line and best-fit shrank the item name.
            active.text=session.Active?session.Active.definition.displayName+" ×"+heldCount:"HANDS EMPTY";
            var toasts=GetComponent<DesignerToasts>();if(toasts)toasts.Present(session.Message,session.MessageIsError,session.FullNoticeVersion);else {status.text=session.Message;status.color=session.MessageIsError?new Color(1,.68f,.32f):Color.white;}
            int groups=0;
            for(int i=0;i<session.carried.Count;i++)
            {
                var type=session.carried[i].definition;bool seen=false;
                for(int g=0;g<groups;g++)if(session.carried[selectionIndices[g]].definition==type){seen=true;break;}
                if(!seen&&groups<selectionIndices.Length)selectionIndices[groups++]=i;
            }
            if(inventoryPanel)inventoryPanel.SetActive(designerSkin||session.carried.Count>0);
            if(inventorySummary)
            {
                inventorySummary.supportRichText=true;
                inventorySummary.text=designerSkin
                    ? "COLLECTED ITEMS  <color=#FFE000>"+session.carried.Count+"/"+session.capacity+"</color>"
                    : "Collected Items  "+session.carried.Count+" / "+session.capacity;
            }
            int pageSize=designerSkin?inventoryButtons.Length:Mathf.Min(10,inventoryButtons.Length);
            int pages=Mathf.Max(1,Mathf.CeilToInt(groups/(float)pageSize));pageCount=pages;page=Mathf.Clamp(page,0,pages-1);
            var selectedType=session.Active?session.Active.definition:null;
            bool reveal=selectedType!=lastSelectedType&&selectedType&&autoScroll&&!autoScroll.ManualBusy&&!session.player.blocked;
            lastSelectedType=selectedType;
            if(reveal)for(int g=0;g<groups;g++)if(session.carried[selectionIndices[g]].definition==selectedType){page=g/pageSize;break;}
            if(previousPage){previousPage.gameObject.SetActive(pages>1);previousPage.interactable=page>0&&!session.player.blocked;}
            if(nextPage){nextPage.gameObject.SetActive(pages>1);nextPage.interactable=page<pages-1&&!session.player.blocked;}
            if(pageLabel){pageLabel.gameObject.SetActive(pages>1);pageLabel.text=(page+1)+" / "+pages;}
            for(int slot=0;slot<inventoryButtons.Length;slot++)
            {
                int group=page*pageSize+slot;bool visible=slot<pageSize&&group<groups;inventoryButtons[slot].gameObject.SetActive(visible);if(!visible){buttonTypes[slot]=null;shownCounts[slot]=0;shownSelected[slot]=false;pulseRemaining[slot]=0;if(inventoryIcons!=null&&slot<inventoryIcons.Length&&inventoryIcons[slot])inventoryIcons[slot].transform.localScale=Vector3.one;continue;}
                var type=session.carried[selectionIndices[group]].definition;int count=0;
                if(inventoryIcons!=null&&slot<inventoryIcons.Length&&inventoryIcons[slot]){inventoryIcons[slot].sprite=type.icon;inventoryIcons[slot].enabled=type.icon;}
                foreach(var item in session.carried)if(item.definition==type)count++;
                bool selected=session.Active&&session.Active.definition==type;
                if(reveal&&selected)autoScroll.Reveal((RectTransform)inventoryButtons[slot].transform);
                if(!session.player.blocked&&(buttonTypes[slot]!=type||shownCounts[slot]!=count||selected&&!shownSelected[slot]))pulseRemaining[slot]=.24f;
                buttonTypes[slot]=type;shownCounts[slot]=count;shownSelected[slot]=selected;
                bool separateCount=inventoryCounts!=null&&slot<inventoryCounts.Length&&inventoryCounts[slot];
                inventoryLabels[slot].text=type.displayName+(separateCount?"":" x"+count);
                if(separateCount)inventoryCounts[slot].text="x"+count;
                inventoryButtons[slot].interactable=!session.player.blocked;
                inventoryButtons[slot].image.color=designerSkin?(selected?Color.white:new Color(.94f,.96f,1)):(selected?new Color(.08f,.52f,.43f):new Color(.10f,.16f,.22f));
            }
        }
    }
}


