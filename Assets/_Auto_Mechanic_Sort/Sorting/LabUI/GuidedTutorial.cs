using UnityEngine;
using UnityEngine.UI;
using LabSorting.Sorting;

namespace LabSorting.UI
{
    // First-run tutorial. Each step waits for the player to really do it. An animated hand shows which on-screen
    // control to use: it drags on the joystick or look area, taps a button, or points at the aim cross in the middle.
    // The hand only ever sits on fixed screen controls, so it never slides around when the camera turns, and it gets
    // out of the way while the player is using the control it demonstrates. The Pick step temporarily allows only the PICK button.
    public sealed partial class GuidedTutorial : MonoBehaviour
    {
        public enum Step { Move, Look, Pick, Place, Throw, Tools, Done }
        public enum HandMode { Hidden, Tap, Drag, Aim }
        public SortingSession session;
        public ContextActionHUD actions;
        [Tooltip("Space the hand and bubble live in (the HUD safe area).")] public RectTransform area;
        public CanvasGroup group;
        public RectTransform hand;
        public RectTransform bubble;
        public Text message, stepLabel;
        public Button skipButton, gotItButton;
        public RectTransform joystick, lookArea, pickButton, placeButton, throwButton, searchButton, magnetButton;
        public RectTransform capacityButton;
        public int ToolPage {get;private set;}
        [Min(0)] public int reward=3;
        public string preferencesPrefix="AutoMechanic.";
        [Min(.1f)] public float moveDistance=1.5f, lookDegrees=45;
        [Tooltip("Seconds without moving/turning before the hand shows the gesture again.")] [Min(0)] public float idleDelay=1.2f;
        public bool IsRunning {get;private set;}
        public Step Current {get;private set;}
        public HandMode Mode {get;private set;}
        public bool Completed=>PlayerPrefs.GetInt(preferencesPrefix+"GuidedDone",0)==1;
        public const int StepCount=7;
        const float TargetGrace=.3f, FadeSpeed=6;
        Vector3 lastPosition;float lastYaw,walked,looked,hideAt,lastActivity=-99,lastPickTarget=-99,lastRackTarget=-99,handAlpha;
        bool subscribed,paid,fresh,canThrow;float nextThrowCheck;string shown;Image handImage;
        RectTransform pointedControl,aimCrosshair;
        float nextToolAdvance;
        float lookGestureAt;

        void Awake(){if(area&&area.parent)aimCrosshair=area.parent.Find("Crosshair") as RectTransform;Hide();}
        void OnEnable(){Canvas.willRenderCanvases+=RefreshPointerLayout;if(IsRunning){Subscribe();SetToolModal(Current==Step.Tools);}}
        void OnDisable(){Canvas.willRenderCanvases-=RefreshPointerLayout;Unsubscribe();HidePickGuide();HideRackGuide();SetToolModal(false);}
        // Safe-area/canvas geometry may change after Update (resize, camera handoff).
        // Resolve the fingertip against the final control geometry just before rendering.
        void RefreshPointerLayout(){if(toolModal)UpdateToolHighlight();if(IsRunning&&session&&!session.player.NetworkBlocked&&(!session.player.blocked||toolModal)){if(Mode==HandMode.Tap&&pointedControl)Tap(pointedControl);else if(Mode==HandMode.Aim)Aim();}}

        // Start from the beginning, or from the step saved when the game was closed.
        public void Begin(bool restart)
        {
            
            int saved=restart?0:Mathf.Clamp(PlayerPrefs.GetInt(preferencesPrefix+"GuidedStep",0),0,(int)Step.Tools);
            if(saved==(int)Step.Throw)saved=(int)Step.Tools; // Older saves: dropping is now optional.
            ToolPage=restart||saved!=(int)Step.Tools?0:Mathf.Clamp(PlayerPrefs.GetInt(preferencesPrefix+"GuidedToolPage",0),0,2);
            IsRunning=true;paid=false;Subscribe();Enter((Step)saved);
        }
        public void Skip()
        {
            if(!IsRunning)return;
            
            PlayerPrefs.SetInt(preferencesPrefix+"GuidedDone",1);PlayerPrefs.DeleteKey(preferencesPrefix+"GuidedStep");PlayerPrefs.Save();
            Stop();
        }
        string StepName=>Current==Step.Tools?"tools_"+(ToolPage+1):Current.ToString().ToLowerInvariant();
        int StepOrdinal=>(int)Current+(Current==Step.Tools?ToolPage:0);
        public void GotIt(){if(!IsRunning||Current!=Step.Tools||session.player.NetworkBlocked||Time.unscaledTime<nextToolAdvance)return;nextToolAdvance=Time.unscaledTime+.35f;if(ToolPage<2){ToolPage++;Enter(Step.Tools);}else Enter(Step.Done);}
        void Stop(){IsRunning=false;Unsubscribe();Hide();}
        void Enter(Step step)
        {
            HidePickGuide();Current=step;fresh=true;lastActivity=-99;nextThrowCheck=0;canThrow=false;
            // Funnel: which step players reach (and where they leave). Each tools page counts as its own step.
            if(step!=Step.Done)
            if(step==Step.Look)lookGestureAt=Time.unscaledTime+.35f;
            if(step==Step.Done)
            {
                
                paid=session.ClaimTutorialReward(reward);hideAt=Time.unscaledTime+5;
                PlayerPrefs.SetInt(preferencesPrefix+"GuidedDone",1);PlayerPrefs.DeleteKey(preferencesPrefix+"GuidedStep");
            }
            else PlayerPrefs.SetInt(preferencesPrefix+"GuidedStep",(int)step);
            if(step==Step.Tools)PlayerPrefs.SetInt(preferencesPrefix+"GuidedToolPage",ToolPage);
            if(step==Step.Done)PlayerPrefs.DeleteKey(preferencesPrefix+"GuidedToolPage");
            PlayerPrefs.Save();
            if(gotItButton)gotItButton.gameObject.SetActive(step==Step.Tools);
            if(gotItButton){var text=gotItButton.GetComponentInChildren<Text>(true);if(text)text.text=step==Step.Tools?(ToolPage==2?"DONE":"NEXT"):"GOT IT";}
            if(skipButton)skipButton.gameObject.SetActive(step!=Step.Done&&step!=Step.Tools); SetToolModal(step==Step.Tools);
            if(stepLabel)stepLabel.text=step==Step.Done?"":"STEP "+(step==Step.Tools?5+ToolPage:Mathf.Min((int)step+1,StepCount))+" / "+StepCount;
            shown=null;
        }

        void Subscribe(){if(subscribed||!session)return;session.Feedback+=OnFeedback;session.SearchStarted+=OnSearch;session.MagnetCollected+=OnMagnet;subscribed=true;}
        void Unsubscribe(){if(!subscribed||!session)return;session.Feedback-=OnFeedback;session.SearchStarted-=OnSearch;session.MagnetCollected-=OnMagnet;subscribed=false;}
        // Doing a later action early skips ahead (someone who already picks things up knows how to walk).
        void OnFeedback(SortingCue cue)
        {
            if(!IsRunning)return;
            if(cue==SortingCue.Pick&&Current<=Step.Pick)Enter(Step.Place);
            else if(cue==SortingCue.Throw&&Current==Step.Place&&!session.Active){HideRackGuide();Enter(Step.Pick);}
            else if(cue==SortingCue.Place&&Current<=Step.Place){Enter(Step.Tools);placedHintUntil=Time.unscaledTime+1.3f;}
            else if(cue==SortingCue.Throw&&Current==Step.Throw)Enter(Step.Tools);
            // A toss is a placement made with the THROW button: it counts for either step.
            else if(cue==SortingCue.Toss){if(Current<=Step.Place)Enter(Step.Throw);else if(Current==Step.Throw)Enter(Step.Tools);}
        }
        void OnSearch(ItemDefinition type,int count){} // Tool use is optional; only NEXT advances these explanations.
        void OnMagnet(ItemDefinition type,Vector3[] origins){}

        void Update()
        {
            if(!IsRunning)return;
            if(gotItButton&&Current==Step.Tools)gotItButton.interactable=!session.player.NetworkBlocked&&Time.unscaledTime>=nextToolAdvance;
            // Walking and turning are measured frame by frame from the first frame of the step. One-frame jumps
            // (loading a save restores the player's position and view) are not counted as walking or looking.
            var position=session.player.transform.position;float yaw=session.player.look.Yaw;
            if(fresh){fresh=false;lastPosition=position;lastYaw=yaw;walked=looked=0;}
            float stepDistance=Flat(position-lastPosition),turn=Mathf.Abs(Mathf.DeltaAngle(lastYaw,yaw));lastPosition=position;lastYaw=yaw;
            if(stepDistance<1){walked+=stepDistance;if(stepDistance>.002f)lastActivity=Time.unscaledTime;}
            if(turn<90){looked+=turn;if(turn>.05f)lastActivity=Time.unscaledTime;}
            if(actions&&actions.PickVisible)lastPickTarget=Time.unscaledTime;
            if(RackReady())lastRackTarget=Time.unscaledTime;
            bool blocked=session.player.NetworkBlocked||(session.player.blocked&&!session.player.TutorialBlocked);
            if(blocked)HidePickGuide();
            UpdateRackGuide(blocked);
            group.alpha=blocked?0:1;group.blocksRaycasts=!blocked;
            if(Current==Step.Done){SetHand(HandMode.Hidden);SetText();FadeHand();if(Time.unscaledTime>=hideAt)Stop();return;}
            if(blocked)return;
            bool idle=Time.unscaledTime-lastActivity>idleDelay;
            switch(Current)
            {
                case Step.Move:
                    if(walked>=moveDistance){Enter(Step.Look);return;}
                    if(idle)Drag(joystick,new Vector2(0,-10),new Vector2(0,55),55);else SetHand(HandMode.Hidden);
                    break;
                case Step.Look:
                    if(looked>=lookDegrees){Enter(Step.Pick);return;}
                    // The look area spans the whole screen; demonstrate the swipe where the right thumb rests.
                    if(Time.unscaledTime>=lookGestureAt&&(idle||looked<1))Drag(lookArea,new Vector2(-140,-60),new Vector2(140,-60),55,.75f);else SetHand(HandMode.Hidden);
                    break;
                case Step.Pick:
                    // Hands already full (e.g. replaying the tutorial later): picking can't be practised, move on.
                    if(session.carried.Count>=session.capacity){Enter(Step.Place);return;}
                    ShowPick();break;
                case Step.Place:
                    if(!session.Active){HideRackGuide();Enter(Step.Pick);ShowPick();break;}
                    if(Recent(lastRackTarget))Tap(placeButton);else Aim();
                    break;
                case Step.Throw:
                    if(!session.Active||session.Active.Moving){ShowPick();break;}
                    // A throw needs clear floor ahead, and the lab is full of piles: only show THROW when it will work.
                    if(Time.unscaledTime>=nextThrowCheck){nextThrowCheck=Time.unscaledTime+.25f;canThrow=session.TossRack||session.TryThrowPosition(session.Active,out _);}
                    if(canThrow)Tap(throwButton);else Aim();
                    break;
                case Step.Tools:
                    Tap(gotItButton?gotItButton.transform as RectTransform:null);UpdateToolHighlight();if(hand)hand.SetAsLastSibling();break;
            }
            SetText();FadeHand();
        }
        // Aiming at an item shows PICK; otherwise the hand points at the aim cross. Short gaps (moving over a pile)
        // keep the hand where it is, so it does not flicker between the two.
        void ShowPick(){if(Current==Step.Pick&&UpdatePickGuide())return;if(Recent(lastPickTarget))Tap(pickButton);else Aim();}
        bool Recent(float time)=>Time.unscaledTime-time<=TargetGrace;
        bool RackReady()=>session.TargetRack&&session.Active&&!session.Active.Moving&&session.TargetRack.CanAccept(session.Active.definition);

        // ---------- Hand ----------
        void SetHand(HandMode mode){Mode=mode;}
        // Fade in/out instead of popping, so short changes do not look like flicker.
        void FadeHand()
        {
            if(!hand)return;if(!handImage)handImage=hand.GetComponent<Image>();
            handAlpha=Mathf.MoveTowards(handAlpha,Mode==HandMode.Hidden?0:1,FadeSpeed*Time.unscaledDeltaTime);
            hand.gameObject.SetActive(handAlpha>0);
            if(handImage){var c=handImage.color;c.a=handAlpha;handImage.color=c;}
        }
        Vector2 Local(RectTransform target)=>Local(target,.5f);
        // A point across the target's width (0 = left edge, 1 = right edge) in the hand's space.
        Vector2 Local(RectTransform target,float across){var r=target.rect;return area.InverseTransformPoint(target.TransformPoint(new Vector2(Mathf.Lerp(r.xMin,r.xMax,across),r.center.y)));}
        // The sprite points right with its pivot on the fingertip. Mirror it for targets on the left of the screen.
        void PutHand(Vector2 tip,float angle,bool mirror,float press)
        {
            hand.localPosition=new Vector3(tip.x,tip.y,0);
            hand.localRotation=Quaternion.Euler(0,0,angle);hand.localScale=new Vector3(mirror?-press:press,press,1);
        }
        void Tap(RectTransform target)
        {
            pointedControl=target;
            if(!target||!target.gameObject.activeInHierarchy){SetHand(HandMode.Hidden);return;}
            SetHand(HandMode.Tap);
            if(Current==Step.Tools&&gotItButton&&target==gotItButton.transform)
            {
                var bottom=target.rect;
                Vector2 nextTip=area.InverseTransformPoint(target.TransformPoint(new Vector2(bottom.center.x,bottom.yMin)));
                float phase=Mathf.Repeat(Time.unscaledTime,1f);
                float gap=8+14*(.5f+.5f*Mathf.Cos(phase*Mathf.PI*2));
                PutHand(nextTip-Vector2.up*gap,90,false,1);
                return;
            }
            bool mirror=Local(target).x<area.rect.center.x-area.rect.width*.2f;
            // Touch the near end of the button so its label stays readable.
            var tip=Local(target,mirror?.85f:.15f);
            float angle=mirror?20:-20;var direction=Quaternion.Euler(0,0,angle)*(mirror?Vector3.left:Vector3.right);
            // Move in, press, move back out: one tap per second.
            float t=Mathf.Repeat(Time.unscaledTime,1f),away=t<.4f?Mathf.Lerp(30,0,Smooth(t/.4f)):t<.65f?0:Mathf.Lerp(0,30,Smooth((t-.65f)/.35f));
            PutHand(tip-(Vector2)direction*away,angle,mirror,t>=.4f&&t<.65f?.9f:1);
        }
        void Drag(RectTransform target,Vector2 from,Vector2 to,float angle,float across=.5f)
        {
            if(!target||!target.gameObject.activeInHierarchy){SetHand(HandMode.Hidden);return;}
            SetHand(HandMode.Drag);
            float t=Mathf.Repeat(Time.unscaledTime,1.6f)/1.6f;float k=t<.5f?Smooth(t*2):Smooth(2-t*2);
            PutHand(Local(target,across)+Vector2.Lerp(from,to,k),angle,false,.92f);
        }
        // Points at the aim cross in the middle of the screen from below-left, nudging gently. Fixed on screen.
        void Aim()
        {
            SetHand(HandMode.Aim);
            var center=aimCrosshair?(Vector2)area.InverseTransformPoint(aimCrosshair.position):area.rect.center;
            float angle=35;var direction=(Vector2)(Quaternion.Euler(0,0,angle)*Vector3.right);
            float away=26+Mathf.Sin(Time.unscaledTime*5)*6;
            PutHand(center-direction*away,angle,false,.9f);
        }
        static float Smooth(float t){t=Mathf.Clamp01(t);return t*t*(3-2*t);}
        static float Flat(Vector3 v)=>new Vector2(v.x,v.z).magnitude;

        // ---------- Text ----------
        void SetText()
        {
            string text=Instruction();if(text==shown)return;shown=text;if(message)message.text=text;
        }
        string Instruction()
        {
            bool pc=!Application.isMobilePlatform;bool carrying=session.Active;
            switch(Current)
            {
                case Step.Move: return "Use the joystick to walk around the lab."+(pc?"  (W A S D)":"");
                case Step.Look: return "Drag on the right side of the screen to look around."+(pc?"  (drag with mouse or touchpad)":"");
                case Step.Pick: if(pickGuideTarget)return pickGuideReady?"Tap PICK to grab this item.":"Looking at a nearby item..."; return Mode==HandMode.Tap?"Tap PICK to grab the item you are aiming at."+(pc?"  (E)":""):"Aim the + at any item on the floor. PICK appears when you can grab it.";
                case Step.Place:
                    if(!carrying)return "Pick up an item first.";
                    return Mode==HandMode.Tap?"Tap PLACE. The first item on a rack decides what that rack holds."+(pc?"  (F)":""):GuidedRack?"Walk to the marked rack ("+Mathf.CeilToInt(Vector3.Distance(session.player.transform.position,GuidedRack.transform.position))+" m), then aim the + anywhere on it.":"Find an empty rack on this floor, or one holding the same item.";
                case Step.Throw:
                    if(!carrying)return "Pick up another item first.";
                    if(Mode!=HandMode.Tap)return "Your item will drop forward when there is room.";
                    return "Tap DROP to throw one item gently forward."+(pc?"  (Q)":"");
                case Step.Tools: return ToolPage==0?"SEARCH outlines matching loose items for at least 30 seconds.":ToolPage==1?"MAGNET collects matching items. Hands full? Place or drop an item.":"CAPACITY is how many items you can carry. The + offers extra slots for cash or an ad.";
                default: return paid?"Well done! +$"+reward+"\nNow sort every item to finish the lab.":"Well done!\nNow sort every item to finish the lab.";
            }
        }
        void Hide(){HidePickGuide();SetToolModal(false);HideRackGuide();Mode=HandMode.Hidden;handAlpha=0;if(hand)hand.gameObject.SetActive(false);if(group){group.alpha=0;group.blocksRaycasts=false;}}
    }
}

