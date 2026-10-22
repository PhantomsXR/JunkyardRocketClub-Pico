using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
namespace JunkyardRocketClub
{
    public static class WorkshopPlatform
    {
        public const string PreviewKey="JRC.PhonePreview";
        public static bool TouchControls
        {
            get
            {
#if JRC_PHONE
                return true;
#elif UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(PreviewKey,false);
#else
                return Application.isMobilePlatform&&!WantsXR;
#endif
            }
        }
        public static bool WantsXR
        {
            get
            {
#if JRC_PHONE
                return false;
#elif UNITY_EDITOR
                return !UnityEditor.EditorPrefs.GetBool(PreviewKey,false)&&XRSettings.isDeviceActive;
#else
                var settings=XRGeneralSettings.Instance;
                return XRSettings.isDeviceActive||(Application.isMobilePlatform&&settings&&settings.InitManagerOnStart&&settings.Manager&&settings.Manager.activeLoaders.Count>0);
#endif
            }
        }
    }
}
