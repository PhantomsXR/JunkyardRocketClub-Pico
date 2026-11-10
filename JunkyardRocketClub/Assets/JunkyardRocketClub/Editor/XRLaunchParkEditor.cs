#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string ParkFolder="Assets/JunkyardRocketClub/Resources/XRLaunchPark";
        internal const string LaunchParkValidation="JRC.XR.LaunchParkValidation";
        static readonly string LaunchParkOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRStylizedLaunchPark"));
        static readonly (string role,Color color)[] ParkPalette={
            ("Meadow",new Color(.43f,.59f,.39f)),("MeadowLight",new Color(.60f,.71f,.47f)),("MeadowShade",new Color(.34f,.53f,.35f)),
            ("Mint",new Color(.32f,.56f,.46f)),("Forest",new Color(.20f,.40f,.35f)),("Butter",new Color(.85f,.76f,.38f)),
            ("Sand",new Color(.84f,.75f,.56f)),("Clay",new Color(.62f,.43f,.29f)),("Soil",new Color(.41f,.34f,.28f)),
            ("Stone",new Color(.70f,.74f,.66f)),("Bark",new Color(.43f,.29f,.20f)),("Cedar",new Color(.73f,.47f,.29f)),
            ("Cream",new Color(.94f,.88f,.73f)),("Teal",new Color(.13f,.40f,.40f)),("Coral",new Color(.94f,.39f,.22f)),
            ("Glass",new Color(.96f,.69f,.32f)),("Ink",new Color(.13f,.24f,.26f))};
        static Material ParkMaterial(string role,Color color,Shader shader=null)
        {
            string path=ParkFolder+"/Materials/"+role+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);shader=shader?shader:Shader.Find("Universal Render Pipeline/Lit");
            if(!material){material=new Material(shader){name="Launch Park · "+role};AssetDatabase.CreateAsset(material,path);}material.shader=shader;material.SetColor("_BaseColor",color);
            if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",role=="Teal"?.35f:.12f);if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",0);
            material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }
        static void PrepareParkAssets()
        {
            Directory.CreateDirectory(ParkFolder+"/Materials");AssetDatabase.Refresh();
            var aoImporter=AssetImporter.GetAtPath(ParkFolder+"/LaunchPark_AO.png") as TextureImporter;
            if(aoImporter){aoImporter.sRGBTexture=false;aoImporter.maxTextureSize=1024;aoImporter.mipmapEnabled=true;aoImporter.textureCompression=TextureImporterCompression.Compressed;aoImporter.SaveAndReimport();}
            var ao=AssetDatabase.LoadAssetAtPath<Texture2D>(ParkFolder+"/LaunchPark_AO.png");
            foreach(var item in ParkPalette){var material=ParkMaterial(item.role,item.color);material.SetTexture("_OcclusionMap",ao);material.SetFloat("_OcclusionStrength",.58f);material.EnableKeyword("_OCCLUSIONMAP");EditorUtility.SetDirty(material);}
            foreach(var name in new[]{"LaunchPark","Pond","WindProps","PadModule"})
            {
                var importer=AssetImporter.GetAtPath(ParkFolder+"/"+name+".fbx") as ModelImporter;if(!importer)throw new InvalidOperationException("Generate the Blender launch park before composition.");
                importer.importAnimation=false;importer.addCollider=false;importer.importCameras=false;importer.importLights=false;importer.isReadable=false;importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.SaveAndReimport();
            }
            var glass=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Glass.mat");glass.SetColor("_EmissionColor",new Color(1,.53f,.16f)*1.1f);glass.EnableKeyword("_EMISSION");EditorUtility.SetDirty(glass);
            ParkMaterial("WindCoral",new Color(.94f,.39f,.22f));ParkMaterial("WindCream",new Color(.94f,.88f,.73f));
            foreach(var name in new[]{"clubhouse-afternoon","pond-water-bed","forest-bird-phrase"})
            {
                var audio=AssetImporter.GetAtPath(ParkFolder+"/Audio/"+name+".wav") as AudioImporter;if(audio==null)continue;var settings=audio.defaultSampleSettings;settings.loadType=name=="clubhouse-afternoon"?AudioClipLoadType.Streaming:AudioClipLoadType.CompressedInMemory;settings.compressionFormat=AudioCompressionFormat.Vorbis;settings.quality=.65f;audio.defaultSampleSettings=settings;audio.forceToMono=name!="clubhouse-afternoon";audio.SaveAndReimport();
            }
            var mobileWater=AssetDatabase.LoadAssetAtPath<Material>("Assets/JunkyardRocketClub/Art/Materials/Lakeside/Lake.mat");
            if(!mobileWater)throw new InvalidOperationException("The existing mobile lake material is missing.");
            var water=ParkMaterial("Pond",Color.white,mobileWater.shader);water.CopyPropertiesFromMaterial(mobileWater);
            water.SetFloat("_TabletopMode",1);water.SetFloat("_TabletopWaveScale",.018f);
            // The mobile static rock SDF belongs to its 52m valley, not this tabletop.
            water.SetTexture("_ShoreField",Texture2D.whiteTexture);water.SetFloat("_DynamicContactActive",0);water.enableInstancing=true;EditorUtility.SetDirty(water);
            PrepareMeadowAssets();
            string path=ParkFolder+"/Materials/QuietSky.mat";var sky=AssetDatabase.LoadAssetAtPath<Material>(path);if(!sky){sky=new Material(Shader.Find("JRC/XR/Quiet Gradient Sky"));AssetDatabase.CreateAsset(sky,path);}sky.shader=Shader.Find("JRC/XR/Quiet Gradient Sky");sky.SetColor("_Top",new Color(.12f,.22f,.27f));sky.SetColor("_Horizon",new Color(.31f,.44f,.46f));sky.SetColor("_Bottom",new Color(.17f,.29f,.32f));EditorUtility.SetDirty(sky);AssetDatabase.SaveAssets();
        }
        static void ComposePark(XRAssemblySceneLayout layout)
        {
            var root=layout.diorama.Root;var pad=layout.diorama.LaunchPad;
            foreach(Transform child in root.Cast<Transform>().ToArray())if(child!=pad)UnityEngine.Object.DestroyImmediate(child.gameObject);
            root.name="Lakeside launch park · stylized miniature";
            foreach(var name in new[]{"LaunchPark","Pond"})
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(ParkFolder+"/"+name+".fbx");var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.name=name=="LaunchPark"?"Authored cartoon launch park":"Turquoise pond · shoreline shader";go.transform.SetParent(root,false);go.transform.localRotation=Quaternion.Euler(0,180,0);
                foreach(var node in go.GetComponentsInChildren<Transform>(true))node.gameObject.layer=2;
                foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>())
                {
                    string role=name=="Pond"?"Pond":renderer.name.Replace("Park · ","");var material=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/"+role+".mat");if(!material)throw new InvalidOperationException("Missing shared finish: "+role);
                    renderer.sharedMaterials=Enumerable.Repeat(material,renderer.sharedMaterials.Length).ToArray();renderer.receiveShadows=true;renderer.shadowCastingMode=name=="Pond"?ShadowCastingMode.Off:ShadowCastingMode.On;
                }
            }
            root.localPosition=new Vector3(-.04f,0,.48f);
            var arena=layout.GetComponent<XRSharedArenaLayout>();if(!arena)arena=layout.gameObject.AddComponent<XRSharedArenaLayout>();arena.landscapeCenter=root;arena.launchPads=new Transform[4];arena.workstations=new Transform[4];arena.workRadius=.30f;
            var positions=new[]{new Vector3(0,.081f,-.355f),new Vector3(.435f,.081f,0),new Vector3(0,.081f,.355f),new Vector3(-.435f,.081f,0)};
            foreach(var old in layout.playSpaceAnchor.Cast<Transform>().Where(t=>t.name=="Shared arena workstations").ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);
            var stations=new GameObject("Shared arena workstations").transform;stations.SetParent(layout.playSpaceAnchor,false);
            for(int i=0;i<4;i++)
            {
                var launch=i==0?pad:new GameObject("Fixed miniature launch reference · "+(i+1)).transform;launch.SetParent(root,false);launch.localPosition=positions[i];launch.localRotation=Quaternion.identity;launch.localScale=Vector3.one;arena.launchPads[i]=launch;
                if(i==0)arena.workstations[i]=layout.assemblyAnchor;
                else{var work=new GameObject("Player "+(i+1)+" · private assembly region").transform;work.SetParent(stations,false);var turn=Quaternion.Euler(0,-90*i,0);var local=root.localPosition+turn*(Vector3.back*.53f);local.y=layout.assemblyAnchor.localPosition.y;work.localPosition=local;work.localRotation=turn;arena.workstations[i]=work;}
            }
            ConfigureAdaptivePads(layout);ConfigureMeadow(layout);ConfigureVendorMeadow(layout);layout.assemblyDisplayScale=.65f;arena.previewPlayers=1;arena.SetParticipants(new[]{1});
            var windSource=AssetDatabase.LoadAssetAtPath<GameObject>(ParkFolder+"/WindProps.fbx");var wind=(GameObject)PrefabUtility.InstantiatePrefab(windSource);wind.transform.SetParent(root,false);wind.transform.localRotation=Quaternion.Euler(0,180,0);wind.name="Shared breeze · animated windsocks";
            foreach(var node in wind.GetComponentsInChildren<Transform>())node.gameObject.layer=2;
            foreach(var renderer in wind.GetComponentsInChildren<MeshRenderer>()){renderer.sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/WindCoral.mat"),AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/WindCream.mat")};renderer.shadowCastingMode=ShadowCastingMode.Off;}
            var atmosphere=layout.GetComponent<XRParkAtmosphere>();if(!atmosphere)atmosphere=layout.gameObject.AddComponent<XRParkAtmosphere>();atmosphere.musicClip=AssetDatabase.LoadAssetAtPath<AudioClip>(ParkFolder+"/Audio/clubhouse-afternoon.wav");atmosphere.waterClip=AssetDatabase.LoadAssetAtPath<AudioClip>(ParkFolder+"/Audio/pond-water-bed.wav");atmosphere.birdClip=AssetDatabase.LoadAssetAtPath<AudioClip>(ParkFolder+"/Audio/forest-bird-phrase.wav");atmosphere.windSocks=wind.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("WindSock_")).ToArray();
            arena.ApplyDimensions();
            // Preserve the palm-placed anchor, real-scale assembly and existing UI reach envelope.
            layout.backdropMaterial=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/QuietSky.mat");layout.backdropColor=new Color(.17f,.29f,.32f);layout.authoredRoom=null;
            foreach(var node in layout.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Baked PBR · Fixture"||t.name=="Fixture"||t.name=="Refined oak worktable"||t.name=="Crafted workshop room").ToArray())if(node)UnityEngine.Object.DestroyImmediate(node.gameObject);
        }
        [MenuItem("Junkyard Rocket Club/XR 场景/搭建卡通湖畔发射公园（不构建）")]
        public static void BuildLaunchPark()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before composing the authored scene.");
            if(EditorSceneManager.GetActiveScene().path!=AssemblyScene)OpenAssemblyScene();PrepareParkAssets();
            var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
            try{var authored=prefab.GetComponent<XRAssemblySceneLayout>();ComposePark(authored);RecordGeneratedReferences(authored);PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();ComposePark(boot.xrAssemblyLayout);boot.xrAssemblyLayout.ApplyLighting();
            if(boot.xrAssemblyLayout.fillLight){boot.xrAssemblyLayout.fillLight.color=new Color(.80f,.92f,1);boot.xrAssemblyLayout.fillLight.intensity=1.2f;boot.xrAssemblyLayout.fillLight.shadows=LightShadows.None;}
            if(boot.tabletopRigInstance&&boot.tabletopRigInstance.Camera){boot.tabletopRigInstance.Camera.clearFlags=CameraClearFlags.Skybox;boot.tabletopRigInstance.Camera.backgroundColor=boot.xrAssemblyLayout.backdropColor;}
            RecordGeneratedReferences(boot.xrAssemblyLayout);EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);AssetDatabase.SaveAssets();
            Directory.CreateDirectory(LaunchParkOutput);EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlaying&&boot){CaptureParkView(boot.xrAssemblyLayout,"01-authored-park",false);CaptureParkView(boot.xrAssemblyLayout,"02-park-detail",true);}};FrameAssembly();
        }
        static void CaptureParkView(XRAssemblySceneLayout layout,string name,bool close)
        {
            var root=layout.diorama.Root;var go=new GameObject("Temporary park review camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.01f;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=close?34:46;camera.clearFlags=CameraClearFlags.Skybox;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var point=root.TransformPoint(new Vector3(0,.055f,0));var frame=layout.playSpaceAnchor.rotation;var arena=layout.GetComponent<XRSharedArenaLayout>();float framing=arena?arena.LandscapeScale/.64f:1;var delta=frame*(close?new Vector3(.22f,.40f,-.46f):new Vector3(.30f,.56f,-.73f))*framing;camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
            var texture=new RenderTexture(1800,1300,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=texture;
            try{layout.GetComponent<XRMeadowField>()?.RefreshPreview();foreach(var points in root.GetComponentsInChildren<MicahW.PointGrass.PointGrassRenderer>())if(points.isActiveAndEnabled)points.SendMessage("LateUpdate");camera.Render();RenderTexture.active=texture;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();Directory.CreateDirectory(LaunchParkOutput);File.WriteAllBytes(Path.Combine(LaunchParkOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
        static void VerifyLaunchPark(WorkshopSession s,Action<bool,string> check)
        {
            var layout=s.Tabletop.Layout;var root=layout.diorama.Root;var renderers=root.GetComponentsInChildren<MeshRenderer>();
            check(root.name.StartsWith("Lakeside launch park")&&root.Find("Meadow · vendor trees and bushes")&&layout.GetComponent<XRMeadowField>().pointGrass,"The authored cartoon park contains the vendor meadow vegetation and one shared pond");
            check(!root.GetComponentsInChildren<Collider>(true).Any()&&!root.GetComponentsInChildren<Rigidbody>(true).Any(),"Decorative park geometry introduces no colliders or rigidbodies that could block native hands");
            check(renderers.All(r=>r.gameObject.layer==2&&r.sharedMaterials.All(m=>m)),"Every decorative mesh is on Ignore Raycast and has an assigned shared material");
            int tris=root.GetComponentsInChildren<MeshFilter>().Sum(m=>Enumerable.Range(0,m.sharedMesh.subMeshCount).Sum(i=>(int)m.sharedMesh.GetIndexCount(i))/3);check(tris<200000,"Authored vegetation including all LOD meshes and fallback remains below 200,000 stored triangles: "+tris);
            check(renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count()<=32,"The park uses at most 32 shared material finishes");
            check(Vector3.Distance(s.Tabletop.Board.position,layout.diorama.LaunchPad.position)<.001f&&Vector3.Distance(layout.diorama.LaunchPad.localPosition,new Vector3(0,.081f,-.355f))<.001f,"Production flight coordinates use the authored launch pad's exact position");
            check(layout.playSpaceAnchor&&root.IsChildOf(layout.playSpaceAnchor)&&layout.assemblyAnchor.IsChildOf(layout.playSpaceAnchor),"The entire scene still follows one palm-placed content anchor");
            check(!layout.authoredRoom&&!layout.GetComponentsInChildren<Transform>().Any(t=>t.name=="Refined oak worktable"||t.name=="Crafted workshop room"),"Tabletop remains the play mode without a virtual table or room mesh");
            check(s.rig.view.clearFlags==CameraClearFlags.Skybox&&RenderSettings.skybox==layout.backdropMaterial,"The XR scene uses its authored quiet gradient backdrop");
            foreach(var name in new[]{"JRC/XR/Stylized Pond","JRC/XR/Quiet Gradient Sky","JRC/XR/Soft Atmosphere Particle"}){var shader=Shader.Find(name);check(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Scene shader compiles and is supported: "+name);}
            CaptureParkView(layout,"03-live-park",false);CaptureParkView(layout,"04-live-park-detail",true);
        }
        static void ValidateLaunchPark(string id)
        {ValidateSpatialControls(id);SessionState.SetBool(LaunchParkValidation,true);}
    }
}
#endif
