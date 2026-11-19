#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]
    public static class XRObserverSetup
    {
        public const string Scene="Assets/JunkyardRocketClub/Scenes/PhoneMRObserver.unity";
        public const string AndroidProfile="Assets/Settings/Build Profiles/Phone MR Observer Android.asset";
        public const string IOSProfile="Assets/Settings/Build Profiles/Phone MR Observer iOS.asset";
        public const string NativePath="Assets/JunkyardRocketClub/Plugins/QuestCard/Android/arm64-v8a/libmrutilitykitshared.so";
        public const string Folder="Assets/JunkyardRocketClub/Resources/XRShared";
        const string LoaderSnapshot="Assets/Settings/Build Profiles/Headset XR Loaders.json";
        static double next;
        [Serializable]sealed class LoaderState {public string[] loaders,iosLoaders;}
        public static bool IsPhoneActive=>BuildProfile.GetActiveBuildProfile() is BuildProfile p&&p.scriptingDefines.Contains("JRC_SPECTATOR");
        static XRObserverSetup(){EditorApplication.update+=Observe;EditorApplication.delayCall+=InstallNativeGate;}
        public static bool IncludeNative(string path)=>!XRRokidSetup.IsRokidActive&&!IsPhoneActive;
        public static void InstallNativeGate(){if(AssetImporter.GetAtPath(NativePath) is PluginImporter plugin)plugin.SetIncludeInBuildDelegate(IncludeNative);}
        static XRManagerSettings Manager(BuildTargetGroup group)
        {
            if(!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,out XRGeneralSettingsPerBuildTarget perTarget))return null;
            if(!perTarget.HasSettingsForBuildTarget(group))perTarget.CreateDefaultSettingsForBuildTarget(group);
            if(!perTarget.HasManagerSettingsForBuildTarget(group))perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var general=perTarget.SettingsForBuildTarget(group);general.InitManagerOnStart=true;EditorUtility.SetDirty(general);
            return perTarget.ManagerSettingsForBuildTarget(group);
        }
        static void SetLoaders(XRManagerSettings manager,BuildTargetGroup group,string[] types)
        {
            if(!manager)return;
            foreach(var loader in manager.activeLoaders.ToArray())if(!types.Contains(loader.GetType().FullName))XRPackageMetadataStore.RemoveLoader(manager,loader.GetType().FullName,group);
            foreach(var type in types)if(!manager.activeLoaders.Any(l=>l.GetType().FullName==type)&&!XRPackageMetadataStore.AssignLoader(manager,type,group))throw new InvalidOperationException("Cannot assign "+type);
            EditorUtility.SetDirty(manager);AssetDatabase.SaveAssetIfDirty(manager);
        }
        public static void ApplyProfile()
        {
            var android=Manager(BuildTargetGroup.Android);if(!android)return;
            if(IsPhoneActive)
            {
                if(!File.Exists(LoaderSnapshot))File.WriteAllText(LoaderSnapshot,JsonUtility.ToJson(new LoaderState{loaders=android.activeLoaders.Select(l=>l.GetType().FullName).ToArray(),iosLoaders=Manager(BuildTargetGroup.iOS).activeLoaders.Select(l=>l.GetType().FullName).ToArray()},true));
                SetLoaders(android,BuildTargetGroup.Android,new[]{"UnityEngine.XR.ARCore.ARCoreLoader"});
                if(EditorUserBuildSettings.activeBuildTarget==BuildTarget.iOS)SetLoaders(Manager(BuildTargetGroup.iOS),BuildTargetGroup.iOS,new[]{"UnityEngine.XR.ARKit.ARKitLoader"});
            }
            else if(XRBuildProfiles.IsHeadset)SetLoaders(android,BuildTargetGroup.Android,new[]{"UnityEngine.XR.OpenXR.OpenXRLoader"});
            else if(File.Exists(LoaderSnapshot)){var prior=JsonUtility.FromJson<LoaderState>(File.ReadAllText(LoaderSnapshot));SetLoaders(android,BuildTargetGroup.Android,prior.loaders);if(prior.iosLoaders!=null)SetLoaders(Manager(BuildTargetGroup.iOS),BuildTargetGroup.iOS,prior.iosLoaders);}
            InstallNativeGate();
        }
        static void Observe()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;
            var manager=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android)?.Manager;
            bool phoneLoader=manager&&manager.activeLoaders.Any(l=>l.GetType().FullName=="UnityEngine.XR.ARCore.ARCoreLoader");
            bool iosPending=IsPhoneActive&&EditorUserBuildSettings.activeBuildTarget==BuildTarget.iOS&&!Manager(BuildTargetGroup.iOS).activeLoaders.Any(l=>l.GetType().Name=="ARKitLoader");
            if(phoneLoader!=IsPhoneActive||iosPending)ApplyProfile();
            InstallNativeGate();
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Shared card and phone observer/Prepare assets (no build)")]
        public static void Prepare()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first");
            var card=PrepareCardAssets();
            card.landscape=PrepareLandscape();EditorUtility.SetDirty(card);
            PreparePhoneScene();Profile(AndroidProfile,"Assets/Settings/Build Profiles/Android™.asset");Profile(IOSProfile,"Assets/Settings/Build Profiles/iOS.asset");
            ConfigureNative();UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);XRQuestPassthroughSetup.Ensure();AssetDatabase.SaveAssets();
        }
        // Card-only preparation is also used by isolated validation. It does not
        // recreate scenes, touch build profiles, or overwrite image identities.
        public static XRWorkshopCard PrepareCardAssets()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            string libPath=Folder+"/WorkshopCardImages.asset";
            var images=AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(libPath);
            if(!images){images=ScriptableObject.CreateInstance<XRReferenceImageLibrary>();AssetDatabase.CreateAsset(images,libPath);}
            void Image(string file,string name,float defaultWidth)
            {
                string path="Assets/JunkyardRocketClub/Art/SharedCard/"+file;
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                if(!importer)throw new InvalidOperationException("Missing reference image: "+path);
                importer.isReadable=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;importer.mipmapEnabled=false;importer.npotScale=TextureImporterNPOTScale.None;importer.SaveAndReimport();
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);int index=-1;
                var textureGuid=new Guid(AssetDatabase.AssetPathToGUID(path));
                for(int i=0;i<images.count;i++)if(images[i].name==name||images[i].textureGuid==textureGuid){index=i;break;}
                if(index<0){index=images.count;images.Add();}
                float width=images[index].specifySize&&images[index].size.x>0?images[index].size.x:defaultWidth;
                images.SetTexture(index,texture,false);images.SetName(index,name);images.SetSpecifySize(index,true);
                importer.GetSourceTextureWidthAndHeight(out int sourceWidth,out int sourceHeight);
                images.SetSize(index,new Vector2(width,width*sourceHeight/sourceWidth));
            }
            Image("WorkshopCard.png",XRWorkshopCard.ReferenceId,.24f);
            Image("WorkshopCard2.png",XRWorkshopCard.PreferredImageName,.15f);
            var card=AssetDatabase.LoadAssetAtPath<XRWorkshopCard>(Folder+"/WorkshopCard.asset");
            if(!card){card=ScriptableObject.CreateInstance<XRWorkshopCard>();AssetDatabase.CreateAsset(card,Folder+"/WorkshopCard.asset");}
            card.images=images;EditorUtility.SetDirty(card);AssetDatabase.SaveAssetIfDirty(card);
            RestoreRokidCardData(images);return card;
        }
        public static void RestoreRokidCardData(XRReferenceImageLibrary images=null)
        {
            images??=AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(Folder+"/WorkshopCardImages.asset");if(!images)return;
            // AR Foundation clears provider data after a player build. Keep the
            // original serialized Rokid library usable for Editor checks as well.
            var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Rokid.UXR.Editor.RokidImage")).First(t=>t!=null);
            var bytes=(byte[])type.GetMethod("BuildDb",BindingFlags.Static|BindingFlags.Public,null,new[]{typeof(XRReferenceImageLibrary)},null).Invoke(null,new object[]{images});
            images.SetDataForKey("com.rokid.openxr.arfoundation",bytes);EditorUtility.SetDirty(images);AssetDatabase.SaveAssetIfDirty(images);
        }
        static GameObject PrepareLandscape()
        {
            const string stage="Assets/JunkyardRocketClub/Prefabs/Tabletop/XRAssemblyStage.prefab";
            var root=PrefabUtility.LoadPrefabContents(stage);
            try
            {
                var source=root.GetComponentInChildren<XRTabletopDiorama>(true).Root;
                var copy=UnityEngine.Object.Instantiate(source.gameObject);copy.name="Meadow observer landscape";copy.transform.SetParent(null);copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);copy.transform.localScale=Vector3.one;
                try
                {
                    foreach(var c in copy.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
                    foreach(var c in copy.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(c);
                    foreach(var c in copy.GetComponentsInChildren<MonoBehaviour>(true))if(c&&c.GetType().Namespace=="JunkyardRocketClub"&&c is not XRMeadowField)UnityEngine.Object.DestroyImmediate(c);
                    var field=root.GetComponentInChildren<XRMeadowField>(true);
                    if(field&&!copy.GetComponentInChildren<XRMeadowField>(true))
                    {
                        var meadow=copy.AddComponent<XRMeadowField>();meadow.style=field.style;meadow.grassMaterial=field.grassMaterial;meadow.edgeMaterial=field.edgeMaterial;meadow.pointMaterial=field.pointMaterial;
                        Transform Map(Transform original)=>original&&original.IsChildOf(source)?copy.transform.Find(AnimationUtility.CalculateTransformPath(original,source)):null;
                        T Component<T>(T original)where T:Component=>original?Map(original.transform)?.GetComponent<T>():null;
                        meadow.grassRenderer=Component(field.grassRenderer);meadow.edgeRenderer=Component(field.edgeRenderer);meadow.pointGrass=Component(field.pointGrass);meadow.fluffyCover=Component(field.fluffyCover);meadow.ghibliFoliage=field.ghibliFoliage?.Select(Component).ToArray();
                    }
                    return PrefabUtility.SaveAsPrefabAsset(copy,Folder+"/ObserverLandscape.prefab");
                }
                finally{UnityEngine.Object.DestroyImmediate(copy);}
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        static void PreparePhoneScene()
        {
            var prior=UnityEngine.SceneManagement.SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                new GameObject("AR Session",typeof(ARSession),typeof(ARInputManager));var originGo=new GameObject("Phone XR Origin");var origin=originGo.AddComponent<XROrigin>();var offset=new GameObject("Camera offset");offset.transform.SetParent(originGo.transform,false);origin.CameraFloorOffsetObject=offset;
                var cameraGo=new GameObject("AR Camera");cameraGo.tag="MainCamera";cameraGo.transform.SetParent(offset.transform,false);var camera=cameraGo.AddComponent<Camera>();camera.nearClipPlane=.03f;camera.farClipPlane=50;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;origin.Camera=camera;
                cameraGo.AddComponent<AudioListener>();cameraGo.AddComponent<ARCameraManager>();cameraGo.AddComponent<ARCameraBackground>();
                XRObserver.ARFoundation.Editor.ObserverARViewerTemplate.ConfigureCameraPose(cameraGo.AddComponent<TrackedPoseDriver>());
                var app=new GameObject("Readonly phone observer").AddComponent<XRPhoneObserver>();app.origin=origin;app.assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>("Assets/JunkyardRocketClub/Data/WorkshopAssets.asset");
                const string panelPath=Folder+"/ObserverPanel.asset";if(!AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath))AssetDatabase.CopyAsset("Assets/JunkyardRocketClub/UI/PhonePanelSettings.asset",panelPath);app.panel=AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);app.panel.referenceResolution=new Vector2Int(960,540);
                app.pipeline=PreparePipeline(app.assets.phonePipeline);
                var light=new GameObject("Meadow daylight").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.08f;light.color=new Color(1,.95f,.85f);light.transform.rotation=Quaternion.Euler(48,-32,0);light.shadows=LightShadows.Soft;
                RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.53f,.59f,.62f);RenderSettings.ambientEquatorColor=new Color(.42f,.45f,.44f);RenderSettings.ambientGroundColor=new Color(.27f,.25f,.22f);RenderSettings.fog=false;
                EditorSceneManager.SaveScene(scene,Scene);
            }
            finally{UnityEngine.SceneManagement.SceneManager.SetActiveScene(prior);EditorSceneManager.CloseScene(scene,true);}
        }
        static UniversalRenderPipelineAsset PreparePipeline(UniversalRenderPipelineAsset source)
        {
            const string path=Folder+"/ObserverPipeline.asset";var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if(pipeline){EnsureObserverARCommands(pipeline);return pipeline;}
            pipeline=UnityEngine.Object.Instantiate(source);pipeline.name="Phone AR observer pipeline";AssetDatabase.CreateAsset(pipeline,path);
            var data=UnityEngine.Object.Instantiate((ScriptableRendererData)new SerializedObject(source).FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue);data.name="Phone AR observer renderer";AssetDatabase.CreateAsset(data,Folder+"/ObserverRenderer.asset");
            var background=ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();background.name="AR camera background";AssetDatabase.AddObjectToAsset(background,data);data.rendererFeatures.Add(background);data.SetDirty();
            var serialized=new SerializedObject(pipeline);serialized.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue=data;serialized.ApplyModifiedPropertiesWithoutUndo();EnsureObserverARCommands(pipeline);return pipeline;
        }
        static void EnsureObserverARCommands(UniversalRenderPipelineAsset pipeline)
        {
            var data=(ScriptableRendererData)new SerializedObject(pipeline).FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue;
            if(data.rendererFeatures.Any(feature=>feature is ARCommandBufferSupportRendererFeature))return;
            // ARCore Vulkan imports camera buffers through this session render pass.
            var commands=ScriptableObject.CreateInstance<ARCommandBufferSupportRendererFeature>();commands.name="AR session command buffers";
            AssetDatabase.AddObjectToAsset(commands,data);data.rendererFeatures.Insert(0,commands);data.SetDirty();EditorUtility.SetDirty(data);
        }
        static void Profile(string path,string template)
        {
            if(!AssetDatabase.LoadAssetAtPath<BuildProfile>(path)&&!AssetDatabase.CopyAsset(template,path))throw new InvalidOperationException("Missing installed profile "+template);
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(path);profile.overrideGlobalScenes=true;profile.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};profile.scriptingDefines=new[]{"JRC_SPECTATOR"};var s=new SerializedObject(profile);s.FindProperty("m_HasScriptingDefines").boolValue=true;s.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(profile);
        }
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Shared card and phone observer/Validate provider configuration (no build)")]
        public static void ValidateConfiguration()
        {
            var checks=new System.Collections.Generic.List<string>();
            void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);checks.Add(text);}
            var manager=Manager(BuildTargetGroup.Android);var loaders=manager.activeLoaders.Select(l=>l.GetType().FullName).ToArray();var features=XRRokidSetup.Capture();var ios=Manager(BuildTargetGroup.iOS);var iosLoaders=ios.activeLoaders.Select(l=>l.GetType().FullName).ToArray();
            try
            {
                SetLoaders(manager,BuildTargetGroup.Android,new[]{"UnityEngine.XR.ARCore.ARCoreLoader"});
                Check(manager.activeLoaders.Count==1&&manager.activeLoaders[0].GetType().Name=="ARCoreLoader","Android phone uses ARCore alone");
                SetLoaders(Manager(BuildTargetGroup.iOS),BuildTargetGroup.iOS,new[]{"UnityEngine.XR.ARKit.ARKitLoader"});
                Check(Manager(BuildTargetGroup.iOS).activeLoaders.Single().GetType().Name=="ARKitLoader","iOS phone uses ARKit alone");
                SetLoaders(manager,BuildTargetGroup.Android,loaders);
                Check(manager.activeLoaders.Select(l=>l.GetType().FullName).SequenceEqual(loaders),"The original headset OpenXR loader selection restores exactly");
                XRRokidSetup.ApplyRokid();var settings=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                Check(settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Any(f=>f&&f.enabled&&f.GetType().Name=="RokidARFoundationFeature")&&!settings.GetFeature<XRQuestCardFeature>().enabled,"Rokid enables its image provider and excludes Quest QR hooks");
                XRRokidSetup.RestoreQuest();var feature=settings.GetFeature<XRQuestCardFeature>();feature.enabled=true;
                Check(feature&&!settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Any(f=>f&&f.enabled&&f.GetType().Name=="RokidFeature"),"Quest QR tracking runs with the existing Quest OpenXR feature set");
                var plugin=(PluginImporter)AssetImporter.GetAtPath(NativePath);
                Check(!plugin.GetCompatibleWithAnyPlatform()&&!plugin.GetCompatibleWithEditor()&&plugin.GetCompatibleWithPlatform(BuildTarget.Android)&&plugin.GetPlatformData(BuildTarget.Android,"CPU")=="ARM64","Official Quest native library is Android ARM64 only, never Editor/iOS");
                Check(XRObserver.Discovery.ObserverDiscovery.ServiceType!=Multiplayer.HeightLanDiscovery.ServiceType,"Spectator discovery cannot change the existing player room listing");
                File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSharedObserver/provider-configuration.json")),JsonUtility.ToJson(new ConfigurationReport{passed=true,checks=checks.ToArray()},true));
            }
            finally{SetLoaders(manager,BuildTargetGroup.Android,loaders);SetLoaders(ios,BuildTargetGroup.iOS,iosLoaders);XRRokidSetup.Restore(features);}
        }
        [Serializable]sealed class ConfigurationReport{public bool passed;public string[] checks;}
        static void ConfigureNative()
        {
            var p=(PluginImporter)AssetImporter.GetAtPath(NativePath);p.SetCompatibleWithAnyPlatform(false);p.SetCompatibleWithEditor(false);p.SetCompatibleWithPlatform(BuildTarget.Android,true);p.SetPlatformData(BuildTarget.Android,"CPU","ARM64");p.SaveAndReimport();InstallNativeGate();
        }
    }
    public sealed class XRObserverBuildGuard:IPreprocessBuildWithReport
#if UNITY_ANDROID
        ,UnityEditor.Android.IPostGenerateGradleAndroidProject
#endif
    {
        public int callbackOrder=>160;
        public void OnPreprocessBuild(BuildReport report)
        {
            XRObserverSetup.ApplyProfile();if(!XRObserverSetup.IsPhoneActive)return;
            if(!report.summary.platformGroup.Equals(BuildTargetGroup.Android)&&report.summary.platform!=BuildTarget.iOS)throw new BuildFailedException("Phone observer requires Android ARCore or iOS ARKit");
            if(report.summary.platform==BuildTarget.iOS)PlayerSettings.iOS.cameraUsageDescription="用于识别桌面定位卡并观看同一空间中的火箭游戏。";
        }
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if(XRRokidSetup.IsRokidActive||XRObserverSetup.IsPhoneActive)return;
            string file=Path.Combine(path,"src/main/AndroidManifest.xml");var doc=new XmlDocument();doc.Load(file);const string ns="http://schemas.android.com/apk/res/android";
            if(doc.SelectNodes("/manifest/uses-permission").Cast<XmlElement>().Any(e=>e.GetAttribute("name",ns)=="com.oculus.permission.USE_SCENE"))return;
            var permission=doc.CreateElement("uses-permission");permission.SetAttribute("name",ns,"com.oculus.permission.USE_SCENE");doc.DocumentElement.AppendChild(permission);doc.Save(file);
        }
    }
}
#endif
