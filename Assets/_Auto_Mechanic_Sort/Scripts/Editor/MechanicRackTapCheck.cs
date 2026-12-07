using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;
using LabSorting.UI;
[InitializeOnLoad]
public static class MechanicRackTapCheck
{
    const string Key="Mechanic.RackTapCheck";static double started;
    static MechanicRackTapCheck(){EditorApplication.update+=Tick;}
    public static void Run(){SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup(){if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode){SceneManager.sceneLoaded-=Loaded;var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();s.persistence=false;s.saveName=Path.GetFullPath("Temp/rack-tap-check.json");var settings=UnityEngine.Object.FindFirstObjectByType<SettingsTutorialPanel>();if(settings){settings.autoTutorial=false;settings.preferencesPrefix="Mechanic.RackTapCheck.";}Application.runInBackground=true;started=EditorApplication.timeSinceStartup;}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Ready(SortingSession s){typeof(SortingSession).GetField("nextAction",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(s,0f);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();if(!s||!s.Initialized||EditorApplication.timeSinceStartup-started<3)return;
        try
        {
            foreach(var t in UnityEngine.Object.FindObjectsByType<GuidedTutorial>(FindObjectsSortMode.None))t.Skip();s.player.blocked=false;
            foreach(var i in s.items)if(i.hitbox)i.hitbox.enabled=false;
            var rack=s.racks.First(r=>r.name.Contains("AirCompressor"));var item=s.items.First(i=>i.definition==rack.acceptedDefinition);
            var b=(Bounds)typeof(SortingSession).GetMethod("RackBounds",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(s,new object[]{rack});
            var camera=s.player.view;var front=-rack.transform.forward;var point=b.center;camera.transform.position=point+front*2;camera.transform.LookAt(point+Vector3.up*.3f);Physics.SyncTransforms();
            Check(s.TryPick(item),"pickup setup");item.CompleteMotion();Ready(s);
            var screen=(Vector2)camera.WorldToScreenPoint(point);
            s.player.blocked=true;Check(!s.TryTouchPick(screen)&&item.location==ItemLocation.Hand,"blocked input");s.player.blocked=false;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=point+front;wall.transform.localScale=Vector3.one*.6f;Physics.SyncTransforms();
            Check(!s.TryTouchPick(screen)&&item.location==ItemLocation.Hand,"foreground obstruction");UnityEngine.Object.DestroyImmediate(wall);Physics.SyncTransforms();
            camera.transform.position=point+front*(s.reach+3);camera.transform.LookAt(point);screen=camera.WorldToScreenPoint(point);
            Check(!s.TryTouchPick(screen)&&item.location==ItemLocation.Hand,"out of reach");
            camera.transform.position=point+front*2;camera.transform.LookAt(point+Vector3.up*.3f);screen=camera.WorldToScreenPoint(point);
            Check(s.TryTouchPick(screen)&&item.location==ItemLocation.Rack&&item.rack==rack,"matching rack tap placement");item.CompleteMotion();
            var wrong=s.items.First(i=>i.definition!=rack.acceptedDefinition&&i.location==ItemLocation.Loose);Check(s.TryPick(wrong),"wrong type setup");wrong.CompleteMotion();Ready(s);
            Check(!s.TryTouchPick(screen)&&wrong.location==ItemLocation.Hand&&rack.Count==1,"wrong type rejection");
            // A drag across the same rack must not place anything.
            var touch=UnityEngine.Object.FindObjectsByType<LabSorting.Player.LabTouchArea>(FindObjectsSortMode.None).First(t=>!t.movement&&t.session==s&&t.isActiveAndEnabled);
            var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){pointerId=47,position=screen};touch.OnPointerDown(e);e.delta=new Vector2(100,0);e.position+=e.delta;touch.OnDrag(e);touch.OnPointerUp(e);Check(wrong.location==ItemLocation.Hand,"drag should not place");
            File.WriteAllText("Logs/rack-tap-check.txt","PASS: matching rack tap places held item; wrong item, blocked input, foreground obstruction and out-of-reach rejected; look drag does not place. User save isolated.");
        }
        catch(Exception e){File.WriteAllText("Logs/rack-tap-check.txt","FAIL "+e);Debug.LogException(e);}
        finally{SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;}
    }
}
