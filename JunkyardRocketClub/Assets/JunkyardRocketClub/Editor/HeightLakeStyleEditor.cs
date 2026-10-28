#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightLakeStyleEditor
    {
        static HeightLakeStyleEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.LakeStyle",false)){SessionState.SetBool("JRC.LakeStyle",false);EditorApplication.delayCall+=()=>new GameObject("Lake style validation").AddComponent<HeightLakeStyleValidation>().Begin();}};}
        [MenuItem("Junkyard Rocket Club/Validation/Stylized lake - PC (no build)")] public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Stylized lake - Phone (no build)")] public static void Phone()=>Run(true);
        static void Run(bool mobile){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?1334:1600,mobile?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.LakeStyle",true);EditorApplication.isPlaying=true;}
    }
}
#endif
