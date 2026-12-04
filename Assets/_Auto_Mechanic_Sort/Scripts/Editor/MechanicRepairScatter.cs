using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicRepairScatter
{
    sealed class Box
    {
        public Vector3 center,half;
        public Vector3[] axes;
        public Bounds broad;
        public Box Move(Vector3 delta)=>new Box{center=center+delta,half=half,axes=axes,broad=new Bounds(broad.center+delta,broad.size)};
    }
    static readonly Dictionary<Vector2Int,List<Box>> grid=new Dictionary<Vector2Int,List<Box>>();
    static IEnumerable<Vector2Int> Cells(Bounds b){for(int x=Mathf.FloorToInt(b.min.x);x<=Mathf.FloorToInt(b.max.x);x++)for(int z=Mathf.FloorToInt(b.min.z);z<=Mathf.FloorToInt(b.max.z);z++)yield return new Vector2Int(x,z);}
    static Box AxisBox(Bounds b)=>new Box{center=b.center,half=b.extents,axes=new[]{Vector3.right,Vector3.up,Vector3.forward},broad=b};
    static Box ItemBox(SortItem i)
    {
        var q=i.transform.rotation;float scale=Mathf.Max(1,i.definition.groundScale);
        var b=SortRack.RotatedBounds(i.definition,q);b.center*=scale;b.size*=scale;b.center+=i.transform.position+i.GroundLift(q);
        return new Box{center=b.center,half=i.definition.size*scale*.5f,axes=new[]{q*Vector3.right,q*Vector3.up,q*Vector3.forward},broad=b};
    }
    static bool Separated(Box a,Box b,Vector3 axis,float gap)
    {
        float length=axis.magnitude;if(length<.00001f)return false;axis/=length;
        float ra=0,rb=0;for(int n=0;n<3;n++){ra+=Mathf.Abs(Vector3.Dot(a.axes[n],axis))*a.half[n];rb+=Mathf.Abs(Vector3.Dot(b.axes[n],axis))*b.half[n];}
        return Mathf.Abs(Vector3.Dot(b.center-a.center,axis))>ra+rb+gap;
    }
    static bool Intersects(Box a,Box b,float gap=0)
    {
        var broad=a.broad;broad.Expand(gap*2);if(!broad.Intersects(b.broad))return false;
        for(int n=0;n<3;n++)if(Separated(a,b,a.axes[n],gap)||Separated(a,b,b.axes[n],gap))return false;
        for(int n=0;n<3;n++)for(int m=0;m<3;m++)if(Separated(a,b,Vector3.Cross(a.axes[n],b.axes[m]),gap))return false;
        return true;
    }
    static void Add(Box box){foreach(var key in Cells(box.broad)){if(!grid.TryGetValue(key,out var list))grid[key]=list=new List<Box>();list.Add(box);}}
    static bool Hit(Box box){var b=box.broad;b.Expand(.024f);foreach(var key in Cells(b))if(grid.TryGetValue(key,out var list))foreach(var other in list)if(Intersects(box,other,.012f))return true;return false;}
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        const string copy="Assets/_Auto_Mechanic_Sort/Scenes/ScatterRepairBackup.unity";
        EditorSceneManager.SaveScene(scene,copy,true);File.Copy(copy,"Logs/Car Mechanic 1.before-user-rack-scatter-fix.unity",true);AssetDatabase.DeleteAsset(copy);
        var rackTransforms=s.racks.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Distinct().ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
        File.WriteAllLines("Logs/User-rack-transforms-before.txt",s.racks.Select(r=>$"{r.id}|{r.transform.position:F6}|{r.transform.rotation:F6}|{r.transform.localScale:F6}"));
        var rackBoxes=s.racks.Select(r=>{var b=MechanicRackClearance.BoundsOf(r);b.Expand(.16f);return AxisBox(b);}).ToArray();
        var boxes=s.items.ToDictionary(i=>i,ItemBox);
        var overlapping=s.items.Where(i=>i.location==ItemLocation.Loose&&rackBoxes.Any(b=>Intersects(boxes[i],b))).ToArray();
        var neighbourhoods=overlapping.Select(i=>{var b=boxes[i].broad;b.Expand(new Vector3(1.4f,2f,1.4f));return b;}).ToArray();
        var pending=s.items.Where(i=>i.location==ItemLocation.Loose&&neighbourhoods.Any(b=>b.Intersects(boxes[i].broad))).OrderByDescending(i=>boxes[i].broad.size.x*boxes[i].broad.size.z).ToArray();
        grid.Clear();foreach(var i in s.items.Except(pending))Add(boxes[i]);foreach(var b in rackBoxes)Add(b);
        var roots=scene.GetRootGameObjects();foreach(var c in roots.First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>())Add(AxisBox(c.bounds));
        var env=roots.First(g=>g.name=="Car Mechanic Env");foreach(var b in MechanicRackClearance.PipeBounds(env))Add(AxisBox(b));
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))foreach(var b in MechanicRackClearance.PipeBounds(r.gameObject,true))Add(AxisBox(b));
        Add(AxisBox(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f))));
        Add(AxisBox(new Bounds(s.player.transform.position+Vector3.up,new Vector3(1.2f,2,1.2f))));
        var rng=new System.Random(412043);var moves=new Dictionary<SortItem,Vector3>();
        foreach(var item in pending)
        {
            var old=boxes[item];bool found=false;
            for(int n=0;n<150000;n++)
            {
                var p=item.transform.position;
                if(n<1000){float radius=.3f+n*.003f;p.x+=((float)rng.NextDouble()*2-1)*radius;p.z+=((float)rng.NextDouble()*2-1)*radius;}
                else{p.x=-22.8f+(float)rng.NextDouble()*28.2f;p.z=-30.1f+(float)rng.NextDouble()*34.8f;}
                p.y+=.06f-old.broad.min.y;
                if(p.x>.2f&&p.z> -14.6f)continue;
                var box=old.Move(p-item.transform.position);var b=box.broad;
                if(b.min.x< -23.2f||b.max.x>5.55f||b.min.z< -30.5f||b.max.z>4.95f||Hit(box))continue;
                moves.Add(item,p);Add(box);found=true;break;
            }
            if(!found)throw new Exception("No clear position for "+item.id+"; scene item poses have not been changed");
        }
        var fixes=s.layoutFixes.ToList();var details=new List<string>();
        foreach(var pair in moves)
        {
            var item=pair.Key;Undo.RecordObject(item.transform,"Clear scattered item from rack");
            fixes.Add(new SortingSession.LayoutFix{id=item.id,previous=item.transform.position});details.Add(item.id+" | "+item.transform.position+" -> "+pair.Value);
            item.transform.position=pair.Value;PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
        }
        foreach(var pair in rackTransforms)if(pair.Key.localPosition!=pair.Value.Item1||pair.Key.localRotation!=pair.Value.Item2||pair.Key.localScale!=pair.Value.Item3)throw new Exception("Rack transform unexpectedly changed");
        int remaining=s.items.Count(i=>i.location==ItemLocation.Loose&&rackBoxes.Any(b=>Intersects(ItemBox(i),b)));
        if(remaining!=0)throw new Exception("Remaining rack overlaps: "+remaining);
        Undo.RecordObject(s,"Save targeted scatter relocation");s.layoutFixes=fixes.ToArray();EditorUtility.SetDirty(s);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllLines("Logs/MechanicSorting-user-rack-scatter-fix.txt",new[]{$"PASS: {moves.Count} scattered items relocated ({overlapping.Length} rack-overlapping, {moves.Count-overlapping.Length} nearby to provide space). {s.items.Length} items checked at actual gameplay scale; zero intersections with rack volumes plus 8 cm clearance. All {s.racks.Length} rack hierarchies' local positions/rotations/scales unchanged. Item rotations/scales/counts and other item poses retained. New locations checked against existing items, racks, pipes, props, walls and spawn exclusion. Targeted save migration recorded."}.Concat(details));
        foreach(var r in s.racks.Where(r=>pending.Any(i=>Intersects(boxes[i],AxisBox(MechanicRackClearance.BoundsOf(r))))).Take(4))
        {
            var target=r.transform.position+Vector3.up*.7f;var camera=target-r.transform.forward*2.8f+Vector3.up*1.4f;
            MechanicSortingLayout.Preview(s,camera,Quaternion.LookRotation(target-camera).eulerAngles,"Cleared-"+r.id);
        }
    }
}

