using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicNaturalScatter
{
    sealed class Plan {public SortItem item;public Quaternion rest,rotation;public Vector3 position;public Bounds bounds;}
    struct Volume {public Bounds bounds;public Vector3 right,forward;public Vector2 half;}
    static readonly Dictionary<Vector2Int,List<Volume>> grid=new Dictionary<Vector2Int,List<Volume>>();
    static IEnumerable<Vector2Int> Cells(Bounds b){for(int x=Mathf.FloorToInt(b.min.x);x<=Mathf.FloorToInt(b.max.x);x++)for(int z=Mathf.FloorToInt(b.min.z);z<=Mathf.FloorToInt(b.max.z);z++)yield return new Vector2Int(x,z);}
    static Volume Box(Bounds b)=>new Volume{bounds=b,right=Vector3.right,forward=Vector3.forward,half=new Vector2(b.extents.x,b.extents.z)};
    static void Add(Bounds b)=>Add(Box(b));
    static void Add(Volume v){foreach(var key in Cells(v.bounds)){if(!grid.TryGetValue(key,out var list))grid[key]=list=new List<Volume>();list.Add(v);}}
    static bool Separated(Volume a,Volume b,Vector3 axis){float distance=Mathf.Abs(Vector3.Dot(b.bounds.center-a.bounds.center,axis));float ra=Mathf.Abs(Vector3.Dot(a.right,axis))*a.half.x+Mathf.Abs(Vector3.Dot(a.forward,axis))*a.half.y;float rb=Mathf.Abs(Vector3.Dot(b.right,axis))*b.half.x+Mathf.Abs(Vector3.Dot(b.forward,axis))*b.half.y;return distance>ra+rb+.012f;}
    static bool Hit(Volume v){var broad=v.bounds;broad.Expand(.024f);foreach(var key in Cells(broad))if(grid.TryGetValue(key,out var list))foreach(var o in list){if(!broad.Intersects(o.bounds))continue;if(!Separated(v,o,v.right)&&!Separated(v,o,v.forward)&&!Separated(v,o,o.right)&&!Separated(v,o,o.forward))return true;}return false;}
    static Bounds Shape(SortItem i,Quaternion q){var b=SortRack.RotatedBounds(i.definition,q);b.center*=i.definition.groundScale;b.size*=i.definition.groundScale;return b;}
    static Quaternion Rest(SortItem i,System.Random rng)
    {
        string id=i.definition.id;double chance=rng.NextDouble();
        if(id.Contains("car-wheel")||id=="mechanic-car-rim")return Quaternion.Euler(0,0,chance<.85?(rng.Next(2)==0?90:-90):0);
        if(id.Contains("generator")||id.Contains("aircompressor")||id.Contains("tool-box"))return chance<.85?Quaternion.identity:Quaternion.Euler(0,0,rng.Next(2)==0?90:-90);
        if(id.Contains("oil-barrel")||id.Contains("fueltank"))return chance<.65?Quaternion.identity:Quaternion.Euler(rng.Next(2)==0?90:-90,0,0);
        if(id.Contains("spray-paint")||id.Contains("engine-oil")||id.Contains("metalbottle")||id.Contains("coolant")||id.Contains("synthetic"))return chance<.4?Quaternion.identity:Quaternion.Euler(rng.Next(2)==0?90:-90,0,0);
        var faces=new[]{Quaternion.identity,Quaternion.Euler(90,0,0),Quaternion.Euler(-90,0,0),Quaternion.Euler(0,0,90),Quaternion.Euler(0,0,-90)};
        // Thin objects usually rest on their broad face; boxes use different stable faces.
        if(id.Contains("tool-")||id.Contains("plate")||id.Contains("spoiler")||id.Contains("steering"))
        {
            float low=faces.Min(q=>Shape(i,q).size.y);var flat=faces.Where(q=>Shape(i,q).size.y<=low+.005f).ToArray();
            return chance<.85?flat[rng.Next(flat.Length)]:faces[rng.Next(faces.Length)];
        }
        return faces[rng.Next(faces.Length)];
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play mode");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        File.Copy(scene.path,"Logs/Car Mechanic 1.before-natural-scatter.unity",true);
        grid.Clear();var roots=scene.GetRootGameObjects();
        foreach(var c in roots.First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>())Add(c.bounds);
        foreach(var r in s.racks){var b=MechanicRackClearance.BoundsOf(r);b.Expand(.08f);Add(b);}
        var env=roots.First(g=>g.name=="Car Mechanic Env");foreach(var b in MechanicRackClearance.PipeBounds(env))Add(b);
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))foreach(var b in MechanicRackClearance.PipeBounds(r.gameObject,true))Add(b);
        Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        Add(new Bounds(s.player.transform.position+Vector3.up,new Vector3(1.2f,2,1.2f)));
        var rng=new System.Random(649855);var plans=s.items.Select(i=>new Plan{item=i,rest=Rest(i,rng)}).ToArray();
        foreach(var plan in plans.OrderByDescending(p=>{var b=Shape(p.item,p.rest);return b.size.x*b.size.z;}))
        {
            bool found=false;
            for(int n=0;n<120000;n++)
            {
                if(n==2500 && !plan.item.definition.id.Contains("car-wheel") && plan.item.definition.id!="mechanic-car-rim") { var alternatives=new[]{Quaternion.identity,Quaternion.Euler(90,0,0),Quaternion.Euler(0,0,90)};plan.rest=alternatives.OrderBy(q=>{var shape=Shape(plan.item,q);return shape.size.x*shape.size.z;}).First(); }
                var yaw=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var q=yaw*plan.rest;var b=Shape(plan.item,q);
                var p=plan.item.transform.position;
                if(n>=16&&n<160){p.x+=((float)rng.NextDouble()*2-1)*1.5f;p.z+=((float)rng.NextDouble()*2-1)*1.5f;}
                else if(n>=160){p.x=-22.8f+(float)rng.NextDouble()*28.2f;p.z=-30.1f+(float)rng.NextDouble()*34.8f;}
                if(p.x>.2f&&p.z> -14.6f)continue;
                p.y=.06f-b.min.y;b.center+=p;
                var restBounds=Shape(plan.item,plan.rest);var volume=new Volume{bounds=b,right=yaw*Vector3.right,forward=yaw*Vector3.forward,half=new Vector2(restBounds.extents.x,restBounds.extents.z)};
                if(b.min.x< -23.2f||b.max.x>5.55f||b.min.z< -30.5f||b.max.z>4.95f||Hit(volume))continue;
                plan.position=p-plan.item.GroundLift(q);plan.rotation=q;plan.bounds=b;Add(volume);found=true;break;
            }
            if(!found)throw new Exception("No clear resting position for "+plan.item.id+" after "+plans.Count(p=>p.rotation!=default(Quaternion))+" items; no scene poses changed");
        }
        foreach(var p in plans){p.item.transform.SetPositionAndRotation(p.position,p.rotation);PrefabUtility.RecordPrefabInstancePropertyModifications(p.item.transform);}
        s.layoutRevision++;EditorUtility.SetDirty(s);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        int wheels=plans.Count(p=>p.item.definition.id.Contains("car-wheel")||p.item.definition.id=="mechanic-car-rim");
        int sideways=plans.Count(p=>(p.item.definition.id.Contains("car-wheel")||p.item.definition.id=="mechanic-car-rim")&&Mathf.Abs((p.rest*Vector3.up).y)<.1f);
        int nonUpright=plans.Count(p=>Vector3.Dot(p.rest*Vector3.up,Vector3.up)<.95f);
        File.WriteAllText("Logs/MechanicSorting-natural-scatter.txt",$"PASS: {plans.Length} unique varied resting poses; {nonUpright} non-upright items. {sideways}/{wheels} rims/tyres have local Z +/-90 degree rest rotation plus random world yaw. All placed at floor Y=0.06 with separated oriented bounds, no rack/structural/prop/pipe intersections; player spawn and covered-car zone clear. Uses actual gameplay ground scales (barrels1.65, generator/compressor1.2, wheels0.55). Original meshes, rack poses, slot rotations, quantities and scales preserved. Layout revision={s.layoutRevision}.");
        Preview();
    }
    public static void Preview()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var poses=s.items.ToDictionary(i=>i,i=>(i.transform.position,i.transform.localScale));
        try
        {
            foreach(var i in s.items)i.ApplyGroundSize();
            MechanicSortingLayout.Preview(s,new Vector3(-18,3,-20),new Vector3(55,35,0),"Natural-scatter-overview");
            MechanicSortingLayout.Preview(s,new Vector3(-13,2.4f,-16),new Vector3(58,130,0),"Natural-scatter-closeup");
        }
        finally{foreach(var pair in poses){pair.Key.transform.position=pair.Value.Item1;pair.Key.transform.localScale=pair.Value.Item2;}}
    }
}

