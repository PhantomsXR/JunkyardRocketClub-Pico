using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static class WorkshopIPhoneSettings
    {
        public const string PipelinePath="Assets/JunkyardRocketClub/Resources/Performance/iPhonePipeline.asset";
        [MenuItem("Junkyard Rocket Club/Mobile/Configure iPhone (no build)")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before configuring iPhone.");
            if(!AssetDatabase.IsValidFolder("Assets/JunkyardRocketClub/Resources/Performance"))AssetDatabase.CreateFolder("Assets/JunkyardRocketClub/Resources","Performance");
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if(!pipeline)
            {
                AssetDatabase.CopyAsset("Assets/Settings/Phone_RPAsset.asset",PipelinePath);
                pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            }
            pipeline.name="iPhonePipeline";pipeline.renderScale=.9f;pipeline.msaaSampleCount=2;
            pipeline.supportsHDR=false;pipeline.supportsCameraOpaqueTexture=false;pipeline.supportsCameraDepthTexture=false;
            pipeline.shadowDistance=28;pipeline.shadowCascadeCount=2;
            var render=new SerializedObject(pipeline);
            render.FindProperty("m_MainLightShadowmapResolution").intValue=1024;
            render.FindProperty("m_SoftShadowsSupported").boolValue=true;
            render.FindProperty("m_SoftShadowQuality").intValue=1;
            render.FindProperty("m_AdditionalLightsRenderingMode").intValue=1; // Per vertex, no extra shadow maps.
            render.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(pipeline);

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS,ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS,new[]{GraphicsDeviceType.Metal});
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.iOS,true);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS,ManagedStrippingLevel.Low);
            PlayerSettings.gcIncremental=true;PlayerSettings.iOS.sdkVersion=iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.requiresFullScreen=false;PlayerSettings.resetResolutionOnWindowResize=true;
            // Prefer landscape on ordinary iPhones; Duo's inner screen and split windows can still resize.
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft=PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.allowedAutorotateToPortrait=PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            if(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS).Contains("Unity-Technologies"))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,"club.junkyardrocket.workshop.phone");
            var player=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("metalFramebufferOnly").boolValue=true;
            player.FindProperty("framebufferDepthMemorylessMode").intValue=2; // Automatic; do not force unreadable depth.
            player.FindProperty("resolutionScalingMode").intValue=0; // Native UI; only URP scales the scene.
            player.ApplyModifiedPropertiesWithoutUndo();

            var quality=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var tiers=quality.FindProperty("m_QualitySettings");int index=Enumerable.Range(0,tiers.arraySize).Where(i=>tiers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue=="iPhone").DefaultIfEmpty(-1).First();
            if(index<0){index=tiers.arraySize;tiers.InsertArrayElementAtIndex(index);tiers.GetArrayElementAtIndex(index).FindPropertyRelative("name").stringValue="iPhone";}
            var tier=tiers.GetArrayElementAtIndex(index);tier.FindPropertyRelative("customRenderPipeline").objectReferenceValue=pipeline;
            tier.FindPropertyRelative("vSyncCount").intValue=0;tier.FindPropertyRelative("lodBias").floatValue=1;
            tier.FindPropertyRelative("skinWeights").intValue=2;tier.FindPropertyRelative("shadowmaskMode").intValue=0;
            tier.FindPropertyRelative("antiAliasing").intValue=0;
            var excluded=tier.FindPropertyRelative("excludedTargetPlatforms");excluded.arraySize=2;excluded.GetArrayElementAtIndex(0).stringValue="Standalone";excluded.GetArrayElementAtIndex(1).stringValue="Android";
            var defaults=quality.FindProperty("m_PerPlatformDefaultQuality");
            for(int i=0;i<defaults.arraySize;i++){var pair=defaults.GetArrayElementAtIndex(i);if(pair.FindPropertyRelative("first").stringValue=="iPhone")pair.FindPropertyRelative("second").intValue=index;}
            quality.ApplyModifiedPropertiesWithoutUndo();
            ConfigureTextures();AssetDatabase.SaveAssets();
            Debug.Log("iPhone configured: Metal, IL2CPP, native UI, adaptive 60 FPS scene budget. No build performed.");
        }
        static void ConfigureTextures()
        {
            // Keep UI/icon textures unchanged. PBR surfaces use hardware ASTC compression on iOS.
            foreach(string folder in new[]{"Assets/JunkyardRocketClub/Resources/Polish","Assets/JunkyardRocketClub/Resources/World"})
            {
                if(!AssetDatabase.IsValidFolder(folder))continue;
                foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{folder}))
                {
                    var importer=AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                    if(!importer||importer.assetPath.EndsWith(".hdr",StringComparison.OrdinalIgnoreCase))continue;
                    var settings=importer.GetPlatformTextureSettings("iPhone");
                    if(settings.overridden&&settings.format==TextureImporterFormat.ASTC_6x6&&settings.maxTextureSize==2048)continue;
                    settings.name="iPhone";settings.overridden=true;settings.format=TextureImporterFormat.ASTC_6x6;settings.maxTextureSize=2048;
                    importer.SetPlatformTextureSettings(settings);importer.SaveAndReimport();
                }
            }
        }
    }
}
