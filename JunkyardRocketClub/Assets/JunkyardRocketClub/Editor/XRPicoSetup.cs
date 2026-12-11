#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR;
using Unity.XR.OpenXR.Features.PICOSupport;
using Unity.XR.PXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.SceneManagement;

namespace JunkyardRocketClub.Editor
{
    public static class XRPicoSetup
    {
        public const string ProfilePath = "Assets/Settings/Build Profiles/XR Tabletop Pico.asset";
        public static bool IsPicoActive =>
            BuildProfile.GetActiveBuildProfile() is BuildProfile profile &&
            profile.scriptingDefines.Contains("JRC_PICO");

        public static bool FeaturesEnabled => OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)?
            .GetFeature<PICOFeature>()?.enabled == true;

        public static void ConfigureSceneCamera(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var boot = root.GetComponentInChildren<WorkshopBoot>(true);
                if (boot && boot.xrTabletop && boot.tabletopRigInstance && boot.tabletopRigInstance.Camera)
                    XRPassthrough.ConfigurePicoCamera(boot.tabletopRigInstance.Camera);
            }
        }

        public static void InstallNativeGate()
        {
            const string packageRoot = "Packages/com.unity.xr.picoxr/";
            foreach (var importer in PluginImporter.GetAllImporters())
            {
                if (!importer.assetPath.StartsWith(packageRoot, StringComparison.Ordinal) ||
                    !importer.GetCompatibleWithPlatform(BuildTarget.Android))
                    continue;

                // Unity OpenXR and the SDK choose their own loader and runtime AAR.
                if (importer.assetPath.StartsWith(packageRoot + "Runtime/Android/", StringComparison.Ordinal))
                    continue;
                importer.SetIncludeInBuildDelegate(_ => IsPicoActive);
            }
        }

        public static void Apply()
        {
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var required = new[]
            {
                typeof(PICOFeature), typeof(OpenXRExtensions), typeof(PassthroughFeature), typeof(OpenXRCompositionLayersFeature), typeof(PICOSceneCapture),
                typeof(PICO4ControllerProfile), typeof(PICO4UltraControllerProfile),
                typeof(UnityEngine.XR.Hands.OpenXR.HandTracking), typeof(XRPicoHandTrackingState), typeof(HandInteractionProfile)
            }.Select(type => type.FullName).ToArray();
            var snapshot = XRAndroidFeatures.Capture();
            foreach (var type in required)
            {
                if (!snapshot.features.Any(feature => feature.type == type))
                    throw new InvalidOperationException("Missing PICO OpenXR feature: " + type);
            }

            var config = PXR_OpenXRProjectSetting.GetProjectConfig();
            if (!config.isHandTracking || config.handTrackingSupportType != HandTrackingSupport.ControllersAndHands)
            {
                config.isHandTracking = true;
                config.handTrackingSupportType = HandTrackingSupport.ControllersAndHands;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
            }

            foreach (var feature in snapshot.features)
                feature.enabled = required.Contains(feature.type);
            XRAndroidFeatures.Restore(snapshot);

            var passthrough = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)
                .GetFeature<PassthroughFeature>();
            if (passthrough.isCameraSubsystem)
            {
                // The existing MR flow explicitly toggles the compositor layer.
                passthrough.isCameraSubsystem = false;
                EditorUtility.SetDirty(passthrough);
                AssetDatabase.SaveAssetIfDirty(passthrough);
            }
        }
    }
}
#endif
