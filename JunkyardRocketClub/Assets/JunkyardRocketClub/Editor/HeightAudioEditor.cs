#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightAudioEditor
    {
        static HeightAudioEditor(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);SessionState.SetBool("JRC.TutorialFixtureBoot",false);}
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.AudioPolish",false))
            {SessionState.SetBool("JRC.AudioPolish",false);EditorApplication.delayCall+=()=>new GameObject("Audio polish validation").AddComponent<HeightAudioValidation>().Begin();}
        };}
        [MenuItem("Junkyard Rocket Club/Audio/Import polished bank (no build)")]
        public static void Import()
        {
            if(EditorApplication.isPlaying)return;AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            const string root="Assets/JunkyardRocketClub/";var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(root+"Data/WorkshopAssets.asset");
            var entries=assets.references.ToList();
            foreach(string path in Directory.GetFiles(root+"Audio","*.wav"))
            {
                if(Path.GetFileNameWithoutExtension(path)=="lakeside-ambience")continue;
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);importer.forceToMono=true;
                var serialized=new SerializedObject(importer);var normalize=serialized.FindProperty("m_Normalize")??serialized.FindProperty("normalize");if(normalize!=null){normalize.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();}
                importer.loadInBackground=false;var sample=importer.defaultSampleSettings;
                sample.compressionFormat=AudioCompressionFormat.PCM;sample.loadType=AudioClipLoadType.DecompressOnLoad;
                sample.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;sample.preloadAudioData=true;importer.defaultSampleSettings=sample;importer.SaveAndReimport();
                string key="Audio/"+Path.GetFileNameWithoutExtension(path);entries.RemoveAll(e=>e.key==key);entries.Add(new WorkshopAssets.Entry{key=key,asset=AssetDatabase.LoadAssetAtPath<AudioClip>(path)});
            }
            assets.references=entries.ToArray();EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
        }
        [MenuItem("Junkyard Rocket Club/Validation/Audio polish - PC (no build)")]public static void PC()=>Run(false);
        [MenuItem("Junkyard Rocket Club/Validation/Audio polish - Phone (no build)")]public static void Phone()=>Run(true);
        static void Run(bool phone)
        {
            if(EditorApplication.isPlaying)return;Import();HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.AudioPolish",true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
