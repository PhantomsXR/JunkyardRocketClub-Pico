#if JRC_SPECTATOR && (JRC_XR || JRC_QUEST || JRC_ROKID || JRC_PICO)
#error Observer and headset build macros cannot be combined. Select a single Build Profile.
#endif
#if (JRC_QUEST && (JRC_ROKID || JRC_PICO)) || (JRC_ROKID && JRC_PICO)
#error Headset build macros cannot be combined. Select a single Build Profile.
#endif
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
        // Build Profiles can enable OpenXR without a custom JRC_XR define.
        // Detect the player loader as well as an active device during XR startup.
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
