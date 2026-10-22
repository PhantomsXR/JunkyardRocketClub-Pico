using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopPhoneBuilder
    {
        const string Pending="JRC.PendingPhoneBuild";
        [MenuItem("Junkyard Rocket Club/Mobile/Build Android Phone APK")]
        public static void Android()=>Start(BuildTarget.Android);
        [MenuItem("Junkyard Rocket Club/Mobile/Export iPhone Xcode Project")]
        public static void IPhone()=>Start(BuildTarget.iOS);
        [InitializeOnLoadMethod]
        static void Resume()
        {
            EditorApplication.delayCall+=()=>
            {
                string pending=SessionState.GetString(Pending,"");if(pending.Length==0)return;
                if(EditorApplication.isCompiling||EditorApplication.isUpdating){Resume();return;}
                var target=(BuildTarget)Enum.Parse(typeof(BuildTarget),pending);
                if(EditorUserBuildSettings.activeBuildTarget!=target)return;
                SessionState.EraseString(Pending);BuildNow(target);
            };
        }
        static void Start(BuildTarget target)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before building.");
            var group=BuildPipeline.GetBuildTargetGroup(target);
            if(!BuildPipeline.IsBuildTargetSupported(group,target))throw new InvalidOperationException("Install "+target+" Build Support for this Unity Editor first.");
            if(EditorUserBuildSettings.activeBuildTarget!=target)
            {
                SessionState.SetString(Pending,target.ToString());
                if(!EditorUserBuildSettings.SwitchActiveBuildTarget(group,target)){SessionState.EraseString(Pending);throw new InvalidOperationException("Could not switch build target to "+target);}
                Resume();return;
            }
            BuildNow(target);
        }
        static void SetPipelineAt(int index,RenderPipelineAsset asset)
        {int current=QualitySettings.GetQualityLevel();QualitySettings.SetQualityLevel(index,false);QualitySettings.renderPipeline=asset;QualitySettings.SetQualityLevel(current,false);}
        public static BuildReport BuildNow(BuildTarget target)
        {
            if(target!=BuildTarget.Android&&target!=BuildTarget.iOS)throw new ArgumentException("Phone target must be Android or iOS.");
            WorkshopMobileAuthoring.PrepareAssets();var group=BuildPipeline.GetBuildTargetGroup(target);var named=NamedBuildTarget.FromBuildTargetGroup(group);
            var xr=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);var manager=xr?xr.Manager:null;
            bool init=xr&&xr.InitManagerOnStart;var loaders=manager?manager.activeLoaders.ToList():null;
            var openXR=OpenXRSettings.GetSettingsForBuildTargetGroup(group);var features=openXR?openXR.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>():Array.Empty<UnityEngine.XR.OpenXR.Features.OpenXRFeature>();
            var featureStates=features.Select(f=>f.enabled).ToArray();
            var orientation=PlayerSettings.defaultInterfaceOrientation;bool left=PlayerSettings.allowedAutorotateToLandscapeLeft,right=PlayerSettings.allowedAutorotateToLandscapeRight,portrait=PlayerSettings.allowedAutorotateToPortrait,upsideDown=PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            var identifier=PlayerSettings.GetApplicationIdentifier(named);var backend=PlayerSettings.GetScriptingBackend(named);bool defaultAPI=PlayerSettings.GetUseDefaultGraphicsAPIs(target);var apis=PlayerSettings.GetGraphicsAPIs(target);
            var min=PlayerSettings.Android.minSdkVersion;var architectures=PlayerSettings.Android.targetArchitectures;var blit=PlayerSettings.Android.blitType;bool aab=EditorUserBuildSettings.buildAppBundle;
            var minimumIOS=PlayerSettings.iOS.targetOSVersionString;var iosSDK=PlayerSettings.iOS.sdkVersion;
            var defaultPipeline=GraphicsSettings.defaultRenderPipeline;var pipelines=Enumerable.Range(0,QualitySettings.names.Length).Select(QualitySettings.GetRenderPipelineAssetAt).ToArray();
            try
            {
                if(xr){xr.InitManagerOnStart=false;EditorUtility.SetDirty(xr);}if(manager&&!manager.TrySetLoaders(new System.Collections.Generic.List<XRLoader>()))throw new InvalidOperationException("Cannot disable XR loaders for phone build.");if(manager)EditorUtility.SetDirty(manager);
                foreach(var feature in features){feature.enabled=false;EditorUtility.SetDirty(feature);}
                PlayerSettings.SetApplicationIdentifier(named,"club.junkyardrocket.workshop.phone");PlayerSettings.SetScriptingBackend(named,ScriptingImplementation.IL2CPP);
                PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;PlayerSettings.allowedAutorotateToLandscapeLeft=PlayerSettings.allowedAutorotateToLandscapeRight=true;PlayerSettings.allowedAutorotateToPortrait=PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
                PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
                if(target==BuildTarget.Android){PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;PlayerSettings.Android.blitType=AndroidBlitType.Auto;EditorUserBuildSettings.buildAppBundle=false;PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Vulkan,GraphicsDeviceType.OpenGLES3});}
                else{PlayerSettings.iOS.targetOSVersionString="15.0";PlayerSettings.iOS.sdkVersion=iOSSdkVersion.DeviceSDK;PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Metal});}
                var phone=AssetDatabase.LoadAssetAtPath<JunkyardRocketClub.WorkshopAssets>("Assets/JunkyardRocketClub/Data/WorkshopAssets.asset").phonePipeline;
                GraphicsSettings.defaultRenderPipeline=phone;for(int i=0;i<pipelines.Length;i++)SetPipelineAt(i,phone);
                AssetDatabase.SaveAssets();string output=target==BuildTarget.Android?"Builds/Phone/Android/JunkyardRocketClub-Phone.apk":"Builds/Phone/iOS";Directory.CreateDirectory(target==BuildTarget.Android?Path.GetDirectoryName(output):output);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{CoreBuilder.ScenePath},target=target,locationPathName=output,options=BuildOptions.None,extraScriptingDefines=new[]{"JRC_PHONE"}});
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Phone build failed: "+report.summary.result);
                return report;
            }
            finally
            {
                if(xr){xr.InitManagerOnStart=init;EditorUtility.SetDirty(xr);}if(manager){manager.TrySetLoaders(loaders);EditorUtility.SetDirty(manager);}
                for(int i=0;i<features.Length;i++){features[i].enabled=featureStates[i];EditorUtility.SetDirty(features[i]);}
                PlayerSettings.SetApplicationIdentifier(named,identifier);PlayerSettings.SetScriptingBackend(named,backend);PlayerSettings.SetGraphicsAPIs(target,apis);PlayerSettings.SetUseDefaultGraphicsAPIs(target,defaultAPI);
                PlayerSettings.defaultInterfaceOrientation=orientation;PlayerSettings.allowedAutorotateToLandscapeLeft=left;PlayerSettings.allowedAutorotateToLandscapeRight=right;PlayerSettings.allowedAutorotateToPortrait=portrait;PlayerSettings.allowedAutorotateToPortraitUpsideDown=upsideDown;
                PlayerSettings.Android.minSdkVersion=min;PlayerSettings.Android.targetArchitectures=architectures;PlayerSettings.Android.blitType=blit;EditorUserBuildSettings.buildAppBundle=aab;PlayerSettings.iOS.targetOSVersionString=minimumIOS;PlayerSettings.iOS.sdkVersion=iosSDK;
                GraphicsSettings.defaultRenderPipeline=defaultPipeline;for(int i=0;i<pipelines.Length;i++)SetPipelineAt(i,pipelines[i]);AssetDatabase.SaveAssets();
            }
        }
    }
}
