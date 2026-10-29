#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightExperimentEditor
    {
        static HeightExperimentEditor()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Experiments",false))
                {SessionState.SetBool("JRC.Experiments",false);EditorApplication.delayCall+=()=>new GameObject("Experiment feedback validation").AddComponent<HeightExperimentValidation>().Begin(WorkshopPhonePreview.SetSize);}
            };
        }
        [MenuItem("Junkyard Rocket Club/Validation/Experiment loop - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Experiment loop - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool mobile)
        {
            if(EditorApplication.isPlaying)return;
            var font=AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>("Assets/JunkyardRocketClub/Art/Fonts/ClubUIChinese.asset");
            string text=string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub/Runtime","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText))+
                File.ReadAllText("Assets/JunkyardRocketClub/Resources/HeightCareerRules.json");
            font.TryAddCharacters(new string(text.Where(c=>c>=' ').Distinct().ToArray()),out string missing);
            if(!string.IsNullOrEmpty(missing))Debug.LogWarning("Experiment font missing: "+missing);
            EditorUtility.SetDirty(font);foreach(var atlas in font.atlasTextures)EditorUtility.SetDirty(atlas);AssetDatabase.SaveAssets();
            HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,mobile);WorkshopPhonePreview.SetSize(mobile?1334:1600,mobile?750:900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.Experiments",true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
