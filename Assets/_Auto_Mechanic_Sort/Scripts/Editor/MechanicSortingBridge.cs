using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MechanicSortingBridge
{
    const string Request = "Temp/MechanicSorting.request";
    static MechanicSortingBridge() { EditorApplication.update += Tick; }
    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Request)) return;
        string action = File.ReadAllText(Request).Trim();
        if(action != "inspect" && typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingSetup") == null) return;
        File.Delete(Request);
        try
        {
            if(action == "refresh") AssetDatabase.Refresh();
            else if(action == "inspect") Inspect();
            else if(action == "build") typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingSetup").GetMethod("Build").Invoke(null,null);
            else if(action == "test") typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingSetup").GetMethod("Test").Invoke(null,null);
            else if(action == "playcheck") typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingPlayCheck").GetMethod("Run").Invoke(null,null);
            else if(action == "polish") typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingSetup").GetMethod("Polish").Invoke(null,null);
            else if(action == "layout") typeof(MechanicSortingBridge).Assembly.GetType("MechanicSortingLayout").GetMethod("Apply").Invoke(null,null);
            else if(action == "originalmodels") typeof(MechanicSortingBridge).Assembly.GetType("MechanicOriginalModels").GetMethod("Apply").Invoke(null,null);
            else if(action == "clearance") typeof(MechanicSortingBridge).Assembly.GetType("MechanicRackClearance").GetMethod("Apply").Invoke(null,null);
            else if(action == "review") typeof(MechanicSortingBridge).Assembly.GetType("MechanicRackClearance").GetMethod("Review").Invoke(null,null);
            else if(action == "wallfirst") typeof(MechanicSortingBridge).Assembly.GetType("MechanicWallFirstLayout").GetMethod("Apply").Invoke(null,null);
            else if(action == "shutter") typeof(MechanicSortingBridge).Assembly.GetType("MechanicWallFirstLayout").GetMethod("FillShutter").Invoke(null,null);
            else if(action == "aisle") typeof(MechanicSortingBridge).Assembly.GetType("MechanicAisleLayout").GetMethod("Apply").Invoke(null,null);
            else if(action == "gapprobe") typeof(MechanicSortingBridge).Assembly.GetType("MechanicAisleLayout").GetMethod("Probe").Invoke(null,null);
            File.WriteAllText("Temp/MechanicSorting.result", action + " OK");
        }
        catch(Exception e) { File.WriteAllText("Temp/MechanicSorting.result", e.ToString()); Debug.LogException(e); }
    }
    static void Inspect()
    {
        using(var writer = new StreamWriter("Temp/MechanicSorting.inspect"))
        {
            foreach(string name in new[]{"Items", "Racks"})
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Auto_Mechanic_Sort/Art/Fbx/"+name+".fbx");
                var go = UnityEngine.Object.Instantiate(asset);
                writer.WriteLine(name);
                foreach(var r in go.GetComponentsInChildren<MeshRenderer>()) writer.WriteLine(r.name+" | "+r.bounds+" | "+r.transform.localScale);
                UnityEngine.Object.DestroyImmediate(go);
            }
            var scene=EditorSceneManager.OpenScene("Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.unity",OpenSceneMode.Additive);
            foreach(var root in scene.GetRootGameObjects())
            {
                writer.WriteLine("ROOT "+root.name+" "+root.transform.position);
                foreach(var r in root.GetComponentsInChildren<Renderer>(true)) writer.WriteLine("RENDER "+r.name+" | "+r.bounds);
                foreach(var m in root.GetComponentsInChildren<MonoBehaviour>(true)) if(m) writer.WriteLine("SCRIPT "+m.GetType().Name+" "+m.name);
            }
            EditorSceneManager.CloseScene(scene,true);
        }
    }
}
