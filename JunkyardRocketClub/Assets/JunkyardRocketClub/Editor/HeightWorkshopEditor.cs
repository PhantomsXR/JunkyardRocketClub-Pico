#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]
    public static class HeightWorkshopEditor
    {
        public const string Scene="Assets/JunkyardRocketClub/Scenes/HeightWorkshop.unity";
        const string Pending="JRC.Height.Validation";
        static HeightWorkshopEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Height.Competition",false)){SessionState.SetBool("JRC.Height.Competition",false);EditorApplication.delayCall+=()=>new GameObject("Competition validation").AddComponent<HeightCompetitionValidation>().Begin();}if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Height.Balance",false)){SessionState.SetBool("JRC.Height.Balance",false);EditorApplication.delayCall+=()=>new GameObject("Balance sweep").AddComponent<HeightBalanceSweep>().Begin();}if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Height.Structures",false)){SessionState.SetBool("JRC.Height.Structures",false);EditorApplication.delayCall+=()=>new GameObject("Structure validation").AddComponent<HeightStructureValidation>().Begin(SessionState.GetBool("JRC.Height.InputOnly",false));}if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=()=>new GameObject("Height career validation").AddComponent<HeightCareerValidation>().Begin();}};}
        [MenuItem("Junkyard Rocket Club/Height Club/Compare structure benchmarks")]
        public static void Competition(){if(EditorApplication.isPlaying)return;Open();SessionState.SetBool("JRC.Height.Competition",true);EditorApplication.isPlaying=true;}
        [MenuItem("Junkyard Rocket Club/Height Club/Sweep material balance")]
        public static void Balance(){if(EditorApplication.isPlaying)return;Open();SessionState.SetBool("JRC.Height.Balance",true);EditorApplication.isPlaying=true;}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate PC structures and library")]
        public static void StructuresPC()=>Structures(false);
        [MenuItem("Junkyard Rocket Club/Height Club/Validate mobile structures and library")]
        public static void StructuresMobile()=>Structures(true);
        [MenuItem("Junkyard Rocket Club/Height Club/Validate PC input only")]
        public static void InputPC()=>Structures(false,true);
        [MenuItem("Junkyard Rocket Club/Height Club/Validate mobile input only")]
        public static void InputMobile()=>Structures(true,true);
        [MenuItem("Junkyard Rocket Club/Height Club/Validate mobile wide input only")]
        public static void InputWide()=>Structures(true,true,true);
        static void Structures(bool mobile,bool inputOnly=false,bool wide=false)
        {if(EditorApplication.isPlaying)return;Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(wide?2532:mobile?1334:1600,wide?1170:mobile?750:900);WorkshopP0Tools.BakeFonts();SessionState.SetBool("JRC.Height.InputOnly",inputOnly);SessionState.SetBool("JRC.Height.Structures",true);EditorApplication.isPlaying=true;}
        [MenuItem("Junkyard Rocket Club/Height Club/Open cloned scene")]
        public static void Open()
        {if(EditorApplication.isPlaying)return;if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;EditorSceneManager.OpenScene(Scene);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate PC career")]
        public static void ValidatePC(){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);Validate();}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate mobile career")]
        public static void ValidateMobile(){Validate(true);}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate mobile wide")]
        public static void ValidateWide(){Validate(true,true);}
        [MenuItem("Junkyard Rocket Club/Height Club/Validate three step progression")]
        public static void Validate()=>Validate(false);
        static void Validate(bool mobile,bool wide=false)
        {if(EditorApplication.isPlaying)return;Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(wide?2532:mobile?1334:1600,wide?1170:mobile?750:900);WorkshopP0Tools.BakeFonts();SessionState.SetBool(Pending,true);EditorApplication.isPlaying=true;}
    }
}
#endif
