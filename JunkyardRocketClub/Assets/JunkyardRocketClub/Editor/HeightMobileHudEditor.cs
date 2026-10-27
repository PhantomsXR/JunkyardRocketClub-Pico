#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightMobileHudEditor
    {
        static HeightMobileHudEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.PhoneHud",false)){SessionState.SetBool("JRC.PhoneHud",false);EditorApplication.delayCall+=()=>new GameObject("Phone HUD density and feedback validation").AddComponent<HeightMobileHudValidation>().Begin();}};}
        public static void Wide()=>Run(false);public static void Compact()=>Run(true);
        static void Run(bool compact){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);WorkshopPhonePreview.SetSize(compact?1334:2532,compact?750:1170);SessionState.SetBool("JRC.PhoneHud",true);EditorApplication.isPlaying=true;}
    }
}
#endif
