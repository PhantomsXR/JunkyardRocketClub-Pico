#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        public const string AssemblyScene="Assets/JunkyardRocketClub/Scenes/XRAssemblyWorkshop.unity";
        const string StagePrefab="Assets/JunkyardRocketClub/Prefabs/Tabletop/XRAssemblyStage.prefab";
        const string StageAssets="Assets/JunkyardRocketClub/Art/XRAssemblyStageAssets.asset";

        [MenuItem("Junkyard Rocket Club/XR Hologram/Open authored assembly scene (no build)")]
        public static void OpenAssemblyScene()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before opening the assembly scene.");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(AssemblyScene))CreateAssemblyScene();
            else EditorSceneManager.OpenScene(AssemblyScene);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);
            FrameAssembly();
        }

        static void CreateAssemblyScene()
        {
            var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>("Assets/JunkyardRocketClub/Data/WorkshopAssets.asset");
            var hands=AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if(!assets||!hands)throw new InvalidOperationException("Prepare the native hands and artwork before creating this scene.");
            PrepareArtwork();WorkshopAssets.Active=assets;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var boot=new GameObject("01 · Single player gameplay").AddComponent<WorkshopBoot>();
            boot.assets=assets;boot.heightProgression=true;boot.xrTabletop=true;boot.tabletopRigPrefab=hands;
            boot.tabletopAvatarPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopAvatar.prefab");
            boot.tabletopKeyboardPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.6.1/Spatial Keyboard/Prefabs/XRI Spatial Keyboard.prefab");
            var simulation=new GameObject("04 · Production simulation and room").transform;
            boot.environmentInstance=(GameObject)PrefabUtility.InstantiatePrefab(assets.environmentPrefab);boot.environmentInstance.transform.SetParent(simulation,false);
            boot.benchInstance=(GameObject)PrefabUtility.InstantiatePrefab(assets.benchPrefab);boot.benchInstance.transform.SetParent(simulation,false);
            // Keep the original flight colliders and business objects. Only the room is displayed at full scale.
            foreach(var r in simulation.GetComponentsInChildren<Renderer>(true))
                if(!r.GetComponentsInParent<Transform>(true).Any(t=>t.name=="OpenClubhouse"))r.enabled=false;
            var stage=new GameObject("XR Assembly Stage");var layout=stage.AddComponent<XRAssemblySceneLayout>();
            var wood=Resources.Load<Material>("XRAssembly/TableWoodPBR");
            var metal=WorkshopArt.Material(new Color(.18f,.24f,.27f));
            WorkshopArt.Shape("Oak work surface · 128 × 120 cm",PrimitiveType.Cube,stage.transform,new Vector3(0,1.01f,.45f),new Vector3(1.28f,.065f,1.20f),wood,true);
            // Four inset legs leave the viewer's near edge and both hand workspaces unobstructed.
            foreach(float x in new[]{-.50f,.50f})foreach(float z in new[]{.04f,.92f})
                WorkshopArt.Shape("Inset metal table leg",PrimitiveType.Cube,stage.transform,new Vector3(x,.50f,z),new Vector3(.055f,.96f,.055f),metal);
            XRAssemblyArt.Model("Fixture",stage.transform,new Vector3(.16f,1.047f,.24f));
            layout.materialAnchor=SceneAnchor(stage.transform,"Desktop material pickup anchor",new Vector3(-.29f,1.047f,.14f));
            layout.assemblyAnchor=SceneAnchor(stage.transform,"Assembly reference anchor",new Vector3(.16f,1.105f,.24f));
            layout.diorama=stage.AddComponent<XRTabletopDiorama>();layout.diorama.Setup(stage.transform,boot.environmentInstance.transform);
            PersistStageResources(stage);
            var prefab=PrefabUtility.SaveAsPrefabAssetAndConnect(stage,StagePrefab,InteractionMode.AutomatedAction);
            if(!prefab)throw new InvalidOperationException("Could not save the authored stage prefab.");
            stage.name="02 · Tabletop assembly and miniature world";boot.xrAssemblyLayout=layout;
            var origin=(GameObject)PrefabUtility.InstantiatePrefab(hands);origin.name="03 · Native XRI Hands Origin";origin.transform.position=new Vector3(0,0,-.35f);
            boot.tabletopRigInstance=origin.GetComponent<Unity.XR.CoreUtils.XROrigin>();
            var camera=origin.GetComponentInChildren<Camera>(true);camera.transform.localRotation=Quaternion.Euler(20,0,0);
            var lighting=new GameObject("05 · Lakeside lighting").transform;
            var sun=new GameObject("Warm afternoon key").AddComponent<Light>();sun.transform.SetParent(lighting,false);sun.type=LightType.Directional;sun.intensity=1.18f;sun.color=new Color(1,.91f,.73f);sun.transform.rotation=Quaternion.Euler(48,-28,0);sun.shadows=LightShadows.Soft;sun.shadowNormalBias=.005f;sun.shadowBias=.003f;boot.tabletopKeyLight=sun;
            RenderSettings.sun=sun;RenderSettings.skybox=assets.skyMaterial;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.48f,.65f,.78f);RenderSettings.ambientEquatorColor=new Color(.52f,.59f,.57f);RenderSettings.ambientGroundColor=new Color(.25f,.28f,.22f);
            EditorSceneManager.SaveScene(scene,AssemblyScene);AssetDatabase.SaveAssets();
            CaptureAuthoredScene();
        }

        static Transform SceneAnchor(Transform parent,string name,Vector3 at)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=at;return t;}

        static void CreateEditPreview(XRAssemblySceneLayout layout,WorkshopAssets assets)
        {
            var preview=new GameObject("Edit preview · replaced by live catalogue and blueprint");preview.transform.SetParent(layout.transform,false);layout.editPreview=preview;
            var art=preview.AddComponent<XRAssemblyArt>();
            var dark=art.Finish(new Color(.022f,.10f,.10f),true);var cyan=art.Finish(new Color(.06f,.86f,.91f),true);
            var projection=new Material(Resources.Load<Shader>("Projection"));projection.SetColor("_BaseColor",new Color(.1f,.85f,.95f,.4f));
            var candidates=assets.parts.Where(p=>p.kind==PartKind.Bottle).Take(3).ToArray();
            for(int i=0;i<candidates.Length;i++)
            {
                var def=candidates[i];var card=SceneAnchor(preview.transform,"Preview · "+def.title,layout.materialAnchor.position+new Vector3((i-1)*.135f,.112f,0));card.localRotation=Quaternion.Euler(20,0,0);
                var frame=new Vector3[5]{new Vector3(-.0595f,-.010f,0),new Vector3(-.0595f,.180f,0),new Vector3(.0595f,.180f,0),new Vector3(.0595f,-.010f,0),new Vector3(-.0595f,-.010f,0)};
                var line=WorkshopArt.Line("Open holographic card perimeter",card,frame,Color.cyan,.0017f);line.sharedMaterial=cyan;
                art.Panel("Stable card information",card,new Vector3(0,.025f,-.001f),new Vector3(.110f,.079f,.007f),.010f,dark);
                XRAssemblyArt.Label(card,def.title,new Vector3(0,.049f,-.008f),new Vector2(.105f,.027f),.014f,Color.white);
                XRAssemblyArt.Label(card,XRMaterialCard.Parameters(def),new Vector3(0,.023f,-.008f),new Vector2(.105f,.024f),.0115f,Color.white);
                XRAssemblyArt.Label(card,def.starter?"基础材料":"材料预览",new Vector3(0,-.002f,-.008f),new Vector2(.106f,.020f),.011f,Color.cyan);
                var sample=WorkshopArt.PartVisual(def,card);var bounds=WorkshopArt.VisibleModelBounds(sample);sample.transform.localScale*=.075f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);bounds=WorkshopArt.VisibleModelBounds(sample);sample.transform.position+=card.TransformPoint(new Vector3(0,.108f,-.027f))-bounds.center;
                foreach(var r in sample.GetComponentsInChildren<Renderer>())r.sharedMaterial=projection;
            }
            var bottle=assets.parts.First(p=>p.kind==PartKind.Bottle&&p.starter);var rocket=WorkshopArt.PartVisual(bottle,preview.transform);rocket.name="Blueprint scale preview";
            var b=WorkshopArt.VisibleModelBounds(rocket);rocket.transform.localScale*=.245f/b.size.y;b=WorkshopArt.VisibleModelBounds(rocket);rocket.transform.position+=layout.assemblyAnchor.position-new Vector3(b.center.x,b.min.y,b.center.z);
            // Geometry/materials are saved separately; this helper owns no runtime behaviour in the prefab.
            UnityEngine.Object.DestroyImmediate(art);
        }

        static void PersistStageResources(GameObject stage)
        {
            var container=AssetDatabase.LoadAssetAtPath<Material>(StageAssets);
            if(!container){container=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Authored stage resources"};AssetDatabase.CreateAsset(container,StageAssets);}
            int n=AssetDatabase.LoadAllAssetsAtPath(StageAssets).Length;
            void Keep(UnityEngine.Object obj){if(!obj||EditorUtility.IsPersistent(obj))return;obj.name=obj.name+" · "+n++;AssetDatabase.AddObjectToAsset(obj,container);}
            foreach(var filter in stage.GetComponentsInChildren<MeshFilter>(true))if(!filter.GetComponent<TMP_Text>())Keep(filter.sharedMesh);
            foreach(var renderer in stage.GetComponentsInChildren<Renderer>(true))foreach(var mat in renderer.sharedMaterials)Keep(mat);
            AssetDatabase.SaveAssets();
        }

        static void FrameAssembly()
        {
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();if(!layout)return;Selection.activeGameObject=layout.gameObject;
            var view=SceneView.lastActiveSceneView;if(view){view.in2DMode=false;view.LookAt(new Vector3(0,1.14f,.45f),Quaternion.Euler(32,-20,0),1.35f,false,true);view.Repaint();}
        }

        [MenuItem("Junkyard Rocket Club/XR Hologram/Capture authored scene (no build)")]
        static void CaptureAuthoredScene()
        {
            var go=new GameObject("Temporary authored scene capture");var camera=go.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(.70f,1.90f,-1.05f),Quaternion.LookRotation(new Vector3(-.70f,-.90f,1.52f)));camera.fieldOfView=48;camera.clearFlags=CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
            var target=new RenderTexture(1800,1300,24){antiAliasing=4};camera.allowMSAA=true;var previous=RenderTexture.active;
            var origin=UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();var devices=origin?origin.GetComponentsInChildren<Renderer>(true):Array.Empty<Renderer>();var hidden=devices.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in devices)r.forceRenderingOff=true;
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();Directory.CreateDirectory(Output);File.WriteAllBytes(Path.Combine(Output,"04-authored-scene.png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{for(int i=0;i<devices.Length;i++)if(devices[i])devices[i].forceRenderingOff=hidden[i];RenderTexture.active=previous;camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
