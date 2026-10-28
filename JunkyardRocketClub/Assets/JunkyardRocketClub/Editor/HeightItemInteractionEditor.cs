#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightItemInteractionEditor
    {
        static HeightItemInteractionEditor(){EditorApplication.playModeStateChanged+=state=>
        {if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.ItemInteraction",false)){SessionState.SetBool("JRC.ItemInteraction",false);EditorApplication.delayCall+=()=>new GameObject("Item gestures and assembly validation").AddComponent<HeightItemInteractionValidation>().Begin(WorkshopPhonePreview.SetSize);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Item scrolling and assembly - Phone (no build)")]
        public static void Phone()=>Run(true);
        [MenuItem("Junkyard Rocket Club/Validation/Item scrolling and assembly - PC (no build)")]
        public static void PC()=>Run(false);
        static void Run(bool phone){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.ItemInteraction",true);EditorApplication.isPlaying=true;}
    }
}
#endif
