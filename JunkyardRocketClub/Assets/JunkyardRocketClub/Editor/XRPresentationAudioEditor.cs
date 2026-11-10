#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string PresentationAudioFolder="Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio";
        static void ImportXRPresentationAudio()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play before importing presentation audio.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(string path in Directory.GetFiles(PresentationAudioFolder,"*.wav",SearchOption.AllDirectories))
            {
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);bool music=Path.GetFileName(path)=="clubhouse-afternoon.wav",wind=Path.GetFileName(path)=="meadow-wind-bed.wav",foley=path.Contains("/SFX/");
                importer.forceToMono=!music&&!wind;var settings=new SerializedObject(importer);var normalize=settings.FindProperty("m_Normalize")??settings.FindProperty("normalize");if(normalize!=null){normalize.boolValue=false;settings.ApplyModifiedPropertiesWithoutUndo();}
                importer.loadInBackground=music;var sample=importer.defaultSampleSettings;sample.loadType=music?AudioClipLoadType.Streaming:AudioClipLoadType.DecompressOnLoad;sample.compressionFormat=music?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;sample.quality=.65f;sample.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;sample.preloadAudioData=!music;importer.defaultSampleSettings=sample;importer.SaveAndReimport();
            }
            string destination=PresentationAudioFolder+"/PresentationAudio.asset";var bank=AssetDatabase.LoadAssetAtPath<XRPresentationAudioBank>(destination);if(!bank){bank=ScriptableObject.CreateInstance<XRPresentationAudioBank>();AssetDatabase.CreateAsset(bank,destination);}
            AudioClip Clip(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(PresentationAudioFolder+"/"+name+".wav");
            bank.music=Clip("clubhouse-afternoon");bank.water=Clip("pond-water-bed");bank.wind=Clip("meadow-wind-bed");bank.birds=new[]{Clip("forest-bird-phrase"),Clip("forest-bird-phrase-1"),Clip("forest-bird-phrase-2")};
            bank.sfx=Directory.GetFiles(PresentationAudioFolder+"/SFX","*.wav").OrderBy(p=>p).Select(path=>new XRPresentationAudioBank.Cue{key=Path.GetFileNameWithoutExtension(path),clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path)}).ToArray();EditorUtility.SetDirty(bank);AssetDatabase.SaveAssetIfDirty(bank);
        }
    }
}
#endif
