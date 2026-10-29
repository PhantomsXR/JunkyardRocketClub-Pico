#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightRankingEditor
    {
        const string Key="JRC.RankingProbe";
        static HeightRankingEditor(){EditorApplication.playModeStateChanged+=state=>{
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.RankingBackground",false)){SessionState.SetBool("JRC.RankingBackground",false);EditorApplication.delayCall+=()=>new GameObject("Ranking design capture").AddComponent<HeightRankingValidation>().CaptureBackground();}
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
            {SessionState.SetBool(Key,false);EditorApplication.delayCall+=()=>new GameObject("Ranking scoring probe").AddComponent<HeightRankingValidation>().Begin();}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Ranking design background (no build)")]
        public static void Background()
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();WorkshopPhonePreview.SetSize(1600,900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.RankingBackground",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/Validation/Ranking scoring and repeatability (no build)")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();WorkshopPhonePreview.SetSize(1600,900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
