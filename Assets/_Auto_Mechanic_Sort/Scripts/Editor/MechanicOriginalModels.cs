using System;
using System.IO;
using System.Linq;
using LabSorting.Sorting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Gameplay pivots are wrapper transforms. Every rendered mesh stays a direct FBX subasset reference.
public static class MechanicOriginalModels
{
    const string Art="Assets/_Auto_Mechanic_Sort/Art/Fbx/";
    const string Generated="Assets/_Auto_Mechanic_Sort/Sorting/Generated";
    static string Slug(string s)=>System.Text.RegularExpressions.Regex.Replace(s.Trim().ToLowerInvariant(),"[^a-z0-9]+","-").Trim('-');
    public static GameObject CreateVisualRoot(string name,MeshRenderer source,float maximum,bool reverse,Transform parent)
    {
        var root=new GameObject(name);root.transform.SetParent(parent,false);Attach(root,source,maximum,reverse);return root;
    }
    public static MeshRenderer Attach(GameObject root,MeshRenderer source,float maximum,bool reverse)
    {
        var old=root.transform.Find("Original FBX Model");if(old)Object.DestroyImmediate(old.gameObject);
        var bounds=source.bounds;float scale=1f; // Preserve the imported FBX dimensions; gameplay must not normalize model sizes.
        var rotation=reverse?Quaternion.Euler(0,180,0):Quaternion.identity;
        var anchor=new GameObject("Original FBX Model").transform;anchor.SetParent(root.transform,false);
        anchor.localPosition=rotation*(-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale);
        anchor.localRotation=rotation;anchor.localScale=Vector3.one*scale;
        var visual=new GameObject(source.name.Trim(),typeof(MeshFilter),typeof(MeshRenderer));visual.transform.SetParent(anchor,false);
        visual.transform.localPosition=source.transform.position;visual.transform.localRotation=source.transform.rotation;visual.transform.localScale=source.transform.lossyScale;
        visual.GetComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
        var renderer=visual.GetComponent<MeshRenderer>();renderer.sharedMaterials=source.sharedMaterials;return renderer;
    }
    public static Bounds BoundsOf(SortRack rack)
    {
        bool first=true;Bounds result=default;
        foreach(var r in rack.GetComponentsInChildren<MeshRenderer>())
        {
            if(!rack.IsFrameRenderer(r))continue;
            var b=r.GetComponent<MeshFilter>().sharedMesh.bounds;var matrix=rack.transform.worldToLocalMatrix*r.localToWorldMatrix;
            for(int i=0;i<8;i++)
            {
                var point=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                if(first){result=new Bounds(point,Vector3.zero);first=false;}else result.Encapsulate(point);
            }
        }
        return result;
    }
    [MenuItem("Auto Mechanic/Sorting/Use Original FBX Meshes")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before changing model references.");
        var itemsSource=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Items.fbx"));
        var racksSource=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Racks.fbx"));
        try
        {
            var itemModels=itemsSource.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>Slug(r.name));
            var rackModels=racksSource.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name.Trim());
            foreach(var pair in itemModels)
            {
                string path=Generated+"/Prefabs/"+pair.Key+".prefab";
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var renderer=root.GetComponent<MeshRenderer>();if(renderer)Object.DestroyImmediate(renderer);
                    var filter=root.GetComponent<MeshFilter>();if(filter)Object.DestroyImmediate(filter);
                    var item=root.GetComponent<SortItem>();item.visual=Attach(root,pair.Value,.42f,false);
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var session=Object.FindFirstObjectByType<SortingSession>();
            foreach(var item in session.items)
            {
                // Explicitly clear the former renderer override, keeping all IDs, poses and collider data.
                var rootRenderer=item.GetComponent<MeshRenderer>();if(rootRenderer)Object.DestroyImmediate(rootRenderer);
                var rootFilter=item.GetComponent<MeshFilter>();if(rootFilter)Object.DestroyImmediate(rootFilter);
                item.visual=item.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault();
                if(!item.visual)item.visual=Attach(item.gameObject,itemModels[item.definition.id.Substring("mechanic-".Length)],.42f,false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);EditorUtility.SetDirty(item);
            }
            foreach(var rack in session.racks)
            {
                string id=rack.acceptedDefinition.id;
                string name=id.Contains("plate")?"no. Plate  Rack":id.Contains("spoiler")?"Car Spoiler Rack":id.Contains("wheel-0")||id=="mechanic-car-rim"?"Tires Rack":"Rack";
                var renderer=rack.GetComponent<MeshRenderer>();if(renderer)Object.DestroyImmediate(renderer);
                var filter=rack.GetComponent<MeshFilter>();if(filter)Object.DestroyImmediate(filter);
                Attach(rack.gameObject,rackModels[name],1.8f,true);rack.outlineMesh=null;EditorUtility.SetDirty(rack);
            }
            Object.DestroyImmediate(itemsSource);Object.DestroyImmediate(racksSource);
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);EditorSceneManager.SaveScene(session.gameObject.scene);AssetDatabase.SaveAssets();
            // Validate live and prefab references before removing the obsolete generated assets.
            foreach(var item in session.items)if(AssetDatabase.GetAssetPath(item.visual.GetComponent<MeshFilter>().sharedMesh)!=Art+"Items.fbx")throw new Exception("Non-FBX item mesh: "+item.id);
            foreach(var rack in session.racks)foreach(var r in rack.GetComponentsInChildren<MeshRenderer>().Where(rack.IsFrameRenderer))
                if(AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh)!=Art+"Racks.fbx")throw new Exception("Non-FBX rack mesh: "+rack.id);
            AssetDatabase.DeleteAsset("Assets/_Auto_Mechanic_Sort/Sorting/Resources/PreparedOutlineMeshes.asset");
            AssetDatabase.DeleteAsset(Generated+"/Meshes");
            AssetDatabase.SaveAssets();
            MechanicSortingSetup.Test();
            File.WriteAllText("Logs/MechanicSorting-original-models.txt",$"PASS: {session.items.Length} items reference Items.fbx; {session.racks.Length} racks reference Racks.fbx; duplicate mesh and outline assets removed. Pivots/scales use wrapper transforms.");
        }
        finally{Object.DestroyImmediate(itemsSource);Object.DestroyImmediate(racksSource);}
    }
}
