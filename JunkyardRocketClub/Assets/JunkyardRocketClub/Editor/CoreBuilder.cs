using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace JunkyardRocketClub.Editor
{
    public static class CoreBuilder
    {
        const string Root="Assets/JunkyardRocketClub";
        public const string ScenePath=Root+"/Scenes/CoreWorkshop.unity";
        [MenuItem("Junkyard Rocket Club/Create Core Workshop")]
        public static void Create()
        {
            Directory.CreateDirectory(Root+"/Scenes");Directory.CreateDirectory(Root+"/Data/Parts");
            AssetDatabase.Refresh();
            ImportFont();WorkshopFontBuilder.Bake();CreateMaterials();CreateParts();ConfigureXR();ConfigurePlayer();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Workshop Bootstrap").AddComponent<WorkshopBoot>().assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"/Data/WorkshopAssets.asset");
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();WorkshopAuthoring.Begin();Debug.Log("JRC workshop created. 24 part variants; XR and Android configured.");
        }
        static void ImportFont()
        {
            if(!AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"))
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
                UnityEditor.AssetPackage.Package.Import(Path.Combine(package.resolvedPath,"Package Resources/TMP Essential Resources.unitypackage"),false);
            }
        }
        static void CreateMaterials()
        {
            Directory.CreateDirectory(Root+"/Art/Materials");AssetDatabase.Refresh();
            var rounded=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Art/Models/RoundedBox.fbx");
            if(rounded)
            {
                string meshPath=Root+"/Art/Models/RoundedBoxMesh.asset";
                var source=rounded.GetComponentInChildren<MeshFilter>().sharedMesh;
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,meshPath);}
                EditorUtility.CopySerialized(source,mesh);mesh.name="RoundedBoxMesh";
                var vertices=source.vertices;var bounds=source.bounds;for(int i=0;i<vertices.Length;i++)vertices[i]=Vector3.Scale(vertices[i]-bounds.center,new Vector3(1/bounds.size.x,1/bounds.size.y,1/bounds.size.z));
                mesh.vertices=vertices;mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            }
            foreach(var item in new[]{("Cartoon","JunkyardRocketClub/Soft Cartoon"),("Unlit","Universal Render Pipeline/Unlit"),("Particles","Universal Render Pipeline/Particles/Unlit")})
            {
                string path=Root+"/Art/Materials/"+item.Item1+".mat";
                var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!saved)AssetDatabase.CreateAsset(new Material(Shader.Find(item.Item2)),path);else {saved.shader=Shader.Find(item.Item2);EditorUtility.SetDirty(saved);}
            }
            var fade=new Material(Shader.Find("Universal Render Pipeline/Unlit"));fade.SetFloat("_Surface",1);fade.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);fade.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);fade.SetFloat("_ZWrite",0);fade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");fade.SetOverrideTag("RenderType","Transparent");fade.renderQueue=4000;fade.color=new Color(0,0,0,0);
            var fadePath=Root+"/Art/Materials/Fade.mat";if(!AssetDatabase.LoadAssetAtPath<Material>(fadePath))AssetDatabase.CreateAsset(fade,fadePath);else UnityEngine.Object.DestroyImmediate(fade);
            string ghostPath=Root+"/Art/Materials/Ghost.mat";
            if(!AssetDatabase.LoadAssetAtPath<Material>(ghostPath)){var ghost=new Material(AssetDatabase.LoadAssetAtPath<Material>(fadePath));ghost.color=new Color(.16f,.9f,.73f,.28f);ghost.renderQueue=3000;AssetDatabase.CreateAsset(ghost,ghostPath);}
            var stickerPath=Root+"/Art/Materials/Stickers.mat";
            if(!AssetDatabase.LoadAssetAtPath<Material>(stickerPath)){var sticker=new Material(Shader.Find("Universal Render Pipeline/Unlit"));sticker.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Textures/ClubStickerAtlas.png");sticker.SetFloat("_AlphaClip",1);sticker.EnableKeyword("_ALPHATEST_ON");sticker.SetFloat("_Cutoff",.1f);AssetDatabase.CreateAsset(sticker,stickerPath);}
            foreach(var name in new[]{"Celebration","WaterMist"})
            {
                var path=Root+"/Art/Materials/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));AssetDatabase.CreateAsset(material,path);}
                material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
                if(name=="Celebration"){material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/ThirdParty/Kenney/particles/RecordSpark.png");material.SetFloat("_AlphaClip",0);material.DisableKeyword("_ALPHATEST_ON");}
                EditorUtility.SetDirty(material);
            }
        }
        static void Add(string id,string name,PartKind kind,string model,Color color,float mass,float capacity,float drag,float strength,float area=.009f,float nozzle=.00007f,float height=.36f,int price=0,int goal=0,Vector3? scale=null)
        {
            string path=Root+"/Data/Parts/"+id+".asset";
            var p=AssetDatabase.LoadAssetAtPath<RocketPartDefinition>(path);
            if(!p){p=ScriptableObject.CreateInstance<RocketPartDefinition>();AssetDatabase.CreateAsset(p,path);}
            p.id=id;p.title=name;p.kind=kind;p.model=model;p.color=color;p.mass=mass;p.capacity=capacity;p.drag=drag;p.strength=strength;p.finArea=area;p.nozzleArea=nozzle;p.height=height;EditorUtility.SetDirty(p);
            p.buildCost=new[]{22,30,5,8,12,8,12,5,25,40,45,60,9,12,20,6,12,10,20,10,16,6,12,10}[int.Parse(id.Substring(0,2))-1];p.price=price;p.unlockGoal=goal;p.starter=price==0;p.visualScale=scale??Vector3.one;
        }
        static void CreateParts()
        {
            Add("01_bottle_small","LIGHT BOTTLE",PartKind.Bottle,"BottleSmall",WorkshopArt.Teal,.048f,.5f,.48f,74f,height:.32f);
            Add("02_bottle_large","STURDY BOTTLE",PartKind.Bottle,"BottleLarge",new Color(.28f,.62f,.88f),.085f,1f,.66f,98f,height:.39f);
            Add("03_paper_nose","PAPER CUP",PartKind.Nose,"PaperNose",WorkshopArt.Cream,.012f,0,.76f,70f);
            Add("04_fin_small","SMALL FIN",PartKind.Fin,"FinSmall",WorkshopArt.Orange,.008f,0,.09f,65f,area:.01f);
            Add("05_fin_large","LARGE FIN",PartKind.Fin,"FinLarge",WorkshopArt.Purple,.018f,0,.16f,80f,area:.017f);
            Add("06_nozzle_small","SLIM NOZZLE",PartKind.Nozzle,"NozzleSmall",WorkshopArt.Purple,.009f,0,1f,80f,nozzle:.000035f);
            Add("07_nozzle_large","WIDE NOZZLE",PartKind.Nozzle,"NozzleLarge",WorkshopArt.Orange,.016f,0,1f,85f,nozzle:.000075f);
            Add("08_tape","SEAM TAPE",PartKind.Tape,"Tape",WorkshopArt.Cream,.012f,0,1f,12f);
            Add("09_bottle_slim","SLIM BOTTLE",PartKind.Bottle,"BottleSmall",WorkshopArt.Purple,.037f,.4f,.31f,68,height:.32f,price:45,goal:1,scale:new Vector3(.84f,1,.84f));
            Add("10_bottle_tall","TALL BOTTLE",PartKind.Bottle,"BottleLarge",WorkshopArt.Orange,.09f,1.2f,.58f,108,height:.45f,price:65,goal:2,scale:new Vector3(1,1.15f,1));
            Add("11_bottle_tough","TOUGH BOTTLE",PartKind.Bottle,"BottleLarge",WorkshopArt.Teal,.11f,.9f,.72f,148,height:.39f,price:95,goal:3);
            Add("12_bottle_racer","RACER BOTTLE",PartKind.Bottle,"BottleSmall",new Color(.93f,.45f,.56f),.055f,.8f,.24f,205,height:.4f,price:160,goal:5,scale:new Vector3(.92f,1.25f,.92f));
            Add("13_nose_round","ROUND NOSE",PartKind.Nose,"RoundNose",WorkshopArt.Teal,.023f,0,.66f,70,price:35,goal:1);
            Add("14_nose_point","POINTY NOSE",PartKind.Nose,"PaperNose",WorkshopArt.Orange,.018f,0,.52f,70,price:60,goal:2,scale:new Vector3(.8f,1.3f,.8f));
            Add("15_nose_racer","RACER NOSE",PartKind.Nose,"PaperNose",WorkshopArt.Purple,.028f,0,.38f,70,price:125,goal:4,scale:new Vector3(.8f,1.6f,.8f));
            Add("16_fin_card","CARD FIN",PartKind.Fin,"FinSmall",WorkshopArt.Cream,.005f,0,.075f,45,area:.009f,price:30,goal:1,scale:new Vector3(.95f,.9f,1));
            Add("17_fin_swept","SWEPT FIN",PartKind.Fin,"FinLarge",WorkshopArt.Teal,.011f,0,.095f,90,area:.015f,price:55,goal:2,scale:new Vector3(1,.85f,1));
            Add("18_fin_stub","STUB FIN",PartKind.Fin,"FinSmall",WorkshopArt.Purple,.009f,0,.05f,100,area:.007f,price:75,goal:3,scale:new Vector3(.75f,.7f,1.2f));
            Add("19_fin_racer","RACER FIN",PartKind.Fin,"FinSmall",new Color(.93f,.45f,.56f),.014f,0,.035f,170,area:.012f,price:135,goal:4,scale:new Vector3(1.1f,1.05f,.75f));
            Add("20_nozzle_mid","BALANCED NOZZLE",PartKind.Nozzle,"NozzleSmall",WorkshopArt.Teal,.011f,0,1,100,nozzle:.000052f,price:45,goal:1);
            Add("21_nozzle_jet","JET NOZZLE",PartKind.Nozzle,"NozzleLarge",WorkshopArt.Purple,.02f,0,1,145,nozzle:.00011f,price:105,goal:3,scale:new Vector3(1.15f,.9f,1.15f));
            Add("22_weight_light","SMALL BALANCE",PartKind.Weight,"Weight",WorkshopArt.Orange,.013f,0,1,80,area:.11f,price:35,goal:1);
            Add("23_weight_heavy","HEAVY BALANCE",PartKind.Weight,"Weight",WorkshopArt.Purple,.035f,0,1,100,area:.22f,price:65,goal:2,scale:new Vector3(1.25f,1.25f,1.25f));
            Add("24_tape_tough","TOUGH TAPE",PartKind.Tape,"Tape",WorkshopArt.Teal,.027f,0,1,32,price:100,goal:3);
        }
        [MenuItem("Junkyard Rocket Club/Configure OpenXR")]
        public static void ConfigureXR()
        {
            Directory.CreateDirectory("Assets/XR/Settings");AssetDatabase.Refresh();
            if(!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,out XRGeneralSettingsPerBuildTarget perTarget))
            {
                perTarget=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget,"Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey,perTarget,true);
            }
            if(!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if(!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var general=perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);general.InitManagerOnStart=true;
            var manager=perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            if(!XRPackageMetadataStore.AssignLoader(manager,"UnityEngine.XR.OpenXR.OpenXRLoader",BuildTargetGroup.Android))throw new Exception("Unable to assign Android OpenXR loader");
            var packageType=typeof(FeatureHelpers).Assembly.GetType("UnityEditor.XR.OpenXR.OpenXRPackageSettings");
            packageType.GetMethod("GetOrCreateInstance",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            settings.renderMode=OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.GetFeature<MetaQuestFeature>().enabled=true;
            settings.GetFeature<OculusTouchControllerProfile>().enabled=true;
            settings.GetFeature<MetaQuestTouchPlusControllerProfile>().enabled=true;
            var quest=settings.GetFeature<MetaQuestFeature>();
            var so=new SerializedObject(quest);var devices=so.FindProperty("targetDevices");
            if(devices!=null)for(int i=0;i<devices.arraySize;i++)
            {var item=devices.GetArrayElementAtIndex(i);var key=item.FindPropertyRelative("manifestName").stringValue;item.FindPropertyRelative("enabled").boolValue=key=="quest2"||key=="eureka"||key=="quest3s";}
            var symmetric=so.FindProperty("m_symmetricProjection");if(symmetric!=null)symmetric.boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);EditorUtility.SetDirty(general);EditorUtility.SetDirty(manager);EditorUtility.SetDirty(perTarget);AssetDatabase.SaveAssets();
        }
        static void ConfigurePlayer()
        {
            var target=NamedBuildTarget.Android;
            PlayerSettings.companyName="JunkyardRocketClub";PlayerSettings.productName="Junkyard Rocket Club";
            PlayerSettings.SetApplicationIdentifier(target,"club.junkyardrocket.workshop");PlayerSettings.bundleVersion="0.1.0";
            PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.IL2CPP);PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel32;PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.Vulkan});
            PlayerSettings.colorSpace=ColorSpace.Linear;PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.runInBackground=true;PlayerSettings.gpuSkinning=false;
            PlayerSettings.Android.blitType=AndroidBlitType.Never;
            foreach(var urp in new[]{GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset,AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset")}.Distinct())
            if(urp){urp.supportsHDR=false;urp.msaaSampleCount=4;urp.renderScale=1f;var renderSettings=new SerializedObject(urp);renderSettings.FindProperty("m_MainLightShadowsSupported").boolValue=false;renderSettings.ApplyModifiedPropertiesWithoutUndo();urp.supportsCameraDepthTexture=false;urp.supportsCameraOpaqueTexture=false;EditorUtility.SetDirty(urp);}
            var atlas=AssetImporter.GetAtPath(Root+"/Art/Textures/ClubStickerAtlas.png") as TextureImporter;
            if(atlas){atlas.maxTextureSize=1024;atlas.alphaIsTransparency=true;atlas.wrapMode=TextureWrapMode.Clamp;atlas.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Android",overridden=true,maxTextureSize=1024,format=TextureImporterFormat.ASTC_6x6});atlas.SaveAndReimport();}
            QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=4;
        }
        [MenuItem("Junkyard Rocket Club/Build Quest APK")]
        public static void BuildQuest()
        {
            ConfigureXR();ConfigurePlayer();Directory.CreateDirectory("Builds/Quest");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},target=BuildTarget.Android,locationPathName="Builds/Quest/JunkyardRocketClub-Core.apk",options=BuildOptions.None});
            File.WriteAllText("Builds/Quest/build-report.json",JsonUtility.ToJson(new BuildSummaryData{result=report.summary.result.ToString(),errors=report.summary.totalErrors,bytes=report.summary.totalSize},true));
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Quest APK build failed: "+report.summary.result);
        }
        [Serializable]class BuildSummaryData{public string result;public int errors;public ulong bytes;}
        public static string ValidateSimulation()
        {
            float Run(RocketSpec s){var f=new RocketFlight(s);for(int i=0;i<2500&&!f.finished;i++)f.Step(.01f);if(!f.finished)throw new Exception("Flight did not terminate");return f.peak;}
            var baseline=new RocketSpec{dryMass=.105f,capacityLitres=.5f,fill=.3f,pressure=60,drag=.75f,stability=.8f,strength=85,nozzleArea=.000075f,hasNozzle=true,finCount=3};
            float first=Run(baseline);if(first<10)throw new Exception("Baseline fails initial target: "+first);
            for(int i=0;i<20;i++)if(Mathf.Abs(Run(baseline)-first)>.001f)throw new Exception("Non-deterministic result");
            var weak=baseline;weak.pressure=1;if(Run(weak)>=first)throw new Exception("Pressure has no effect");
            var heavy=baseline;heavy.fill=.85f;if(Run(heavy)>=first)throw new Exception("High fill has no tradeoff");
            var noFin=baseline;noFin.stability=0;if(Run(noFin)>=first)throw new Exception("Instability has no effect");
            var burst=baseline;burst.pressure=150;if(new RocketFlight(burst).failure!="BOTTLE BURST")throw new Exception("Overpressure does not burst");
            var noNozzle=baseline;noNozzle.hasNozzle=false;if(!new RocketFlight(noNozzle).finished)throw new Exception("Nozzle validation failed");
            return "PASS: 20 repeated flights; pressure, fill, stability, burst and nozzle checks. Baseline "+first.ToString("F2")+" m";
        }
    }
}
