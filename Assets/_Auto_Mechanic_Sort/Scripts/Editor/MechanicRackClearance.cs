using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LabSorting.Sorting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class MechanicRackClearance
{
    const float WallGap=.12f, ObstacleGap=.14f;
    public static void Review()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();
        foreach(var id in new[]{"rack-tool-wrench","rack-car-spoiler-002","rack-bolts-and-nuts","rack-screws"})
        {
            var rack=s.racks.First(r=>r.id==id);var position=rack.transform.position-rack.transform.forward*4.5f+Vector3.up*2.4f;
            var target=rack.transform.position+Vector3.up*1.7f;
            MechanicSortingLayout.Preview(s,position,Quaternion.LookRotation(target-position).eulerAngles,"Clearance-"+id);
        }
        MechanicSortingLayout.Preview(s,new Vector3(-19,3.5f,-1),new Vector3(22,0,0),"Covered-car-clearance");
        MechanicSortingLayout.Preview(s,new Vector3(3,2.8f,-26),new Vector3(0,180,0),"Wall-mounted-racks-final");
        MechanicSortingLayout.Preview(s,new Vector3(-19.5f,2.8f,-22),new Vector3(0,-90,0),"Wall-mounted-pipe-clearance");
        MechanicSortingLayout.Preview(s,new Vector3(-15.08f,2.2f,-.3f),new Vector3(18,0,0),"Tool-cabinet-clearance");
        var meshes=s.items.Select(i=>i.visual.GetComponent<MeshFilter>().sharedMesh).Concat(s.racks.SelectMany(r=>r.GetComponentsInChildren<MeshFilter>()).Select(f=>f.sharedMesh)).Where(m=>m).ToArray();
        if(meshes.Any(m=>!AssetDatabase.GetAssetPath(m).EndsWith(".fbx",StringComparison.OrdinalIgnoreCase)))throw new Exception("A rendered model does not reference an FBX mesh.");
        File.WriteAllText("Logs/MechanicSorting-final-review.txt",$"PASS: {s.items.Length} items, {s.racks.Length} racks; all rendered models use original FBX mesh references. Clearance and wall-mount previews captured.");
    }
    internal static Bounds BoundsOf(SortRack rack)
    {
        var local=MechanicOriginalModels.BoundsOf(rack);var b=new Bounds(rack.transform.TransformPoint(local.center),Vector3.zero);
        for(int i=0;i<8;i++)b.Encapsulate(rack.transform.TransformPoint(local.center+Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));return b;
    }
    static bool Intersects(Bounds a,Bounds b,float gap){b.Expand(new Vector3(gap*2,.06f,gap*2));return a.Intersects(b);}
    internal static IEnumerable<Bounds> PipeBounds(GameObject environment,bool allComponents=false)
    {
        foreach(var filter in environment.GetComponentsInChildren<MeshFilter>())
        {
            var mesh=filter.sharedMesh;if(!mesh)continue;
            using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);var input=data[0];
            using var vertices=new Unity.Collections.NativeArray<Vector3>(input.vertexCount,Unity.Collections.Allocator.Temp);
            input.GetVertices(vertices);var parents=new int[vertices.Length];var weld=new Dictionary<Vector3Int,int>();
            int Find(int i){while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;}
            void Join(int a,int b){a=Find(a);b=Find(b);if(a!=b)parents[b]=a;}
            for(int i=0;i<vertices.Length;i++)
            {
                parents[i]=i;var v=vertices[i];var key=new Vector3Int(Mathf.RoundToInt(v.x*10000),Mathf.RoundToInt(v.y*10000),Mathf.RoundToInt(v.z*10000));
                if(weld.TryGetValue(key,out int prior))Join(i,prior);else weld[key]=i;
            }
            for(int sub=0;sub<input.subMeshCount;sub++)
            {
                if(input.GetSubMesh(sub).topology!=UnityEngine.MeshTopology.Triangles)continue;
                using var indices=new Unity.Collections.NativeArray<int>(input.GetSubMesh(sub).indexCount,Unity.Collections.Allocator.Temp);input.GetIndices(indices,sub);
                for(int i=0;i<indices.Length;i+=3){Join(indices[i],indices[i+1]);Join(indices[i],indices[i+2]);}
            }
            var components=new Dictionary<int,Bounds>();
            for(int i=0;i<vertices.Length;i++)
            {
                int id=Find(i);var p=filter.transform.TransformPoint(vertices[i]);
                if(components.TryGetValue(id,out var b)){b.Encapsulate(p);components[id]=b;}else components[id]=new Bounds(p,Vector3.zero);
            }
            foreach(var b in components.Values)
                if(allComponents||(b.size.y>.55f&&b.size.x<1.25f&&b.size.z<1.25f&&b.min.y<3.2f)
                    ||(b.min.y>1.5f&&b.max.y<4.5f&&Mathf.Min(b.size.x,b.size.z)<.65f&&Mathf.Max(b.size.x,b.size.z)>1.25f))yield return b;
        }
    }
    [MenuItem("Auto Mechanic/Sorting/Fix Wall and Obstacle Clearance")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode before editing rack clearance.");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var collisions=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=collisions.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        obstacles.AddRange(env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")).Select(r=>r.bounds));
        var pipes=PipeBounds(env).ToArray();obstacles.AddRange(pipes);
        // The narrow strip behind the covered car/lift is not a usable player approach.
        obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        // Authoring colliders contain the structural columns; preserve each full width plus clearance.
        var reserved=new List<Bounds>();int moved=0;
        var walls=s.racks.Where(r=>r.transform.position.x< -22||r.transform.position.x>.5f||r.transform.position.z>4||r.transform.position.z< -29).ToArray();
        var islands=s.racks.Except(walls).ToArray();
        var overflow=new List<SortRack>();
        foreach(var rack in islands){var b=BoundsOf(rack);if(obstacles.Any(o=>Intersects(b,o,ObstacleGap)))overflow.Add(rack);else reserved.Add(b);}
        foreach(var rack in walls.OrderBy(r=>r.acceptedDefinition.displayName.Contains("Plate")?0:1).ThenBy(r=>r.transform.position.z).ThenBy(r=>r.transform.position.y))
        {
            var before=rack.transform.position;var local=MechanicOriginalModels.BoundsOf(rack);
            bool plate=rack.acceptedDefinition.displayName.Contains("Plate");bool side=Mathf.Abs(rack.transform.forward.x)>.8f;
            float y=before.y;
            // The long-wall lower row crosses the metal pipe. Move both rows above it.
            if(plate&&side)y=before.y<2.7f?2.5f:2.94f;
            float boundary=side?(before.x<0?-23.49f:before.x>3?5.82f:1.16f):(before.z<0?-30.78f:5.23f);
            float coordinate=boundary-(side?rack.transform.forward.x:rack.transform.forward.z)*(local.max.z+WallGap);
            float oldAlong=side?before.z:before.x;
            float minimum=side?-28.65f:-22.15f,maximum=side?3.35f:4.8f;
            if(!side&&before.z>0)maximum=-2;
            if(plate&&!side){minimum=1.25f+local.extents.x;maximum=5.7f-local.extents.x;}
            bool found=false;
            // Prefer the smallest shift along the wall; check the entire rack against columns/cabinets.
            for(int step=0;step<700;step++)
            {
                float delta=(step+1)/2*.06f*(step%2==0?1:-1);if(step==0)delta=0;
                float along=oldAlong+delta;if(along<minimum||along>maximum)continue;
                var p=side?new Vector3(coordinate,y,along):new Vector3(along,y,coordinate);rack.transform.position=p;
                var b=BoundsOf(rack);
                if(obstacles.Any(o=>Intersects(b,o,ObstacleGap))||reserved.Any(o=>Intersects(b,o,.09f)))continue;
                reserved.Add(b);found=true;if(Vector3.Distance(before,p)>.01f)moved++;break;
            }
            if(!found){rack.transform.position=before;overflow.Add(rack);}
        }
        // Move any floor rack that no longer fits a wall into a free aisle-end position.
        foreach(var rack in overflow)
        {
            if(rack.acceptedDefinition.displayName.Contains("Plate"))throw new Exception("No clear wall mount for "+rack.id);
            bool found=false;
            for(float z=-26.3f;z<=.2f&&!found;z+=3.3f)for(float x=-21f;x<=-3.5f&&!found;x+=1.94f)foreach(int side in new[]{-1,1})
            {
                rack.transform.SetPositionAndRotation(new Vector3(x,.06f,z+side*.4f),Quaternion.Euler(0,side<0?0:180,0));var b=BoundsOf(rack);
                if(obstacles.Any(o=>Intersects(b,o,ObstacleGap))||reserved.Any(o=>Intersects(b,o,.08f)))continue;
                reserved.Add(b);found=true;moved++;break;
            }
            if(!found)throw new Exception("No clear floor placement for "+rack.id);
        }
        // Also reject pre-existing island/prop collisions using the same geometry checks.
        var overlaps=s.racks.Where(r=>obstacles.Any(o=>Intersects(BoundsOf(r),o,.02f))).Select(r=>r.id).ToArray();
        foreach(var r in s.racks)EditorUtility.SetDirty(r);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/MechanicSorting-clearance.txt",$"Moved {moved} racks. Wall clearance {WallGap}m; pillar/prop clearance {ObstacleGap}m. Checked {pipes.Length} narrow environment components. Remaining obstacle intersections: {string.Join(", ",overlaps)}");
        if(overlaps.Length>0)throw new Exception("Remaining rack/prop intersections: "+string.Join(", ",overlaps));
        MechanicSortingSetup.Test();
    }
}
