#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace JunkyardRocketClub.Editor
{
    // Unity shares this feature list across Android build profiles.
    public static class XRAndroidFeatures
    {
        const string QuestBaseline = "Assets/Settings/Build Profiles/Quest OpenXR Baseline.json";

        [Serializable] public sealed class FeatureState { public string type; public bool enabled; }
        [Serializable] public sealed class FeatureSnapshot { public FeatureState[] features; }

        static OpenXRFeature[] Features() => OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)
            .GetFeatures<OpenXRFeature>().Where(feature => feature).ToArray();

        public static FeatureSnapshot Capture() => new FeatureSnapshot
        {
            features = Features().Select(feature => new FeatureState
            {
                type = feature.GetType().FullName,
                enabled = feature.enabled
            }).ToArray()
        };

        public static void Restore(FeatureSnapshot snapshot)
        {
            foreach (var feature in Features())
            {
                var state = snapshot.features.FirstOrDefault(item => item.type == feature.GetType().FullName);
                bool enabled = state != null && state.enabled;
                if (feature.enabled == enabled) continue;
                feature.enabled = enabled;
                EditorUtility.SetDirty(feature);
                AssetDatabase.SaveAssetIfDirty(feature);
            }
        }

        public static void RestoreQuest() =>
            Restore(JsonUtility.FromJson<FeatureSnapshot>(File.ReadAllText(QuestBaseline)));
    }
}
#endif
