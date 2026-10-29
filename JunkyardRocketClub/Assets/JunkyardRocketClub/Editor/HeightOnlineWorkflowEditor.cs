#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightOnlineWorkflowEditor
    {
        const string Key="JRC.OnlineWorkflow";
        static HeightOnlineWorkflowEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false)){SessionState.SetBool(Key,false);EditorApplication.delayCall+=()=>new GameObject("Real online workflow validation").AddComponent<HeightOnlineWorkflowPlayCheck>().Begin(async run=>(await HeightDevelopmentVerifier.VerifyNext(run))?.status=="verified");}};}
        [MenuItem("Junkyard Rocket Club/Online Rankings/Real UI flow - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Online Rankings/Real UI flow - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool phone)
        {
            if(EditorApplication.isPlaying)return;
            var font=AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>("Assets/JunkyardRocketClub/Art/Fonts/ClubUIChinese.asset");var copy=string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub/Runtime","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText));font.TryAddCharacters(new string(copy.Where(c=>c>=' ').Distinct().ToArray()),out string missing);
            EditorUtility.SetDirty(font);foreach(var atlas in font.atlasTextures)EditorUtility.SetDirty(atlas);AssetDatabase.SaveAssets();
            HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
