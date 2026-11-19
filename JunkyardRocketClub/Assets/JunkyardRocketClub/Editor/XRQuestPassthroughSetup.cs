#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class XRQuestPassthroughSetup
    {
        static XRQuestPassthroughSetup(){EditorApplication.delayCall+=Ensure;}
        public static void Ensure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||XRRokidSetup.IsRokidActive||XRObserverSetup.IsPhoneActive)return;
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);if(!settings)return;
            var camera=settings.GetFeature<ARCameraFeature>();var session=settings.GetFeature<ARSessionFeature>();var layers=settings.GetFeature<OpenXRCompositionLayersFeature>();
            EnsurePlaneSupport(settings);
            var card=settings.GetFeature<XRQuestCardFeature>();if(card&&!card.enabled){card.enabled=true;EditorUtility.SetDirty(card);AssetDatabase.SaveAssetIfDirty(card);}
            if(camera&&!camera.enabled){camera.enabled=true;EditorUtility.SetDirty(camera);}if(camera&&camera.cameraImageSupportEnabled){camera.cameraImageSupportEnabled=false;EditorUtility.SetDirty(camera);}
            if(session&&!session.enabled){session.enabled=true;EditorUtility.SetDirty(session);}if(layers&&!layers.enabled){layers.enabled=true;EditorUtility.SetDirty(layers);}
            AssetDatabase.SaveAssetIfDirty(settings);if(camera)AssetDatabase.SaveAssetIfDirty(camera);if(session)AssetDatabase.SaveAssetIfDirty(session);if(layers)AssetDatabase.SaveAssetIfDirty(layers);
        }
        internal static void EnsurePlaneSupport(OpenXRSettings settings)
        {
            var planes=settings.GetFeature<ARPlaneFeature>();if(!planes||planes.enabled)return;
            planes.enabled=true;EditorUtility.SetDirty(planes);AssetDatabase.SaveAssetIfDirty(planes);
        }
    }
}
#endif
