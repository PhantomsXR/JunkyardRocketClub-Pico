#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightSafeAreaEditor
    {
        static HeightSafeAreaEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.SafeArea.Validation",false)){SessionState.SetBool("JRC.SafeArea.Validation",false);EditorApplication.delayCall+=()=>new GameObject("Full screen overlays and cutout validation").AddComponent<HeightSafeAreaValidation>().Begin();}};}
        public static void PC()=>Run(false);
        public static void Mobile()=>Run(true);
        static void Run(bool mobile){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?2532:1600,mobile?1170:900);SessionState.SetBool("JRC.SafeArea.Validation",true);EditorApplication.isPlaying=true;}
    }
}
#endif
