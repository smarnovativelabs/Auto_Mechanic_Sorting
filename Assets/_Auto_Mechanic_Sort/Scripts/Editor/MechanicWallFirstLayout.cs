using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using LabSorting.Sorting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class MechanicWallFirstLayout
{
    static bool Touch(Bounds a,Bounds b,float gap){b.Expand(new Vector3(2*gap,.04f,2*gap));return a.Intersects(b);}
    public static void FillShutter()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var collisionRoot=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=collisionRoot.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        obstacles.AddRange(env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")).Select(r=>r.bounds));
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        var moved=new List<SortRack>();
        foreach(float z in new[]{-22.4f,-20.4f})
        {
            if(s.racks.Any(r=>r.transform.position.x>4.5f&&Mathf.Abs(r.transform.position.z-z)<.2f))continue;
            var rack=s.racks.Where(r=>r.transform.position.x< -2&&r.transform.position.x> -22&&r.transform.position.z> -28&&r.transform.position.z<3&&r.CapacityFor(r.acceptedDefinition)==6&&!r.acceptedDefinition.displayName.Contains("Wheel"))
                .OrderByDescending(r=>r.transform.position.x).ThenBy(r=>Mathf.Abs(r.transform.position.z-z)).First();
            var before=new Pose(rack.transform.position,rack.transform.rotation);var local=MechanicOriginalModels.BoundsOf(rack);
            bool fitted=false;
            for(int depth=0;depth<=10&&!fitted;depth++)for(int step=0;step<=30;step++)
            {
                float offset=(step+1)/2*.04f*(step%2==0?1:-1);if(step==0)offset=0;
                rack.transform.SetPositionAndRotation(new Vector3(5.82f-local.max.z-.12f-depth*.02f,.06f,z+offset),Quaternion.Euler(0,90,0));
                var bounds=MechanicRackClearance.BoundsOf(rack);
                if(obstacles.Any(o=>Touch(bounds,o,.12f))||s.racks.Any(r=>r!=rack&&Touch(bounds,MechanicRackClearance.BoundsOf(r),.10f)))continue;
                fitted=true;break;
            }
            if(!fitted)
            {var b=MechanicRackClearance.BoundsOf(rack);var blocked=string.Join(";",obstacles.Where(o=>Touch(b,o,.12f)));rack.transform.SetPositionAndRotation(before.position,before.rotation);throw new Exception("Shutter position is obstructed: "+blocked);}
            moved.Add(rack);EditorUtility.SetDirty(rack);
        }
        var allBounds=s.racks.Select(MechanicRackClearance.BoundsOf).ToArray();
        var random=new System.Random(994);int relocated=0;
        foreach(var item in s.items)
        {
            if(!moved.Any(r=>Touch(item.visual.bounds,MechanicRackClearance.BoundsOf(r),.04f)))continue;
            var before=item.transform.position;bool found=false;
            for(int attempt=0;attempt<20000;attempt++)
            {
                var p=new Vector3(-22.6f+(float)random.NextDouble()*22f,before.y,-29.2f+(float)random.NextDouble()*30f);
                var b=item.visual.bounds;b.center+=p-before;
                if(allBounds.Any(o=>Touch(b,o,.08f))||obstacles.Any(o=>Touch(b,o,.06f)))continue;
                if(s.items.Any(other=>other!=item&&(other.transform.position-p).sqrMagnitude<.09f))continue;
                item.transform.position=p;EditorUtility.SetDirty(item);relocated++;found=true;break;
            }
            if(!found)throw new Exception("No clear item position: "+item.id);
        }
        if(moved.Count>0){s.layoutRevision++;EditorUtility.SetDirty(s);}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);MechanicSortingSetup.Test();
        File.WriteAllText("Logs/MechanicSorting-shutter.txt",$"Moved {moved.Count} existing racks from center to shutter: {string.Join(", ",moved.Select(r=>r.id))}. Relocated {relocated} loose items. Total {s.racks.Length} racks / {s.items.Length} items; exact per-type capacity verified; no rack/obstacle intersections at the new positions.");
        MechanicSortingLayout.Preview(s,new Vector3(1.3f,2.5f,-21.4f),new Vector3(12,90,0),"Shutter-racks-final");
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var collisionRoot=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=collisionRoot.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        obstacles.AddRange(env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")).Select(r=>r.bounds));
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        // User approved rack placement in front of the closed side-bay shutter.
        var poses=s.racks.ToDictionary(r=>r,r=>new Pose(r.transform.position,r.transform.rotation));
        var plates=s.racks.Where(r=>r.acceptedDefinition.displayName.Contains("Plate")).ToArray();
        var plateBounds=new List<Bounds>();
        var lower=plates.Where(r=>r.transform.position.x< -22&&("123".Contains(r.acceptedDefinition.displayName.Last()))).OrderBy(r=>r.transform.position.z).ToArray();
        var upper=plates.Where(r=>r.transform.position.x< -22&&!lower.Contains(r)).ToList();
        var plateGroups=new List<SortRack[]>();
        foreach(var rack in lower){var mate=upper.OrderBy(r=>Mathf.Abs(r.transform.position.z-rack.transform.position.z)).First();upper.Remove(mate);plateGroups.Add(new[]{rack,mate});}
        plateGroups.AddRange(plates.Where(r=>r.transform.position.x>=-22).Select(r=>new[]{r}));
        foreach(var group in plateGroups)
        {
            var starts=group.Select(r=>r.transform.position).ToArray();bool found=false;
            float baseHeight=group.Length>1?2.5f:starts[0].y;
            for(int step=0;step<100;step++)
            {
                float offset=(step+1)/2*.04f*(step%2==0?1:-1);if(step==0)offset=0;
                var candidates=new List<Bounds>();bool clear=true;
                for(int i=0;i<group.Length;i++)
                {
                    var p=starts[i];p.y=baseHeight+offset+i*.44f;if(p.y<1.9f||p.y>3.6f){clear=false;break;}
                    group[i].transform.position=p;var b=MechanicRackClearance.BoundsOf(group[i]);
                    if(obstacles.Any(o=>Touch(b,o,.12f))||plateBounds.Any(o=>Touch(b,o,.08f))){clear=false;break;}
                    candidates.Add(b);
                }
                if(!clear)continue;
                plateBounds.AddRange(candidates);found=true;break;
            }
            if(!found){foreach(var pair in poses)pair.Key.transform.SetPositionAndRotation(pair.Value.position,pair.Value.rotation);throw new Exception("No pipe-clear wall height for "+group[0].id);}
        }
        var floor=s.racks.Except(plates).OrderBy(r=>r.id=="rack-tool-hexahedron"?0:1).ThenBy(r=>r.id).ToArray();
        var reserved=plates.Select(MechanicRackClearance.BoundsOf).ToList();
        var wall=new HashSet<SortRack>();
        // Segment: wall coordinate, along-wall limits, direction toward the wall.
        var segments=new[]{
            new Vector4(5.82f,-29.2f,-23.4f,90),
            new Vector4(-23.49f,-28.65f,3.35f,-90),
            new Vector4(-30.78f,-22.3f,.75f,180),
            new Vector4(5.23f,-22.3f,.65f,0),
            new Vector4(1.16f,-13.5f,.7f,90),
            new Vector4(5.82f,-18.8f,-14.8f,90),
            new Vector4(1.08f,-29.8f,-26.2f,90),
            new Vector4(5.82f,-23.4f,-18.8f,90)
        };
        foreach(var rack in floor)
        {
            bool found=false;var local=MechanicOriginalModels.BoundsOf(rack);
            foreach(var seg in segments)
            {
                bool side=Mathf.Abs(seg.w)==90;var rotation=Quaternion.Euler(0,seg.w,0);var back=rotation*Vector3.forward;
                float coord=seg.x-(side?back.x:back.z)*(local.max.z+.12f);
                for(float along=seg.y+local.extents.x;along<=seg.z-local.extents.x;along+=.04f)
                {
                    rack.transform.SetPositionAndRotation(side?new Vector3(coord,.06f,along):new Vector3(along,.06f,coord),rotation);
                    var b=MechanicRackClearance.BoundsOf(rack);
                    if(obstacles.Any(o=>Touch(b,o,.12f))||reserved.Any(o=>Touch(b,o,.10f)))continue;
                    var approach=new Bounds(b.center-back*(side?b.extents.x+.45f:b.extents.z+.45f),side?new Vector3(.8f,1.5f,b.size.z):new Vector3(b.size.x,1.5f,.8f));
                    if(obstacles.Any(o=>Touch(approach,o,.04f)))continue;
                    reserved.Add(b);wall.Add(rack);found=true;break;
                }
                if(found)break;
            }
            if(!found)rack.transform.SetPositionAndRotation(poses[rack].position,poses[rack].rotation);
        }
        // Retain already separated center rows only after every usable wall segment has been tried.
        var pending=new List<SortRack>();
        foreach(var rack in floor.Where(r=>!wall.Contains(r)))
        {
            var b=MechanicRackClearance.BoundsOf(rack);
            if(obstacles.Any(o=>Touch(b,o,.12f))||reserved.Any(o=>Touch(b,o,.10f)))pending.Add(rack);
            else reserved.Add(b);
        }
        foreach(var rack in pending)
        {
            bool found=false;
            for(float z=-26.3f;z<=.2f&&!found;z+=3.3f)for(float x=-21;x<=-3.5f&&!found;x+=1.94f)foreach(int side in new[]{-1,1})
            {
                rack.transform.SetPositionAndRotation(new Vector3(x,.06f,z+side*.4f),Quaternion.Euler(0,side<0?0:180,0));
                var b=MechanicRackClearance.BoundsOf(rack);
                if(obstacles.Any(o=>Touch(b,o,.12f))||reserved.Any(o=>Touch(b,o,.08f)))continue;
                reserved.Add(b);found=true;break;
            }
            if(!found){foreach(var pair in poses)pair.Key.transform.SetPositionAndRotation(pair.Value.position,pair.Value.rotation);throw new Exception("Cannot fit existing rack count safely.");}
        }
        // Move only loose items covered by a relocated rack; retain the authored count and IDs.
        var random=new System.Random(412);int movedItems=0;
        foreach(var item in s.items)
        {
            if(!reserved.Any(b=>Touch(item.visual.bounds,b,.04f)))continue;
            bool found=false;var before=item.transform.position;
            for(int attempt=0;attempt<20000;attempt++)
            {
                var p=new Vector3(-22.6f+(float)random.NextDouble()*27.5f,before.y,-29.2f+(float)random.NextDouble()*33.3f);
                if(p.x>.5f&&p.z>-14)continue;
                var b=item.visual.bounds;b.center+=p-before;
                if(reserved.Any(o=>Touch(b,o,.08f))||obstacles.Any(o=>Touch(b,o,.06f)))continue;
                if(s.items.Any(other=>other!=item&&(other.transform.position-p).sqrMagnitude<.09f))continue;
                item.transform.position=p;EditorUtility.SetDirty(item);found=true;movedItems++;break;
            }
            if(!found)throw new Exception("No clear loose item position: "+item.id);
        }
        // Shared meshes/materials stay intact. Avoid hundreds of small dynamic shadow casters.
        int renderers=0;
        foreach(var r in s.items.SelectMany(i=>i.GetComponentsInChildren<MeshRenderer>()).Concat(s.racks.SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>())))
        {
            if(!r.GetComponent<MeshFilter>())continue;
            r.shadowCastingMode=ShadowCastingMode.Off;
            foreach(var mat in r.sharedMaterials)if(mat&&!mat.enableInstancing){mat.enableInstancing=true;EditorUtility.SetDirty(mat);}
            EditorUtility.SetDirty(r);renderers++;
        }
        foreach(var rack in s.racks)EditorUtility.SetDirty(rack);
        s.layoutRevision++;EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        MechanicSortingSetup.Test();
        var capacity=s.items.GroupBy(i=>i.definition).Select(g=>$"{g.Key.displayName}: {g.Count()} items / {s.racks.Where(r=>r.acceptedDefinition==g.Key).Sum(r=>r.CapacityFor(g.Key))} slots");
        File.WriteAllText("Logs/MechanicSorting-wall-first.txt",$"{wall.Count} floor racks at walls; {plates.Length} wall-mounted; {floor.Length-wall.Count} center racks. {movedItems} items relocated clear of racks. {renderers} model renderers use shared geometry/materials and no dynamic shadow casting.\n"+string.Join("\n",capacity));
        MechanicSortingLayout.Preview(s,new Vector3(1,2.5f,-26.3f),new Vector3(12,90,0),"Wall-first-side-bay");
        var roof=env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Roof").ToArray();
        var roofStates=roof.Select(r=>r.enabled).ToArray();
        try{foreach(var r in roof)r.enabled=false;MechanicSortingLayout.Preview(s,new Vector3(-10,25,-12),new Vector3(90,0,0),"Wall-first-overview");}
        finally{for(int i=0;i<roof.Length;i++)roof[i].enabled=roofStates[i];}
        MechanicSortingLayout.Preview(s,new Vector3(-19.5f,3.1f,-1),new Vector3(0,-90,0),"Wall-first-upper-pipe");
    }
}
