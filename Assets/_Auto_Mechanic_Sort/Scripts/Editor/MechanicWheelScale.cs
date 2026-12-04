using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicWheelScale
{
    static bool Wheel(ItemDefinition d) => d.id=="mechanic-car-rim" || d.id.StartsWith("mechanic-car-wheel-");
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play mode first");
        var s=Object.FindFirstObjectByType<SortingSession>();
        File.Copy(s.gameObject.scene.path,"Logs/Car Mechanic 1.before-wheel-scale.unity",true);
        foreach(var d in s.items.Select(i=>i.definition).Distinct().Where(Wheel))
        {
            string path="Assets/_Auto_Mechanic_Sort/Sorting/Generated/Prefabs/"+d.id.Substring(9)+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var item=root.GetComponent<SortItem>();float ratio=.55f/item.originalScale.x;
                d.center*=ratio;d.size*=ratio;d.groundScale=1;
                item.originalScale=Vector3.one*.55f;root.transform.localScale=item.originalScale;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            EditorUtility.SetDirty(d);
            foreach(var item in s.items.Where(i=>i.definition==d))
            {
                item.originalScale=Vector3.one*.55f;item.transform.localScale=item.originalScale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
            }
        }
        foreach(var r in s.racks.Where(r=>Wheel(r.acceptedDefinition)))
        {
            var old=MechanicRackClearance.BoundsOf(r);float oldScale=r.transform.localScale.x;
            r.transform.localScale=Vector3.one*.55f;
            var now=MechanicRackClearance.BoundsOf(r);var back=r.transform.forward;
            float oldRear=Vector3.Dot(old.center,back)+Mathf.Abs(back.x)*old.extents.x+Mathf.Abs(back.z)*old.extents.z;
            float newRear=Vector3.Dot(now.center,back)+Mathf.Abs(back.x)*now.extents.x+Mathf.Abs(back.z)*now.extents.z;
            r.transform.position+=back*(oldRear-newRear)+Vector3.up*(old.min.y-now.min.y);
            r.label.characterSize*=oldScale/.55f;
            EditorUtility.SetDirty(r);
        }
        s.layoutRevision++;EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(s.gameObject.scene);EditorSceneManager.SaveScene(s.gameObject.scene);
        Audit();
    }
    public static void Audit()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var proxies=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=proxies.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))obstacles.AddRange(MechanicRackClearance.PipeBounds(r.gameObject,true));
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        var lines=new List<string>();int issues=0;
        foreach(var r in s.racks)
        {
            var b=MechanicRackClearance.BoundsOf(r);var inner=b;inner.Expand(-.015f);
            var hits=obstacles.Where(o=>inner.Intersects(o)).ToArray();
            var peers=s.racks.Where(o=>o!=r&&inner.Intersects(MechanicRackClearance.BoundsOf(o))).ToArray();
            var front=-r.transform.forward;var approach=b;
            approach.center=b.center+front*((Mathf.Abs(front.x)>.5f?b.extents.x:b.extents.z)+.42f);
            approach.center=new Vector3(approach.center.x,.95f,approach.center.z);
            approach.size=Mathf.Abs(front.x)>.5f?new Vector3(.8f,1.7f,b.size.z):new Vector3(b.size.x,1.7f,.8f);
            int access=r.acceptedDefinition.id.Contains("no-plate")?0:obstacles.Count(o=>approach.Intersects(o))+s.racks.Count(o=>o!=r&&approach.Intersects(MechanicRackClearance.BoundsOf(o)));
            int slotHits=0;var used=new List<Bounds>();
            for(int n=0;n<r.slots.Length;n++){var p=r.SlotPoseFor(r.acceptedDefinition,n);var ib=SortRack.RotatedBounds(r.acceptedDefinition,p.rotation);ib.center+=p.position;if(used.Any(o=>o.Intersects(ib)))slotHits++;used.Add(ib);}
            issues+=hits.Length+peers.Length+access+slotHits;
            lines.Add($"{r.id}: body obstacles={hits.Length}, racks={peers.Length}, front access={access}, slot overlaps={slotHits}, bounds={b}, scale={r.transform.localScale}");
            foreach(var hit in hits)lines.Add("  obstacle "+hit);
        }
        lines.Insert(0,$"Reviewed {s.racks.Length} racks; findings={issues}. Rim/tyre types={s.racks.Count(r=>Wheel(r.acceptedDefinition))}. Capacity unchanged.");
        File.WriteAllLines("Logs/MechanicSorting-wheel-layout-review.txt",lines);
    }
    public static void FixPlates()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var obstacles=scene.GetRootGameObjects().First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>().Select(c=>c.bounds).ToList();
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        foreach(var mr in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")))obstacles.AddRange(MechanicRackClearance.PipeBounds(mr.gameObject,true));
        foreach(var r in s.racks.Where(r=>r.id=="rack-no-plate3"||r.id=="rack-no-plate4"))
        {
            bool found=false;var local=MechanicOriginalModels.BoundsOf(r);
            foreach(float y in new[]{2.5f,2.85f,3.15f})
            {
                if(found)break;
                for(float x=-22.3f+local.extents.x;x<.75f-local.extents.x;x+=.04f)
                {
                    var p=new Vector3(x,y,-30.78f+local.max.z+.14f);var rot=Quaternion.Euler(0,180,0);
                    var b=new Bounds(p+rot*local.center,local.size);var inflated=b;inflated.Expand(.2f);
                    if(obstacles.Any(o=>inflated.Intersects(o))||s.racks.Any(o=>o!=r&&inflated.Intersects(MechanicRackClearance.BoundsOf(o))))continue;
                    if(s.racks.Where(o=>Wheel(o.acceptedDefinition)).Any(o=>MechanicSeparatePlateRacks.OverTyre(b,MechanicRackClearance.BoundsOf(o))))continue;
                    r.transform.SetPositionAndRotation(p,rot);found=true;break;
                }
            }
            if(!found)throw new Exception("No clear wall position for "+r.id);
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Audit();
    }
    public static void Preview()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var clones=new List<GameObject>();
        try
        {
            foreach(var r in s.racks.Where(r=>Wheel(r.acceptedDefinition)))
            {
                var template=s.items.First(i=>i.definition==r.acceptedDefinition);
                for(int n=0;n<r.slots.Length;n++){var go=Object.Instantiate(template.gameObject);clones.Add(go);var p=r.SlotPoseFor(r.acceptedDefinition,n);go.transform.SetPositionAndRotation(p.position,p.rotation);go.transform.localScale=Vector3.one*.55f;}
                var target=r.transform.position+Vector3.up*.75f;var camera=target-r.transform.forward*3.1f+Vector3.up*.25f;
                MechanicSortingLayout.Preview(s,camera,Quaternion.LookRotation(target-camera).eulerAngles,"Scaled-"+r.id);
            }
        }
        finally{foreach(var go in clones)Object.DestroyImmediate(go);}
        MechanicSortingLayout.Preview(s,new Vector3(-10,24,-12),new Vector3(90,0,0),"Scaled-racks-overview");
    }
}
