#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightWaterRocketHelpEditor
    {
        static HeightWaterRocketHelpEditor(){EditorApplication.playModeStateChanged+=state=>
        {if(state==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.WaterRocketHelp",false)){SessionState.SetBool("JRC.WaterRocketHelp",false);EditorApplication.delayCall+=()=>new GameObject("Water rocket help validation").AddComponent<HeightWaterRocketHelpValidation>().Begin(WorkshopPhonePreview.SetSize);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Water rocket help - Phone (no build)")]
        public static void Phone()=>Run(true);
        [MenuItem("Junkyard Rocket Club/Validation/Water rocket help - PC (no build)")]
        public static void PC()=>Run(false);
        static void Run(bool phone)
        {if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelp",true);EditorApplication.isPlaying=true;}
    }
}
#endif
