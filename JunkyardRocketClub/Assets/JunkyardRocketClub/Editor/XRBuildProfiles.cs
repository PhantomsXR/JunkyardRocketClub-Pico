#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    // Profile macros/scenes are local to the profile. Unity XR loaders and renderer
    // settings are shared, so switching must also synchronize and restore them.
    [InitializeOnLoad]
    public static class XRBuildProfiles
    {
        public enum Role { Unmanaged,Quest,ObserverAndroid=3,ObserverIOS,Pico }
        public const string QuestProfile="Assets/Settings/Build Profiles/XR Tabletop Quest.asset";
        const string SharedStatePath="Library/JRCObserverSharedSettings.json";
        static readonly string[] RoleSymbols={"JRC_XR","JRC_QUEST","JRC_ROKID","JRC_SPECTATOR","JRC_PICO"};
        static bool pending=true,applying;
        public static Role Current=>Identify(BuildProfile.GetActiveBuildProfile());
        public static bool IsHeadset=>Current is Role.Quest or Role.Pico;
        public static bool IsObserver(Role role)=>role==Role.ObserverAndroid||role==Role.ObserverIOS;
        static XRBuildProfiles()
        {
            BuildProfile.activeProfileChanged+=(_,__)=>pending=true;
            EditorUserBuildSettings.activeBuildTargetChanged+=()=>pending=true;
            EditorApplication.update+=Update;
            EditorApplication.quitting+=RestoreSharedSettings;
        }
        static void Update()
        {
            if(!pending||applying||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)return;
            pending=false;
            try{ApplyCurrent();}catch(Exception error){Debug.LogError("Build profile synchronization failed: "+error.Message);}
        }
        public static Role Identify(BuildProfile profile)
        {
            if(!profile)return Role.Unmanaged;
            string path=AssetDatabase.GetAssetPath(profile);
            if(path==QuestProfile)return Role.Quest;
            if(path==XRPicoSetup.ProfilePath)return Role.Pico;
            if(path==XRObserverSetup.AndroidProfile)return Role.ObserverAndroid;
            if(path==XRObserverSetup.IOSProfile)return Role.ObserverIOS;
            return Role.Unmanaged;
        }
        public static string PathFor(Role role)=>role switch {
            Role.Quest=>QuestProfile,Role.Pico=>XRPicoSetup.ProfilePath,
            Role.ObserverAndroid=>XRObserverSetup.AndroidProfile,Role.ObserverIOS=>XRObserverSetup.IOSProfile,
            _=>throw new ArgumentOutOfRangeException(nameof(role))};
        public static string[] Symbols(Role role)=>role switch {
            Role.Quest=>new[]{"JRC_XR","JRC_QUEST"},
            Role.Pico=>new[]{"JRC_XR","JRC_PICO"},
            Role.ObserverAndroid or Role.ObserverIOS=>new[]{"JRC_SPECTATOR"},_=>Array.Empty<string>()};
        public static string SceneFor(Role role)=>IsObserver(role)?XRObserverSetup.Scene:XRHologramEditor.AssemblyScene;
        public static bool AllowsScene(Role role,string path)=>IsObserver(role)?path==XRObserverSetup.Scene:path==XRHologramEditor.AssemblyScene||path==XRTabletopEditor.Scene;
        [MenuItem("Junkyard Rocket Club/Build Target/Quest headset (no build)")]
        public static void Quest()=>Activate(Role.Quest);
        [MenuItem("Junkyard Rocket Club/Build Target/Android observer (no build)")]
        public static void AndroidObserver()=>Activate(Role.ObserverAndroid);
        [MenuItem("Junkyard Rocket Club/Build Target/iOS observer (no build)")]
        public static void IOSObserver()=>Activate(Role.ObserverIOS);
        public static void Activate(Role role)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)throw new InvalidOperationException("Stop Play Mode or the active build before switching profiles.");
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(PathFor(role));
            if(!profile)throw new InvalidOperationException("Missing build profile: "+PathFor(role));
            profile.scriptingDefines=profile.scriptingDefines.Except(RoleSymbols).Concat(Symbols(role)).Distinct().ToArray();
            profile.overrideGlobalScenes=true;profile.scenes=new[]{new EditorBuildSettingsScene(SceneFor(role),true)};
            var serialized=new SerializedObject(profile);serialized.FindProperty("m_HasScriptingDefines").boolValue=true;serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);
            BuildProfile.SetActiveBuildProfile(profile);pending=true;
            var target=role==Role.ObserverIOS?BuildTarget.iOS:BuildTarget.Android;
            if(EditorUserBuildSettings.activeBuildTarget!=target&&!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildPipeline.GetBuildTargetGroup(target),target))
                throw new InvalidOperationException("Cannot switch to "+target);
        }
        public static void ApplyCurrent()
        {
            if(applying)return;applying=true;
            try
            {
                var role=Current;
                if(role==Role.Pico&&EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)return;
                if(!IsObserver(role)&&role!=Role.Pico)RestoreSharedSettings();
                else
                {
                    if(File.Exists(SharedStatePath)&&JsonUtility.FromJson<SharedState>(File.ReadAllText(SharedStatePath)).owner!=role)RestoreSharedSettings();
                    if(!File.Exists(SharedStatePath))File.WriteAllText(SharedStatePath,JsonUtility.ToJson(Capture(role),true));
                    if(role!=Role.Pico)ConfigureObserver(role);
                    else
                    {
                        if(PlayerSettings.Android.minSdkVersion!=AndroidSdkVersions.AndroidApiLevel29)
                            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel29;
                        if(!PlayerSettings.preserveFramebufferAlpha)PlayerSettings.preserveFramebufferAlpha=true;
                    }
                }
                if(role!=Role.Pico&&XRPicoSetup.FeaturesEnabled)
                    XRAndroidFeatures.RestoreQuest();
                if(role==Role.Unmanaged)return;
                XRObserverSetup.ApplyProfile();
                if(role==Role.Pico)XRPicoSetup.Apply();
                else if(role==Role.Quest)XRQuestPassthroughSetup.Ensure();
            }
            finally{applying=false;}
        }
        [Serializable]sealed class Tier {public string name,pipeline;public int aa;}
        [Serializable]sealed class SharedState
        {
            public Role owner;public string product,androidId,iosId,pipeline,iosMinimum,iosCamera;
            public int androidMin,androidTarget,architecture,androidBackend,iosBackend,androidStripping,iosStripping,iosSdk;
            public bool androidAuto,iosAuto,preserveFramebufferAlpha;public int[] androidApis,iosApis;public Tier[] tiers;
        }
        static string GuidFor(UnityEngine.Object asset)=>asset?AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset)):"";
        static RenderPipelineAsset Pipeline(string guid)=>string.IsNullOrEmpty(guid)?null:AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
        static SerializedObject Quality()=>new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        static SharedState Capture(Role owner)
        {
            var quality=Quality();var levels=quality.FindProperty("m_QualitySettings");
            var state=new SharedState{owner=owner,product=PlayerSettings.productName,androidId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),iosId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS),
                androidMin=(int)PlayerSettings.Android.minSdkVersion,androidTarget=(int)PlayerSettings.Android.targetSdkVersion,architecture=(int)PlayerSettings.Android.targetArchitectures,
                androidBackend=(int)PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android),iosBackend=(int)PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS),
                androidStripping=(int)PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android),iosStripping=(int)PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.iOS),
                androidAuto=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android),iosAuto=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.iOS),preserveFramebufferAlpha=PlayerSettings.preserveFramebufferAlpha,
                androidApis=PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).Select(a=>(int)a).ToArray(),iosApis=PlayerSettings.GetGraphicsAPIs(BuildTarget.iOS).Select(a=>(int)a).ToArray(),
                iosMinimum=PlayerSettings.iOS.targetOSVersionString,iosCamera=PlayerSettings.iOS.cameraUsageDescription,iosSdk=(int)PlayerSettings.iOS.sdkVersion,
                pipeline=GuidFor(GraphicsSettings.defaultRenderPipeline),tiers=new Tier[levels.arraySize]};
            for(int i=0;i<levels.arraySize;i++){var tier=levels.GetArrayElementAtIndex(i);state.tiers[i]=new Tier{name=tier.FindPropertyRelative("name").stringValue,pipeline=GuidFor(tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue),aa=tier.FindPropertyRelative("antiAliasing").intValue};}
            return state;
        }
        static void ConfigureObserver(Role role)
        {
            var target=role==Role.ObserverIOS?BuildTarget.iOS:BuildTarget.Android;var named=NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
            PlayerSettings.productName=ClubAppNameLocalization.EnglishName;PlayerSettings.SetApplicationIdentifier(named,"club.junkyardrocket.workshop.observer");
            PlayerSettings.SetScriptingBackend(named,ScriptingImplementation.IL2CPP);PlayerSettings.SetManagedStrippingLevel(named,ManagedStrippingLevel.Low);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);PlayerSettings.SetGraphicsAPIs(target,new[]{target==BuildTarget.iOS?GraphicsDeviceType.Metal:GraphicsDeviceType.Vulkan});
            if(target==BuildTarget.Android){PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel32;PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;}
            else{PlayerSettings.iOS.targetOSVersionString="15.0";PlayerSettings.iOS.sdkVersion=iOSSdkVersion.DeviceSDK;PlayerSettings.iOS.cameraUsageDescription="用于识别桌面定位卡并观看同一空间中的火箭游戏。";}
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(XRObserverSetup.Folder+"/ObserverPipeline.asset");
            if(!pipeline)throw new InvalidOperationException("Observer pipeline is missing.");
            GraphicsSettings.defaultRenderPipeline=pipeline;
            var quality=Quality();var levels=quality.FindProperty("m_QualitySettings");
            for(int i=0;i<levels.arraySize;i++){var tier=levels.GetArrayElementAtIndex(i);tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue=pipeline;tier.FindPropertyRelative("antiAliasing").intValue=0;}
            quality.ApplyModifiedPropertiesWithoutUndo();SaveSettings();
        }
        public static void RestoreSharedSettings()
        {
            if(!File.Exists(SharedStatePath))return;var state=JsonUtility.FromJson<SharedState>(File.ReadAllText(SharedStatePath));
            PlayerSettings.productName=state.product;PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,state.androidId);PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,state.iosId);
            if(state.owner==Role.Pico)PlayerSettings.preserveFramebufferAlpha=state.preserveFramebufferAlpha;
            PlayerSettings.Android.minSdkVersion=(AndroidSdkVersions)state.androidMin;PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)state.androidTarget;PlayerSettings.Android.targetArchitectures=(AndroidArchitecture)state.architecture;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,(ScriptingImplementation)state.androidBackend);PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS,(ScriptingImplementation)state.iosBackend);
            PlayerSettings.iOS.targetOSVersionString=state.iosMinimum;PlayerSettings.iOS.cameraUsageDescription=state.iosCamera;PlayerSettings.iOS.sdkVersion=(iOSSdkVersion)state.iosSdk;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,(ManagedStrippingLevel)state.androidStripping);PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS,(ManagedStrippingLevel)state.iosStripping);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,state.androidApis.Select(a=>(GraphicsDeviceType)a).ToArray());PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,state.iosApis.Select(a=>(GraphicsDeviceType)a).ToArray());
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,state.androidAuto);PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,state.iosAuto);GraphicsSettings.defaultRenderPipeline=Pipeline(state.pipeline);
            var quality=Quality();var levels=quality.FindProperty("m_QualitySettings");
            for(int i=0;i<levels.arraySize;i++){var tier=levels.GetArrayElementAtIndex(i);var old=state.tiers.FirstOrDefault(t=>t.name==tier.FindPropertyRelative("name").stringValue);if(old==null)continue;tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue=Pipeline(old.pipeline);tier.FindPropertyRelative("antiAliasing").intValue=old.aa;}
            quality.ApplyModifiedPropertiesWithoutUndo();SaveSettings();File.Delete(SharedStatePath);
        }
        static void SaveSettings()
        {
            foreach(string path in new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"})
                foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(path)){EditorUtility.SetDirty(asset);AssetDatabase.SaveAssetIfDirty(asset);}
        }
        public static void ValidateSelection(Role role,BuildProfile profile,BuildTarget target)
        {
            if(role==Role.Unmanaged)return;
            var actual=profile.scriptingDefines.Where(RoleSymbols.Contains).OrderBy(s=>s).ToArray();
            if(!actual.SequenceEqual(Symbols(role).OrderBy(s=>s)))throw new BuildFailedException("Conflicting build-role macros. Select the target through Junkyard Rocket Club > Build Target.");
            var expected=role==Role.ObserverIOS?BuildTarget.iOS:BuildTarget.Android;
            if(target!=expected)throw new BuildFailedException("Build target does not match the active profile: "+role);
            var scenes=profile.scenes.Where(s=>s.enabled).ToArray();
            if(!profile.overrideGlobalScenes||scenes.Length!=1||!AllowsScene(role,scenes[0].path))throw new BuildFailedException("The active profile must contain only its own startup scene: "+SceneFor(role));
            var named=NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
            if(PlayerSettings.GetScriptingDefineSymbols(named).Split(';').Any(RoleSymbols.Contains))throw new BuildFailedException("Role macros must be set on Build Profiles, not shared Player Settings.");
        }
        public static void ClearGeneratedAndroidSceneData()
        {
            // Only generated player/Gradle assets. Preserve IL2CPP and shader caches.
            foreach(string backend in new[]{"IL2CPP","Mono2x"})
            {
                string root="Library/Bee/Android/Prj/"+backend+"/Gradle";
                foreach(string relative in new[]{"unityLibrary/src/main/assets/bin/Data","unityLibrary/build/intermediates/assets","launcher/build/intermediates/assets"})
                {string path=Path.Combine(root,relative);if(Directory.Exists(path))Directory.Delete(path,true);}
            }
        }
    }
    public sealed class XRBuildProfileGuard:IPreprocessBuildWithReport,IProcessSceneWithReport
    {
        public int callbackOrder=>-5000;
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform==BuildTarget.Android)XRPicoSetup.InstallNativeGate();
            var role=XRBuildProfiles.Current;if(role==XRBuildProfiles.Role.Unmanaged)return;
            XRBuildProfiles.ValidateSelection(role,BuildProfile.GetActiveBuildProfile(),report.summary.platform);XRBuildProfiles.ApplyCurrent();
            if(report.summary.platform==BuildTarget.Android)XRBuildProfiles.ClearGeneratedAndroidSceneData();
        }
        public void OnProcessScene(UnityEngine.SceneManagement.Scene scene,BuildReport report)
        {
            if(report==null)return;
            var role=XRBuildProfiles.Current;
            if(role!=XRBuildProfiles.Role.Unmanaged&&!XRBuildProfiles.AllowsScene(role,scene.path))
                throw new BuildFailedException("Unexpected scene in this build profile: "+scene.path);
            if(role==XRBuildProfiles.Role.Pico)XRPicoSetup.ConfigureSceneCamera(scene);
        }
    }
}
#endif
