using System.IO;
using UnityEditor;
using UnityEngine;
using LabSorting.Sorting;
[InitializeOnLoad] public static class MechanicSouthGapBridge {
 static MechanicSouthGapBridge(){EditorApplication.update+=Tick;}
 static void Tick(){const string p="Temp/SouthGap.request";if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(p))return;var action=File.ReadAllText(p).Trim();File.Delete(p);try{var s=Object.FindFirstObjectByType<SortingSession>();if(action=="probe"){MechanicSortingLayout.Preview(s,new Vector3(-21,5,-25),new Vector3(25,100,0),"South-gap-before");File.WriteAllText("Temp/SouthGap.result", "probe OK");}else if(action=="apply"){MechanicSouthGap.Apply();File.WriteAllText("Temp/SouthGap.result","apply OK");}}catch(System.Exception e){File.WriteAllText("Temp/SouthGap.result",e.ToString());}}
}
