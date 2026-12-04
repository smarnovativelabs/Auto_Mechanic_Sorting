using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;
public static class MechanicSouthGap {
 static Bounds B(SortRack r)=>MechanicRackClearance.BoundsOf(r);
 static bool Hit(Bounds a,Bounds b,float gap){b.Expand(new Vector3(gap*2,.03f,gap*2));return a.Intersects(b);}
 public static void Apply(){
 if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first");var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
 File.Copy(scene.path,"Logs/Car Mechanic 1.before-south-gap.unity",true);
 var wall=s.racks.Where(r=>r.transform.position.z< -29&&r.transform.position.y<1).ToArray();float front=wall.Max(r=>B(r).max.z),edge=front+3.2f;
 var centers=s.racks.Where(r=>r.transform.position.x> -22&&r.transform.position.x<0&&r.transform.position.z> -29&&r.transform.position.z<2).ToArray();float before=centers.Min(r=>B(r).min.z)-front;
 var moving=centers.Where(r=>B(r).min.z<edge).ToArray();var reserved=s.racks.Except(moving).Select(B).ToList();
 var env=scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");var proxy=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
 var obstacles=proxy.GetComponentsInChildren<Collider>().Where(c=>!(c.bounds.size.y>4&&Mathf.Max(c.bounds.size.x,c.bounds.size.z)>4)).Select(c=>c.bounds).ToList();
 foreach(var r in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))obstacles.AddRange(MechanicRackClearance.PipeBounds(r.gameObject,true));obstacles.AddRange(MechanicRackClearance.PipeBounds(env));obstacles.Add(new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f)));
 foreach(var rack in moving){bool found=false;for(float z=-5.7f;z<=.8f&&!found;z+=3.4f)for(float x=-18.8f;x< -2&&!found;x+=.15f){rack.transform.SetPositionAndRotation(new Vector3(x,.06f,z),Quaternion.identity);var b=B(rack);if(obstacles.Any(o=>Hit(b,o,.15f))||reserved.Any(o=>Hit(b,o,.14f)))continue;reserved.Add(b);found=true;}if(!found)throw new Exception("No clear rack space: "+rack.id);}
 var corridor=new Bounds(new Vector3(-11,1,(front+edge)/2),new Vector3(22,2,3.2f));var pending=s.items.Where(i=>Hit(i.visual.bounds,corridor,.06f)||reserved.Any(b=>Hit(i.visual.bounds,b,.04f))).OrderByDescending(i=>i.definition.size.sqrMagnitude).ToArray();var occupied=s.items.Except(pending).Select(i=>i.visual.bounds).ToList();var random=new System.Random(392);int moved=0;
 foreach(var item in pending){bool found=false;for(int n=0;n<30000;n++){var p=new Vector3(-19.8f+(float)random.NextDouble()*19.2f,.06f,edge+.2f+(float)random.NextDouble()*(-.5f-edge));var b=SortRack.RotatedBounds(item.definition,item.transform.rotation);b.center+=p;if(Hit(b,corridor,.08f)||reserved.Any(o=>Hit(b,o,.08f))||obstacles.Any(o=>Hit(b,o,.08f))||occupied.Any(o=>Hit(b,o,.025f)))continue;item.transform.position=p;occupied.Add(b);PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);found=true;moved++;break;}if(!found)throw new Exception("No item space: "+item.id);}
 float after=centers.Min(r=>B(r).min.z)-front;if(after<3.199f)throw new Exception("Too narrow");s.layoutRevision++;EditorUtility.SetDirty(s);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);MechanicSortingSetup.Test();
 File.WriteAllText("Logs/MechanicSorting-south-gap.txt",$"PASS: Auto Service / Car Wheel 02 south-wall aisle {before:F2}m -> {after:F2}m; {moving.Length} racks relocated; {moved} items cleared from 3.2m walking strip. 81 racks and 1100 items, sizes/capacities unchanged.");MechanicSortingLayout.Preview(s,new Vector3(-21,5,-25),new Vector3(25,100,0),"South-gap-after");
 }
}
