#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightControlSkinEditor
    {
        static HeightControlSkinEditor(){EditorApplication.playModeStateChanged+=state=>
        {if(state==PlayModeStateChange.EnteredEditMode)SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.ControlSkin",false)){SessionState.SetBool("JRC.ControlSkin",false);EditorApplication.delayCall+=()=>new GameObject("Control skin native input validation").AddComponent<HeightControlSkinValidation>().Begin(WorkshopPhonePreview.SetSize);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Control skin - Phone (no build)")]
        public static void Phone()=>Run(true);
        [MenuItem("Junkyard Rocket Club/Validation/Control skin - PC (no build)")]
        public static void PC()=>Run(false);
        static void Run(bool phone)
        {if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.ControlSkin",true);EditorApplication.isPlaying=true;}
    }
}
#endif
