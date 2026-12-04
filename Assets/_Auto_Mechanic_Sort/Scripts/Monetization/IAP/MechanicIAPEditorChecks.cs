#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;
using LabSorting.Sorting;
using LabSorting.Services;
using IAPProject;

[InitializeOnLoad]
public static class MechanicIAPEditorChecks
{
    const string Key = "MechanicIAP.EditorCheck";
    const string Fixture = "Assets/__MechanicIAPTest.unity";
    const string Menu = "Assets/_Auto_Mechanic_Sort/Scenes/MainMenu.unity";
    const string Report = "Logs/IAP-Editor-Checks.txt";
    static IEnumerator routine;
    static double began;
    static readonly List<string> successes = new List<string>();
    static readonly List<PendingOrder> orders = new List<PendingOrder>();
    static readonly List<string> failures = new List<string>();
    static StoreController observer;
    static MechanicIAPEditorChecks() { EditorApplication.update += Tick; EditorApplication.playModeStateChanged += StateChanged; }
    static string Hash(string path) { using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path))); }
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Log(string message) { File.AppendAllText(Report, message + Environment.NewLine); Debug.Log("IAP CHECK: " + message); }
    public static void Run()
    {
        Check(!EditorApplication.isPlaying, "Exit Play mode before running IAP checks.");
        Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Save current user changes first.");
        Directory.CreateDirectory("Logs"); File.WriteAllText(Report, "Unity Fake Store end-to-end checks\n");
        var store = UnityEngine.Object.FindFirstObjectByType<StoreManager>();
        Check(store && store.inAppProducts.Count == 6, "Open MainMenu containing six IAP products.");
        string catalog = JsonUtility.ToJson(store);
        SessionState.SetString(Key+".scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
        SessionState.SetString(Key+".hash", Hash(Menu));
        SessionState.SetBool(Key+".hadAds", PlayerPrefs.HasKey("RemoveAds"));
        SessionState.SetInt(Key+".ads", PlayerPrefs.GetInt("RemoveAds",0));
        string testDir=Path.GetFullPath("Temp/IAP-Editor-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDir); SessionState.SetString(Key+".dir",testDir);
        var scene=EditorSceneManager.OpenScene("Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.unity");
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        session.saveName=Path.Combine(testDir,"progress.json"); session.persistence=true;
        var tutorial=UnityEngine.Object.FindFirstObjectByType<LabSorting.UI.SettingsTutorialPanel>();
        if(tutorial){tutorial.autoTutorial=false;tutorial.preferencesPrefix="AutoMechanic.IAPCheck.";}
        var go=new GameObject("IAP Test Store");go.AddComponent<Purchaser>();
        var clone=go.AddComponent<StoreManager>();JsonUtility.FromJsonOverwrite(catalog,clone);clone.isIAPInitialized=false;
        EditorSceneManager.SaveScene(scene,Fixture,true);
        EditorSceneManager.OpenScene(Fixture);
        SessionState.SetBool(Key,true);SessionState.SetBool(Key+".finished",false);
        EditorApplication.isPlaying=true;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Isolate()
    {
        if(!SessionState.GetBool(Key,false))return;
        CommerceEntitlements.StorageFile=Path.Combine(SessionState.GetString(Key+".dir",""),"entitlements.json");
        CommerceEntitlements.ResetCacheForTests();PlayerPrefs.SetInt("RemoveAds",0);
    }
    static void StateChanged(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(Key,false))return;
        SessionState.SetBool(Key,false);
        if(SessionState.GetBool(Key+".hadAds",false))PlayerPrefs.SetInt("RemoveAds",SessionState.GetInt(Key+".ads",0));else PlayerPrefs.DeleteKey("RemoveAds");
        PlayerPrefs.Save();CommerceEntitlements.StorageFile="auto-mechanic-entitlements.json";CommerceEntitlements.ResetCacheForTests();
        EditorSceneManager.OpenScene(SessionState.GetString(Key+".scene",Menu));
        AssetDatabase.DeleteAsset(Fixture);
        Log(Hash(Menu)==SessionState.GetString(Key+".hash","")?"PASS: MainMenu SHA-256 unchanged.":"FAIL: MainMenu bytes changed!");
        Log("Restored original RemoveAds preference and original scene. Test progress/entitlement files are isolated in Temp.");
    }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling||SessionState.GetBool(Key+".finished",false))return;
        try
        {
            if(routine==null){began=EditorApplication.timeSinceStartup;routine=Checks();}
            if(EditorApplication.timeSinceStartup-began>180)throw new Exception("Timed out: "+(StoreManager.Instance?StoreManager.Instance.PurchaseStatus:"No store"));
            if(!routine.MoveNext()){Log("ALL REQUESTED CHECKS PASSED");Finish();}
        }
        catch(Exception error){Log("FAIL: "+error);Finish();}
    }
    static void Finish(){SessionState.SetBool(Key+".finished",true);if(observer!=null)observer.OnPurchasePending-=Observe;StoreManager.PurchaseSucceeded-=Success;StoreManager.PurchaseFailed-=Failure;EditorApplication.isPlaying=false;}
    static void Observe(PendingOrder order){orders.Add(order);}
    static void Success(InAppProduct product){successes.Add(product.productID);}
    static void Failure(string message){failures.Add(message);}
    static bool ClickDialog(string label)
    {
        var window=GameObject.Find("UIFakeStoreWindow");if(!window)return false;
        var button=window.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.GetComponentInChildren<Text>()?.text==label);
        if(!button)return false;button.onClick.Invoke();return true;
    }
    static IEnumerator Checks()
    {
        while(!StoreManager.Instance)yield return null;
        var store=StoreManager.Instance;var purchaser=Purchaser.purchaser;
        var session=UnityEngine.Object.FindFirstObjectByType<SortingSession>();
        var commerce=UnityEngine.Object.FindFirstObjectByType<SupplyCommerce>();
        while(!session.Initialized)yield return null;
        session.player.SetBlocked(true);
        StoreManager.PurchaseSucceeded+=Success;StoreManager.PurchaseFailed+=Failure;
        observer=UnityIAPServices.StoreController();observer.OnPurchasePending+=Observe;
        store.InitializeStore();
        while(!store.isIAPInitialized)yield return null;
        Check(store.inAppProducts.All(p=>store.StorePrice(p.productID)!=null),"Not all six prices available.");
        Log("PASS: All six products initialized with Fake Store localized prices.");
        int cash=session.Cash, searches=session.SearchCredits, magnets=session.MagnetCredits, capacity=session.capacity;
        int failed=failures.Count;
        commerce.Buy(SupplyKind.Cash);
        while(!ClickDialog("Cancel"))yield return null;
        while(failures.Count==failed)yield return null;
        Check(session.Cash==cash&&!store.PurchaseBusy,"Cancelled purchase granted reward or remained busy.");
        Log("PASS: Cancelled cash purchase grants nothing and releases purchase UI.");
        for(int i=0;i<6;i++)
        {
            string id=store.inAppProducts[i].productID;int count=successes.Count;
            if(id==StoreManager.SortingRemoveAds)commerce.BuyRemoveAds();
            else if(id==StoreManager.SortingSmallCash)commerce.Buy(SupplyKind.Cash);
            else if(id==StoreManager.SortingLargeCash)commerce.BuyLargeCash();
            else if(id==StoreManager.SortingMagnet)commerce.Buy(SupplyKind.Magnet);
            else if(id==StoreManager.SortingSearch)commerce.Buy(SupplyKind.Search);
            else commerce.Buy(SupplyKind.Slot);
            while(!ClickDialog("Buy"))yield return null;
            while(successes.Count==count)yield return null;
            Check(successes.Last()==id,"Wrong success callback.");
            if(id==StoreManager.SortingSmallCash)cash+=500;
            if(id==StoreManager.SortingLargeCash)cash+=1500;
            if(id==StoreManager.SortingMagnet)magnets+=10;
            if(id==StoreManager.SortingSearch)searches+=25;
            if(id==StoreManager.SortingSlots)capacity+=5;
            Check(session.Cash==cash&&session.SearchCredits==searches&&session.MagnetCredits==magnets&&session.capacity==capacity,"Incorrect reward for "+id);
            if(id==StoreManager.SortingRemoveAds)Check(CommerceEntitlements.RemoveAds&&PlayerPrefs.GetInt("RemoveAds")==1,"Remove Ads entitlement not persisted.");
            else
            {
                var save=JsonUtility.FromJson<SortingSession.Snapshot>(File.ReadAllText(session.SavePath));
                Check(save.cash==cash&&save.searchCredits==searches&&save.magnetCredits==magnets&&save.capacity==capacity,"Reward not durable before confirmation.");
            }
            Log("PASS: "+id+" bought, reward persisted, store confirmation received.");
            // Replay the actual native pending callback after confirmation.
            var order=orders.Last(o=>o.CartOrdered.Items().Any(x=>x.Product.definition.id==id));
            purchaser.SendMessage("Pending",order,SendMessageOptions.RequireReceiver);
            Check(successes.Count==count+1&&session.Cash==cash&&session.SearchCredits==searches&&session.MagnetCredits==magnets&&session.capacity==capacity,"Duplicate callback granted twice.");
            yield return null;
        }
        Log("PASS: Duplicate pending callbacks for all six orders do not grant twice.");
        Check(!commerce.CanBuy(SupplyKind.Slot),"Slot pack still purchasable at maximum capacity.");
        Log("PASS: Slot pack disabled at maximum capacity.");
        int previousOrders=orders.Count,previousSuccesses=successes.Count;
        session.persistence=false;
        store.OnRequestPurchase(store.FindProduct(StoreManager.SortingSmallCash));
        while(!ClickDialog("Buy"))yield return null;
        while(orders.Count==previousOrders)yield return null;
        Check(successes.Count==previousSuccesses&&session.Cash==cash,"Unsaveable purchase acknowledged early.");
        session.persistence=true;purchaser.RetryPendingPurchases();
        while(successes.Count==previousSuccesses)yield return null;
        cash+=500;Check(session.Cash==cash,"Pending reward retry wrong.");
        Log("PASS: A second cash transaction waits while persistence is unavailable, then grants once and confirms.");
        // Remove only isolated entitlement state, then restore from the Fake Store purchase history.
        foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(CommerceEntitlements.PathName+suffix))File.Delete(CommerceEntitlements.PathName+suffix);
        CommerceEntitlements.ResetCacheForTests();PlayerPrefs.SetInt("RemoveAds",0);
        Check(!CommerceEntitlements.RemoveAds,"Restore precondition failed.");
        commerce.RestorePurchases();
        while(store.PurchaseBusy)yield return null;
        Check(CommerceEntitlements.RemoveAds&&PlayerPrefs.GetInt("RemoveAds")==1,"Restore failed: "+store.PurchaseStatus);
        Check(session.Cash==cash&&session.SearchCredits==searches&&session.MagnetCredits==magnets&&session.capacity==capacity,"Restore regranted consumables.");
        Log("PASS: Restore recovers Remove Ads from store history; consumables are not duplicated. Status: "+store.PurchaseStatus);
        Check(session.Load(),"Purchased progress did not reload.");
        Check(session.Cash==cash&&session.SearchCredits==searches&&session.MagnetCredits==magnets&&session.capacity==capacity,"Reload lost purchased rewards.");
        Log("PASS: Saved purchased cash/search/magnet/capacity rewards reload correctly.");
    }
}
#endif