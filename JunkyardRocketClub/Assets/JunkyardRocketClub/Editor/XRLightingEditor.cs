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
        static readonly string LightingOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLighting"));
        static XRAssemblySceneLayout contactPreviewLayout;
        [InitializeOnLoadMethod]
        static void InstallContactPreview()
        {
            EditorApplication.delayCall+=ApplySceneContactPreview;
            EditorSceneManager.sceneOpened+=(_,__)=>{contactPreviewLayout=null;EditorApplication.delayCall+=ApplySceneContactPreview;};
            EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode)EditorApplication.delayCall+=ApplySceneContactPreview;};
            SceneView.duringSceneGui+=_=>ApplySceneContactPreview();
        }
        static void ApplySceneContactPreview()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)return;
            if(!contactPreviewLayout)contactPreviewLayout=UnityEngine.Object.FindObjectsByType<XRAssemblySceneLayout>(FindObjectsSortMode.None).FirstOrDefault(l=>l.gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            var layout=contactPreviewLayout;if(!layout||!layout.lighting||!layout.diorama||!layout.diorama.Root)return;var profile=layout.lighting;
            var strength=profile.contactShade?new Vector4(profile.contactStrength,profile.canopyShade,0,0):Vector4.zero;
            if(Shader.GetGlobalTexture("_JRCContactShade")!=profile.contactShade||Shader.GetGlobalMatrix("_JRCContactW2L")!=layout.diorama.Root.worldToLocalMatrix||Shader.GetGlobalVector("_JRCContactStrength")!=strength)profile.ApplyContactFrame(layout);
        }
        static void CaptureLightingReview(XRAssemblySceneLayout layout,string prefix)
        {
            Directory.CreateDirectory(LightingOutput);
            var go=new GameObject("Temporary lighting review camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.fieldOfView=48;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            void Picture(string name,Vector3 point,Vector3 offset)
            {
                var delta=layout.playSpaceAnchor.rotation*offset;camera.transform.SetPositionAndRotation(point+delta,Quaternion.LookRotation(-delta));
                var target=new RenderTexture(1500,1100,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=target;
                try{layout.GetComponent<XRMeadowField>()?.RefreshPreview();foreach(var grass in layout.GetComponentsInChildren<MicahW.PointGrass.PointGrassRenderer>())if(grass.isActiveAndEnabled)grass.SendMessage("LateUpdate");camera.Render();RenderTexture.active=target;var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(LightingOutput,prefix+"-"+name+".png"),pixels.EncodeToPNG());UnityEngine.Object.DestroyImmediate(pixels);}
                finally{camera.targetTexture=null;RenderTexture.active=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);}
            }
            try
            {
                var park=layout.diorama.Root.TransformPoint(new Vector3(0,.08f,0));Picture("overview",Vector3.Lerp(park,layout.assemblyAnchor.position,.35f),new Vector3(.70f,.90f,-1.35f));
                Picture("park",park,new Vector3(.40f,.62f,-.83f));Picture("assembly",layout.assemblyAnchor.position+Vector3.up*.16f,new Vector3(.30f,.25f,-.50f));
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        static void InspectLighting()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play mode before capturing authored lighting.");
            var layout=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>().xrAssemblyLayout;
            CaptureLightingReview(layout,"before");
            var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            File.WriteAllText(Path.Combine(LightingOutput,"before.txt"),"Pipeline: "+GraphicsSettings.currentRenderPipeline+"\nAmbient: "+RenderSettings.ambientSkyColor+" / "+RenderSettings.ambientEquatorColor+" / "+RenderSettings.ambientGroundColor+"\n"+string.Join("\n",lights.Select(l=>l.name+" "+l.type+" intensity="+l.intensity+" shadows="+l.shadows+" color="+l.color)));
        }
        const string LightingFolder="Assets/JunkyardRocketClub/Resources/XRLaunchPark/Lighting";
        static UniversalRenderPipelineAsset PrepareTabletopPipeline()
        {
            string path=LightingFolder+"/TabletopPipeline.asset";
            if(!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path))AssetDatabase.CopyAsset("Assets/Settings/Mobile_RPAsset.asset",path);
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);var data=new SerializedObject(pipeline);
            void Flag(string id,bool value)=>data.FindProperty(id).boolValue=value;
            void Number(string id,int value)=>data.FindProperty(id).intValue=value;
            void Scalar(string id,float value)=>data.FindProperty(id).floatValue=value;
            Flag("m_MainLightShadowsSupported",true);Flag("m_SoftShadowsSupported",true);Flag("m_AdditionalLightShadowsSupported",false);Flag("m_ReflectionProbeBoxProjection",false);
            Number("m_MainLightShadowmapResolution",1024);Number("m_ShadowCascadeCount",1);Number("m_SoftShadowQuality",1);Number("m_AdditionalLightsPerObjectLimit",1);Number("m_MSAA",4);
            Scalar("m_ShadowDistance",4);Scalar("m_ShadowDepthBias",.1f);Scalar("m_ShadowNormalBias",.1f);Scalar("m_RenderScale",1);data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pipeline);
            // Register the XR asset as an available quality tier so player shader
            // stripping retains its shadow variants; existing mobile/PC tiers and
            // platform defaults keep their original pipeline references.
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);var tiers=settings.FindProperty("m_QualitySettings");int index=-1;
            for(int i=0;i<tiers.arraySize;i++)if(tiers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue=="XR Tabletop")index=i;
            if(index<0){index=tiers.arraySize;tiers.InsertArrayElementAtIndex(index);}
            var tier=tiers.GetArrayElementAtIndex(index);tier.FindPropertyRelative("name").stringValue="XR Tabletop";tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue=pipeline;tier.FindPropertyRelative("excludedTargetPlatforms").ClearArray();tier.FindPropertyRelative("realtimeReflectionProbes").boolValue=false;tier.FindPropertyRelative("pixelLightCount").intValue=2;tier.FindPropertyRelative("lodBias").floatValue=1.5f;
            settings.ApplyModifiedPropertiesWithoutUndo();QualitySettings.SetQualityLevel(index,true);return pipeline;
        }
        static (ReflectionProbe assembly,ReflectionProbe park) AuthoredLightingProbes(XRAssemblySceneLayout layout,XRTabletopLightingProfile profile)
        {
            var group=layout.playSpaceAnchor.Find("Authored lighting · baked reflections");if(!group){group=new GameObject("Authored lighting · baked reflections").transform;group.SetParent(layout.playSpaceAnchor,false);}
            ReflectionProbe Probe(string name){var child=group.Find(name);if(child)return child.GetComponent<ReflectionProbe>();var go=new GameObject(name);go.transform.SetParent(group,false);return go.AddComponent<ReflectionProbe>();}
            var assembly=Probe("Assembly reflection");var park=Probe("Park reflection");XRTabletopLightingProfile.PlaceProbes(layout,assembly,park);assembly.transform.SetParent(group,true);park.transform.SetParent(group,true);
            XRTabletopLightingProfile.ConfigureProbe(assembly,profile.assemblyReflection,profile.assemblyIntensity,20);XRTabletopLightingProfile.ConfigureProbe(park,profile.parkReflection,profile.parkIntensity,10);
            layout.lightingPreview=group.gameObject;layout.previewReflection=assembly;return(assembly,park);
        }
        static void ApplyContactContrast(XRTabletopLightingProfile profile)
        {
            var style=AssetDatabase.LoadAssetAtPath<XRMeadowStyle>(VegetationFolder+"/MeadowStyle.asset");
            foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{ParkFolder+"/Materials",VegetationFolder}))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));if(!material)continue;
                if(material.HasProperty("_ReceiveShadows")){material.SetFloat("_ReceiveShadows",1);material.DisableKeyword("_RECEIVE_SHADOWS_OFF");}
                if(material.shader.name=="JRC/XR/Fluffy Groundcover")material.SetFloat("_ShadowFactor",profile.grassShadowInfluence);
                if(material.shader.name=="Universal Render Pipeline/Lit"&&material.HasProperty("_OcclusionMap")&&material.GetTexture("_OcclusionMap"))material.SetFloat("_OcclusionStrength",profile.propOcclusion);
                if(style&&material.shader.name=="Shader Graphs/Leaves")
                {
                    var shade=Color.Lerp(style.foliageMid,style.foliageShade,profile.treeBaseShade);
                    if(material.HasProperty("_Bottom_Color"))material.SetColor("_Bottom_Color",shade);
                    if(material.HasProperty("_Color")){shade.a=material.GetColor("_Color").a;material.SetColor("_Color",shade);}
                }
                EditorUtility.SetDirty(material);
            }
        }
        [MenuItem("Junkyard Rocket Club/XR Hologram/Relight tabletop and bake reflections (no build)")]
        public static void RelightTabletop()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play mode before baking tabletop reflections.");
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();if(!boot||boot.gameObject.scene.path!=AssemblyScene)throw new InvalidOperationException("Open the authored XR assembly scene first.");
            Directory.CreateDirectory(LightingFolder);Directory.CreateDirectory(LightingOutput);AssetDatabase.Refresh();
            string path=LightingFolder+"/MeadowDaylight.asset";var profile=AssetDatabase.LoadAssetAtPath<XRTabletopLightingProfile>(path);if(!profile){profile=ScriptableObject.CreateInstance<XRTabletopLightingProfile>();AssetDatabase.CreateAsset(profile,path);}profile.pipeline=PrepareTabletopPipeline();
            ApplyContactContrast(profile);var layout=boot.xrAssemblyLayout;BakeTabletopContactShade(layout,profile);layout.lighting=profile;profile.Apply(layout);
            if(boot.environmentInstance)foreach(var light in boot.environmentInstance.GetComponentsInChildren<Light>(true))if(light!=layout.keyLight&&light!=layout.fillLight)light.enabled=false;
            if(layout.previewReflection&&!layout.lightingPreview)UnityEngine.Object.DestroyImmediate(layout.previewReflection.gameObject);
            var probes=AuthoredLightingProbes(layout,profile);
            bool preview=layout.editPreview&&layout.editPreview.activeSelf;bool rig=boot.tabletopRigInstance&&boot.tabletopRigInstance.gameObject.activeSelf;
            var cards=new GameObject("Temporary reflection softboxes · bake only");var white=new Material(Shader.Find("Universal Render Pipeline/Unlit"));var blue=new Material(white);
            var reflectionFlags=new System.Collections.Generic.Dictionary<GameObject,StaticEditorFlags>();
            white.SetColor("_BaseColor",new Color(1.65f,1.58f,1.40f));blue.SetColor("_BaseColor",new Color(.48f,.65f,.80f));
            void Card(string name,Vector3 offset,Vector2 size,Material material)
            {var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.transform.SetParent(cards.transform,false);go.layer=30;go.transform.position=probes.assembly.transform.position+offset;go.transform.rotation=Quaternion.LookRotation(offset.normalized);go.transform.localScale=new Vector3(size.x,size.y,1);go.GetComponent<Renderer>().sharedMaterial=material;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());}
            Card("Broad warm key",new Vector3(-1.5f,1.8f,-1.5f),new Vector2(1.35f,2.4f),white);Card("Soft cool strip",new Vector3(1.7f,.8f,.6f),new Vector2(1.0f,2.7f),blue);
            Cubemap Bake(ReflectionProbe probe,string name)
            {
                string destination=LightingFolder+"/"+name+".exr";probe.mode=ReflectionProbeMode.Baked;probe.hdr=true;probe.resolution=128;probe.nearClipPlane=.015f;probe.farClipPlane=8;probe.cullingMask=~((1<<5)|(1<<6)|(1<<31));probe.clearFlags=ReflectionProbeClearFlags.Skybox;
                if(!Lightmapping.BakeReflectionProbe(probe,destination))throw new InvalidOperationException("Reflection bake failed: "+name);
                AssetDatabase.ImportAsset(destination,ImportAssetOptions.ForceSynchronousImport);var importer=AssetImporter.GetAtPath(destination) as TextureImporter;
                if(importer){importer.textureShape=TextureImporterShape.TextureCube;importer.mipmapEnabled=true;importer.isReadable=false;importer.sRGBTexture=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=128;importer.SaveAndReimport();}
                var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(destination);if(!cube)throw new InvalidOperationException("Missing baked cubemap: "+destination);return cube;
            }
            try
            {
                if(layout.editPreview)layout.editPreview.SetActive(false);if(boot.tabletopRigInstance)boot.tabletopRigInstance.gameObject.SetActive(false);
                // Baked probes omit the movable tabletop by default. Mark capture
                // geometry only for this offline bake, including the softboxes.
                foreach(var renderer in layout.GetComponentsInChildren<Renderer>(true).Concat(cards.GetComponentsInChildren<Renderer>()))
                    if(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.gameObject.layer!=5&&renderer.gameObject.layer!=6&&renderer.gameObject.layer!=31&&!reflectionFlags.ContainsKey(renderer.gameObject))
                    {var original=GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);reflectionFlags.Add(renderer.gameObject,original);GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,original|StaticEditorFlags.ReflectionProbeStatic);}
                profile.assemblyReflection=Bake(probes.assembly,"AssemblyReflection");profile.parkReflection=Bake(probes.park,"ParkReflection");
            }
            finally{foreach(var pair in reflectionFlags)if(pair.Key)GameObjectUtility.SetStaticEditorFlags(pair.Key,pair.Value);if(layout.editPreview)layout.editPreview.SetActive(preview);if(boot.tabletopRigInstance)boot.tabletopRigInstance.gameObject.SetActive(rig);UnityEngine.Object.DestroyImmediate(cards);UnityEngine.Object.DestroyImmediate(white);UnityEngine.Object.DestroyImmediate(blue);}
            profile.Apply(layout);AuthoredLightingProbes(layout,profile);EditorUtility.SetDirty(profile);EditorUtility.SetDirty(layout);
            var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
            try{var authored=prefab.GetComponent<XRAssemblySceneLayout>();authored.lighting=profile;PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
            AuthoredLightingProbes(layout,profile);PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
            foreach(var renderer in layout.GetComponentsInChildren<Renderer>(true))if(renderer.receiveShadows&&PrefabUtility.IsPartOfPrefabInstance(renderer))PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            foreach(var light in boot.environmentInstance.GetComponentsInChildren<Light>(true))if(PrefabUtility.IsPartOfPrefabInstance(light))PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);AssetDatabase.SaveAssets();CaptureLightingReview(layout,"after");
            File.WriteAllText(Path.Combine(LightingOutput,"bake.json"),"{\"reflectionResolution\":128,\"runtimeCaptures\":0,\"shadowCastingLights\":1,\"shadowDistance\":4,\"shadowMapResolution\":1024,\"buildRun\":false}");
        }
    }
}
#endif
