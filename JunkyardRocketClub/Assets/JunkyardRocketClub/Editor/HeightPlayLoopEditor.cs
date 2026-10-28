#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightPlayLoopEditor
    {
        static HeightPlayLoopEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.PlayLoop",false)){SessionState.SetBool("JRC.PlayLoop",false);EditorApplication.delayCall+=()=>new GameObject("Play loop regression").AddComponent<HeightPlayLoopValidation>().Begin();}};}
        [MenuItem("Junkyard Rocket Club/Validation/Play loop - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Play loop - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool mobile){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?1334:1600,mobile?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.PlayLoop",true);EditorApplication.isPlaying=true;}
    }
}
#endif
