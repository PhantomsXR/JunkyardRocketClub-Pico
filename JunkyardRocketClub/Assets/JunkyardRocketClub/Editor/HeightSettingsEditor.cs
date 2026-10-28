#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightSettingsEditor
    {
        static HeightSettingsEditor(){EditorApplication.playModeStateChanged+=state=>
        {if(state==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.SettingsDesign",false)){SessionState.SetBool("JRC.SettingsDesign",false);EditorApplication.delayCall+=()=>new GameObject("Settings design native input validation").AddComponent<HeightSettingsValidation>().Begin(WorkshopPhonePreview.SetSize);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Settings design - Phone (no build)")]
        public static void Phone()=>Run(true);
        [MenuItem("Junkyard Rocket Club/Validation/Settings design - PC (no build)")]
        public static void PC()=>Run(false);
        static void Run(bool phone)
        {if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.SettingsDesign",true);EditorApplication.isPlaying=true;}
    }
}
#endif
