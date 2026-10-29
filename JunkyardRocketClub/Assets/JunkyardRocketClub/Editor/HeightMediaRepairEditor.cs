#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightMediaRepairEditor
    {
        static HeightMediaRepairEditor(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.MediaRepair",false)){SessionState.SetBool("JRC.MediaRepair",false);EditorApplication.delayCall+=()=>new GameObject("Media and assembly regression").AddComponent<HeightMediaRepairValidation>().Begin();}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.MediaRepair.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.MediaRepair.Preview",false));SessionState.SetBool("JRC.MediaRepair.Restore",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Media and PET regression - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Media and PET regression - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool phone)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.MediaRepair.Preview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.MediaRepair.Restore",true);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.MediaRepair",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
    }
}
#endif
