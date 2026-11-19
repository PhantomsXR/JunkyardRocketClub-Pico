#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEditor.XR.Management;

namespace JunkyardRocketClub.Editor
{
    // Explicitly invoked export for the read-only phone client. Never calls the
    // ordinary mobile-game builder, which disables XR and selects another scene.
    [InitializeOnLoad]
    public static class XRObserverIOSBuilder
    {
        public const string Output="Builds/Observer/iOS";
        public const string Report="Builds/Observer/ios-export-report.json";
        const string Pending="JRC.ObserverIOS.Pending",PreviousProfile="JRC.ObserverIOS.PreviousProfile",PreviousTarget="JRC.ObserverIOS.PreviousTarget";
        const string QualityBackup="Library/ObserverIOSQualityBeforeBuild.json";
        [Serializable]public sealed class ExportReport
        {
            public string phase,output,bundleIdentifier="club.junkyardrocket.workshop.observer",result,failure,started,finished;
            public bool passed,signed;public int errors,warnings;public long bytes;public double seconds;
        }
        static bool running;static double next;
        static XRObserverIOSBuilder(){EditorApplication.update+=Resume;}
        static void Write(ExportReport value){Directory.CreateDirectory("Builds/Observer");File.WriteAllText(Report,JsonUtility.ToJson(value,true));}
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Shared card and phone observer/Export iOS observer Xcode project")]
        public static void Start()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer||running||SessionState.GetString(Pending,"").Length>0)throw new InvalidOperationException("Stop Play Mode or the current build first");
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS,BuildTarget.iOS))throw new InvalidOperationException("Install iOS Build Support for this Unity Editor");
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(XRObserverSetup.IOSProfile);if(!profile)throw new InvalidOperationException("Prepare the observer assets first");
            CaptureQuality();
            SessionState.SetString(PreviousProfile,AssetDatabase.GetAssetPath(BuildProfile.GetActiveBuildProfile()));SessionState.SetInt(PreviousTarget,(int)EditorUserBuildSettings.activeBuildTarget);SessionState.SetString(Pending,"switching");
            Write(new ExportReport{phase="switching-to-ios",output=Path.GetFullPath(Output),started=DateTime.UtcNow.ToString("O")});
            BuildProfile.SetActiveBuildProfile(profile);
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.iOS&&!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.iOS,BuildTarget.iOS))throw new InvalidOperationException("Cannot activate iOS target");
        }
        static void Resume()
        {
            if(running||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1;
            if(SessionState.GetString(Pending,"")!="switching"||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.iOS||!XRObserverSetup.IsPhoneActive)return;
            XRObserverSetup.ApplyProfile();
#if UNITY_IOS && UNITY_XR_ARKIT_LOADER_ENABLED
            // The ARKit package updates its define on the Editor loop. Building
            // in the same callback as loader assignment silently omits native AR.
            var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnityEditor.XR.ARKit.ARKitBuildProcessor")).FirstOrDefault(t=>t!=null);
            if(type?.GetField("loaderEnabled",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)?.GetValue(null) is not true)return;
            SessionState.SetString(Pending,"building");Build();
#endif
        }
        [Serializable]sealed class QualityState{public Tier[] tiers;}
        [Serializable]sealed class Tier{public string pipeline;public int antiAliasing;}
        static SerializedObject QualityObject()=>new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        static void CaptureQuality()
        {
            var quality=QualityObject();var tiers=quality.FindProperty("m_QualitySettings");var state=new QualityState{tiers=new Tier[tiers.arraySize]};
            for(int i=0;i<tiers.arraySize;i++){var tier=tiers.GetArrayElementAtIndex(i);state.tiers[i]=new Tier{pipeline=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue)),antiAliasing=tier.FindPropertyRelative("antiAliasing").intValue};}
            File.WriteAllText(QualityBackup,JsonUtility.ToJson(state,true));
        }
        public static void RestoreQuality()
        {
            if(!File.Exists(QualityBackup))return;var state=JsonUtility.FromJson<QualityState>(File.ReadAllText(QualityBackup));var quality=QualityObject();var tiers=quality.FindProperty("m_QualitySettings");
            if(tiers.arraySize!=state.tiers.Length)throw new InvalidOperationException("Quality tiers changed during export");
            for(int i=0;i<tiers.arraySize;i++){var tier=tiers.GetArrayElementAtIndex(i);tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue=AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(state.tiers[i].pipeline));tier.FindPropertyRelative("antiAliasing").intValue=state.tiers[i].antiAliasing;}
            quality.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(quality.targetObject);AssetDatabase.SaveAssets();
        }
        static void SetPipeline(int index,RenderPipelineAsset pipeline)
        {var quality=QualityObject();quality.FindProperty("m_QualitySettings").GetArrayElementAtIndex(index).FindPropertyRelative("customRenderPipeline").objectReferenceValue=pipeline;quality.ApplyModifiedPropertiesWithoutUndo();}
        static void Build()
        {
            running=true;var result=File.Exists(Report)?JsonUtility.FromJson<ExportReport>(File.ReadAllText(Report)):new ExportReport();result.phase="exporting";Write(result);
            var identifier=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);var product=PlayerSettings.productName;var sdk=PlayerSettings.iOS.sdkVersion;var minimum=PlayerSettings.iOS.targetOSVersionString;var camera=PlayerSettings.iOS.cameraUsageDescription;
            var backend=PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS);var stripping=PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.iOS);bool defaultAPI=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.iOS);var apis=PlayerSettings.GetGraphicsAPIs(BuildTarget.iOS);
            var graphics=GraphicsSettings.defaultRenderPipeline;var pipelines=Enumerable.Range(0,QualitySettings.names.Length).Select(QualitySettings.GetRenderPipelineAssetAt).ToArray();var developer=Environment.GetEnvironmentVariable("DEVELOPER_DIR");
            try
            {
                if(!XRObserverSetup.IsPhoneActive||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.iOS)throw new InvalidOperationException("Wrong observer build profile");
                XRObserverSetup.ApplyProfile();var loader=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.iOS)?.Manager;
                if(!loader||loader.activeLoaders.Count!=1||loader.activeLoaders[0].GetType().Name!="ARKitLoader")throw new InvalidOperationException("The iOS observer needs only ARKitLoader");
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,result.bundleIdentifier);PlayerSettings.productName=ClubAppNameLocalization.EnglishName;PlayerSettings.iOS.sdkVersion=iOSSdkVersion.DeviceSDK;PlayerSettings.iOS.targetOSVersionString="15.0";
                PlayerSettings.iOS.cameraUsageDescription="用于识别桌面定位卡并观看同一空间中的火箭游戏。";PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS,ScriptingImplementation.IL2CPP);PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS,ManagedStrippingLevel.Low);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,new[]{GraphicsDeviceType.Metal});
                var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(XRObserverSetup.Folder+"/ObserverPipeline.asset");if(!pipeline)throw new InvalidOperationException("Missing observer AR render pipeline");
                GraphicsSettings.defaultRenderPipeline=pipeline;for(int i=0;i<pipelines.Length;i++)SetPipeline(i,pipeline);
                const string xcode="/Applications/Xcode.app/Contents/Developer";if(Directory.Exists(xcode))Environment.SetEnvironmentVariable("DEVELOPER_DIR",xcode);
                AssetDatabase.SaveAssets();Directory.CreateDirectory(Path.GetDirectoryName(Output));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{XRObserverSetup.Scene},target=BuildTarget.iOS,targetGroup=BuildTargetGroup.iOS,locationPathName=Output,extraScriptingDefines=new[]{"JRC_SPECTATOR"},options=BuildOptions.None});
                result.result=report.summary.result.ToString();result.errors=(int)report.summary.totalErrors;result.warnings=(int)report.summary.totalWarnings;result.bytes=(long)report.summary.totalSize;result.seconds=report.summary.totalTime.TotalSeconds;
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Observer iOS export failed: "+report.summary.result+" ("+report.summary.totalErrors+" errors)");
                // ARKit 6.6 compiles reference images into a CAR stored inside the
                // serialized image library, so an external xcassets folder is optional.
                var resources=Path.Combine(Output,"Data/resources.assets");var data=File.Exists(resources)?File.ReadAllBytes(resources):Array.Empty<byte>();
                bool Has(string marker)=>data.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(marker))>=0;
                if(!Directory.GetFiles(Output,"libUnityARKit.a",SearchOption.AllDirectories).Any()||!Has("BOMStore")||!Has("ARReferenceImages")||!Has(XRWorkshopCard.ReferenceId))throw new InvalidOperationException("ARKit native library/compiled reference images are missing from the exported project");
                result.passed=true;result.phase="exported";
            }
            catch(Exception error){result.phase="failed";result.failure=error.ToString();Debug.LogError("OBSERVER_IOS_EXPORT "+error);}
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,identifier);PlayerSettings.productName=product;PlayerSettings.iOS.sdkVersion=sdk;PlayerSettings.iOS.targetOSVersionString=minimum;PlayerSettings.iOS.cameraUsageDescription=camera;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS,backend);PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS,stripping);PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,apis);PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,defaultAPI);
                GraphicsSettings.defaultRenderPipeline=graphics;RestoreQuality();Environment.SetEnvironmentVariable("DEVELOPER_DIR",developer);AssetDatabase.SaveAssets();
                try{XRObserverSetup.RestoreRokidCardData();}catch(Exception restoreError){Debug.LogWarning("Observer export card cache restore: "+restoreError.Message);}
                result.finished=DateTime.UtcNow.ToString("O");Write(result);SessionState.EraseString(Pending);running=false;
                var profile=SessionState.GetString(PreviousProfile,"");BuildProfile.SetActiveBuildProfile(string.IsNullOrEmpty(profile)?null:AssetDatabase.LoadAssetAtPath<BuildProfile>(profile));XRObserverSetup.ApplyProfile();
                var target=(BuildTarget)SessionState.GetInt(PreviousTarget,(int)BuildTarget.Android);if(EditorUserBuildSettings.activeBuildTarget!=target)EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildPipeline.GetBuildTargetGroup(target),target);
            }
        }
    }
}
#endif
