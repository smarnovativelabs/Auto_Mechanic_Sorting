using LabSorting.Sorting;
using UnityEngine;
using UnityEngine.UI;

namespace LabSorting.UI
{
    // A short, skippable interlude inside the existing completion modal owns no gameplay/input state.
    public sealed class WorkshopComparison : MonoBehaviour
    {
        GameObject overlay;
        RawImage before,after;
        RectTransform beforeFrame,afterFrame;
        float remaining;
        bool paused;
        public bool IsShowing=>overlay&&overlay.activeSelf;
        public void Show(Transform parent,Font font,WorkshopCleanup cleanup)
        {
            Hide();
            if(!cleanup||!cleanup.CaptureAfter())return;
            if(!overlay)Build(parent,font);
            before.texture=cleanup.Before;after.texture=cleanup.After;
            remaining=4.5f;overlay.SetActive(true);overlay.transform.SetAsLastSibling();Layout();
        }
        void Build(Transform parent,Font font)
        {
            overlay=new GameObject("Workshop before and after",typeof(RectTransform),typeof(Image));
            overlay.transform.SetParent(parent,false);Stretch((RectTransform)overlay.transform,Vector2.zero,Vector2.one);
            overlay.GetComponent<Image>().color=new Color(.025f,.04f,.055f,1f);
            Label("A WORKSHOP WORTH THE WORK",font,new Vector2(.06f,.88f),new Vector2(.94f,.96f),28);
            Label("The clutter is gone. Your workshop is ready.",font,new Vector2(.06f,.79f),new Vector2(.94f,.87f),19);
            beforeFrame=Frame("BEFORE",font,out before);afterFrame=Frame("AFTER",font,out after);
            var buttonObject=new GameObject("Continue to results",typeof(RectTransform),typeof(Image),typeof(Button));
            buttonObject.transform.SetParent(overlay.transform,false);
            Stretch((RectTransform)buttonObject.transform,new Vector2(.25f,.035f),new Vector2(.75f,.12f));
            buttonObject.GetComponent<Image>().color=new Color(.12f,.42f,.31f);
            var button=buttonObject.GetComponent<Button>();button.targetGraphic=buttonObject.GetComponent<Image>();button.onClick.AddListener(Hide);
            var text=Label("CONTINUE",font,Vector2.zero,Vector2.one,22);
            text.transform.SetParent(buttonObject.transform,false);Stretch(text.rectTransform,Vector2.zero,Vector2.one);
        }
        RectTransform Frame(string title,Font font,out RawImage image)
        {
            var go=new GameObject(title,typeof(RectTransform),typeof(Image));go.transform.SetParent(overlay.transform,false);
            go.GetComponent<Image>().color=new Color(.055f,.075f,.09f);go.GetComponent<Image>().raycastTarget=false;
            var label=Label(title,font,new Vector2(.02f,.86f),new Vector2(.98f,1),21);
            label.transform.SetParent(go.transform,false);Stretch(label.rectTransform,new Vector2(.02f,.86f),new Vector2(.98f,1));
            var viewport=new GameObject("Photo bounds",typeof(RectTransform));viewport.transform.SetParent(go.transform,false);
            Stretch((RectTransform)viewport.transform,new Vector2(.02f,.02f),new Vector2(.98f,.85f));
            var photo=new GameObject("Photo",typeof(RectTransform),typeof(RawImage),typeof(AspectRatioFitter));photo.transform.SetParent(viewport.transform,false);
            image=photo.GetComponent<RawImage>();image.raycastTarget=false;
            var fit=photo.GetComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=16f/9;
            return (RectTransform)go.transform;
        }
        Text Label(string value,Font font,Vector2 min,Vector2 max,int size)
        {
            var go=new GameObject(value,typeof(RectTransform),typeof(Text));go.transform.SetParent(overlay.transform,false);
            var text=go.GetComponent<Text>();text.text=value;text.font=font;text.fontSize=size;text.color=Color.white;
            text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;text.resizeTextForBestFit=true;text.resizeTextMinSize=12;text.resizeTextMaxSize=size;
            Stretch(text.rectTransform,min,max);return text;
        }
        static void Stretch(RectTransform rect,Vector2 min,Vector2 max){rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;}
        void Layout()
        {
            var rect=(RectTransform)overlay.transform;
            if(rect.rect.width>=rect.rect.height)
            {Stretch(beforeFrame,new Vector2(.04f,.18f),new Vector2(.49f,.77f));Stretch(afterFrame,new Vector2(.51f,.18f),new Vector2(.96f,.77f));}
            else
            {Stretch(beforeFrame,new Vector2(.06f,.47f),new Vector2(.94f,.77f));Stretch(afterFrame,new Vector2(.06f,.15f),new Vector2(.94f,.45f));}
        }
        void Update()
        {
            if(!IsShowing||paused)return;
            Layout();remaining-=Time.unscaledDeltaTime;
            if(remaining<=0)Hide();
        }
        public void Hide(){if(overlay)overlay.SetActive(false);}
        void OnApplicationPause(bool value){paused=value;}
        void OnDisable(){Hide();}
        void OnDestroy(){if(overlay)Destroy(overlay);}
    }
}
