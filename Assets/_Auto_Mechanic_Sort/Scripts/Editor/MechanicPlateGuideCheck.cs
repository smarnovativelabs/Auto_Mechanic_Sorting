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
public static class MechanicPlateGuideCheck
{
    const string Key="Mechanic.PlateGuideCheck";
    static double started;
    static MechanicPlateGuideCheck(){EditorApplication.update+=Tick;}
    public static void Run(){SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup(){if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode){SceneManager.sceneLoaded-=Loaded;var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();s.persistence=false;s.saveName=Path.GetFullPath("Temp/plate-guide-check.json");var settings=UnityEngine.Object.FindFirstObjectByType<SettingsTutorialPanel>();if(settings){settings.autoTutorial=false;settings.preferencesPrefix="Mechanic.PlateGuideCheck.";}Application.runInBackground=true;started=EditorApplication.timeSinceStartup;}
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Invoke(MatchingRackGuide guide,string method){typeof(MatchingRackGuide).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(guide,null);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();if(!s||!s.Initialized||EditorApplication.timeSinceStartup-started<3)return;
        var routes=LabRackRoutes.For(s);if(!routes.Ready)return;
        try
        {
            var log=new System.Text.StringBuilder();var guide=UnityEngine.Object.FindObjectsByType<MatchingRackGuide>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);if(guide.tutorial)guide.tutorial.Skip();s.player.blocked=false;
            foreach(var rack in s.racks){Check(routes.Route(s.player.transform.position,rack,out _,out _),"regression route "+rack.name);Check(MatchingRackGuide.FindRack(s,rack.acceptedDefinition)==rack,"regression selection "+rack.name);}log.AppendLine("PASS: all 43 rack routes and matching item destinations.");s.capacity=50;var racks=s.racks.Where(r=>r.name.Contains("Plate")||r.name.Contains("AirCompressor")||r.name.Contains("Car Rim")||r.name=="Rack - Car Spoiler.001").ToArray();
            foreach(var rack in racks)
            {
                var item=s.items.First(i=>i.definition==rack.acceptedDefinition&&i.location==ItemLocation.Loose);
                Check(s.TryPick(item),"pickup "+rack.name);item.CompleteMotion();
                Check(routes.Route(s.player.transform.position,rack,out var distance,out var waypoint,out var destination),"route "+rack.name);
                Check(MatchingRackGuide.FindRack(s,item.definition)==rack,"selection "+rack.name);
                Check(Mathf.Abs(destination.y-s.player.transform.position.y)<1.8f,"incorrect floor "+rack.name);
                var center=rack.GetComponentsInChildren<MeshRenderer>().First(r=>rack.IsFrameRenderer(r)).bounds.center;
                var camera=s.player.view;camera.transform.position=center-rack.transform.forward*7;camera.transform.LookAt(center+Vector3.up*.7f+rack.transform.right*1.5f);
                Canvas.ForceUpdateCanvases();Invoke(guide,"Update");Invoke(guide,"LateUpdate");
                Check(guide.MarkerVisible&&guide.MarkerIsPin,"onscreen pin "+rack.name+" occluded="+guide.MarkerOccluded+" guided="+guide.GuidedRack+" markerRack="+guide.MarkerRack+" rect="+guide.MarkerScreenRect+" screen="+camera.WorldToScreenPoint(center)+" blocked="+s.player.blocked+" tutorial="+(guide.tutorial&&guide.tutorial.IsRunning));
                camera.transform.rotation=Quaternion.LookRotation(camera.transform.position-center);
                Invoke(guide,"LateUpdate");Check(guide.MarkerVisible&&!guide.MarkerIsPin,"offscreen arrow "+rack.name);
                log.AppendLine("PASS "+rack.name+": reachable, correct floor, matching destination, onscreen pin, offscreen arrow.");
            }
            File.WriteAllText("Logs/plate-guide-check.txt",log.ToString());
        }
        catch(Exception e){File.WriteAllText("Logs/plate-guide-check.txt","FAIL "+e);Debug.LogException(e);}
        finally{SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;}
    }
}



