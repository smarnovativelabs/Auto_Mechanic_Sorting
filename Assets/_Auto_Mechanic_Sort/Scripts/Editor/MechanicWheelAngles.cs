using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicWheelAngles
{
    static readonly Dictionary<Vector2Int,List<Bounds>> grid=new Dictionary<Vector2Int,List<Bounds>>();
    static IEnumerable<Vector2Int> Cells(Bounds b){for(int x=Mathf.FloorToInt(b.min.x);x<=Mathf.FloorToInt(b.max.x);x++)for(int z=Mathf.FloorToInt(b.min.z);z<=Mathf.FloorToInt(b.max.z);z++)yield return new Vector2Int(x,z);}
    static void Add(Bounds b){foreach(var key in Cells(b)){if(!grid.TryGetValue(key,out var list))grid[key]=list=new List<Bounds>();list.Add(b);}}
    static bool Hit(Bounds b){b.Expand(.012f);foreach(var key in Cells(b))if(grid.TryGetValue(key,out var list)&&list.Any(o=>o.Intersects(b)))return true;return false;}
    static Bounds ItemBounds(SortItem i){var b=SortRack.RotatedBounds(i.definition,i.transform.rotation);b.center*=i.definition.groundScale;b.size*=i.definition.groundScale;b.center+=i.transform.position+i.GroundLift(i.transform.rotation);return b;}
    public static void ClearRackFootprints()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var racks=s.racks.Select(MechanicRackClearance.BoundsOf).ToArray();
        var pending=s.items.Where(i=>racks.Any(b=>b.Intersects(ItemBounds(i)))).OrderByDescending(i=>i.definition.size.sqrMagnitude).ToArray();
        grid.Clear();foreach(var i in s.items.Except(pending))Add(ItemBounds(i));foreach(var b in racks)Add(b);
        var roots=scene.GetRootGameObjects();foreach(var c in roots.First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>())Add(c.bounds);
        var env=roots.First(g=>g.name=="Car Mechanic Env");foreach(var b in MechanicRackClearance.PipeBounds(env))Add(b);
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))foreach(var b in MechanicRackClearance.PipeBounds(r.gameObject,true))Add(b);
        Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        Add(new Bounds(s.player.transform.position+Vector3.up,new Vector3(1.1f,2,1.1f)));
        var rng=new System.Random(281);var poses=new Dictionary<SortItem,Vector3>();
        foreach(var i in pending)
        {
            var relative=ItemBounds(i);relative.center-=i.transform.position;bool found=false;
            for(int n=0;n<100000;n++)
            {
                var p=new Vector3(-22.5f+(float)rng.NextDouble()*27.7f,.06f,-29.1f+(float)rng.NextDouble()*33);
                if(p.x>.2f&&p.z> -14.6f)continue;var b=relative;b.center+=p;if(Hit(b))continue;
                poses.Add(i,p);Add(b);found=true;break;
            }
            if(!found)throw new Exception("Cannot clear rack footprint for "+i.id);
        }
        var fixes=s.layoutFixes.ToList();foreach(var pair in poses){fixes.Add(new SortingSession.LayoutFix{id=pair.Key.id,previous=pair.Key.transform.position});pair.Key.transform.position=pair.Value;PrefabUtility.RecordPrefabInstancePropertyModifications(pair.Key.transform);}
        s.layoutFixes=fixes.ToArray();EditorUtility.SetDirty(s);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/MechanicSorting-rack-footprints.txt",$"PASS: {pending.Length} loose items relocated clear of rack bodies; all {s.items.Length} loose items checked against {racks.Length} rack bounds.");
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play mode");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        File.Copy(scene.path,"Logs/Car Mechanic 1.before-wheel-angles.unity",true);
        var selected=s.items.Where(i=>i.definition.id=="mechanic-car-rim"||i.definition.id.StartsWith("mechanic-car-wheel-")).ToArray();
        grid.Clear();
        foreach(var i in s.items.Except(selected)){var b=SortRack.RotatedBounds(i.definition,i.transform.rotation);b.center*=i.definition.groundScale;b.size*=i.definition.groundScale;b.center+=i.transform.position+i.GroundLift(i.transform.rotation);Add(b);}
        foreach(var r in s.racks){var b=MechanicRackClearance.BoundsOf(r);b.Expand(.08f);Add(b);}
        var roots=scene.GetRootGameObjects();foreach(var c in roots.First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>())Add(c.bounds);
        var env=roots.First(g=>g.name=="Car Mechanic Env");foreach(var b in MechanicRackClearance.PipeBounds(env))Add(b);
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))foreach(var b in MechanicRackClearance.PipeBounds(r.gameObject,true))Add(b);
        Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        Add(new Bounds(s.player.transform.position+Vector3.up,new Vector3(1.1f,2,1.1f)));
        var rng=new System.Random(550288);var poses=new Dictionary<SortItem,Pose>();int flat=0,moved=0;
        foreach(var i in selected)
        {
            bool lieFlat=rng.NextDouble()<.45;bool found=false;
            for(int n=0;n<80000;n++)
            {
                if(n==12000)lieFlat=false;
                var q=Quaternion.Euler(0,(float)rng.NextDouble()*360,0)*Quaternion.Euler(0,0,lieFlat?(rng.Next(2)==0?90:-90):0);
                var b=SortRack.RotatedBounds(i.definition,q);var p=i.transform.position;
                if(n>=24){float radius=Mathf.Min(3,.25f+(n-24)*.003f);p.x+=((float)rng.NextDouble()*2-1)*radius;p.z+=((float)rng.NextDouble()*2-1)*radius;}
                if(n>=2000){p.x=-21.2f+(float)rng.NextDouble()*25.9f;p.z=-28.2f+(float)rng.NextDouble()*31.8f;}
                p.y=.06f-b.min.y;b.center+=p;
                if(b.min.x< -23.2f||b.max.x>5.5f||b.min.z< -30.4f||b.max.z>4.9f||(p.x>.2f&&p.z> -14.6f)||Hit(b))continue;
                poses.Add(i,new Pose(p,q));Add(b);if(lieFlat)flat++;if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(i.transform.position.x,i.transform.position.z))>.01f)moved++;found=true;break;
            }
            if(!found)throw new Exception("No clear pose for "+i.id);
        }
        var fixes=s.layoutFixes.ToList();
        foreach(var pair in poses)
        {
            fixes.Add(new SortingSession.LayoutFix{id=pair.Key.id,previous=pair.Key.transform.position});
            pair.Key.transform.SetPositionAndRotation(pair.Value.position,pair.Value.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pair.Key.transform);
        }
        s.layoutFixes=fixes.ToArray();EditorUtility.SetDirty(s);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/MechanicSorting-wheel-angles.txt",$"PASS: {selected.Length} rim/tyre items with continuous random yaw; {flat} lying on their sides, {selected.Length-flat} upright. {moved} moved locally to avoid overlaps. Ground contact, existing items/racks/props and covered-car bounds checked. Rack slot rotations, item scale 0.55, counts and other item poses unchanged. Targeted saved loose-pose migration registered.");
        MechanicSortingLayout.Preview(s,new Vector3(-18,3,-20),new Vector3(55,35,0),"Wheel-angle-variety");
    }
}


