using UnityEngine;
namespace LabSorting.UI
{
    public sealed class SettingsReferenceArt:MonoBehaviour
    {
        public SettingsTutorialPanel panel;
        public UnityEngine.UI.Image image;
        public Sprite settingsSprite,tutorialSprite;
        public GameObject tutorialTitle;
        public bool separateMetallicHeader;
        void LateUpdate()
        {
            bool tutorial=panel.ShowingTutorial;
            if(separateMetallicHeader)
            {
                image.sprite=tutorial?tutorialSprite:settingsSprite;
                image.type=UnityEngine.UI.Image.Type.Sliced;
                image.preserveAspect=false;
                image.useSpriteMesh=false;
                tutorialTitle.SetActive(true);
                ((RectTransform)tutorialTitle.transform).sizeDelta=new Vector2(tutorial?660:440,tutorial?160:98);
                panel.title.rectTransform.sizeDelta=new Vector2(tutorial?550:365,48);
                panel.title.resizeTextMaxSize=tutorial?26:34;
                panel.title.rectTransform.anchoredPosition=((RectTransform)tutorialTitle.transform).anchoredPosition;
                var parent=image.rectTransform.parent as RectTransform;
                if(parent)image.rectTransform.localScale=Vector3.one*Mathf.Min(1f,Mathf.Min((parent.rect.width-32)/820f,(parent.rect.height-40)/(tutorial?700f:650f)));
                return;
            }
            image.sprite=tutorial?tutorialSprite:settingsSprite;image.type=tutorial?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;image.preserveAspect=!tutorial;image.useSpriteMesh=!tutorial;
            tutorialTitle.SetActive(tutorial);
            // Tutorial heading sits inside its top plate (it used to float just under it).
            float plate=tutorialTitle?((RectTransform)tutorialTitle.transform).anchoredPosition.y:220;
            panel.title.rectTransform.anchoredPosition=new Vector2(0,tutorial?plate:image.rectTransform.rect.height*.427f);
        }
    }
}
