using UnityEngine;
using UnityEngine.EventSystems;
using LabSorting.Sorting;
namespace LabSorting.UI
{
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public sealed class SortingHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public SortingSession session;
        public bool place;
        int pointer=int.MinValue; int generation;
        UnityEngine.UI.Image holdProgress;
        void Awake()
        {
            var go=new GameObject("Hold progress",typeof(RectTransform),typeof(UnityEngine.UI.Image));
            go.layer=gameObject.layer;go.transform.SetParent(transform,false);
            holdProgress=go.GetComponent<UnityEngine.UI.Image>();holdProgress.raycastTarget=false;
            holdProgress.color=new Color(.55f,1f,.85f,.85f);
            var rect=holdProgress.rectTransform;rect.anchorMin=new Vector2(.15f,.08f);rect.anchorMax=new Vector2(.15f,.08f);
            rect.pivot=Vector2.zero;rect.sizeDelta=new Vector2(0,3);holdProgress.enabled=false;
        }
        public bool PointerHeld=>pointer!=int.MinValue;
        public void OnPointerDown(PointerEventData e)
        {
            if(pointer!=int.MinValue||e.button!=PointerEventData.InputButton.Left||!GetComponent<UnityEngine.UI.Button>().IsInteractable())return;
            pointer=e.pointerId;session.BeginHold(place);generation=session.HoldGeneration;
        }
        public void OnPointerUp(PointerEventData e){if(e.pointerId==pointer)Release();}
        public void OnPointerExit(PointerEventData e){if(e.pointerId==pointer)Cancel();}
        void Release(){pointer=int.MinValue;if(session&&generation==session.HoldGeneration)session.EndHold(place);}
        void Cancel(){bool owned=PointerHeld;pointer=int.MinValue;if(owned&&session&&generation==session.HoldGeneration)session.CancelHold();}
        void Update()
        {
            if(PointerHeld&&session&&(session.player.blocked||generation!=session.HoldGeneration))Cancel();
            if(!holdProgress)return;
            holdProgress.enabled=PointerHeld&&session&&session.IsHoldingAction(place);
            if(holdProgress.enabled){var rect=holdProgress.rectTransform;rect.anchorMax=new Vector2(.15f+.7f*session.HoldProgress,.08f);}
        }
        void OnDisable(){Cancel();if(holdProgress)holdProgress.enabled=false;}
        void OnApplicationFocus(bool focus){if(!focus)Cancel();}
        void OnApplicationPause(bool pause){if(pause)Cancel();}
    }
}
