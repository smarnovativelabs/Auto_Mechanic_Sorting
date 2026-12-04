using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LabSorting.Sorting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class MechanicAisleLayout
{
    static Bounds B(SortRack r)=>MechanicRackClearance.BoundsOf(r);
    static bool Hit(Bounds a,Bounds b,float gap){b.Expand(new Vector3(gap*2,.04f,gap*2));return a.Intersects(b);}
    public static void Probe()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var r=s.racks.First(r=>r.transform.position.x< -2&&r.transform.position.x> -21&&r.CapacityFor(r.acceptedDefinition)==6);
        var pose=new Pose(r.transform.position,r.transform.rotation);var local=MechanicOriginalModels.BoundsOf(r);
        var lines=new List<string>();
        try{
            r.transform.SetPositionAndRotation(new Vector3(5.82f-local.max.z-.14f,.06f,-17.35f),Quaternion.Euler(0,90,0));var b=B(r);lines.Add("Candidate "+b);
            foreach(var root in scene.GetRootGameObjects().Where(g=>g.name=="Car Mechanic Env"||g.name=="Colliders"))
            {
                foreach(var c in root.GetComponentsInChildren<Collider>())if(Hit(b,c.bounds,.12f))lines.Add("Collider "+c.name+" "+c.bounds);
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>().Where(m=>m.name.StartsWith("Props")))
                    foreach(var cb in MechanicRackClearance.PipeBounds(renderer.gameObject,true))if(Hit(b,cb,.12f))lines.Add("Prop "+renderer.name+" "+cb);
                foreach(var cb in MechanicRackClearance.PipeBounds(root))if(Hit(b,cb,.12f))lines.Add("Pipe "+cb);
            }
            foreach(var other in s.racks)if(other!=r&&Hit(b,B(other),.10f))lines.Add("Rack "+other.id+" "+B(other));
        }finally{r.transform.SetPositionAndRotation(pose.position,pose.rotation);}
        File.WriteAllLines("Logs/MechanicSorting-gap-probe.txt",lines);
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var proxies=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=proxies.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))
            obstacles.AddRange(MechanicRackClearance.PipeBounds(r.gameObject,true));
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        var centers=s.racks.Where(r=>r.transform.position.x> -22&&r.transform.position.x< -2&&r.transform.position.z> -28&&r.transform.position.z<4&&!r.acceptedDefinition.displayName.Contains("Plate")).ToList();
        var original=s.racks.ToDictionary(r=>r,r=>new Pose(r.transform.position,r.transform.rotation));
        var originalItems=s.items.ToDictionary(i=>i,i=>i.transform.position);
        var fixedRacks=s.racks.Except(centers).ToList();var reserved=fixedRacks.Select(B).ToList();
        int wallMoved=0;
        try
        {
            // Fill the user-indicated free wall/shutter section before using the center.
            foreach(var rack in centers.Where(r=>r.CapacityFor(r.acceptedDefinition)==6&&!r.acceptedDefinition.displayName.Contains("Wheel")).ToArray())
            {
                var local=MechanicOriginalModels.BoundsOf(rack);bool found=false;
                for(float z=-19.3f;z<=-15.8f&&!found;z+=.04f)for(int d=0;d<=10;d++)
                {
                    rack.transform.SetPositionAndRotation(new Vector3(5.82f-local.max.z-.12f-d*.02f,.06f,z),Quaternion.Euler(0,90,0));var b=B(rack);
                    if(obstacles.Any(o=>Hit(b,o,.12f))||reserved.Any(o=>Hit(b,o,.10f)))continue;
                    reserved.Add(b);fixedRacks.Add(rack);centers.Remove(rack);wallMoved++;found=true;break;
                }
                if(!found)rack.transform.SetPositionAndRotation(original[rack].position,original[rack].rotation);
            }
            float wallFront=s.racks.Where(r=>r.transform.position.x< -22&&r.transform.position.y<1).Max(r=>B(r).max.x);
            float oldEdge=centers.Min(r=>B(r).min.x);float shift=Mathf.Max(0,wallFront+1.7f-oldEdge);
            var pending=new List<SortRack>();
            foreach(var rack in centers)
            {
                rack.transform.position=original[rack].position+Vector3.right*shift;var b=B(rack);
                if(obstacles.Any(o=>Hit(b,o,.12f))||reserved.Any(o=>Hit(b,o,.08f)))pending.Add(rack);else reserved.Add(b);
            }
            foreach(var rack in pending)
            {
                bool found=false;
                for(float z=-26.3f;z<=3.5f&&!found;z+=3.3f)for(float x=-21+shift;x<=-2.3f&&!found;x+=1.94f)foreach(int side in new[]{-1,1})
                {
                    rack.transform.SetPositionAndRotation(new Vector3(x,.06f,z+side*.4f),Quaternion.Euler(0,side<0?0:180,0));var b=B(rack);
                    if(b.min.x<wallFront+1.7f-.001f||b.max.z>4.15f)continue;
                    if(obstacles.Any(o=>Hit(b,o,.12f))||reserved.Any(o=>Hit(b,o,.08f)))continue;
                    reserved.Add(b);found=true;break;
                }
                if(!found)throw new Exception("No collision-free aisle relocation for "+rack.id);
            }
            int movedItems=0;var rng=new System.Random(882);
            foreach(var item in s.items)
            {
                var ib=item.visual.bounds;
                bool inAisle=ib.min.x<wallFront+1.7f&&ib.max.x>wallFront&&ib.center.z> -28&&ib.center.z<1.5f;
                if(!inAisle&&!reserved.Any(b=>Hit(ib,b,.04f)))continue;
                var before=item.transform.position;bool found=false;
                for(int attempt=0;attempt<20000;attempt++)
                {
                    var p=new Vector3(wallFront+1.85f+(float)rng.NextDouble()*20f,before.y,-29.2f+(float)rng.NextDouble()*29.8f);
                    if(p.x>.5f)continue;var b=ib;b.center+=p-before;
                    if(reserved.Any(o=>Hit(b,o,.08f))||obstacles.Any(o=>Hit(b,o,.08f)))continue;
                    if(s.items.Any(other=>other!=item&&(other.transform.position-p).sqrMagnitude<.09f))continue;
                    item.transform.position=p;found=true;movedItems++;break;
                }
                if(!found)throw new Exception("Cannot move aisle item: "+item.id);
            }
            float gap=centers.Min(r=>B(r).min.x)-wallFront;
            if(gap<1.699f)throw new Exception("Aisle clearance below target.");
            foreach(var r in s.racks)EditorUtility.SetDirty(r);foreach(var i in s.items)EditorUtility.SetDirty(i);
            s.layoutRevision++;EditorUtility.SetDirty(s);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);MechanicSortingSetup.Test();
            File.WriteAllText("Logs/MechanicSorting-aisle.txt",$"PASS: minimum rack-to-rack west aisle {gap:F2}m (previous {oldEdge-wallFront:F2}m). {wallMoved} existing center racks moved beside shutter. Center bank shifted {shift:F2}m; {pending.Count} obstructed positions relocated. {movedItems} items cleared from aisle/new rack footprints. Count and per-type capacity unchanged: {s.racks.Length} racks, {s.items.Length} items.");
            MechanicSortingLayout.Preview(s,new Vector3(wallFront+.85f,2.7f,-27.5f),new Vector3(12,0,0),"Walking-aisle-final");
            MechanicSortingLayout.Preview(s,new Vector3(1.3f,2.5f,-18.5f),new Vector3(12,90,0),"Shutter-left-racks-final");
        }
        catch{foreach(var p in original)p.Key.transform.SetPositionAndRotation(p.Value.position,p.Value.rotation);foreach(var p in originalItems)p.Key.transform.position=p.Value;throw;}
    }
}
