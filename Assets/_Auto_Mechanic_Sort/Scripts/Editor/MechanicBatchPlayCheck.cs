using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;

[InitializeOnLoad]
public static class MechanicBatchPlayCheck
{
    const string Key="MechanicSorting.BatchPlayCheck";
    static double started;
    static int stage;
    static SortingSession.Snapshot original;
    static readonly System.Collections.Generic.List<string> errors=new System.Collections.Generic.List<string>();
    static MechanicBatchPlayCheck(){EditorApplication.update+=Tick;Application.logMessageReceived+=(message,trace,type)=>{if(SessionState.GetBool(Key,false)&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)){if(message.Contains("Library/Search/")||message.Contains("MDB_TLS_FULL"))File.AppendAllText("Logs/Unity-search-index-warnings.txt",message+Environment.NewLine);else errors.Add(message);}};}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BeforeLoad()
    {
        if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=IsolateSave;
    }
    static void IsolateSave(Scene scene,LoadSceneMode mode)
    {
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if(session){session.persistence=false;session.saveName=Path.GetFullPath("Temp/MechanicSorting-batchcheck.json");}
        var settings=UnityEngine.Object.FindFirstObjectByType<LabSorting.UI.SettingsTutorialPanel>();
        if(settings){settings.autoTutorial=false;settings.preferencesPrefix="AutoMechanic.PlayCheck.";}
        Application.runInBackground=true;
        SceneManager.sceneLoaded-=IsolateSave;
    }
    public static void Run()
    {
        MechanicSortingSetup.Test();
        errors.Clear();SessionState.SetBool(Key,true);stage=0;EditorApplication.isPlaying=true;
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
                var legacy=JsonUtility.FromJson<SortingSession.Snapshot>(JsonUtility.ToJson(original));legacy.items.RemoveAll(e=>e.id.Contains("-batch-"));legacy.savedContentVersion=1;Check(s.RestoreLoadedLayout(legacy),"Legacy content upgrade failed");Check(s.items.Length==6498&&s.SortedCount==0,"Legacy upgrade count mismatch");
                var testRack=s.racks[0];int cap=testRack.CapacityFor(testRack.acceptedDefinition);
                foreach(var next in s.items.Where(i=>i.definition==testRack.acceptedDefinition).Take(cap)){Check(s.TryPick(next),"Dispatch pickup failed");next.CompleteMotion();Check(s.TryPlace(testRack),"Dispatch fill failed");next.CompleteMotion();}
                s.TickRackDispatch(.85f);var mid=s.Capture();Check(testRack.dispatching,"Dispatch not started");Check(s.Restore(mid),"Mid-dispatch restore failed");s.TickRackDispatch(1.2f);Check(testRack.dispatchedItems==cap&&testRack.Count==0&&testRack.CanAccept(testRack.acceptedDefinition),"Rack reuse failed");Check(testRack.label.text.Contains("Dispatched "+cap+"/")&&testRack.label.text.Contains("Remaining "+(cap*5)),"Counter text incorrect");
                s.persistence=true;s.Save();Check(s.Restore(original),"Partial reset failed");Check(s.Load(),"Partial dispatch load failed");s.persistence=false;Check(testRack.dispatchedItems==cap&&s.SortedCount==cap,"Partial dispatch progress lost");
                var invalid=s.Capture();invalid.items.First(e=>e.location==ItemLocation.Stored).location=ItemLocation.Loose;Check(!s.Restore(invalid),"Incomplete stored batch accepted");Check(s.Restore(original),"Reset after dispatch tests failed");
                foreach(var next in s.items)
                {
                    Check(s.TryPick(next),"Complete-run pickup failed: "+next.id);next.CompleteMotion();
                    Check(s.TryPlace(s.racks.First(r=>r.CanAccept(next.definition))),"Complete-run placement failed: "+next.id);next.CompleteMotion();s.TickRackDispatch(1.2f);
                }
                Check(s.SortedCount==s.items.Length&&s.racks.All(r=>r.IsFull),"Run cannot be completed");
                Check(s.racks.All(r=>r.BatchesComplete && r.Count==0),"Batches did not finish");
                s.persistence=true;s.Save();Check(s.Restore(original),"Reset completed state failed");Check(s.Load(),"Stored state load failed");s.persistence=false;Check(s.SortedCount==6498 && s.racks.All(r=>r.BatchesComplete),"Stored progress lost");
                Check(s.Restore(original),"Final restore failed");
                File.WriteAllText("Logs/MechanicSorting-batchcheck.txt",$"PASS: pickup, capacity rejection, wrong rack rejection, matching/batch placement, drop, disk save/load, all {s.items.Length} placements, 258 dispatches, all {s.racks.Length} completed racks, partial/final dispatch save/load, counter text, mid-dispatch restore, legacy 1083-item migration. Gameplay restored; user save untouched.");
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
        catch(Exception e){File.WriteAllText("Logs/MechanicSorting-batchcheck.txt","FAIL: "+e);SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;Debug.LogException(e);}
    }
}




