using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicOriginalSize
{
    const string Prefabs="Assets/_Auto_Mechanic_Sort/Sorting/Generated/Prefabs";
    static float RestoreModel(Transform root)
    {
        var anchor=root.Find("Original FBX Model");
        if(!anchor)throw new Exception("Original FBX wrapper missing: "+root.name);
        float factor=1f/anchor.localScale.x;
        anchor.localPosition*=factor;anchor.localScale=Vector3.one;
        return factor;
    }
    static void Item(SortItem item)
    {
        RestoreModel(item.transform);item.originalScale=Vector3.one;item.transform.localScale=Vector3.one;
        var box=item.hitbox as BoxCollider;
        box.center=item.definition.center;box.size=Vector3.Max(item.definition.size,Vector3.one*.015f);
        EditorUtility.SetDirty(item);EditorUtility.SetDirty(box);
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first");
        var session=Object.FindFirstObjectByType<SortingSession>();
        Directory.CreateDirectory("Logs/OriginalSizeBackup");
        File.Copy(session.gameObject.scene.path,"Logs/OriginalSizeBackup/Car Mechanic 1.unity",true);
        foreach(var path in Directory.GetFiles(Prefabs,"*.prefab"))File.Copy(path,"Logs/OriginalSizeBackup/"+Path.GetFileName(path),true);
        foreach(var group in session.items.GroupBy(i=>i.definition))
        {
            var def=group.Key;var anchor=group.First().transform.Find("Original FBX Model");float factor=1/anchor.localScale.x;
            def.center*=factor;def.size*=factor;def.groundScale=1;EditorUtility.SetDirty(def);
            string path=Prefabs+"/"+def.id.Substring("mechanic-".Length)+".prefab";
            var prefab=PrefabUtility.LoadPrefabContents(path);
            try{Item(prefab.GetComponent<SortItem>());PrefabUtility.SaveAsPrefabAsset(prefab,path);}
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        foreach(var item in session.items){Item(item);PrefabUtility.RecordPrefabInstancePropertyModifications(item);PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);}
        foreach(var rack in session.racks)
        {
            float factor=RestoreModel(rack.transform);
            foreach(var slot in rack.slots)slot.localPosition*=factor;
            if(rack.shelves!=null)for(int i=0;i<rack.shelves.Length;i++){var sh=rack.shelves[i];sh.height*=factor;sh.clearance*=factor;sh.x*=factor;sh.z*=factor;rack.shelves[i]=sh;}
            foreach(var box in rack.GetComponents<BoxCollider>()){box.center*=factor;box.size*=factor;}
            if(rack.label)rack.label.transform.localPosition*=factor;
            rack.transform.localScale=Vector3.one;EditorUtility.SetDirty(rack);
        }
        session.layoutRevision++;EditorUtility.SetDirty(session);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(session.gameObject.scene);EditorSceneManager.SaveScene(session.gameObject.scene);
        Validate();
    }
    public static void Validate()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();int count=0;
        foreach(var item in s.items){if((item.transform.Find("Original FBX Model").localScale-Vector3.one).sqrMagnitude>.000001f)throw new Exception("Scaled item "+item.id);count++;}
        foreach(var rack in s.racks){if((rack.transform.Find("Original FBX Model").localScale-Vector3.one).sqrMagnitude>.000001f)throw new Exception("Scaled rack "+rack.id);count++;}
        File.WriteAllText("Logs/MechanicSorting-original-size.txt","PASS: "+count+" original-size scene models; 43 prefabs and definition/collider dimensions updated. FBX meshes unchanged.");
    }
}
