using UnityEngine;
using UnityEngine.Rendering;
namespace LabSorting.Sorting
{
    // One draw call for the next legal slot; no cloned item, collider or per-item Update.
    public sealed class RackPlacementPreview : MonoBehaviour
    {
        public Material previewMaterial;
        public Shader previewShader;
        bool ownsMaterial;
        MaterialPropertyBlock properties;
        SortingSession session;
        public bool Visible {get;private set;}
        public Pose PreviewPose {get;private set;}
        void Awake(){properties=new MaterialPropertyBlock();session=GetComponent<SortingSession>();if(!previewMaterial&&previewShader){previewMaterial=new Material(previewShader){name="Slot ghost",hideFlags=HideFlags.DontSave};ownsMaterial=true;}}
        void OnDestroy(){if(ownsMaterial&&previewMaterial)Destroy(previewMaterial);}
        void LateUpdate()
        {
            Visible=false;if(!session||!previewMaterial||!session.player||session.player.blocked)return;
            var item=session.Active;var rack=session.TargetRack;
            if(!item||!rack||item.Moving)return;
            // Smart Place: ghost the carried type PLACE will switch to.
            var type=session.PlaceableType(rack);if(type&&type!=item.definition)item=session.CarriedOf(type);if(!item)return;
            int slot=rack.NextSlot(item.definition);if(slot<0||!item.visual)return;
            var filter=item.visual.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)return;
            // Create native rendering state on the main thread, including after script reloads.
            if(properties==null)properties=new MaterialPropertyBlock();
            properties.SetColor("_Color",new Color(.15f,1f,.5f,.22f+.035f*Mathf.Sin(Time.unscaledTime*4f)));
            PreviewPose=rack.SlotPoseFor(item.definition,slot);Visible=true;
            var relative=item.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var matrix=Matrix4x4.TRS(PreviewPose.position,PreviewPose.rotation,item.originalScale)*relative;
            for(int i=0;i<filter.sharedMesh.subMeshCount;i++)Graphics.DrawMesh(filter.sharedMesh,matrix,previewMaterial,gameObject.layer,session.player.view,i,properties,ShadowCastingMode.Off,false);
        }
        void OnDisable(){Visible=false;}
    }
}
