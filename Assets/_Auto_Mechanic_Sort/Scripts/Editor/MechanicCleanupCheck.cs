using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;
using LabSorting.UI;

[InitializeOnLoad]
public static class MechanicCleanupCheck
{
    const string Key="Mechanic.CleanupCheck",Request="Temp/request-cleanup-check",Result="Logs/cleanup-play-check.txt";
    static int stage,restoredFrame;static double started,screenshotAt;static bool screenshotSaved;static SortingSession.Snapshot initial;
    static MechanicCleanupCheck(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=ModeChanged;}
    [MenuItem("Tools/Sorting/Check cleanup payoff")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
        {File.WriteAllText(Result,"SKIPPED: stop Play mode and save scene edits before running this check.");return;}
        SessionState.SetString(Key+"Scene",SceneManager.GetActiveScene().path);
        EditorSceneManager.OpenScene("Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.unity");
        SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup(){if(SessionState.GetBool(Key,false))SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        SceneManager.sceneLoaded-=Loaded;
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if(!session)return;
        session.persistence=false;session.saveName=Path.GetFullPath("Temp/cleanup-check-save.json");
        var settings=UnityEngine.Object.FindFirstObjectByType<SettingsTutorialPanel>();
        if(settings){settings.autoTutorial=false;settings.preferencesPrefix="Mechanic.CleanupCheck.";}
        started=EditorApplication.timeSinceStartup;stage=0;
    }
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Tick()
    {
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(File.Exists(Request)&&!SessionState.GetBool(Key,false)){File.Delete(Request);Run();return;}
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        if(!session||!session.Initialized)return;
        try
        {
            if(EditorApplication.timeSinceStartup-started>60)throw new Exception("Timed out waiting for comparison");
            var cleanup=session.GetComponent<WorkshopCleanup>();
            if(stage==0)
            {
                if(EditorApplication.timeSinceStartup-started<3)return;
                Check(cleanup&&cleanup.ZoneCount>0,"No surface cleanup zones");
                Check(cleanup.Before,"Before view was not captured");
                Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("WorkshopGrime")),"Grime shader failed");
                initial=session.Capture();Save((RenderTexture)cleanup.Before,"Logs/cleanup-before.png");
                // Restore a completed run without collecting rewards or writing a player save.
                var completed=JsonUtility.FromJson<SortingSession.Snapshot>(JsonUtility.ToJson(initial));
                completed.hand.Clear();completed.active=null;
                foreach(var entry in completed.items){entry.location=ItemLocation.Stored;entry.rack=null;entry.slot=-1;}
                if(!completed.milestones.Contains("complete"))completed.milestones.Add("complete");
                completed.completionAcknowledged=false;
                Check(session.Restore(completed),"Completed snapshot restore failed");
                var tutorial=UnityEngine.Object.FindFirstObjectByType<GuidedTutorial>();if(tutorial)tutorial.enabled=false;
                session.player.SetTutorialBlocked(false);session.player.SetPickTutorialLocked(false);session.player.SetBlocked(false);
                stage=1;return;
            }
            if(stage==1)
            {
                var comparison=UnityEngine.Object.FindFirstObjectByType<WorkshopComparison>();
                if(!comparison||!comparison.IsShowing)return;
                Check(cleanup.ClearedZones==cleanup.ZoneCount,"Completed run still has dirty zones");
                Check(cleanup.After,"After view was not captured");
                Save((RenderTexture)cleanup.After,"Logs/cleanup-after.png");
                stage=2;screenshotAt=EditorApplication.timeSinceStartup;return;
            }
            if(stage==2)
            {
                if(EditorApplication.timeSinceStartup-screenshotAt<.5)return;
                screenshotSaved=false;
                cleanup.StartCoroutine(SaveComparison());
                stage=3;screenshotAt=EditorApplication.timeSinceStartup;return;
            }
            if(stage==3)
            {
                if(!screenshotSaved)return;
                var comparison=UnityEngine.Object.FindFirstObjectByType<WorkshopComparison>();
                comparison.Hide();Check(!comparison.IsShowing,"Skip did not hide comparison");
                Check(session.Restore(initial),"Replay-style restore failed");restoredFrame=Time.frameCount;stage=4;return;
            }
            if(stage==4)
            {
                if(Time.frameCount<=restoredFrame+1)return;
                Check(cleanup.ClearedZones==0,"Replay did not restore grime");
                Check(cleanup.Before,"Replay lost the original before image");
                File.WriteAllText(Result,"PASS: surface zones, shader, before/after render textures, completed-save cleanup, skippable comparison, and replay restoration. No player save written.");
                Finish();
            }
        }
        catch(Exception exception){File.WriteAllText(Result,"FAIL: "+exception);Debug.LogException(exception);Finish();}
    }
    static void Save(RenderTexture source,string path)
    {
        var previous=RenderTexture.active;var image=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
        try{RenderTexture.active=source;image.ReadPixels(new Rect(0,0,source.width,source.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
        finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
    }
    static System.Collections.IEnumerator SaveComparison()
    {
        yield return new WaitForEndOfFrame();
        var image=ScreenCapture.CaptureScreenshotAsTexture();
        try{File.WriteAllBytes("Logs/cleanup-comparison.png",image.EncodeToPNG());}
        finally{UnityEngine.Object.Destroy(image);screenshotSaved=true;}
    }
    static void Finish(){SessionState.SetBool(Key,false);SessionState.SetBool(Key+"Restore",true);EditorApplication.isPlaying=false;}
    static void ModeChanged(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(Key+"Restore",false))return;
        SessionState.SetBool(Key+"Restore",false);var path=SessionState.GetString(Key+"Scene","");
        if(!string.IsNullOrEmpty(path))EditorSceneManager.OpenScene(path);
    }
}
