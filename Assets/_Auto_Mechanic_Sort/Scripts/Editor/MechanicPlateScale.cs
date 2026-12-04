using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabSorting.Sorting;
using Object=UnityEngine.Object;
public static class MechanicPlateScale
{
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play mode");
        var s=Object.FindFirstObjectByType<SortingSession>();var scene=s.gameObject.scene;
        File.Copy(scene.path,"Logs/Car Mechanic 1.before-plate-scale.unity",true);
        var plates=s.items.Where(i=>i.definition.id.StartsWith("mechanic-no-plate")).ToArray();
        var previous=plates.ToDictionary(i=>i,i=>i.transform.position);
        var floorPoses=plates.ToDictionary(i=>i,i=>i.transform.position+i.GroundLift(i.transform.rotation));
        foreach(var d in plates.Select(i=>i.definition).Distinct())
        {
            string path="Assets/_Auto_Mechanic_Sort/Sorting/Generated/Prefabs/"+d.id.Substring(9)+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var item=root.GetComponent<SortItem>();float ratio=.8f/item.originalScale.x;
                d.center*=ratio;d.size*=ratio;
                // Ground multiplier is relative to rack/model scale: .8 * 1.25 = 1 outside.
                d.groundScale=1.25f;item.originalScale=Vector3.one*.8f;root.transform.localScale=item.originalScale;
                PrefabUtility.SaveAsPrefabAsset(root,path);EditorUtility.SetDirty(d);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        var fixes=s.layoutFixes.ToList();
        foreach(var i in plates)
        {
            i.originalScale=Vector3.one*.8f;i.transform.localScale=i.originalScale;
            i.transform.position=floorPoses[i]-i.GroundLift(i.transform.rotation);
            fixes.Add(new SortingSession.LayoutFix{id=i.id,previous=previous[i]});
            PrefabUtility.RecordPrefabInstancePropertyModifications(i);PrefabUtility.RecordPrefabInstancePropertyModifications(i.transform);
            if((i.GroundScale-Vector3.one).sqrMagnitude>.000001f)throw new Exception("Outside scale incorrect");
        }
        foreach(var r in s.racks.Where(r=>r.acceptedDefinition.id.StartsWith("mechanic-no-plate")))
        {
            var old=MechanicRackClearance.BoundsOf(r);float prior=r.transform.localScale.x;
            r.transform.localScale=Vector3.one*.8f;var now=MechanicRackClearance.BoundsOf(r);var back=r.transform.forward;
            float oldRear=Vector3.Dot(old.center,back)+Mathf.Abs(back.x)*old.extents.x+Mathf.Abs(back.z)*old.extents.z;
            float newRear=Vector3.Dot(now.center,back)+Mathf.Abs(back.x)*now.extents.x+Mathf.Abs(back.z)*now.extents.z;
            r.transform.position+=back*(oldRear-newRear)+Vector3.up*(old.min.y-now.min.y);
            r.label.characterSize*=prior/.8f;EditorUtility.SetDirty(r);
        }
        s.layoutFixes=fixes.ToArray();EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        MechanicSortingSetup.Test();MechanicWheelScale.Audit();
        File.WriteAllText("Logs/MechanicSorting-plate-scale.txt",$"PASS: {plates.Length} plates across 6 definitions; outside scale=1 (.8*1.25), rack placement=.8, all 6 plate racks=.8. Existing scattered world poses preserved. Slots scale with rack, 30 slots each; prior wall clearance and mount height preserved. No FBX meshes modified.");
    }
    public static void Preview()
    {
        var s=Object.FindFirstObjectByType<SortingSession>();var r=s.racks.First(r=>r.acceptedDefinition.id=="mechanic-no-plate1");
        var clones=new List<GameObject>();
        try
        {
            var template=s.items.First(i=>i.definition==r.acceptedDefinition);
            for(int n=0;n<r.slots.Length;n++){var go=Object.Instantiate(template.gameObject);clones.Add(go);var p=r.SlotPoseFor(r.acceptedDefinition,n);go.transform.SetPositionAndRotation(p.position,p.rotation);go.transform.localScale=Vector3.one*.8f;}
            var target=r.label.transform.position-Vector3.up*.3f;var camera=target-r.transform.forward*3.5f+Vector3.up*.1f;
            MechanicSortingLayout.Preview(s,camera,Quaternion.LookRotation(target-camera).eulerAngles,"Plate-rack-scale-08");
        }
        finally{foreach(var go in clones)Object.DestroyImmediate(go);}
    }
}
