#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class ClubLocalizationEditor
    {
        static ClubLocalizationEditor(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Localization.Check",false)){SessionState.SetBool("JRC.Localization.Check",false);EditorApplication.delayCall+=()=>new GameObject("Twelve locale native UI checks").AddComponent<ClubLocalizationPlayCheck>().Begin();}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Localization.RestorePreview",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Localization.OriginalPreview",false));SessionState.SetBool("JRC.Localization.RestorePreview",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Localization/Validate twelve languages - PC (no build)")]
        public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Localization/Validate twelve languages - Phone (no build)")]
        public static void Phone()=>Run(true);
        static void Run(bool phone)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Localization.OriginalPreview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Localization.RestorePreview",true);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.Localization.Check",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
    }
}
#endif
