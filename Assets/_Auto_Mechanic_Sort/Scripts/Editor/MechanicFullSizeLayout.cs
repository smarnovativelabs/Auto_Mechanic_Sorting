using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;

public static class MechanicFullSizeLayout
{
    static Bounds B(SortRack r)=>MechanicRackClearance.BoundsOf(r);
    static bool Hit(Bounds a,Bounds b,float gap){b.Expand(new Vector3(gap*2,.025f,gap*2));return a.Intersects(b);}
    static List<Vector3> Points(SortRack rack)
    {
        var b=MechanicOriginalModels.BoundsOf(rack);var def=rack.acceptedDefinition;
        var areas=new Dictionary<int,float>();
        foreach(var r in rack.GetComponentsInChildren<MeshRenderer>().Where(rack.IsFrameRenderer))
        {
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;var v=mesh.vertices;var tris=mesh.triangles;var matrix=rack.transform.worldToLocalMatrix*r.localToWorldMatrix;
            for(int i=0;i<tris.Length;i+=3){var a=matrix.MultiplyPoint3x4(v[tris[i]]);var c=matrix.MultiplyPoint3x4(v[tris[i+1]]);var d=matrix.MultiplyPoint3x4(v[tris[i+2]]);var cross=Vector3.Cross(c-a,d-a);if(cross.normalized.y<.95f)continue;int key=Mathf.RoundToInt((a.y+c.y+d.y)/3*1000);areas.TryGetValue(key,out float area);areas[key]=area+cross.magnitude*.5f;}
        }
        var levels=new List<float>();
        foreach(var y in areas.Where(p=>p.Value>b.size.x*b.size.z*.1f).OrderBy(p=>p.Key).Select(p=>p.Key*.001f))if(levels.Count==0||y-levels.Last()>.09f)levels.Add(y);else levels[levels.Count-1]=y;
        if(rack.acceptedDefinition.displayName.Contains("Spoiler"))return new List<Vector3>{new Vector3(0,.48f,-.12f),new Vector3(0,1.12f,-.12f)};
        if(levels.Count==0)throw new Exception("No shelves: "+rack.name);
        var points=new List<Vector3>();
        float width=b.size.x-.16f,depth=b.size.z-.10f;
        // Leave dividers clear on the five-bay number plate / tire models.
        int bays=b.size.x>4?5:1;float bayWidth=width/bays;
        var size=def.size; bool turned=Mathf.FloorToInt((bayWidth-.04f)/(size.z+.045f))*Mathf.FloorToInt(depth/(size.x+.035f))>Mathf.FloorToInt((bayWidth-.04f)/(size.x+.045f))*Mathf.FloorToInt(depth/(size.z+.035f)); if(turned)size=new Vector3(size.z,size.y,size.x);def.shelfEuler=new Vector3(0,turned?90:0,0);EditorUtility.SetDirty(def); int cols=Mathf.Max(0,Mathf.FloorToInt((bayWidth-.04f)/(size.x+.045f)));
        int rows=Mathf.Max(0,Mathf.FloorToInt(depth/(size.z+.035f)));
        foreach(float y in levels){float next=levels.FirstOrDefault(h=>h>y+.09f);float clearance=next>y?next-y-.055f:Mathf.Max(.6f,b.max.y-y);if(def.size.y>clearance)continue;
            for(int bay=0;bay<bays;bay++)for(int c=0;c<cols;c++)for(int row=0;row<rows;row++)points.Add(new Vector3(b.min.x+.08f+bayWidth*(bay+.5f)+(c-(cols-1)*.5f)*(size.x+.045f),y+.006f,b.center.z+(row-(rows-1)*.5f)*(size.z+.035f)));
        }
        if(points.Count==0)throw new Exception("Original item does not fit: "+def.displayName);
        return points;
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode");var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        var kept=new List<SortRack>();var redundant=new List<SortRack>();
        foreach(var group in s.racks.GroupBy(r=>r.acceptedDefinition).ToArray())
        {
            int left=s.items.Count(i=>i.definition==group.Key);
            var candidates=group.OrderBy(r=>r.id).ToList();var template=candidates[0];int per=Points(template).Count;while(candidates.Count*per<left){var clone=Object.Instantiate(template,template.transform.parent);clone.id=template.id+"-fullsize-"+candidates.Count;clone.name=template.name+" Full Size "+candidates.Count;candidates.Add(clone);} foreach(var rack in candidates)
            {
                if(left==0){redundant.Add(rack);continue;}var points=Points(rack);int count=Mathf.Min(left,points.Count);left-=count;
                foreach(var slot in rack.slots)Object.DestroyImmediate(slot.gameObject);
                rack.slots=points.Take(count).Select((p,i)=>{var t=new GameObject("Slot "+i).transform;t.SetParent(rack.transform,false);t.localPosition=p;return t;}).ToArray();rack.shelves=Array.Empty<RackShelf>();rack.Initialize();kept.Add(rack);
            }
            if(left>0)throw new Exception("Insufficient capacity: "+group.Key.name+" "+left);
        }
        s.racks=kept.ToArray();foreach(var r in redundant)Object.DestroyImmediate(r.gameObject);
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");var proxies=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        var obstacles=proxies.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))obstacles.AddRange(MechanicRackClearance.PipeBounds(r.gameObject,true));
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        var reserved=new List<Bounds>();int walls=0;
        var segments=new[]{new Vector4(-30.78f,1.25f,5.65f,180),new Vector4(-23.49f,-28.65f,3.35f,-90),new Vector4(-30.78f,-22.3f,.75f,180),new Vector4(5.23f,-22.3f,.65f,0),new Vector4(5.82f,-29.2f,-14.8f,90),new Vector4(1.16f,-13.5f,.7f,90)};
        foreach(var rack in kept.OrderBy(r=>r.acceptedDefinition.displayName.Contains("Plate")?0:1).ThenByDescending(r=>B(r).size.x*B(r).size.z))
        {
            var local=MechanicOriginalModels.BoundsOf(rack);bool plate=rack.acceptedDefinition.displayName.Contains("Plate"),found=false;
            foreach(var seg in segments){if(found)break;bool side=Mathf.Abs(seg.w)==90;var rot=Quaternion.Euler(0,seg.w,0);var back=rot*Vector3.forward;float coord=seg.x-(side?back.x:back.z)*(local.max.z+(plate?.14f:.34f));
                foreach(float y in plate?new[]{2.5f,3.15f,3.8f}:new[]{.06f}){if(found)break;
                    for(float along=seg.y+local.extents.x;along<=seg.z-local.extents.x;along+=.10f){rack.transform.SetPositionAndRotation(side?new Vector3(coord,y,along):new Vector3(along,y,coord),rot);var b=B(rack);if(obstacles.Any(o=>Hit(b,o,.13f))||reserved.Any(o=>Hit(b,o,.10f)))continue;reserved.Add(b);found=true;walls++;break;}
                }
            }
            if(!found&&!plate)for(float z=-27;z<1&&!found;z+=4.35f)for(float x=-19.5f;x< -1.5f&&!found;x+=.15f)foreach(int direction in new[]{-1,1})
            {
                rack.transform.SetPositionAndRotation(new Vector3(x,.06f,z+direction*(local.max.z+.06f)),Quaternion.Euler(0,direction<0?0:180,0));var b=B(rack);if(b.min.x< -19.9f||b.max.x>.5f)continue;if(obstacles.Any(o=>Hit(b,o,.15f))||reserved.Any(o=>Hit(b,o,.12f)))continue;reserved.Add(b);found=true;break;
            }
            if(!found)throw new Exception("No full-size rack space: "+rack.id);
        }
        // Scatter largest items first so small tools cannot consume spaces required by wheels.
        var occupied=new List<Bounds>();var random=new System.Random(803);int moved=0;
        foreach(var item in s.items.OrderByDescending(i=>i.definition.size.sqrMagnitude))
        {
            bool found=false;for(int attempt=0;attempt<60000;attempt++)
            {
                var p=new Vector3(-19.85f+(float)random.NextDouble()*25.1f,.06f,-30+(float)random.NextDouble()*34.5f);if(p.x>.5f&&p.z> -14)continue;
                var rot=Quaternion.Euler(0,random.Next(4)*90,0);var b=SortRack.RotatedBounds(item.definition,rot);b.center+=p;
                if(reserved.Any(o=>Hit(b,o,.08f))||obstacles.Any(o=>Hit(b,o,.08f))||occupied.Any(o=>Hit(b,o,.025f)))continue;
                item.transform.SetPositionAndRotation(p,rot);occupied.Add(b);found=true;moved++;break;
            }
            if(!found)throw new Exception("No original-size item space: "+item.id);
        }
        s.player.character.transform.position=new Vector3(-21.65f,.1f,-26);s.layoutRevision++;EditorUtility.SetDirty(s);
        foreach(var r in kept)EditorUtility.SetDirty(r);foreach(var i in s.items){EditorUtility.SetDirty(i);PrefabUtility.RecordPrefabInstancePropertyModifications(i.transform);}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();MechanicSortingSetup.Test();
        File.WriteAllText("Logs/MechanicSorting-full-size-layout.txt",$"PASS: {kept.Count} original-size racks, {walls} wall placements, {s.items.Length} original-size loose items. {redundant.Count} redundant racks removed; exact per-type capacity retained; rack/obstacle/item bounds checked.");
    }
}
