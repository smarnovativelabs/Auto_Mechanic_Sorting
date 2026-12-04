using UnityEngine;
using UnityEngine.UI;
using LabSorting.Player;

namespace LabSorting.UI
{
    // Four direct choices in Settings; selecting quality never opens another panel.
    public sealed class GraphicsQualityPanel : MonoBehaviour
    {
        readonly Button[] choices=new Button[4];
        LabQuality shown=(LabQuality)(-1);
        Sprite blueButton,goldButton;
        static readonly Color Gold=new Color(1,.77f,.2f),Navy=new Color(.025f,.07f,.22f);
        public static void Install(SettingsTutorialPanel settings)
        {
            if(!settings.settingsContent||settings.settingsContent.GetComponent<GraphicsQualityPanel>())return;
            settings.settingsContent.AddComponent<GraphicsQualityPanel>().Build(settings);
        }
        void Build(SettingsTutorialPanel settings)
        {
            var font=settings.sensitivityLabel.font;
            var help=settings.settingsContent.transform.Find("HowToPlay");
            if(help)blueButton=help.GetComponent<Image>().sprite;
            if(settings.nextButton)goldButton=settings.nextButton.image.sprite;
            // Retain the artwork's row spacing, with help above compact footer links.
            Move("LanguageLabel",-134);Move("Language",-134);Move("LanguageSoon",-134);
            Move("HowToPlay",-203);Move("PrivacyChoices",-203);Move("PlayAgain",-203);
            Move("PrivacyPolicy",-232);Move("RestorePurchases",-232);
            var version=transform.Find("Version") as RectTransform;
            if(version)version.anchoredPosition=new Vector2(0,-247);
            var heading=Label(transform,font,"GRAPHICS",new Vector2(-255,-65),new Vector2(170,42),20);
            heading.alignment=TextAnchor.MiddleLeft;
            for(int i=0;i<choices.Length;i++)
            {
                var choice=(LabQuality)i;
                var rect=(RectTransform)new GameObject("Quality_"+choice,typeof(RectTransform),typeof(Image),typeof(Button)).transform;
                rect.SetParent(transform,false);rect.gameObject.layer=gameObject.layer;
                rect.anchoredPosition=new Vector2(-104+i*128,-65);rect.sizeDelta=new Vector2(118,44);
                var button=rect.GetComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();
                button.image.sprite=blueButton?blueButton:Rounded();button.image.type=blueButton?Image.Type.Simple:Image.Type.Sliced;button.image.preserveAspect=blueButton;
                var outline=rect.gameObject.AddComponent<UnityEngine.UI.Outline>();outline.effectColor=Gold;outline.effectDistance=new Vector2(1,-1);
                var text=Label(rect,font,choice.ToString().ToUpperInvariant(),Vector2.zero,new Vector2(106,36),18);
                
                button.onClick.AddListener(()=>{LabDeviceQuality.Select(choice);Refresh();});choices[i]=button;
            }
            Refresh();
        }
        static Sprite rounded;
        static Sprite Rounded()
        {
            if(rounded)return rounded;
            var texture=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Quality button corners",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float dx=Mathf.Max(8-x,0,x-23),dy=Mathf.Max(8-y,0,y-23);texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(8.5f-Mathf.Sqrt(dx*dx+dy*dy))));}
            texture.Apply();rounded=Sprite.Create(texture,new Rect(0,0,32,32),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(10,10,10,10));return rounded;
        }
        void Move(string name,float y,float height=0)
        {
            var rect=transform.Find(name) as RectTransform;if(!rect)return;
            rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,y);
            if(height>0)rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        }
        void Refresh()
        {
            if(!choices[0])return;
            LabDeviceQuality.Initialize();shown=LabDeviceQuality.Choice;
            for(int i=0;i<choices.Length;i++)
            {
                bool selected=i==(int)shown;
                choices[i].image.color=blueButton?Color.white:selected?Gold:Navy;
                if(blueButton)choices[i].image.sprite=selected&&goldButton?goldButton:blueButton;
                choices[i].GetComponent<UnityEngine.UI.Outline>().enabled=!blueButton;
                choices[i].GetComponentInChildren<Text>().color=selected?Navy:Color.white;
                choices[i].GetComponent<UnityEngine.UI.Outline>().effectColor=selected?Color.white:Gold;
            }
        }
        void OnEnable(){Refresh();}
        void Update(){if(shown!=LabDeviceQuality.Choice)Refresh();}
        static Text Label(Transform parent,Font font,string value,Vector2 position,Vector2 size,int points)
        {
            var go=new GameObject(value,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);go.layer=parent.gameObject.layer;
            var label=go.GetComponent<Text>();label.font=font;label.text=value;label.color=Color.white;
            label.alignment=TextAnchor.MiddleCenter;label.alignByGeometry=true;label.fontSize=points;label.resizeTextForBestFit=true;
            label.resizeTextMaxSize=points;label.resizeTextMinSize=14;label.raycastTarget=false;
            label.rectTransform.anchoredPosition=position;label.rectTransform.sizeDelta=size;return label;
        }
    }
}
