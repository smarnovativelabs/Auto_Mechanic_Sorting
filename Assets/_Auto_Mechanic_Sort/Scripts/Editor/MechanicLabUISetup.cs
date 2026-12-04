using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using LabSorting.Sorting;
using LabSorting.Player;
using LabSorting.UI;
using LabSorting.Services;
using Object=UnityEngine.Object;

public static class MechanicLabUISetup
{
    const string Folder="Assets/_Auto_Mechanic_Sort/Sorting/LabUI";
    [MenuItem("Auto Mechanic/Sorting/Install Lab Gameplay UI")]
    public static void Install()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        if(Object.FindFirstObjectByType<MechanicLabUIBridge>())throw new Exception("Lab HUD already installed; edit it without rebuilding.");
        File.Copy(scene.path,"Logs/Car Mechanic 1.before-lab-ui.unity",true);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/LabGameplayUI.prefab");
        var ui=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);Undo.RegisterCreatedObjectUndo(ui,"Import Lab gameplay UI");
        PrefabUtility.UnpackPrefabInstance(ui,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        ui.name="Mechanic Lab Gameplay UI";ui.transform.SetParent(s.transform,false);ui.SetActive(true);
        var commerce=ui.AddComponent<SupplyCommerce>();commerce.session=s;
        var feedback=s.GetComponent<SortingFeedback>();
        foreach(var component in ui.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(!component)throw new Exception("Missing UI script");
            foreach(var field in component.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance))
            {
                Object replacement=null;
                if(field.FieldType==typeof(SortingSession))replacement=s;
                else if(field.FieldType==typeof(SortingFeedback))replacement=feedback;
                else if(field.FieldType==typeof(LabPlayerInput))replacement=s.player;
                else if(field.FieldType==typeof(LabLookRig))replacement=s.player.look;
                else if(field.FieldType==typeof(SupplyCommerce))replacement=commerce;
                if(replacement)field.SetValue(component,replacement);
            }
            // External session targets in serialized button events were deliberately cleared during extraction.
            var serialized=new SerializedObject(component);var p=serialized.GetIterator();
            while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference&&p.name=="m_Target"&&!p.objectReferenceValue)
            {
                string parent=p.propertyPath.Substring(0,p.propertyPath.LastIndexOf('.'));
                var method=serialized.FindProperty(parent+".m_MethodName");if(method==null||string.IsNullOrEmpty(method.stringValue))continue;
                Object owner=null;
                foreach(var candidate in new Object[]{s,feedback,s.player,s.player.look,commerce})
                    if(candidate.GetType().GetMethods().Any(m=>m.Name==method.stringValue)){owner=candidate;break;}
                if(owner){p.objectReferenceValue=owner;var type=serialized.FindProperty(parent+".m_TargetAssemblyTypeName");if(type!=null)type.stringValue=owner.GetType().AssemblyQualifiedName;}
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(component);
        }
        var settings=ui.GetComponent<SettingsTutorialPanel>();settings.preferencesPrefix="AutoMechanic.";settings.promptForLanguage=false;settings.autoTutorial=true;
        ui.GetComponent<GuidedTutorial>().preferencesPrefix="AutoMechanic.";
        ui.GetComponent<ServicePresentation>().automaticConnectivity=false;
        var bridge=ui.AddComponent<MechanicLabUIBridge>();bridge.session=s;bridge.menus=ui.GetComponent<DesignerMenus>();
        var save=bridge.menus.pauseRoot.GetComponentsInChildren<Button>(true).First(b=>b.name=="Save");
        var menu=Object.Instantiate(save,save.transform.parent);menu.name="MainMenu";menu.onClick=new Button.ButtonClickedEvent();
        var menuRect=(RectTransform)menu.transform;menu.gameObject.SetActive(true);menuRect.anchoredPosition=new Vector2(0,-194);menu.GetComponentInChildren<Text>().text="MAIN MENU";
        UnityEventTools.AddPersistentListener(menu.onClick,bridge.MainMenu);
        // Source-only language/privacy/service debug panels cannot call another game's services.
        foreach(var t in ui.GetComponentsInChildren<Transform>(true))if(new[]{"Language","LanguageLabel","LanguageSoon","PrivacyChoices","PrivacyPolicy","RestorePurchases","ServicesPanel","ReviewPrompt"}.Contains(t.name))t.gameObject.SetActive(false);
        foreach(var button in ui.GetComponentsInChildren<Button>(true))
            for(int i=button.onClick.GetPersistentEventCount()-1;i>=0;i--)
                if(!button.onClick.GetPersistentTarget(i)){UnityEventTools.RemovePersistentListener(button.onClick,i);button.gameObject.SetActive(false);}
        var old=Object.FindFirstObjectByType<MechanicSortingHUD>();if(old){Undo.RecordObject(old.gameObject,"Replace workshop HUD");old.gameObject.SetActive(false);}
        foreach(var guide in s.GetComponents<MatchingRackGuide>())guide.enabled=false;
        s.bundleEconomy=true;
        EditorUtility.SetDirty(s);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        MechanicSortingSetup.Test();
        Validate();
    }
    public static void Validate()
    {
        var bridge=Object.FindFirstObjectByType<MechanicLabUIBridge>();if(!bridge)throw new Exception("Missing workshop UI");
        var root=bridge.gameObject;var issues=new System.Collections.Generic.List<string>();
        foreach(var t in root.GetComponentsInChildren<Transform>(true))if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)issues.Add("Missing script: "+t.name);
        foreach(var b in root.GetComponentsInChildren<Button>(true))for(int i=0;i<b.onClick.GetPersistentEventCount();i++)if(!b.onClick.GetPersistentTarget(i))issues.Add("Unbound button: "+b.name+"."+b.onClick.GetPersistentMethodName(i));
        foreach(var hud in root.GetComponentsInChildren<MonoBehaviour>(true))foreach(var f in hud.GetType().GetFields())if(f.FieldType==typeof(SortingSession)&&f.GetValue(hud)!=bridge.session)issues.Add("Wrong session: "+hud.GetType().Name);
        File.WriteAllText("Logs/MechanicSorting-lab-ui.txt",$"{root.GetComponentsInChildren<Button>(true).Length} UI buttons; original Lab art/layout.\n"+string.Join("\n",issues));
        if(issues.Any())Debug.LogWarning("Imported UI binding audit: "+string.Join("; ",issues));
    }
    public static void Icons()
    {
            MechanicItemSpriteSheet.Build();
    }
}
