#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class WorkshopP0Tools
    {
        const string Pending="JRC.P0.Validation";
        static WorkshopP0Tools(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Junkyard Rocket Club/P0/Validate playable prototype")]
        public static void Validate()
        {
            if(EditorApplication.isPlaying){Debug.LogWarning("Exit Play Mode before starting validation.");return;}
            BakeFonts();SessionState.SetBool(Pending,true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/P0/Validate existing workshop flow")]
        public static void Regression()
        {
            if(EditorApplication.isPlaying)return;
            SessionState.SetBool("JRC.P0.Regression",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/P1/Validate designs and flight comparison")]
        public static void ValidateP1()
        {
            if(EditorApplication.isPlaying)return;
            BakeFonts();SessionState.SetBool("JRC.P1.Validation",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/P2/Validate repeat trials showcase and ring")]
        public static void ValidateP2()
        {
            if(EditorApplication.isPlaying)return;BakeFonts();SessionState.SetBool("JRC.P2.Validation",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/UX/Validate existing layout interaction fixes")]
        public static void ValidateUX()
        {if(EditorApplication.isPlaying)return;BakeFonts();SessionState.SetBool("JRC.UX.Validation",true);EditorApplication.isPlaying=true;}
        [MenuItem("Junkyard Rocket Club/Flight/Validate visuals and audio")]
        public static void ValidateFlightFeedback()
        {
            if(EditorApplication.isPlaying)return;
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);SessionState.SetBool("JRC.FlightFeedback.Validation",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Junkyard Rocket Club/Assembly/Validate visibility and touch UX")]
        public static void ValidateSpatialUI()
        {
            if(EditorApplication.isPlaying)return;
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);SessionState.SetBool("JRC.SpatialUI.Validation",true);EditorApplication.isPlaying=true;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredPlayMode)return;
            EditorApplication.delayCall+=()=>
            {
                if(SessionState.GetBool("JRC.FlightFeedback.Validation",false))
                {SessionState.SetBool("JRC.FlightFeedback.Validation",false);new GameObject("Flight feedback validation").AddComponent<WorkshopFlightFeedbackValidation>().Begin();}
                if(SessionState.GetBool("JRC.SpatialUI.Validation",false))
                {SessionState.SetBool("JRC.SpatialUI.Validation",false);new GameObject("Spatial UI validation").AddComponent<WorkshopSpatialUIValidation>().Begin();}
                if(SessionState.GetBool("JRC.UX.Validation",false))
                {SessionState.SetBool("JRC.UX.Validation",false);new GameObject("UX validation").AddComponent<WorkshopUXValidation>().Begin();}
                if(SessionState.GetBool("JRC.P2.Validation",false))
                {SessionState.SetBool("JRC.P2.Validation",false);new GameObject("P2 validation").AddComponent<WorkshopP2Validation>().Begin();}
                if(SessionState.GetBool("JRC.P1.Validation",false))
                {SessionState.SetBool("JRC.P1.Validation",false);new GameObject("P1 validation").AddComponent<WorkshopP1Validation>().Begin();}
                if(SessionState.GetBool(Pending,false))
                {SessionState.SetBool(Pending,false);new GameObject("P0 validation").AddComponent<WorkshopP0Validation>().Begin();}
                if(SessionState.GetBool("JRC.P0.Regression",false))
                {SessionState.SetBool("JRC.P0.Regression",false);new GameObject("Workshop regression").AddComponent<WorkshopPlayValidation>().Begin();}
            };
        }
        [MenuItem("Junkyard Rocket Club/P0/Bake task and report fonts")]
        public static void BakeFonts()
        {
            WorkshopFontBuilder.Bake();
            var font=AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>("Assets/JunkyardRocketClub/Art/Fonts/ClubUIChinese.asset");
            string text=string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub/Runtime","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText))+string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub/Resources","*",SearchOption.AllDirectories).Where(p=>p.EndsWith(".json")||p.EndsWith(".uxml")).Select(File.ReadAllText));
            font.TryAddCharacters(new string(text.Where(c=>c>=' ').Distinct().ToArray()),out string missing);
            EditorUtility.SetDirty(font);EditorUtility.SetDirty(font.material);foreach(var texture in font.atlasTextures)EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssets();Debug.Log("P0 fonts ready; missing: "+missing);
        }
    }
}
#endif
