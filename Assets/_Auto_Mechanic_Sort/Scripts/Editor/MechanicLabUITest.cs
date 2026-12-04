using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;
using LabSorting.UI;

[InitializeOnLoad]
public static class MechanicLabUITest
{
    const string Key="MechanicSorting.UIReview";
    static int stage,waitFrame;static double waitUntil;
    static SortingSession.Snapshot snapshot;
    static readonly System.Collections.Generic.List<string> errors=new System.Collections.Generic.List<string>();
    static MechanicLabUITest(){EditorApplication.update+=Tick;Application.logMessageReceived+=(m,t,k)=>{if(SessionState.GetBool(Key,false)&&(k==LogType.Error||k==LogType.Exception||k==LogType.Assert))errors.Add(m);};}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup(){if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        SceneManager.sceneLoaded-=Loaded;var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if(s){s.persistence=false;s.saveName=Path.GetFullPath("Temp/MechanicSorting-ui-test.json");}Application.runInBackground=true;
        var settings=UnityEngine.Object.FindFirstObjectByType<SettingsTutorialPanel>();if(settings){settings.autoTutorial=false;settings.preferencesPrefix="AutoMechanic.UITest.";}
        var tutorial=UnityEngine.Object.FindFirstObjectByType<GuidedTutorial>();if(tutorial)tutorial.preferencesPrefix="AutoMechanic.UITest.";
    }
    public static void Run(){errors.Clear();stage=0;waitFrame=0;waitUntil=0;SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    static void Check(bool value,string why){if(!value)throw new Exception(why);}
    public static void Capture(string name)
    {
        var bridge=UnityEngine.Object.FindFirstObjectByType<MechanicLabUIBridge>();var canvas=bridge.GetComponent<Canvas>();var camera=bridge.session.player.view;
        var responsive=bridge.GetComponent<LabResponsiveLayout>();bool response=responsive.enabled;responsive.enabled=false;
        var scaler=bridge.GetComponent<UnityEngine.UI.CanvasScaler>();var resolution=scaler.referenceResolution;scaler.referenceResolution=new Vector2(1280,720);
        var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;float plane=canvas.planeDistance;var oldRT=camera.targetTexture;var active=RenderTexture.active;
        var rt=new RenderTexture(1280,720,24);Texture2D image=null;
        try{camera.targetTexture=rt;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.5f;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());}
        finally{canvas.renderMode=mode;canvas.worldCamera=oldCamera;canvas.planeDistance=plane;camera.targetTexture=oldRT;RenderTexture.active=active;scaler.referenceResolution=resolution;responsive.enabled=response;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);}
    }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling||EditorApplication.timeSinceStartup<waitUntil||Time.frameCount<waitFrame)return;
        try
        {
            var bridge=UnityEngine.Object.FindFirstObjectByType<MechanicLabUIBridge>();if(!bridge||!bridge.session.Initialized)return;
            var s=bridge.session;var root=bridge.gameObject;var settings=root.GetComponent<SettingsTutorialPanel>();if(!settings.StartupReady)return;
            var menus=root.GetComponent<DesignerMenus>();var progress=root.GetComponent<ItemsProgressPanel>();var supply=root.GetComponent<SupplyPanel>();
            if(stage==0){snapshot=s.Capture();waitUntil=EditorApplication.timeSinceStartup+1;stage++;return;}
            Check(errors.Count==0,"UI runtime errors: "+string.Join("\n",errors.Take(8)));
            switch(stage)
            {
                case 1:
                    Capture("LabUI-gameplay");Check(!s.player.blocked,"Startup remains blocked");
                    foreach(var item in s.items.Take(3)){Check(s.TryPick(item),"UI inventory pickup failed");item.CompleteMotion();}
                    break;
                case 2:
                    Capture("LabUI-inventory");Check(root.GetComponent<SortingHUD>().inventoryIcons.Any(i=>i&&i.sprite),"No mechanic inventory icons");
                    menus.OpenPause();Check(menus.IsOpen&&s.player.blocked,"Pause did not block input");break;
                case 3:
                    Capture("LabUI-pause");menus.Close();Check(!s.player.blocked,"Pause did not restore input");settings.OpenSettings();Check(settings.IsOpen,"Settings did not open");break;
                case 4:
                    Capture("LabUI-settings");float previous=s.player.look.SensitivityMultiplier;settings.ChangeSensitivity(1.25f);Check(Mathf.Abs(s.player.look.SensitivityMultiplier-1.25f)<.001f,"Sensitivity control failed");settings.ChangeSensitivity(previous);settings.CloseRequested();progress.Open();Check(progress.IsOpen,"Item progress did not open");break;
                case 5:
                    Capture("LabUI-item-progress");progress.Close();supply.OpenSlots();Check(supply.IsOpen,"Capacity offer did not open");break;
                case 6:
                    Capture("LabUI-capacity");int capacity=s.capacity,cash=s.Cash;supply.BuyCash();Check(s.capacity==capacity+s.OfferAmount(SupplyKind.Slot)&&s.Cash==cash-s.OfferPrice(SupplyKind.Slot),"Capacity cash offer failed");supply.Close();Check(!s.player.blocked,"Supply panel input lock");Check(s.Restore(snapshot),"Restore UI test state failed");
                    root.GetComponent<GuidedTutorial>().Begin(true);Check(root.GetComponent<GuidedTutorial>().IsRunning,"Guided tutorial did not start");break;
                case 7:
                    Capture("LabUI-tutorial");root.GetComponent<GuidedTutorial>().Skip();Check(!s.player.TutorialBlocked&&!s.player.PickTutorialLocked,"Tutorial skip left controls locked");
                    File.WriteAllText("Logs/MechanicSorting-ui-playcheck.txt","PASS: original Lab HUD startup, mechanic inventory icons, pause/resume input blocking, settings/sensitivity, item progress, capacity cash purchase, tutorial/skip; no runtime exceptions. User save isolated.");
                    SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;return;
            }
            stage++;waitUntil=EditorApplication.timeSinceStartup+.7;waitFrame=Time.frameCount+4;
        }
        catch(Exception e){File.WriteAllText("Logs/MechanicSorting-ui-playcheck.txt","FAIL: "+e);SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;Debug.LogException(e);}
    }
}
