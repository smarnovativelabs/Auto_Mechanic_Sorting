using System.Collections.Generic;
using UnityEngine;
namespace LabSorting.Sorting {
 public sealed partial class SortingSession {
  [Min(1)] public int rackBatchCount=1;
  sealed class Dispatch {public float elapsed;}
  readonly Dictionary<SortRack,Dispatch> dispatches=new Dictionary<SortRack,Dispatch>();
  // Completed racks retain one representative batch, including after loading older
  // saves. These are existing Stored items: no extra inventory, rewards or meshes.
  void RefreshCompletedRackDisplay(SortRack rack)
  {
   if(!rack.BatchesComplete||!rack.acceptedDefinition)return;
   int slot=0,capacity=rack.CapacityFor(rack.acceptedDefinition);
   foreach(var item in items)
   {
    if(item.location!=ItemLocation.Stored||item.definition!=rack.acceptedDefinition)continue;
    if(slot>=capacity){item.gameObject.SetActive(false);continue;}
    var pose=rack.SlotPoseFor(item.definition,slot++);
    item.Snap(pose.position,pose.rotation);item.hitbox.enabled=false;
    item.gameObject.SetActive(true);
   }
  }
  public void ResetRackBatches(){dispatches.Clear();foreach(var item in items)item.SetDispatching(false);foreach(var r in racks){r.batchLimit=Mathf.Max(1,rackBatchCount);r.dispatchedItems=0;r.dispatching=false;}foreach(var i in items)if(i.location==ItemLocation.Stored){foreach(var r in racks)if(r.acceptedDefinition==i.definition){r.dispatchedItems++;break;}}foreach(var r in racks){r.Refresh();RefreshCompletedRackDisplay(r);}}
  bool ValidStoredSnapshot(Snapshot data){var types=new Dictionary<string,ItemDefinition>();foreach(var i in items)types[i.id]=i.definition;var counts=new Dictionary<ItemDefinition,int>();foreach(var e in data.items){if(e==null||string.IsNullOrEmpty(e.id))return false;if(e.location==ItemLocation.Stored){if(rackBatchCount<=1||!string.IsNullOrEmpty(e.rack)||e.slot!=-1||!types.TryGetValue(e.id,out var d))return false;counts.TryGetValue(d,out int count);counts[d]=count+1;}}foreach(var r in racks)if(r.acceptedDefinition&&counts.TryGetValue(r.acceptedDefinition,out int count)){int cap=r.CapacityFor(r.acceptedDefinition);if(cap<=0||count%cap!=0||count>cap*rackBatchCount)return false;}return true;}
  public void TickRackDispatch(float delta){if(rackBatchCount<=1)return;foreach(var r in racks){if(r.Count==0||r.Count!=r.Capacity||r.BatchesComplete)continue;bool moving=false;foreach(var i in r.contents)if(i&&i.Moving){moving=true;break;}if(moving)continue;if(!dispatches.TryGetValue(r,out var state)){state=new Dispatch();dispatches.Add(r,state);r.dispatching=true;foreach(var item in r.contents)if(item)item.SetDispatching(true);r.Refresh();RackCompleted?.Invoke(r);Notify();}state.elapsed+=Mathf.Max(0,delta);if(state.elapsed<.85f)continue;float t=Mathf.Clamp01((state.elapsed-.85f)/.4f);for(int n=0;n<r.contents.Length;n++){var i=r.contents[n];if(!i)continue;var p=r.SlotPose(n);i.transform.localScale=i.originalScale*(1-t);i.transform.position=p.position+Vector3.up*(t*.18f);}
   if(t<1)continue;int count=r.Count;foreach(var i in r.contents){if(!i)continue;i.SetDispatching(false);i.location=ItemLocation.Stored;i.rack=null;i.slot=-1;i.Snap(i.transform.position,i.transform.rotation);i.hitbox.enabled=false;i.gameObject.SetActive(false);i.MarkPoseDirty();}r.dispatchedItems+=count;r.Initialize();r.dispatching=false;dispatches.Remove(r);r.Refresh();RefreshCompletedRackDisplay(r);if(r.BatchesComplete&&completedRacks.Add(r.id)){cash+=RackBonus;SmallGoalEarned?.Invoke("All batches dispatched!",RackBonus);}CheckMilestones();Commit("Dispatched "+count+" "+r.acceptedDefinition.displayName);}}
 }
}



