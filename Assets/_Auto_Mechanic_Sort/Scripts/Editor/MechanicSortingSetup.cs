using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using KinematicCharacterController;
using LabSorting.Player;
using LabSorting.Sorting;
using Object = UnityEngine.Object;

public static class MechanicSortingSetup
{
    const string ScenePath="Assets/_Auto_Mechanic_Sort/Scenes/Car Mechanic 1.unity";
    const string Generated="Assets/_Auto_Mechanic_Sort/Sorting/Generated";
    static Font font;
    static T Save<T>(T asset,string path) where T:Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(old){EditorUtility.CopySerialized(asset,old);Object.DestroyImmediate(asset);return old;}
        AssetDatabase.CreateAsset(asset,path);return asset;
    }
    static string Slug(string s)=>System.Text.RegularExpressions.Regex.Replace(s.Trim().ToLowerInvariant(),"[^a-z0-9]+","-").Trim('-');
    static Mesh MeasureGeometry(MeshRenderer source,string id,float maximum)
    {
        var mesh=Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
        var vertices=mesh.vertices;var matrix=source.localToWorldMatrix;
        var bounds=new Bounds(matrix.MultiplyPoint3x4(vertices[0]),Vector3.zero);
        for(int i=0;i<vertices.Length;i++){vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);bounds.Encapsulate(vertices[i]);}
        float scale=1f; // Preserve the imported FBX dimensions; gameplay must not normalize model sizes.
        var pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        for(int i=0;i<vertices.Length;i++)vertices[i]=(vertices[i]-pivot)*scale;
        mesh.vertices=vertices;
        var normals=mesh.normals;var normal=matrix.inverse.transpose;
        for(int i=0;i<normals.Length;i++)normals[i]=normal.MultiplyVector(normals[i]).normalized;
        mesh.normals=normals;mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.name=id;
        if(id.StartsWith("rack-"))MechanicSortingLayout.FaceOpenSideInward(mesh);
        return mesh;
    }
    static GameObject Model(string name,Mesh mesh,Material[] materials,Transform parent)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=materials;
        return go;
    }
    static List<float> Surfaces(Mesh mesh)
    {
        var areas=new Dictionary<int,float>();var v=mesh.vertices;var t=mesh.triangles;
        for(int i=0;i<t.Length;i+=3)
        {
            var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];var cross=Vector3.Cross(b-a,c-a);
            if(cross.normalized.y<.96f)continue;
            int key=Mathf.RoundToInt((a.y+b.y+c.y)/3*1000);
            areas.TryGetValue(key,out float area);areas[key]=area+cross.magnitude*.5f;
        }
        var levels=areas.Where(p=>p.Value>mesh.bounds.size.x*mesh.bounds.size.z*.12f).OrderBy(p=>p.Key).Select(p=>p.Key*.001f).ToList();
        var result=new List<float>();
        foreach(var y in levels)if(result.Count==0||y-result[result.Count-1]>.08f)result.Add(y);else result[result.Count-1]=y;
        return result;
    }
    [MenuItem("Auto Mechanic/Sorting/Build Workshop Gameplay")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before building.");
        var existing=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
        if(existing.IsValid()&&existing.isDirty)throw new InvalidOperationException("Save the workshop scene before building.");
        foreach(var folder in new[]{"Definitions","Prefabs","Materials"})Directory.CreateDirectory(Generated+"/"+folder);
        AssetDatabase.Refresh();
        var scene=existing.IsValid()?existing:EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Mechanic Sorting Gameplay");
        if(old)throw new InvalidOperationException("Gameplay already exists. Edit the generated scene instead of overwriting it.");
        Directory.CreateDirectory("Logs");File.Copy(ScenePath,"Logs/Car Mechanic 1.before-sorting.unity",true);
        foreach(var camera in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)))camera.gameObject.SetActive(false);
        var root=new GameObject("Mechanic Sorting Gameplay");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);root.SetActive(false);
        var collisionRoot=scene.GetRootGameObjects().First(g=>g.name=="Colliders");
        foreach(var r in collisionRoot.GetComponentsInChildren<MeshRenderer>())
        {
            r.enabled=false;
            if(!r.GetComponent<Collider>()){var collider=r.gameObject.AddComponent<BoxCollider>();var b=r.GetComponent<MeshFilter>().sharedMesh.bounds;collider.center=b.center;collider.size=Vector3.Max(b.size,Vector3.one*.08f);}
        }
        var floor=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>()).First(r=>r.name=="Floor");
        if(!floor.GetComponent<Collider>()){var col=floor.gameObject.AddComponent<MeshCollider>();col.sharedMesh=floor.GetComponent<MeshFilter>().sharedMesh;}
        var tags=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);var layers=tags.FindProperty("layers");
        if(LayerMask.NameToLayer("SortingItem")<0)for(int i=8;i<32;i++)if(string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)){layers.GetArrayElementAtIndex(i).stringValue="SortingItem";tags.ApplyModifiedProperties();break;}
        var player=new GameObject("Mechanic Player");player.transform.SetParent(root.transform);player.layer=2;player.transform.position=new Vector3(-11,.1f,-24);
        var capsule=player.AddComponent<CapsuleCollider>();capsule.height=1.7f;capsule.radius=.3f;capsule.center=new Vector3(0,.85f,0);
        var motor=player.AddComponent<KinematicCharacterMotor>();motor.SetCapsuleDimensions(.3f,1.7f,.85f);motor.MaxStepHeight=.3f;
        var character=player.AddComponent<LabCharacterMotor>();character.Motor=motor;character.MaxStableMoveSpeed=4;character.FramePerfectRotation=false;
        var yaw=new GameObject("LookYaw").transform;yaw.SetParent(player.transform,false);yaw.localPosition=new Vector3(0,1.6f,0);
        var cameraGo=new GameObject("Sorting Camera");cameraGo.tag="MainCamera";cameraGo.transform.SetParent(yaw,false);
        var view=cameraGo.AddComponent<Camera>();view.fieldOfView=65;view.nearClipPlane=.05f;view.farClipPlane=100;cameraGo.AddComponent<AudioListener>();
        var look=yaw.gameObject.AddComponent<LabLookRig>();var serialized=new SerializedObject(look);serialized.FindProperty("yawPivot").objectReferenceValue=yaw;serialized.FindProperty("cameraTarget").objectReferenceValue=view.transform;serialized.ApplyModifiedPropertiesWithoutUndo();look.SetYawPitch(new Vector2(0,12));
        var input=player.AddComponent<LabPlayerInput>();input.character=character;input.look=look;input.view=view;
        var hand=new GameObject("Held Item Socket").transform;hand.SetParent(view.transform,false);hand.localPosition=new Vector3(.42f,-.32f,.85f);
        var session=root.AddComponent<SortingSession>();session.player=input;session.hand=hand;session.saveName="auto-mechanic-sorting-v1.json";session.areaId="mechanic-workshop";session.layoutRevision=1;session.batchPlacement=true;
        var feedback=root.AddComponent<SortingFeedback>();feedback.session=session;
        root.AddComponent<LabSorting.UI.MatchingRackGuide>().session=session;
        var itemSource=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Auto_Mechanic_Sort/Art/Fbx/Items.fbx"));
        var rackSource=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Auto_Mechanic_Sort/Art/Fbx/Racks.fbx"));
        var rackModels=rackSource.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name.Trim());
        var racks=new List<SortRack>();var items=new List<SortItem>();
        var racksParent=new GameObject("Sorting Racks").transform;racksParent.SetParent(root.transform,false);
        var loose=new GameObject("Scattered Mechanic Items").transform;loose.SetParent(root.transform,false);
        var random=new System.Random(73129);float perimeter=0;int typeIndex=0;
        foreach(var source in itemSource.GetComponentsInChildren<MeshRenderer>().OrderBy(r=>r.name,StringComparer.Ordinal))
        {
            string id=Slug(source.name);var mesh=MeasureGeometry(source,id,.42f);
            var definition=ScriptableObject.CreateInstance<ItemDefinition>();definition.id="mechanic-"+id;definition.displayName=source.name.Trim().Replace('_',' ');definition.center=mesh.bounds.center;definition.size=mesh.bounds.size;definition.placementMaterial=PlacementMaterial.Metal;
            definition=Save(definition,Generated+"/Definitions/"+id+".asset");
            var itemGo=MechanicOriginalModels.CreateVisualRoot(definition.displayName,source,.42f,false,null);var box=itemGo.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=Vector3.Max(mesh.bounds.size,Vector3.one*.035f);
            var item=itemGo.AddComponent<SortItem>();item.definition=definition;item.originalScale=Vector3.one;item.hitbox=box;item.visual=itemGo.GetComponentInChildren<MeshRenderer>();item.outline=itemGo.AddComponent<MechanicOutline>();item.outline.enabled=false;
            var prefab=PrefabUtility.SaveAsPrefabAsset(itemGo,Generated+"/Prefabs/"+id+".prefab");Object.DestroyImmediate(itemGo);Object.DestroyImmediate(mesh);
            string rackName=source.name.Contains("Plate")?"no. Plate  Rack":source.name.Contains("Spoiler")?"Car Spoiler Rack":source.name.Contains("Wheel_0")||source.name=="Car_Rim"?"Tires Rack":"Rack";
            var rackModel=rackModels[rackName];var rackMesh=MeasureGeometry(rackModel,"rack-"+Slug(rackName),1.8f);
            var rackGo=MechanicOriginalModels.CreateVisualRoot("Rack - "+definition.displayName,rackModel,1.8f,true,racksParent);
            float pitch=rackMesh.bounds.size.x+.22f;perimeter+=pitch*.5f;
            Vector3 pos;float angle;
            if(perimeter<29){pos=new Vector3(-21.8f,.06f,-28+perimeter);angle=-90;}
            else if(perimeter<48){pos=new Vector3(-21.8f+perimeter-29,.06f,1);angle=0;}
            else if(perimeter<77){pos=new Vector3(-2.8f,.06f,1-(perimeter-48));angle=90;}
            else {pos=new Vector3(-2.8f-(perimeter-77),.06f,-28);angle=180;}
            perimeter+=pitch*.5f;
            if(perimeter>96)throw new InvalidOperationException("Rack layout exceeds workshop perimeter.");
            if(rackName.Contains("Plate"))pos.y=1.0f;
            rackGo.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,angle,0));
            var collider=rackGo.AddComponent<BoxCollider>();collider.center=rackMesh.bounds.center;collider.size=Vector3.Max(rackMesh.bounds.size,Vector3.one*.1f);
            var rack=rackGo.AddComponent<SortRack>();rack.id="rack-"+id;rack.acceptedDefinition=definition;rack.readablePlacement=true;rack.outlineMesh=null;
            var levels=Surfaces(rackMesh);var b=rackMesh.bounds;
            // Hook racks expose no broad horizontal shelf. Their visible hooks define the front-facing rows.
            if(levels.Count==0)levels.Add(b.size.y*.18f);
            var slots=new List<Transform>();
            foreach(float y in levels)
            {
                float next=levels.FirstOrDefault(h=>h>y+.08f);float clearance=next>y?next-y-.03f:b.max.y-y+.08f;
                if(definition.size.y>clearance&&levels.Count>1)continue;
                int columns=Mathf.Clamp(Mathf.FloorToInt((b.size.x-.1f)/(definition.size.x+.06f)),1,4);
                for(int c=0;c<columns;c++)
                {
                    var point=new GameObject("Slot "+slots.Count).transform;point.SetParent(rackGo.transform,false);
                    point.localPosition=new Vector3(columns==1?0:Mathf.Lerp(b.min.x+definition.size.x*.5f+.04f,b.max.x-definition.size.x*.5f-.04f,c/(float)(columns-1)),y+.006f,0);
                    slots.Add(point);
                }
            }
            if(slots.Count==0)throw new InvalidOperationException("No usable slots for "+id);
            rack.slots=slots.Take(6).ToArray();
            var label=new GameObject("Rack Label").AddComponent<TextMesh>();label.transform.SetParent(rackGo.transform,false);label.transform.localPosition=new Vector3(0,b.max.y+.16f,b.min.z-.02f);label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;label.fontSize=48;label.characterSize=.025f;label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;rack.label=label;rack.Initialize();
            racks.Add(rack);Object.DestroyImmediate(rackMesh);
            for(int copy=0;copy<rack.slots.Length;copy++)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);go.transform.SetParent(loose);var instance=go.GetComponent<SortItem>();instance.id=id+"-"+copy;
                bool placed=false;
                for(int attempt=0;attempt<1000;attempt++)
                {
                    var point=new Vector3(-19+(float)random.NextDouble()*14,.06f,-25+(float)random.NextDouble()*23);
                    if((point-player.transform.position).sqrMagnitude<2)continue;
                    if(items.Any(other=>(other.transform.position-point).sqrMagnitude<.4f))continue;
                    Physics.SyncTransforms();
                    if(Physics.CheckBox(point+Vector3.up*.4f,new Vector3(.28f,.32f,.28f),Quaternion.identity,~(1<<2),QueryTriggerInteraction.Ignore))continue;
                    go.transform.SetPositionAndRotation(point,Quaternion.Euler(0,(float)random.NextDouble()*360,0));placed=true;break;
                }
                if(!placed)throw new InvalidOperationException("No clear scatter position for "+instance.id);
                items.Add(instance);
            }
            typeIndex++;
        }
        Object.DestroyImmediate(itemSource);Object.DestroyImmediate(rackSource);
        session.items=items.ToArray();session.racks=racks.ToArray();
        BuildHUD(root.transform,session);
        root.SetActive(true);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/MechanicSorting-build.txt",$"Scene: {ScenePath}\nTypes: {typeIndex}\nItems: {items.Count}\nRack targets: {racks.Count}\nPerimeter used: {perimeter}\n");
        Test();
    }
    static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.anchoredPosition=position;r.sizeDelta=size;return r;
    }
    static Text Label(string name,Transform parent,Vector2 anchor,Vector2 pos,Vector2 size,string text,int fontSize=20)
    {
        var label=Rect(name,parent,anchor,pos,size).gameObject.AddComponent<Text>();label.font=font;label.fontSize=fontSize;label.alignment=TextAnchor.MiddleCenter;label.color=Color.white;label.raycastTarget=false;label.text=text;return label;
    }
    static Button Button(string name,Transform parent,Vector2 pos)
    {
        var rect=Rect(name,parent,new Vector2(1,0),pos,new Vector2(130,58));var image=rect.gameObject.AddComponent<Image>();image.color=new Color(.12f,.17f,.21f,.95f);var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;Label(name+" Label",rect,new Vector2(.5f,.5f),Vector2.zero,rect.sizeDelta,name,18);return button;
    }
    static void BuildHUD(Transform parent,SortingSession session)
    {
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go=new GameObject("Sorting HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));go.transform.SetParent(parent,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        var area=Rect("Look Area",go.transform,new Vector2(.65f,.5f),Vector2.zero,new Vector2(850,720));area.gameObject.AddComponent<Image>().color=Color.clear;var look=area.gameObject.AddComponent<LabTouchArea>();look.input=session.player;look.session=session;
        var hud=go.AddComponent<MechanicSortingHUD>();hud.session=session;
        hud.progress=Label("Progress",go.transform,new Vector2(.5f,1),new Vector2(0,-40),new Vector2(650,50),"",26);
        hud.status=Label("Status",go.transform,new Vector2(.5f,0),new Vector2(0,30),new Vector2(760,50),"");
        hud.inventory=Label("Inventory",go.transform,new Vector2(.5f,0),new Vector2(0,90),new Vector2(660,50),"");
        Label("Crosshair",go.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(25,25),"+",24);
        Label("Help",go.transform,new Vector2(0,1),new Vector2(180,-110),new Vector2(330,75),"WASD move / drag to look\nE pick / F place / Q drop / Tab cycle",16);
        hud.pick=Button("PICK",go.transform,new Vector2(-235,120));hud.place=Button("PLACE",go.transform,new Vector2(-85,120));hud.drop=Button("DROP",go.transform,new Vector2(-85,195));hud.cycle=Button("NEXT ITEM",go.transform,new Vector2(-235,195));hud.search=Button("SEARCH",go.transform,new Vector2(-235,270));hud.magnet=Button("MAGNET",go.transform,new Vector2(-85,270));
        var stick=Rect("Movement",go.transform,Vector2.zero,new Vector2(140,145),new Vector2(170,170));stick.gameObject.AddComponent<Image>().color=new Color(.12f,.17f,.21f,.7f);var touch=stick.gameObject.AddComponent<LabTouchArea>();touch.input=session.player;touch.movement=true;
        var knob=Rect("Knob",stick,new Vector2(.5f,.5f),Vector2.zero,new Vector2(55,55));knob.gameObject.AddComponent<Image>().color=new Color(1,.66f,.12f);knob.GetComponent<Image>().raycastTarget=false;touch.knob=knob;
        var events=new GameObject("Sorting EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(parent,false);events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }
    [MenuItem("Auto Mechanic/Sorting/Validate Workshop Gameplay")]
    public static void Polish()
    {
        
        var session=Object.FindFirstObjectByType<SortingSession>();
        var feedback=session.GetComponent<SortingFeedback>();
        const string audio="Assets/_Auto_Mechanic_Sort/Sorting/Audio/";
        feedback.pick=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Pick.wav");
        feedback.place=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Place.wav");
        feedback.drop=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Throw.wav");
        feedback.reject=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Reject.wav");
        feedback.metalPlace=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Materials/MetalTap.wav");
        feedback.glassPlace=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Materials/GlassTap.wav");
        feedback.plasticPlace=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Materials/PlasticTap.wav");
        feedback.rackChime=AssetDatabase.LoadAssetAtPath<AudioClip>(audio+"Materials/RackChime.wav");
        Material FeedbackMaterial(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));m.color=color;return Save(m,Generated+"/Materials/"+name+".mat");}
        var valid=FeedbackMaterial("Valid",Color.green);var invalid=FeedbackMaterial("Invalid",Color.red);var neutral=FeedbackMaterial("Neutral",Color.gray);
        foreach(var rack in session.racks){rack.valid=valid;rack.invalid=invalid;rack.neutral=neutral;rack.compatible=valid;EditorUtility.SetDirty(rack);}
        EditorUtility.SetDirty(feedback);AssetDatabase.SaveAssets();Test();
    }
    [MenuItem("Auto Mechanic/Sorting/Validate Workshop References")]
    public static void Test()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
        var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SortingSession>(true)).Single();
        if(session.items.Length==0||session.items.Select(i=>i.definition).Distinct().Count()!=43)throw new Exception("Incomplete model catalog.");
        if(session.items.Select(i=>i.id).Distinct().Count()!=session.items.Length)throw new Exception("Duplicate item IDs.");
        if(session.racks.Select(r=>r.id).Distinct().Count()!=session.racks.Length)throw new Exception("Duplicate rack IDs.");
        foreach(var item in session.items)if(!item.definition||!item.hitbox||!item.visual||!item.visual.sharedMaterial)throw new Exception("Missing item reference: "+item.name);
        foreach(var rack in session.racks)if(rack.slots.Length==0||rack.slots.Any(s=>!s))throw new Exception("Missing rack slot.");
        foreach(var group in session.items.GroupBy(i=>i.definition))
        {
            var matching=session.racks.Where(r=>r.acceptedDefinition==group.Key).ToArray();
            if(matching.Sum(r=>r.CapacityFor(group.Key))*session.rackBatchCount!=group.Count())throw new Exception("Capacity mismatch: "+group.Key.name);
        }
        File.WriteAllText("Logs/MechanicSorting-validation.txt",$"PASS: {session.items.Length} items, 43 definitions, {session.racks.Length} racks; unique IDs, model/material references, slots and capacities verified.");
        if(!EditorApplication.isPlaying){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
    }
}
