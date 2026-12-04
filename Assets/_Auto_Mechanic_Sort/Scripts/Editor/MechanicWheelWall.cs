using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;
public static class MechanicWheelWall
{
    static bool Wheel(SortRack r)=>r.acceptedDefinition.id=="mechanic-car-rim"||r.acceptedDefinition.id.StartsWith("mechanic-car-wheel-");
    static bool Hit(Bounds a,Bounds b,float gap){a.Expand(gap*2);return a.Intersects(b);}
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play mode");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        File.Copy(scene.path,"Logs/Car Mechanic 1.before-wheel-wall.unity",true);
        var wheels=s.racks.Where(Wheel).ToArray();var displaced=s.racks.Where(r=>r.transform.position.x>5&&r.transform.position.y<1).ToArray();
        var moved=wheels.Concat(displaced).ToArray();var poses=moved.ToDictionary(r=>r,r=>new Pose(r.transform.position,r.transform.rotation));
        var reserved=s.racks.Except(moved).Select(MechanicRackClearance.BoundsOf).ToList();
        var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        var obstacles=scene.GetRootGameObjects().First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        foreach(var mr in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))obstacles.AddRange(MechanicRackClearance.PipeBounds(mr.gameObject,true));
        obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
        try
        {
            foreach(var r in moved)
            {
                bool wheel=Wheel(r),found=false;float yaw=wheel?90:-90,wall=wheel?5.82f:-23.49f;
                var rot=Quaternion.Euler(0,yaw,0);var back=rot*Vector3.forward;
                var local=MechanicOriginalModels.BoundsOf(r);var scale=r.transform.localScale.x;
                for(float gap=.14f;gap<=.65f&&!found;gap+=.1f)
                for(float along=-29.25f+local.extents.x*scale;along< (wheel?-14.75f:1.5f)-local.extents.x*scale;along+=.04f)
                {
                    var p=new Vector3(wall-back.x*(local.max.z*scale+gap),.06f,along);
                    var b=new Bounds(p+rot*(local.center*scale),new Vector3(local.size.z,local.size.y,local.size.x)*scale);
                    if(obstacles.Any(o=>Hit(b,o,.10f))||reserved.Any(o=>Hit(b,o,.12f)))continue;
                    var access=new Bounds(new Vector3(b.center.x-back.x*(b.extents.x+.42f),.95f,b.center.z),new Vector3(.8f,1.7f,b.size.z));
                    if(obstacles.Any(o=>Hit(access,o,.03f))||reserved.Any(o=>Hit(access,o,.02f)))continue;
                    r.transform.SetPositionAndRotation(p,rot);reserved.Add(b);found=true;break;
                }
                if(!found)throw new Exception("No clear wall position: "+r.id);
            }
        }
        catch{foreach(var pair in poses)pair.Key.transform.SetPositionAndRotation(pair.Value.position,pair.Value.rotation);throw;}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);MechanicWheelScale.Audit();
        File.WriteAllText("Logs/MechanicSorting-wheel-wall.txt",$"Moved {wheels.Length} rim/tyre racks to east shutter/Safety First wall; rehomed {displaced.Length} existing racks to west wall spaces. 43 racks retained.");
        MechanicSortingLayout.Preview(s,new Vector3(1.8f,3.2f,-28),new Vector3(22,60,0),"Wheel-racks-shutter-wall");
    }
}
