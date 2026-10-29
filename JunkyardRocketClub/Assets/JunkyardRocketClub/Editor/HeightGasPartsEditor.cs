#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightGasPartsEditor
    {
        static HeightGasPartsEditor(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.GasParts",false))
            {SessionState.SetBool("JRC.GasParts",false);EditorApplication.delayCall+=()=>new GameObject("Gas model and functional parts validation").AddComponent<HeightGasPartsValidation>().Begin();}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Gas and parts - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Gas and parts - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool phone)
        {
            if(EditorApplication.isPlaying)return;
            var font=AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>("Assets/JunkyardRocketClub/Art/Fonts/ClubUIChinese.asset");
            string text=string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub/Runtime","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText))+
                File.ReadAllText("Assets/JunkyardRocketClub/Resources/HeightParts.json")+File.ReadAllText("Assets/JunkyardRocketClub/Resources/HeightCareerRules.json");
            font.TryAddCharacters(new string(text.Where(c=>c>=' ').Distinct().ToArray()),out string missing);
            if(!string.IsNullOrEmpty(missing))Debug.LogWarning("Gas parts font missing: "+missing);
            EditorUtility.SetDirty(font);foreach(var atlas in font.atlasTextures)EditorUtility.SetDirty(atlas);AssetDatabase.SaveAssets();
            HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.GasParts",true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
