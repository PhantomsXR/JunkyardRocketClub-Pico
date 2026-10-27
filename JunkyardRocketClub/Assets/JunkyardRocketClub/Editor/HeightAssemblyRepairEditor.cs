#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightAssemblyRepairEditor
    {
        static HeightAssemblyRepairEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.AssemblyRepair",false)){SessionState.SetBool("JRC.AssemblyRepair",false);EditorApplication.delayCall+=()=>new GameObject("Assembly repair regression").AddComponent<HeightAssemblyRepairValidation>().Begin();}};}
        public static void PC()=>Run(false);public static void Mobile()=>Run(true);public static void MobileCompact()=>Run(true,true);
        static void Run(bool mobile,bool compact=false){if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?(compact?1334:2532):1600,mobile?(compact?750:1170):900);SessionState.SetBool("JRC.AssemblyRepair",true);EditorApplication.isPlaying=true;}
    }
}
#endif
