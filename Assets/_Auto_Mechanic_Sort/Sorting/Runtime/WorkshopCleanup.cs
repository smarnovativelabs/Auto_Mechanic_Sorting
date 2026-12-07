using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabSorting.Sorting
{
    // Presentation follows the original clutter cohorts. Inventory and save data remain authoritative.
    public sealed class WorkshopCleanup : MonoBehaviour
    {
        sealed class Zone
        {
            public readonly List<SortItem> items=new List<SortItem>();
            public Renderer renderer;
            public Mesh mesh;
            public float amount=1,target=1;
        }
        struct OriginalMesh
        {
            public Mesh mesh;
            public Material[] materials;
            public Vector3 position,scale;
            public Quaternion rotation;
            public Bounds bounds;
            public ShadowCastingMode shadows;
            public bool receiveShadows;
        }
        readonly List<Zone> zones=new List<Zone>();
        readonly List<OriginalMesh> originals=new List<OriginalMesh>();
        MaterialPropertyBlock properties;
        SortingSession session;
        Material grime;
        Camera comparisonCamera;
        RenderTexture before,after;
        int revision=-1;
        bool prepared;
        public Texture Before=>before;
        public Texture After=>after;
        public int ZoneCount=>zones.Count;
        public int ClearedZones {get;private set;}

        // Called before the saved run is restored, so resumed games retain a true authored "before".
        public void Prepare(SortingSession owner)
        {
            if(prepared)return;
            prepared=true;session=owner;properties=new MaterialPropertyBlock();
            var shader=Resources.Load<Shader>("WorkshopGrime");
            if(shader)grime=new Material(shader){name="Workshop grime",hideFlags=HideFlags.DontSave};
            var groups=new Dictionary<(int,int,int),Zone>();
            Physics.SyncTransforms();
            int itemLayer=LayerMask.NameToLayer("SortingItem");
            int mask=~((1<<2)|(itemLayer>=0?1<<itemLayer:0));
            foreach(var item in session.items)
            {
                if(!item||item.location!=ItemLocation.Loose)continue;
                foreach(var filter in item.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer=filter.GetComponent<MeshRenderer>();
                    if(!renderer||!renderer.enabled||!filter.sharedMesh)continue;
                    originals.Add(new OriginalMesh{mesh=filter.sharedMesh,materials=renderer.sharedMaterials,
                        position=filter.transform.position,rotation=filter.transform.rotation,scale=filter.transform.lossyScale,bounds=renderer.bounds,
                        shadows=renderer.shadowCastingMode,receiveShadows=renderer.receiveShadows});
                }
                if(!grime||!item.hitbox)continue;
                var bounds=item.hitbox.bounds;
                var origin=new Vector3(bounds.center.x,bounds.min.y+.08f,bounds.center.z);
                if(!Physics.Raycast(origin,Vector3.down,out var hit,3,mask,QueryTriggerInteraction.Ignore)||hit.normal.y<.96f||
                    hit.collider.GetComponentInParent<SortRack>()||hit.collider.GetComponentInParent<SortItem>()||
                    hit.collider.GetComponentInParent<LabSorting.Player.LabCharacterMotor>())continue;
                var key=(hit.collider.GetInstanceID(),Mathf.FloorToInt(hit.point.x/1.4f),Mathf.FloorToInt(hit.point.z/1.4f));
                if(!groups.TryGetValue(key,out var zone))
                {
                    if(zones.Count>=96)continue;
                    zone=MakeZone(hit,mask);if(zone==null)continue;
                    groups.Add(key,zone);zones.Add(zone);
                }
                zone.items.Add(item);
            }
            var cameraObject=new GameObject("Workshop comparison camera");cameraObject.transform.SetParent(transform,false);
            comparisonCamera=cameraObject.AddComponent<Camera>();comparisonCamera.CopyFrom(session.player.view);
            comparisonCamera.enabled=false;comparisonCamera.targetTexture=null;
            comparisonCamera.transform.SetPositionAndRotation(session.player.view.transform.position,session.player.view.transform.rotation);
            comparisonCamera.aspect=16f/9;comparisonCamera.fieldOfView=Mathf.Max(70,comparisonCamera.fieldOfView);
            comparisonCamera.rect=new Rect(0,0,1,1);comparisonCamera.allowHDR=false;comparisonCamera.allowMSAA=false;
            var data=comparisonCamera.GetUniversalAdditionalCameraData();data.renderType=CameraRenderType.Base;data.renderPostProcessing=false;
            // A separate, non-stacked camera excludes screen-space HUD and held-item overlays.
            comparisonCamera.cullingMask&=~(1<<5);
            session.VisualsReset+=ResetVisuals;
            StartCoroutine(CaptureInitial());
        }

        Zone MakeZone(RaycastHit support,int mask)
        {
            // Project each vertex onto the same support collider: worktop edges never spill onto the floor.
            const int size=5;const float radius=.66f;
            var vertices=new Vector3[size*size];var uv=new Vector2[vertices.Length];var valid=new bool[vertices.Length];
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                int index=z*size+x;uv[index]=new Vector2(x/(float)(size-1),z/(float)(size-1));
                var p=support.point+new Vector3((uv[index].x-.5f)*radius*2,.1f,(uv[index].y-.5f)*radius*2);
                if(Physics.Raycast(p,Vector3.down,out var hit,.2f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==support.collider&&hit.normal.y>.96f)
                {vertices[index]=hit.point+hit.normal*.003f;valid[index]=true;}
            }
            var triangles=new List<int>();
            for(int z=0;z<size-1;z++)for(int x=0;x<size-1;x++)
            {
                int a=z*size+x,b=a+1,c=a+size,d=c+1;
                if(valid[a]&&valid[b]&&valid[c])triangles.AddRange(new[]{a,c,b});
                if(valid[b]&&valid[c]&&valid[d])triangles.AddRange(new[]{b,c,d});
            }
            if(triangles.Count==0)return null;
            var mesh=new Mesh{name="Surface grime patch"};mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            var go=new GameObject("Cleanup surface",typeof(MeshFilter),typeof(MeshRenderer));
            // Vertices are in world space; retain an identity world transform under the scene root.
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=grime;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return new Zone{renderer=renderer,mesh=mesh};
        }

        IEnumerator CaptureInitial()
        {
            yield return null;
            Capture(true);
            RefreshZones(true);
            originals.Clear();
        }
        void ResetVisuals(){revision=-1;}
        void Update()
        {
            if(!prepared||!session.Initialized)return;
            if(revision!=session.Revision)RefreshZones(revision<0);
            foreach(var zone in zones)
            {
                if(zone.amount==zone.target)continue;
                zone.amount=Mathf.MoveTowards(zone.amount,zone.target,Time.unscaledDeltaTime*1.25f);
                Apply(zone,zone.amount);
            }
        }
        void RefreshZones(bool immediate)
        {
            ClearedZones=0;revision=session.Revision;
            foreach(var zone in zones)
            {
                int remaining=0;
                foreach(var item in zone.items)if(item&&(item.location==ItemLocation.Loose||item.location==ItemLocation.Hand))remaining++;
                zone.target=remaining/(float)Mathf.Max(1,zone.items.Count);
                if(remaining==0)ClearedZones++;
                if(immediate)zone.amount=zone.target;
                Apply(zone,zone.amount);
            }
        }
        void Apply(Zone zone,float amount)
        {
            zone.renderer.enabled=amount>.001f;
            properties.SetFloat("_Amount",amount);zone.renderer.SetPropertyBlock(properties);
        }
        public bool CaptureAfter()
        {
            if(!before||!before.IsCreated()||!comparisonCamera)return false;
            RefreshZones(true);return Capture(false);
        }
        bool Capture(bool initial)
        {
            var proxies=new List<GameObject>();var hidden=new List<Renderer>();var unbatched=new List<Renderer>();
            int originalMask=comparisonCamera.cullingMask;
            RenderTexture target=null;
            try
            {
                if(initial)
                {
                    int layer=LayerMask.NameToLayer("SortingItem");if(layer>=0)comparisonCamera.cullingMask&=~(1<<layer);
                    comparisonCamera.cullingMask|=1<<2;
                    var planes=GeometryUtility.CalculateFrustumPlanes(comparisonCamera);
                    foreach(var source in originals)
                    {
                        if(!GeometryUtility.TestPlanesAABB(planes,source.bounds))continue;
                        var go=new GameObject("Before-view item",typeof(MeshFilter),typeof(MeshRenderer));go.layer=2;
                        go.transform.SetPositionAndRotation(source.position,source.rotation);go.transform.localScale=source.scale;
                        go.GetComponent<MeshFilter>().sharedMesh=source.mesh;var renderer=go.GetComponent<MeshRenderer>();
                        renderer.sharedMaterials=source.materials;renderer.shadowCastingMode=source.shadows;renderer.receiveShadows=source.receiveShadows;
                        proxies.Add(go);
                    }
                    foreach(var zone in zones)Apply(zone,1);
                }
                else
                {
                    // ItemBatchRenderer submits instances only to the gameplay camera. Restore the
                    // real renderers just for this synchronous snapshot, including completed racks.
                    foreach(var item in session.items)if(item&&item.gameObject.activeInHierarchy)
                        foreach(var renderer in item.GetComponentsInChildren<Renderer>())
                            if(renderer.enabled&&renderer.forceRenderingOff){unbatched.Add(renderer);renderer.forceRenderingOff=false;}
                }
                // World labels are UI too; the comparison focuses on the workshop itself.
                foreach(var rack in session.racks)if(rack&&rack.label)
                {
                    var renderer=rack.label.GetComponent<Renderer>();if(renderer&&renderer.enabled){hidden.Add(renderer);renderer.enabled=false;}
                }
                target=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){name=initial?"Workshop before":"Workshop after"};target.Create();
                var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
                if(!RenderPipeline.SupportsRenderRequest(comparisonCamera,request))return false;
                RenderPipeline.SubmitRenderRequest(comparisonCamera,request);
                if(initial){Release(before);before=target;}else{Release(after);after=target;}
                target=null;return true;
            }
            catch(System.Exception exception){Debug.LogWarning("Workshop comparison unavailable: "+exception.Message,this);return false;}
            finally
            {
                comparisonCamera.cullingMask=originalMask;
                foreach(var go in proxies){go.SetActive(false);Destroy(go);}
                foreach(var renderer in hidden)if(renderer)renderer.enabled=true;
                foreach(var renderer in unbatched)if(renderer)renderer.forceRenderingOff=true;
                foreach(var zone in zones)Apply(zone,zone.amount);
                Release(target);
            }
        }
        static void Release(RenderTexture texture){if(texture){texture.Release();Destroy(texture);}}
        void OnDestroy()
        {
            if(session)session.VisualsReset-=ResetVisuals;
            foreach(var zone in zones){if(zone.renderer)Destroy(zone.renderer.gameObject);Destroy(zone.mesh);}
            if(comparisonCamera)Destroy(comparisonCamera.gameObject);
            if(grime)Destroy(grime);Release(before);Release(after);
        }
    }
}
