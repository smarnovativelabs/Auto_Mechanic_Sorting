using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace LabSorting.Sorting
{
    // Optional visual-only optimization. IDs, colliders, inventory and persistence stay authoritative.
    [DefaultExecutionOrder(11000)]
    public sealed class ItemBatchRenderer : MonoBehaviour
    {
        public SortingSession session;
        public Camera targetCamera;
        [Min(1)] public int minimumItems=200;
        [Min(1)] public float cellSize=16;
        [Tooltip("Combine unshadowed instances across cells after individual frustum/size culling. Reduces small draw submissions without hiding more items.")]
        public bool coalesceUnshadowedBatches=true;
        public int SubmittedBatches {get;private set;}
        public int BatchedItems {get;private set;}
        public int FallbackItems {get;private set;}
        [Tooltip("Instances whose projected radius is below this many pixels are not drawn. 0 disables size culling.")]
        [Min(0)] public float minScreenRadiusPixels=2.5f;
        public int VisibleInstances {get;private set;}
        // Instances actually submitted after per-instance frustum and size culling (VisibleInstances is the pre-cull group count).
        public int DrawnInstances {get;private set;}
        [Tooltip("Instances farther than this many meters use the cheaper mesh from Resources/ItemMeshLodMap. 0 disables it.")]
        [Min(0)] public float farLodDistance=8f;
        public int FarInstances {get;private set;}
        Dictionary<Mesh,Mesh> farMeshes;
        readonly Matrix4x4[] scratchFar=new Matrix4x4[Limit];
        [Tooltip("Instances between this distance and farLodDistance use the mid mesh (about half the triangles) from Resources/ItemMeshLodMap; closer ones keep full detail. 0 disables it.")]
        [Min(0)] public float midLodDistance=2.5f;
        public int MidInstances {get;private set;}
        Dictionary<Mesh,Mesh> midMeshes;
        readonly Matrix4x4[] scratchMid=new Matrix4x4[Limit];
        [Tooltip("Right after load, render the lab once in six directions to a small off-screen target, so first-use shader and mesh uploads happen behind the loading cover instead of mid-tour.")]
        public bool warmupOnStart=true;
        public static bool WarmingUp {get;private set;}
        Camera warmupCamera;
        public double PrepareMilliseconds {get;private set;}
        const int Limit=256;
        sealed class Source {public SortItem item;public Renderer renderer;public Mesh mesh;public Material normal,search;public bool forceOff;public Group group;public Action changed;}
        struct Key:IEquatable<Key>
        {
            public Mesh mesh;public Material material;public int x,z,layer;public ShadowCastingMode shadows;public bool receive;public LightProbeUsage probes;public uint renderingLayer;
            public bool Equals(Key k)=>mesh==k.mesh&&material==k.material&&x==k.x&&z==k.z&&layer==k.layer&&shadows==k.shadows&&receive==k.receive&&probes==k.probes&&renderingLayer==k.renderingLayer;
            public override bool Equals(object o)=>o is Key k&&Equals(k);
            public override int GetHashCode()=>HashCode.Combine(mesh,material,x,z,layer,shadows,receive,HashCode.Combine(probes,renderingLayer));
        }
        sealed class Group {public readonly HashSet<Source> members=new HashSet<Source>();public readonly List<Matrix4x4[]> chunks=new List<Matrix4x4[]>();public readonly List<Vector4> spheres=new List<Vector4>();public int count;public Bounds bounds;public void Add(Matrix4x4 matrix,Bounds b){int chunk=count/Limit;if(chunk==chunks.Count)chunks.Add(new Matrix4x4[Limit]);chunks[chunk][count%Limit]=matrix;var sphere=new Vector4(b.center.x,b.center.y,b.center.z,b.extents.magnitude);if(count<spheres.Count)spheres[count]=sphere;else spheres.Add(sphere);if(count++==0)bounds=b;else bounds.Encapsulate(b);}}
        readonly Matrix4x4[] scratch=new Matrix4x4[Limit];
        bool SphereVisible(Vector3 center,float radius)
        {
            for(int i=0;i<6;i++){var p=planes[i];if(p.normal.x*center.x+p.normal.y*center.y+p.normal.z*center.z+p.distance<-radius)return false;}
            return true;
        }
        readonly List<Source> sources=new List<Source>();
        readonly HashSet<Source> changedSources=new HashSet<Source>();
        readonly HashSet<Group> changedGroups=new HashSet<Group>();
        public int LastUpdatedSources {get;private set;}
        public int LastRebuiltGroups {get;private set;}
        readonly Dictionary<Key,Group> groups=new Dictionary<Key,Group>();
        readonly Dictionary<Material,Material[]> materials=new Dictionary<Material,Material[]>();
        readonly Plane[] planes=new Plane[6];
        SortItem[] registered;
        bool dirty=true;
        public void MarkDirty(){dirty=true;}
        public void Rebuild()
        {
            Release();if(!session||session.items==null)return;registered=session.items;
            var lodMap=Resources.Load<ItemMeshLodMap>("ItemMeshLodMap");farMeshes=lodMap?lodMap.Build():null;midMeshes=lodMap?lodMap.BuildMid():null;
            if(!SystemInfo.supportsInstancing||registered.Length<minimumItems)return;
            foreach(var item in registered)
            {
                if(!item||!item.visual)continue;var renderer=item.visual as MeshRenderer;var filter=renderer?renderer.GetComponent<MeshFilter>():null;
                if(item.hitbox&&item.hitbox.attachedRigidbody&&!item.hitbox.attachedRigidbody.isKinematic)continue;
                if(!renderer||!filter||!filter.sharedMesh||filter.sharedMesh.subMeshCount!=1||renderer.lightmapIndex>=0||renderer.GetComponentInParent<LODGroup>()||renderer.HasPropertyBlock())continue;
                var shared=renderer.sharedMaterials;if(shared.Length!=1||!shared[0]||shared[0].renderQueue>2500||!shared[0].HasProperty("_BaseColor"))continue;
                if(shared[0].shader.name!="Universal Render Pipeline/Unlit"&&shared[0].shader.name!="Universal Render Pipeline/Lit")continue;
                if(renderer.probeAnchor||renderer.lightProbeUsage==LightProbeUsage.UseProxyVolume||renderer.lightProbeUsage==LightProbeUsage.CustomProvided)continue;
                if(shared[0].shader.name.EndsWith("/Lit")&&renderer.reflectionProbeUsage!=ReflectionProbeUsage.Off)continue;
                if(!materials.TryGetValue(shared[0],out var pair))
                {
                    pair=new[]{new Material(shared[0]),new Material(shared[0])};foreach(var m in pair){m.enableInstancing=true;m.hideFlags=HideFlags.DontSave;}
                    pair[1].SetColor("_BaseColor",Color.Lerp(shared[0].GetColor("_BaseColor"),new Color(.4f,1f,.7f),.55f));materials.Add(shared[0],pair);
                }
                var source=new Source{item=item,renderer=renderer,mesh=filter.sharedMesh,normal=pair[0],search=pair[1],forceOff=renderer.forceRenderingOff};
                source.changed=()=>changedSources.Add(source);sources.Add(source);
                item.VisualChanged+=source.changed;
            }
        }
        void OnEnable(){RenderPipelineManager.beginCameraRendering+=BeginCamera;Camera.onPreCull+=BeforeCamera;}
        void BeginCamera(ScriptableRenderContext context,Camera camera){if(camera==targetCamera)RenderNow();else if(camera&&camera==warmupCamera)RenderFor(camera);}
        void BeforeCamera(Camera camera){if(GraphicsSettings.currentRenderPipeline!=null)return;if(camera==targetCamera)RenderNow();else if(camera&&camera==warmupCamera)RenderFor(camera);}
        void LateUpdate(){if(session&&registered!=session.items)Rebuild();if(!targetCamera&&session)targetCamera=session.player.view;}
        static readonly Quaternion[] WarmupDirections={Quaternion.LookRotation(Vector3.forward),Quaternion.LookRotation(Vector3.right),Quaternion.LookRotation(Vector3.back),Quaternion.LookRotation(Vector3.left),Quaternion.LookRotation(Vector3.down,Vector3.forward),Quaternion.LookRotation(Vector3.up,Vector3.back)};
        // Six off-screen views from the player's start (one per frame): every item mesh, its mid/far meshes and the
        // instanced shader variants get used once while LoadingSceneFade still covers the screen.
        IEnumerator Start()
        {
            if(!warmupOnStart||!Application.isPlaying)yield break;
            WarmingUp=true;
            try
            {
                yield return null; // the first LateUpdate registers the items
                var main=targetCamera?targetCamera:session?session.player.view:null;
                if(!main||!main.isActiveAndEnabled)yield break;
                // A plain scene object: unloading the scene mid-warmup destroys it with everything else.
                warmupRig=new GameObject("Item Warmup Camera");
                warmupTarget=new RenderTexture(256,256,24){name="Item Warmup Target"};
                var camera=warmupRig.AddComponent<Camera>();camera.CopyFrom(main);camera.targetTexture=warmupTarget;camera.fieldOfView=90;camera.aspect=1;camera.depth=main.depth-1;
                warmupRig.transform.position=main.transform.position;warmupCamera=camera;dirty=true;
                foreach(var direction in WarmupDirections){warmupRig.transform.rotation=direction;yield return null;}
                yield return null;
            }
            finally{EndWarmup();}
        }
        GameObject warmupRig;RenderTexture warmupTarget;
        // Also runs from OnDisable: a stopped coroutine never reaches its finally block.
        void EndWarmup()
        {
            if(warmupCamera)warmupCamera.targetTexture=null; // never release a texture a camera still targets
            warmupCamera=null;WarmingUp=false;
            if(warmupRig)Destroy(warmupRig);warmupRig=null;
            if(warmupTarget){warmupTarget.Release();Destroy(warmupTarget);}warmupTarget=null;
        }
        public void RenderNow()
        {
            if(!targetCamera&&session)targetCamera=session.player.view;
            if(!targetCamera||!targetCamera.isActiveAndEnabled){SubmittedBatches=VisibleInstances=DrawnInstances=FarInstances=MidInstances=0;RestoreSources();dirty=true;return;}
            RenderFor(targetCamera);
        }
        void RenderFor(Camera targetCamera)
        {
            long started=System.Diagnostics.Stopwatch.GetTimestamp();SubmittedBatches=VisibleInstances=DrawnInstances=FarInstances=MidInstances=0;
            if(session&&session.SearchType)
            {
                float strength=.80f+.18f*Mathf.Sin(Time.unscaledTime*4);
                foreach(var pair in materials)pair.Value[1].SetColor("_BaseColor",Color.Lerp(pair.Key.GetColor("_BaseColor"),new Color(1f,.72f,.12f),strength));
            }
            if(dirty){foreach(var source in sources)changedSources.Add(source);dirty=false;}
            LastUpdatedSources=changedSources.Count;LastRebuiltGroups=0;
            if(changedSources.Count>0)
            {
            foreach(var source in changedSources)
            {
                if(source.group!=null){source.group.members.Remove(source);changedGroups.Add(source.group);source.group=null;}
                var item=source.item;var renderer=source.renderer;if(!item||!renderer)continue;
                bool active=item.gameObject.activeInHierarchy&&renderer.enabled&&!source.forceOff;
                bool batch=active&&!item.Dispatching&&item.location!=ItemLocation.Hand&&!item.Moving&&!item.Hovered&&!item.Searched&&!item.IsShining&&!item.CompletionFloating;
                item.SetBatchHighlight(active&&!item.Dispatching&&item.location!=ItemLocation.Hand&&!item.Moving);
                renderer.forceRenderingOff=source.forceOff||batch;if(!batch)continue;
                var center=renderer.bounds.center;
                // Each instance is culled below before submitting a draw. Spatial cells
                // unnecessarily split the same mesh/material into many tiny draws. Keep
                // cells for shadow casters, whose offscreen instances must be submitted.
                bool combine=coalesceUnshadowedBatches&&renderer.shadowCastingMode==ShadowCastingMode.Off;
                var key=new Key{mesh=source.mesh,material=item.Searched?source.search:source.normal,x=combine?0:Mathf.FloorToInt(center.x/Mathf.Max(1,cellSize)),z=combine?0:Mathf.FloorToInt(center.z/Mathf.Max(1,cellSize)),layer=renderer.gameObject.layer,shadows=renderer.shadowCastingMode,receive=renderer.receiveShadows,probes=renderer.lightProbeUsage,renderingLayer=renderer.renderingLayerMask};
                if(!groups.TryGetValue(key,out var group)){group=new Group();groups.Add(key,group);}
                group.members.Add(source);source.group=group;changedGroups.Add(group);
            }
            changedSources.Clear();LastRebuiltGroups=changedGroups.Count;
            foreach(var group in changedGroups)
            {
                group.count=0;
                foreach(var source in group.members)if(source.renderer)group.Add(source.renderer.localToWorldMatrix,source.renderer.bounds);
            }
            changedGroups.Clear();BatchedItems=0;foreach(var group in groups.Values)BatchedItems+=group.count;
            FallbackItems=(session&&session.items!=null?session.items.Length:0)-BatchedItems;
            }
            GeometryUtility.CalculateFrustumPlanes(targetCamera,planes);
            var cameraPosition=targetCamera.transform.position;
            bool sizeCull=minScreenRadiusPixels>0&&!targetCamera.orthographic;
            float pixelsPerUnit=sizeCull?targetCamera.pixelHeight*.5f/Mathf.Max(.01f,Mathf.Tan(targetCamera.fieldOfView*.5f*Mathf.Deg2Rad)):0;
            foreach(var entry in groups)
            {
                var key=entry.Key;var group=entry.Value;if(group.count==0||(key.shadows==ShadowCastingMode.Off&&!GeometryUtility.TestPlanesAABB(planes,group.bounds)))continue;
                if((targetCamera.cullingMask&(1<<key.layer))==0)continue;
                var rp=new RenderParams(key.material){camera=targetCamera,worldBounds=group.bounds,layer=key.layer,shadowCastingMode=key.shadows,receiveShadows=key.receive,lightProbeUsage=key.probes,renderingLayerMask=key.renderingLayer};
                VisibleInstances+=group.count;
                if(key.shadows!=ShadowCastingMode.Off)
                {
                    // Off-screen shadow casters can still shadow visible geometry, so keep the whole group.
                    for(int start=0;start<group.count;start+=Limit){int count=Mathf.Min(Limit,group.count-start);Graphics.RenderMeshInstanced(rp,key.mesh,0,group.chunks[start/Limit],count);SubmittedBatches++;DrawnInstances+=count;}
                    continue;
                }
                Mesh far=null;bool useFar=farLodDistance>0&&farMeshes!=null&&farMeshes.TryGetValue(key.mesh,out far);
                Mesh mid=null;bool useMid=midLodDistance>0&&midMeshes!=null&&midMeshes.TryGetValue(key.mesh,out mid);
                int pending=0,pendingFar=0,pendingMid=0;
                for(int i=0;i<group.count;i++)
                {
                    var sphere=group.spheres[i];var center=new Vector3(sphere.x,sphere.y,sphere.z);
                    if(!SphereVisible(center,sphere.w))continue;
                    float distanceSqr=(center-cameraPosition).sqrMagnitude;
                    float projected=sphere.w*pixelsPerUnit;
                    if(sizeCull&&projected*projected<minScreenRadiusPixels*minScreenRadiusPixels*distanceSqr)continue;
                    if(useFar&&distanceSqr>farLodDistance*farLodDistance)
                    {
                        scratchFar[pendingFar++]=group.chunks[i/Limit][i%Limit];
                        if(pendingFar==Limit){Graphics.RenderMeshInstanced(rp,far,0,scratchFar,pendingFar);SubmittedBatches++;DrawnInstances+=pendingFar;FarInstances+=pendingFar;pendingFar=0;}
                        continue;
                    }
                    if(useMid&&distanceSqr>midLodDistance*midLodDistance)
                    {
                        scratchMid[pendingMid++]=group.chunks[i/Limit][i%Limit];
                        if(pendingMid==Limit){Graphics.RenderMeshInstanced(rp,mid,0,scratchMid,pendingMid);SubmittedBatches++;DrawnInstances+=pendingMid;MidInstances+=pendingMid;pendingMid=0;}
                        continue;
                    }
                    scratch[pending++]=group.chunks[i/Limit][i%Limit];
                    if(pending==Limit){Graphics.RenderMeshInstanced(rp,key.mesh,0,scratch,pending);SubmittedBatches++;DrawnInstances+=pending;pending=0;}
                }
                if(pending>0){Graphics.RenderMeshInstanced(rp,key.mesh,0,scratch,pending);SubmittedBatches++;DrawnInstances+=pending;}
                if(pendingFar>0){Graphics.RenderMeshInstanced(rp,far,0,scratchFar,pendingFar);SubmittedBatches++;DrawnInstances+=pendingFar;FarInstances+=pendingFar;}
                if(pendingMid>0){Graphics.RenderMeshInstanced(rp,mid,0,scratchMid,pendingMid);SubmittedBatches++;DrawnInstances+=pendingMid;MidInstances+=pendingMid;}
            }
            PrepareMilliseconds=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        }
        void RestoreSources(){foreach(var source in sources){if(source.renderer)source.renderer.forceRenderingOff=source.forceOff;if(source.item)source.item.SetBatchHighlight(false);}}
        void Release(){RestoreSources();foreach(var source in sources)if(source.item)source.item.VisualChanged-=source.changed;sources.Clear();changedSources.Clear();changedGroups.Clear();groups.Clear();foreach(var pair in materials.Values)foreach(var m in pair)if(m)Destroy(m);materials.Clear();registered=null;dirty=true;}
        void OnDisable(){RenderPipelineManager.beginCameraRendering-=BeginCamera;Camera.onPreCull-=BeforeCamera;EndWarmup();Release();}
    }
}


