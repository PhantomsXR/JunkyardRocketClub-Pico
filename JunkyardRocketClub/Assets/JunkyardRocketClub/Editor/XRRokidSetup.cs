#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace JunkyardRocketClub.Editor
{
    // OpenXR feature lists are shared by Android profiles in Unity. Restore the
    // captured selection when leaving Rokid instead of overwriting Quest setup.
    [InitializeOnLoad]
    public static class XRRokidSetup
    {
        public const string ProfilePath="Assets/Settings/Build Profiles/XR Tabletop Rokid.asset";
        public const string BaselinePath="Assets/Settings/Build Profiles/Quest OpenXR Baseline.json";
        const string AppliedKey="JRC.XR.RokidFeaturesApplied";
        static double next;
        public static bool IsRokidActive=>BuildProfile.GetActiveBuildProfile() is BuildProfile p&&p.scriptingDefines.Contains("JRC_ROKID");
        public static readonly string[] RokidFeatures={
            "RokidFeature","RokidControllerProfile","RokidHandTrackingProfile",
            "HandTracking","HandInteractionProfile","RokidARFoundationFeature"
        };
        public static readonly string[] OptionalRokidFeatures={"RokidHandTrackingAim"};
        [Serializable] public sealed class FeatureState {public string type;public bool enabled;}
        [Serializable] public sealed class FeatureSnapshot {public FeatureState[] features;}
        public const string NativePluginPath="Packages/com.rokid.openxr/Runtime/Android/openxr_loader.aar";
        static XRRokidSetup(){EditorApplication.update+=ObserveProfile;EditorApplication.delayCall+=InstallNativeGate;}
        public static bool IncludeNative(string path)=>IsRokidActive&&RokidEnabled();
        public static void InstallNativeGate()
        {if(AssetImporter.GetAtPath(NativePluginPath) is PluginImporter plugin)plugin.SetIncludeInBuildDelegate(IncludeNative);}
        static void ObserveProfile()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.5;
            bool desired=IsRokidActive,applied=SessionState.GetBool(AppliedKey,false);
            if(!desired&&!File.Exists(BaselinePath))EnsureBaseline();
            InstallNativeGate();
            if(desired&&!applied){ApplyRokid();SessionState.SetBool(AppliedKey,true);}
            else if(!desired&&(applied||RokidEnabled())){RestoreQuest();SessionState.SetBool(AppliedKey,false);XRQuestPassthroughSetup.Ensure();}
            if(desired&&applied)
            {
                var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                var planes=settings?.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().FirstOrDefault(f=>f&&f.GetType().Name=="RokidARFoundationFeature");
                if(planes&&!planes.enabled){planes.enabled=true;EditorUtility.SetDirty(planes);AssetDatabase.SaveAssetIfDirty(planes);}
            }
        }
        static bool RokidEnabled()
        {var s=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);return s&&s.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Any(f=>f&&f.enabled&&f.GetType().Name=="RokidFeature");}
        public static FeatureSnapshot Capture()
        {
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            return new FeatureSnapshot{features=settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Where(f=>f).Select(f=>new FeatureState{type=f.GetType().FullName,enabled=f.enabled}).ToArray()};
        }
        public static void Restore(FeatureSnapshot snapshot)
        {
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            foreach(var feature in settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Where(f=>f))
            {
                var state=snapshot.features.FirstOrDefault(s=>s.type==feature.GetType().FullName);
                bool value=state!=null&&state.enabled;
                if(feature.enabled==value)continue;feature.enabled=value;EditorUtility.SetDirty(feature);AssetDatabase.SaveAssetIfDirty(feature);
            }
        }
        public static void EnsureBaseline()
        {
            if(File.Exists(BaselinePath))return;
            if(IsRokidActive)throw new InvalidOperationException("Capture the existing Quest OpenXR setup before activating the Rokid profile.");
            File.WriteAllText(BaselinePath,JsonUtility.ToJson(Capture(),true));AssetDatabase.ImportAsset(BaselinePath);
        }
        public static void ApplyRokid()
        {
            if(!File.Exists(BaselinePath))EnsureBaseline();
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            foreach(string required in RokidFeatures)
                if(!settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Any(f=>f&&f.GetType().Name==required))throw new InvalidOperationException("Missing official OpenXR feature: "+required);
            Restore(new FeatureSnapshot{features=settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>().Where(f=>f).Select(f=>new FeatureState{type=f.GetType().FullName,enabled=RokidFeatures.Contains(f.GetType().Name)}).ToArray()});
        }
        public static void RestoreQuest()
        {
            if(File.Exists(BaselinePath))Restore(JsonUtility.FromJson<FeatureSnapshot>(File.ReadAllText(BaselinePath)));
        }
    }
}
#endif
