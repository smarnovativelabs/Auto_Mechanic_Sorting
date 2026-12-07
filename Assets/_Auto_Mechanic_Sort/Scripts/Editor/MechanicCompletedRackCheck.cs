using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;
using LabSorting.UI;
[InitializeOnLoad]
public static class MechanicCompletedRackCheck
{
 const string Key="Mechanic.CompletedRackCheck";static double started;
 static MechanicCompletedRackCheck(){EditorApplication.update+=Tick;}
 public static void Run(){SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
 static void Setup(){if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=Loaded;}
 static void Loaded(Scene scene,LoadSceneMode mode){SceneManager.sceneLoaded-=Loaded;var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();s.persistence=false;s.saveName=Path.GetFullPath("Temp/completed-rack-check.json");var settings=UnityEngine.Object.FindFirstObjectByType<SettingsTutorialPanel>();if(settings){settings.autoTutorial=false;settings.preferencesPrefix="Mechanic.CompletedRackCheck.";}Application.runInBackground=true;started=EditorApplication.timeSinceStartup;}
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Tick()
 {
  if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
  var s=UnityEngine.Object.FindFirstObjectByType<SortingSession>();if(!s||!s.Initialized||EditorApplication.timeSinceStartup-started<3)return;
  try{
   foreach(var t in UnityEngine.Object.FindObjectsByType<GuidedTutorial>(FindObjectsSortMode.None))t.Skip();s.player.blocked=false;
   var rack=s.racks.First(r=>r.name.Contains("Generator"));var batch=s.items.Where(i=>i.definition==rack.acceptedDefinition).ToArray();int cap=rack.CapacityFor(rack.acceptedDefinition);
   for(int n=0;n<batch.Length;n++){Check(s.TryPick(batch[n]),"pickup");batch[n].CompleteMotion();Check(s.TryPlace(rack),"place");batch[n].CompleteMotion();if((n+1)%cap==0){s.TickRackDispatch(2);if(n+1<batch.Length)Check(batch.Count(i=>i.gameObject.activeSelf&&i.location==ItemLocation.Stored)==0,"intermediate batch must hide");}}
   Check(rack.BatchesComplete,"completed rack");Check(batch.Count(i=>i.gameObject.activeSelf)==cap,"live completed display");
   var saved=s.Capture();int sorted=s.SortedCount,cash=s.Cash,dispatched=rack.dispatchedItems;
   string json=JsonUtility.ToJson(saved);File.WriteAllText("Temp/completed-rack-check.json",json);
   Check(s.Restore(JsonUtility.FromJson<SortingSession.Snapshot>(File.ReadAllText("Temp/completed-rack-check.json"))),"reload");
   Check(batch.Count(i=>i.gameObject.activeSelf)==cap,"loaded completed display");Check(batch.All(i=>i.location==ItemLocation.Stored&&!i.hitbox.enabled),"stored items not interactive");
   Check(s.SortedCount==sorted&&s.Cash==cash&&rack.dispatchedItems==dispatched,"progress and rewards unchanged");Check(!s.TryPick(batch[0]),"display cannot be picked");
   Check(s.Restore(saved)&&batch.Count(i=>i.gameObject.activeSelf)==cap,"repeat restore no duplicates");
   File.WriteAllText("Logs/completed-rack-check.txt","PASS: six generator batches; intermediate batches hidden; completed rack displays one full batch before and after disk round-trip/repeated restore; progress, rewards and dispatched count unchanged; stored display cannot be picked.");
  }catch(Exception e){File.WriteAllText("Logs/completed-rack-check.txt","FAIL "+e);Debug.LogException(e);}finally{SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;}
 }
}
