#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightLandingEditor
    {
        static HeightLandingEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Landing.Validation",false)){SessionState.SetBool("JRC.Landing.Validation",false);EditorApplication.delayCall+=()=>new GameObject("Recovery and cradle validation").AddComponent<HeightLandingValidation>().Begin();}};}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate PC recovery and cradle")]
        public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Height Club/Validate phone recovery and cradle")]
        public static void Mobile()=>Run(true);
        static void Run(bool mobile){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?2532:1600,mobile?1170:900);SessionState.SetBool("JRC.Landing.Validation",true);EditorApplication.isPlaying=true;}
    }
}
#endif
