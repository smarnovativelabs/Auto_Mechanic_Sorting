using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;

[InitializeOnLoad]
public static class MechanicSortingPlayCheck
{
    const string Key="MechanicSorting.PlayCheck";
    static double started;
    static int stage;
    static SortingSession.Snapshot original;
    static readonly System.Collections.Generic.List<string> errors=new System.Collections.Generic.List<string>();
    static MechanicSortingPlayCheck(){EditorApplication.update+=Tick;Application.logMessageReceived+=(message,trace,type)=>{if(SessionState.GetBool(Key,false)&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors.Add(message);};}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BeforeLoad()
    {
        if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=IsolateSave;
    }
    static void IsolateSave(Scene scene,LoadSceneMode mode)
    {
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if(session){session.persistence=false;session.saveName=Path.GetFullPath("Temp/MechanicSorting-playcheck.json");}
        var settings=UnityEngine.Object.FindFirstObjectByType<LabSorting.UI.SettingsTutorialPanel>();
        if(settings){settings.autoTutorial=false;settings.preferencesPrefix="AutoMechanic.PlayCheck.";}
        Application.runInBackground=true;
        SceneManager.sceneLoaded-=IsolateSave;
    }
    public static void Run()
    {
        MechanicSortingSetup.Test();
        SessionState.SetBool(Key,true);stage=0;EditorApplication.isPlaying=true;
    }
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();if(!s||!s.Initialized)return;
            if(stage==0){started=EditorApplication.timeSinceStartup;stage=1;return;}
            if(EditorApplication.timeSinceStartup-started<1)return;
            if(stage==1)
            {
                original=s.Capture();
                for(int i=0;i<s.capacity;i++){Check(s.TryPick(s.items[i]),"Pickup failed");s.items[i].CompleteMotion();}
                Check(!s.TryPick(s.items[s.capacity]),"Inventory overflow accepted");Check(s.Restore(original),"Restore failed");
                var item=s.items[0];Check(s.TryPick(item),"Pickup after restore failed");item.CompleteMotion();
                var wrong=s.racks.First(r=>r.acceptedDefinition!=item.definition);
                Check(!s.TryPlace(wrong),"Wrong rack accepted item");
                var right=s.racks.First(r=>r.acceptedDefinition==item.definition);
                Check(s.TryPlace(right),"Matching rack rejected item");item.CompleteMotion();
                s.persistence=true;s.Save();Check(File.Exists(s.SavePath),"Save file missing");
                Check(s.Restore(original),"Reset before load failed");Check(s.Load(),"Load failed");Check(s.SortedCount==1,"Saved placement not restored");s.persistence=false;
                Check(s.Restore(original),"Reset after save test failed");
                var batch=s.items.Where(i=>i.definition==s.items[0].definition).Take(2).ToArray();
                foreach(var next in batch){Check(s.TryPick(next),"Batch pickup failed");next.CompleteMotion();}
                Check(s.PlaceMatching(right),"Batch placement failed");foreach(var next in batch)next.CompleteMotion();
                Check(s.SortedCount==batch.Length,"Batch did not place all matching items");Check(s.Restore(original),"Reset after batch failed");
                Check(s.TryPick(s.items[0]),"Drop pickup failed");s.items[0].CompleteMotion();s.ThrowActive();s.items[0].CompleteMotion();
                Check(s.items[0].location==ItemLocation.Loose,"Drop did not release item");Check(s.Restore(original),"Reset after drop failed");
                foreach(var next in s.items)
                {
                    Check(s.TryPick(next),"Complete-run pickup failed: "+next.id);next.CompleteMotion();
                    Check(s.TryPlace(s.racks.First(r=>r.CanAccept(next.definition))),"Complete-run placement failed: "+next.id);next.CompleteMotion();
                }
                Check(s.SortedCount==s.items.Length&&s.racks.All(r=>r.IsFull),"Run cannot be completed");
                Check(s.Restore(original),"Final restore failed");
                File.WriteAllText("Logs/MechanicSorting-playcheck.txt",$"PASS: pickup, capacity rejection, wrong rack rejection, matching/batch placement, drop, disk save/load, all {s.items.Length} placements and all {s.racks.Length} full racks. Gameplay restored; user save untouched.");
                stage=2;started=EditorApplication.timeSinceStartup;return;
            }
            if(stage==2)
            {
                Check(errors.Count==0,"Runtime errors: "+string.Join("\n",errors));
                var camera=s.player.view;
                var rt=new RenderTexture(1280,720,24);var previous=camera.targetTexture;var active=RenderTexture.active;
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                File.WriteAllBytes("Logs/MechanicSorting-preview.png",image.EncodeToPNG());
                camera.targetTexture=previous;RenderTexture.active=active;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
                SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;
            }
        }
        catch(Exception e){File.WriteAllText("Logs/MechanicSorting-playcheck.txt","FAIL: "+e);SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;Debug.LogException(e);}
    }
}
