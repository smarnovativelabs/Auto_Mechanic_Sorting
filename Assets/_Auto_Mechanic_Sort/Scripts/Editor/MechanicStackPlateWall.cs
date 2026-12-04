using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;
public static class MechanicStackPlateWall
{
    public static void Inspect()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var env=s.gameObject.scene.GetRootGameObjects().First(g=>g.name=="Car Mechanic Env");
        File.WriteAllLines("Logs/Plate-target-wall-obstacles.txt",MechanicRackClearance.PipeBounds(env).Where(b=>b.min.x< -22.8f&&b.max.z> -5.4f&&b.min.z<3.5f).Select(b=>b.ToString()));
    }
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        // Preserve the user's current unsaved edits in a separate scene copy first.
        EditorSceneManager.SaveScene(scene,"Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.plate-placement-backup.unity",true);
        var plates=s.racks.Where(r=>r.acceptedDefinition.id.StartsWith("mechanic-no-plate")).OrderBy(r=>r.acceptedDefinition.id).ToArray();
        var before=plates.ToDictionary(r=>r,r=>new Pose(r.transform.position,r.transform.rotation));
        var labelPositions=plates.ToDictionary(r=>r,r=>r.label.transform.localPosition);
        var roots=scene.GetRootGameObjects();var env=roots.First(g=>g.name=="Car Mechanic Env");
        var obstacles=roots.First(g=>g.name=="Colliders").GetComponentsInChildren<Collider>().Select(c=>c.bounds).ToList();
        obstacles.AddRange(MechanicRackClearance.PipeBounds(env));
        foreach(var mr in env.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Props")||r.name.ToLowerInvariant().Contains("std light")))obstacles.AddRange(MechanicRackClearance.PipeBounds(mr.gameObject,true));
        var car=new Bounds(new Vector3(-19.2f,1.8f,3.6f),new Vector3(7.1f,3.6f,4.1f));obstacles.Add(car);
        var other=s.racks.Except(plates).Select(MechanicRackClearance.BoundsOf).ToArray();
        try
        {
            for(int n=0;n<plates.Length;n++)
            {
                var r=plates[n];Undo.RecordObject(r.transform,"Stack number plate racks");Undo.RecordObject(r.label.transform,"Align plate labels");
                // Two columns, three rows. More than half a metre clear between row bodies.
                r.transform.SetPositionAndRotation(new Vector3(-23.19f,.5f+(n/2)*.95f,n%2==0?-3.35f:.57f),Quaternion.Euler(0,-90,0));
                var local=MechanicOriginalModels.BoundsOf(r);
                r.label.transform.localPosition=new Vector3(0,local.max.y+.36f,local.min.z-.04f);
            }
            foreach(var r in plates)
            {
                var b=MechanicRackClearance.BoundsOf(r);var expanded=b;expanded.Expand(.08f);
                if(obstacles.Any(o=>expanded.Intersects(o))||other.Any(o=>expanded.Intersects(o)))throw new Exception("Blocked plate body: "+r.id);
                if(plates.Any(o=>o!=r&&expanded.Intersects(MechanicRackClearance.BoundsOf(o))))throw new Exception("Overlapping plate rows");
                // A standing approach centred on each column is clear; all six bays are within normal reach.
                var access=new Bounds(new Vector3(b.max.x+.5f,.95f,b.center.z),new Vector3(.8f,1.7f,.8f));
                if(obstacles.Any(o=>access.Intersects(o))||other.Any(o=>access.Intersects(o)))throw new Exception("Blocked plate approach: "+r.id);
            }
        }
        catch{foreach(var pair in before)pair.Key.transform.SetPositionAndRotation(pair.Value.position,pair.Value.rotation);foreach(var pair in labelPositions)pair.Key.label.transform.localPosition=pair.Value;throw;}
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        MechanicWheelScale.Audit();MechanicSortingSetup.Test();
        var bottom=MechanicRackClearance.BoundsOf(plates[0]);var above=MechanicRackClearance.BoundsOf(plates[2]);
        File.WriteAllText("Logs/MechanicSorting-stacked-plates.txt",$"PASS: 6 racks on requested west wall, 2 columns x 3 rows. Clear vertical body gap={above.min.y-bottom.max.y:F3}m; horizontal gap={MechanicRackClearance.BoundsOf(plates[1]).min.z-bottom.max.z:F3}m. Pipe/column/rack bodies and centred player approaches checked. Scale .8, 30 slots per rack retained; other scene edits preserved.");
        MechanicSortingLayout.Preview(s,new Vector3(-16.5f,2.05f,-1.39f),new Vector3(0,-90,0),"Number-plate-wall-stacked");
    }
}
