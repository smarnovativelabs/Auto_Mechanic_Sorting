using IAmJanitor.Rendering.Highlighting;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabSorting.Sorting
{
    // One reusable pair of renderers for the one aim target. No per-item visual clones,
    // collider edits, material instances per hover, or per-frame catalog scans.
    public sealed class ItemHoverPresentation : MonoBehaviour
    {
        public const float Scale = 1.06f, Duration = .12f, Width = 2.5f;
        static ItemHoverPresentation instance;
        SortItem target;
        Renderer source;
        MeshFilter bodyMesh, rimMesh;
        MeshRenderer body, rim;
        Mesh cachedSource;
        Material rimMaterial;
        MaterialPropertyBlock properties;
        Vector3 anchor;
        bool wasEnabled;
        float began;
        public static bool IsShowing(SortItem item) => instance && instance.target == item && instance.body.enabled;

        public static bool Show(SortItem item)
        {
            if (!Application.isPlaying || !item || !(item.visual is MeshRenderer) || !item.visual.enabled) return false;
            var filter = item.visual.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) return false;
            if (!instance)
            {
                var template = Resources.Load<Material>("Janitor/HighlightOutline");
                if (!template) return false;
                var go = new GameObject("Item Hover Presentation");
                instance = go.AddComponent<ItemHoverPresentation>();
                instance.Build(template);
            }
            instance.Release();
            instance.target = item; instance.source = item.visual; instance.wasEnabled = item.visual.enabled;
            instance.cachedSource = filter.sharedMesh;
            instance.bodyMesh.sharedMesh = filter.sharedMesh;
            instance.rimMesh.sharedMesh = OutlineMeshCache.Acquire(filter.sharedMesh);
            instance.body.sharedMaterials = item.visual.sharedMaterials;
            instance.source.GetPropertyBlock(instance.properties); instance.body.SetPropertyBlock(instance.properties);
            instance.body.lightProbeUsage = item.visual.lightProbeUsage;
            instance.body.reflectionProbeUsage = item.visual.reflectionProbeUsage;
            instance.body.probeAnchor = item.visual.probeAnchor;
            instance.body.renderingLayerMask = item.visual.renderingLayerMask;
            instance.rim.renderingLayerMask = item.visual.renderingLayerMask;
            instance.body.gameObject.layer = instance.rim.gameObject.layer = item.visual.gameObject.layer;
            instance.anchor = item.visual.transform.InverseTransformPoint(new Vector3(item.visual.bounds.center.x,item.visual.bounds.min.y,item.visual.bounds.center.z));
            // The pool stays in the scene, never parented to an item that can be disabled/destroyed.
            instance.began = Time.unscaledTime;
            instance.source.enabled = false;
            instance.body.enabled = instance.rim.enabled = true;
            instance.UpdatePose();
            return true;
        }
        void Build(Material template)
        {
            properties = new MaterialPropertyBlock();
            bodyMesh = new GameObject("Hover Model",typeof(MeshFilter),typeof(MeshRenderer)).GetComponent<MeshFilter>();
            body = bodyMesh.GetComponent<MeshRenderer>();body.transform.SetParent(transform,false);
            rimMesh = new GameObject("Hover Rim",typeof(MeshFilter),typeof(MeshRenderer)).GetComponent<MeshFilter>();
            rim = rimMesh.GetComponent<MeshRenderer>();rim.transform.SetParent(body.transform,false);
            rimMaterial = new Material(template) { name="Shared Hover Rim", hideFlags=HideFlags.DontSave };
            rimMaterial.SetColor("_OutlineColor",SortItem.HoverColor);rimMaterial.SetFloat("_OutlineWidthPixels",Width);
            rimMaterial.SetFloat("_PulseAmount",0);rimMaterial.SetFloat("_OutlineCull",(float)CullMode.Front);
            rimMaterial.SetFloat("_OutlineZTest",(float)CompareFunction.LessEqual);rimMaterial.SetFloat("_OutlineStencilComp",(float)CompareFunction.Always);
            rim.sharedMaterial=rimMaterial;
            body.shadowCastingMode=rim.shadowCastingMode=ShadowCastingMode.Off;
            body.receiveShadows=rim.receiveShadows=false;
            rim.lightProbeUsage=LightProbeUsage.Off;rim.reflectionProbeUsage=ReflectionProbeUsage.Off;
            body.enabled=rim.enabled=false;
        }
        void LateUpdate()
        {
            if (!target) { Release(); return; }
            if (!target.isActiveAndEnabled || !target.Hovered || target.Moving || target.location==ItemLocation.Hand)
            { target.Highlight(false); Release(); return; }
            UpdatePose();
        }
        void UpdatePose()
        {
            if (!source) return;
            // Search already lifts/scales 20%; dense rack slots retain their real footprint.
            float end=target.location==ItemLocation.Loose&&!target.Searched?Scale:1;
            float t=Mathf.Clamp01((Time.unscaledTime-began)/Duration), scale=Mathf.Lerp(1,end,1-Mathf.Pow(1-t,3));
            var parent=source.transform;
            body.transform.SetPositionAndRotation(parent.TransformPoint(anchor*(1-scale)),parent.rotation);
            body.transform.localScale=parent.lossyScale*scale;
        }
        public static void Hide(SortItem item) { if(instance && instance.target==item)instance.Release(); }
        void Release()
        {
            if(source)source.enabled=wasEnabled;
            target=null;source=null;
            if(body)body.enabled=false;if(rim)rim.enabled=false;
            if(cachedSource)OutlineMeshCache.Release(cachedSource);cachedSource=null;
        }
        void OnDestroy(){Release();if(rimMaterial)Destroy(rimMaterial);if(instance==this)instance=null;}
    }
}
