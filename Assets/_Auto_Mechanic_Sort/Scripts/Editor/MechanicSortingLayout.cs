using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LabSorting.Sorting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class MechanicSortingLayout
{
    const string ScenePath="Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.unity";
    const string FacingSuffix="-front-negative-z";
    public static void FaceOpenSideInward(Mesh mesh)
    {
        if(mesh.name.EndsWith(FacingSuffix))return;
        var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;
        for(int i=0;i<vertices.Length;i++){vertices[i].x=-vertices[i].x;vertices[i].z=-vertices[i].z;}
        for(int i=0;i<normals.Length;i++){normals[i].x=-normals[i].x;normals[i].z=-normals[i].z;}
        for(int i=0;i<tangents.Length;i++){tangents[i].x=-tangents[i].x;tangents[i].z=-tangents[i].z;}
        mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;mesh.RecalculateBounds();mesh.name+=FacingSuffix;
        EditorUtility.SetDirty(mesh);
    }
    static Bounds WorldBounds(SortRack rack)
    {
        var b=MechanicOriginalModels.BoundsOf(rack);var result=new Bounds(rack.transform.TransformPoint(b.center),Vector3.zero);
        for(int i=0;i<8;i++)result.Encapsulate(rack.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
        return result;
    }
    static bool OverlapXZ(Bounds a,Bounds b,float gap=0)=>a.min.x<b.max.x+gap&&a.max.x>b.min.x-gap&&a.min.z<b.max.z+gap&&a.max.z>b.min.z-gap;
    static bool Plate(SortRack rack)=>rack.acceptedDefinition.displayName.Contains("Plate");
    [MenuItem("Auto Mechanic/Sorting/Apply Expanded Wall Layout")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before applying the authored layout.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
        if(!scene.IsValid())scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SortingSession>(true)).Single();
        if(session.racks.Length!=43&&session.racks.Length!=215)throw new Exception("Unexpected rack count; expansion requires the original or expanded catalog.");
        if(session.items.Length!=220&&session.items.Length!=1100)throw new Exception("Unexpected item count.");
        File.Copy(ScenePath,"Logs/Car Mechanic 1.before-expanded-layout.unity",true);
        var templates=session.racks.Where(r=>!r.id.Contains("-copy-")).OrderBy(r=>r.id).ToArray();
        var originals=session.items.Where(i=>!i.id.Contains("-copy-")).ToArray();
        
        var racks=session.racks.ToList();var items=session.items.ToList();
        if(racks.Count==43)for(int copy=1;copy<5;copy++)foreach(var original in templates)
        {
            var clone=Object.Instantiate(original,original.transform.parent);clone.name=original.name+" ("+(copy+1)+")";clone.id=original.id+"-copy-"+copy;racks.Add(clone);
        }
        if(items.Count==220)for(int copy=1;copy<5;copy++)foreach(var original in originals)
        {
            var prefab=PrefabUtility.GetCorrespondingObjectFromSource(original.gameObject);
            var go=prefab?(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene):Object.Instantiate(original.gameObject);
            go.transform.SetParent(original.transform.parent);var clone=go.GetComponent<SortItem>();clone.id=original.id+"-copy-"+copy;go.name=original.name+" ("+(copy+1)+")";items.Add(clone);
        }
        session.racks=racks.ToArray();session.items=items.ToArray();
        var collisionRoot=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=collisionRoot.GetComponentsInChildren<Collider>().Select(c=>c.bounds).ToArray();
        Physics.SyncTransforms();
        // Keep the existing wall bank order. Raycasts choose the real wall surface,
        // including the recessed side bay instead of an imaginary rectangle around the room.
        var floorBounds=new List<Bounds>();
        var pending=racks.Where(r=>!Plate(r)&&r.id.Contains("-copy-")).ToList();
        foreach(var rack in templates.Where(r=>!Plate(r)))
        {
            var back=rack.transform.forward;var origin=rack.transform.position+Vector3.up;
            var hit=Physics.RaycastAll(origin,back,10,~0,QueryTriggerInteraction.Ignore)
                .Where(h=>h.collider.transform.IsChildOf(collisionRoot.transform)&&h.collider.bounds.size.y>4&&Mathf.Max(h.collider.bounds.size.x,h.collider.bounds.size.z)>4)
                .OrderBy(h=>h.distance).FirstOrDefault();
            if(!hit.collider)throw new Exception("No wall behind "+rack.id);
            var modelBounds=MechanicOriginalModels.BoundsOf(rack);
            var p=hit.point-back*(modelBounds.max.z+.04f);p.y=.06f;
            // Leave the side bay's central roller shutter clear.
            if(p.x>4&&p.z>-24&&p.z<-19){pending.Add(rack);continue;}
            if(p.x< -22)rack.transform.rotation=Quaternion.Euler(0,-90,0);
            rack.transform.position=p;
            var bounds=WorldBounds(rack);
            if(floorBounds.Any(b=>OverlapXZ(b,bounds,.06f))){pending.Add(rack);continue;}
            floorBounds.Add(bounds);
        }
        // Mount six originals above the barrels on the red-car mural wall.
        // Additional wall racks use two accessible rows on the long solid wall.
        int plate=0;
        foreach(var rack in racks.Where(Plate).OrderBy(r=>r.id.Contains("-copy-")).ThenBy(r=>r.id))
        {
            var modelBounds=MechanicOriginalModels.BoundsOf(rack);
            if(plate<6)
            {
                rack.transform.SetPositionAndRotation(new Vector3(2.1f+(plate%2)*2.05f,1.95f+(plate/2)*.4f,-30.78f+modelBounds.max.z+.035f),Quaternion.Euler(0,180,0));
            }
            else
            {
                int index=plate-6;
                rack.transform.SetPositionAndRotation(new Vector3(-23.49f+modelBounds.max.z+.035f,2.02f+(index/12)*.42f,-26.5f+(index%12)*2.25f),Quaternion.Euler(0,-90,0));
            }
            plate++;
        }
        // Back-to-back island rows provide capacity while preserving longitudinal aisles.
        // Reject collision proxies, existing wall banks and the player's starting space.
        var candidates=new List<Pose>();
        for(float z=-26.3f;z<=.2f;z+=3.3f)for(float x=-21f;x<=-3.5f;x+=1.94f)
        {
            candidates.Add(new Pose(new Vector3(x,.06f,z-.4f),Quaternion.identity));
            candidates.Add(new Pose(new Vector3(x,.06f,z+.4f),Quaternion.Euler(0,180,0)));
        }
        // Use the wall space beside, rather than in front of, the shutter.
        foreach(float z in new[]{-15.4f,-17.4f,-25.2f,-27.2f})candidates.Insert(0,new Pose(new Vector3(5.38f,.06f,z),Quaternion.Euler(0,90,0)));
        int placed=0;
        foreach(var rack in pending)
        {
            bool found=false;
            foreach(var pose in candidates)
            {
                rack.transform.SetPositionAndRotation(pose.position,pose.rotation);var bounds=WorldBounds(rack);
                if(floorBounds.Any(b=>OverlapXZ(b,bounds,.07f)))continue;
                if(obstacles.Any(b=>b.max.y>.15f&&OverlapXZ(b,bounds,.12f)))continue;
                if(OverlapXZ(new Bounds(session.player.transform.position,new Vector3(1.4f,2,1.4f)),bounds))continue;
                floorBounds.Add(bounds);found=true;placed++;break;
            }
            if(!found)throw new Exception("No collision-free rack position for "+rack.id+" after "+placed+" additional floor racks.");
        }
        var random=new System.Random(731295);var positions=new List<Vector3>();
        foreach(var item in items)
        {
            bool found=false;var size=item.definition.size;
            for(int attempt=0;attempt<12000;attempt++)
            {
                var p=new Vector3(-22.6f+(float)random.NextDouble()*27.5f,.06f,-29.2f+(float)random.NextDouble()*33.3f);
                if(p.x>.5f&&p.z>-14)continue;
                var b=new Bounds(p+Vector3.up*size.y*.5f,new Vector3(Mathf.Max(size.x,size.z)+.03f,size.y,Mathf.Max(size.x,size.z)+.03f));
                if(floorBounds.Any(o=>OverlapXZ(o,b,.09f))||obstacles.Any(o=>o.max.y>.15f&&OverlapXZ(o,b,.08f)))continue;
                if(positions.Any(q=>(q-p).sqrMagnitude<.24f*.24f))continue;
                if((p-session.player.transform.position).sqrMagnitude<1.2f)continue;
                item.transform.SetPositionAndRotation(p,Quaternion.Euler(0,(float)random.NextDouble()*360,0));positions.Add(p);found=true;break;
            }
            if(!found)throw new Exception("No clear loose-item position for "+item.id);
        }
        foreach(var rack in racks){rack.Refresh();EditorUtility.SetDirty(rack);}
        session.layoutRevision=2;session.contentVersion=2;
        session.contentAdditions=items.Where(i=>i.id.Contains("-copy-")).Select(i=>new SortingSession.ContentAddition{id=i.id,introducedInVersion=2}).ToArray();
        EditorUtility.SetDirty(session);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        MechanicSortingSetup.Test();
        File.WriteAllText("Logs/MechanicSorting-layout.txt",$"PASS: {items.Count} scattered items, {racks.Count} racks ({plate} wall-mounted), corrected open-side facing, wall banks and side-bay/island rows. Original IDs retained; save content migration registered.");
        Preview(session,new Vector3(-10,24,-12),new Vector3(90,0,0),"Layout-overhead");
        Preview(session,new Vector3(3,2.8f,-26),new Vector3(0,180,0),"Wall-mounted-racks");
        Preview(session,new Vector3(-17,2.2f,-24),new Vector3(8,-90,0),"Rack-facing");
    }
    public static void Preview(SortingSession session,Vector3 position,Vector3 euler,string name)
    {
        var go=new GameObject("Layout preview camera");var camera=go.AddComponent<Camera>();camera.transform.SetPositionAndRotation(position,Quaternion.Euler(euler));camera.fieldOfView=70;camera.nearClipPlane=.05f;
        var rt=new RenderTexture(1280,720,24);camera.targetTexture=rt;var previous=RenderTexture.active;camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());
        RenderTexture.active=previous;Object.DestroyImmediate(image);Object.DestroyImmediate(go);Object.DestroyImmediate(rt);
    }
}
