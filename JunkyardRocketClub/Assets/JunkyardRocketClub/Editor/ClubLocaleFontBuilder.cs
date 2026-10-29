#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using CoreFont=UnityEngine.TextCore.Text.FontAsset;
namespace JunkyardRocketClub.Editor
{
    public static class ClubLocaleFontBuilder
    {
        const string Folder="Assets/JunkyardRocketClub/Resources/Localization/Fonts";
        [Serializable] public sealed class Report {public bool passed;public List<string> checks=new List<string>(),missing=new List<string>();}
        // These are exclusively generated Resources assets, referenced by path. Recreating them
        // avoids reopening Static atlases whose sourceFontFile is intentionally stripped.
        static void Save(UnityEngine.Object asset,string path,Material material,Texture2D[] textures)
        {
            if(AssetDatabase.LoadMainAssetAtPath(path))AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset,path);AssetDatabase.AddObjectToAsset(material,asset);
            foreach(var texture in textures)if(texture)AssetDatabase.AddObjectToAsset(texture,asset);EditorUtility.SetDirty(asset);
        }
        static CoreFont UI(Font source,string id,string characters,bool dynamic=false,int size=2048)
        {
            var asset=CoreFont.CreateFontAsset(source,48,6,GlyphRenderMode.SDFAA,size,size,UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic);
            asset.name=id;asset.isMultiAtlasTexturesEnabled=true;
            if(characters.Length>0)asset.TryAddCharacters(characters,out string ignored);
            // Unity 6.6 Advanced Text requires a dynamic UI font with its source retained.
            // Glyphs are still prewarmed; TMP world/export atlases may remain Static.
            Save(asset,Folder+"/"+id+".asset",asset.material,asset.atlasTextures);return asset;
        }
        static TMP_FontAsset TMP(Font source,string id,string characters,bool dynamic=false,int size=2048)
        {
            var asset=TMP_FontAsset.CreateFontAsset(source,48,6,GlyphRenderMode.SDFAA,size,size,AtlasPopulationMode.Dynamic,true);
            asset.name=id;if(characters.Length>0)asset.TryAddCharacters(characters,out string ignored);
            if(!dynamic)asset.atlasPopulationMode=AtlasPopulationMode.Static;
            Save(asset,Folder+"/"+id+".asset",asset.material,asset.atlasTextures);return asset;
        }
        [MenuItem("Junkyard Rocket Club/Localization/Prepare twelve language fonts (no build)")]
        public static void Bake()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Prepare fonts outside Play Mode");
            var report=new Report();Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Noto/NotoSansCJKsc-Regular.otf");
            var symbols=AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/STIX/STIXTwoMath-Regular.ttf");
            if(!source||!symbols)throw new InvalidOperationException("Bundled font sources are missing");
            var arrowsUI=UI(symbols,"arrows-UI","\u21B6\u21B7",size:512);var arrowsTMP=TMP(symbols,"arrows-TMP","\u21B6\u21B7",size:512);
            var namesUI=UI(source,"personal-names-UI","",true,1024);var namesTMP=TMP(source,"personal-names-TMP","",true,1024);
            foreach(string group in new[]{"zh-Hans","zh-Hant","ja","ko","latin"})
            {
                var codes=group=="latin"?ClubLocale.Codes.Where(c=>!new[]{"zh-Hans","zh-Hant","ja","ko"}.Contains(c)):new[]{group};
                string text=string.Join("",ClubLocale.NativeNames)+"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz .,:;!?%+-−×/()[]°²³↑↓←→›‹✓○●★☆…–—·";
                foreach(var code in codes)
                {
                    var asset=Resources.Load<TextAsset>("Localization/"+code);if(!asset)throw new InvalidOperationException("Missing locale "+code);
                    text+=string.Join("",JsonUtility.FromJson<ClubLocale.Table>(asset.text).entries.Select(e=>e.value));
                    var extra=Resources.Load<TextAsset>("Localization/Extra/"+code);if(extra)text+=string.Join("",JsonUtility.FromJson<ClubLocale.Table>(extra.text).entries.Select(e=>e.value));
                }
                text=new string(text.Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Distinct().ToArray());
                var ui=UI(source,group+"-UI",text);var tmp=TMP(source,group+"-TMP",text);
                ui.fallbackFontAssetTable=new List<CoreFont>{arrowsUI,namesUI};tmp.fallbackFontAssetTable=new List<TMP_FontAsset>{arrowsTMP,namesTMP};
                string missingUI=new string(text.Where(c=>!ui.HasCharacter(c)&&!arrowsUI.HasCharacter(c)).ToArray());
                string missingTMP=new string(text.Where(c=>!tmp.HasCharacter(c)&&!arrowsTMP.HasCharacter(c)).ToArray());
                if(missingUI.Length>0)report.missing.Add(group+" UI: "+missingUI);if(missingTMP.Length>0)report.missing.Add(group+" TMP: "+missingTMP);
                EditorUtility.SetDirty(ui);EditorUtility.SetDirty(tmp);report.checks.Add(group+": "+text.Length+" glyphs; UI="+ui.atlasTextures.Length+", TMP="+tmp.atlasTextures.Length);
            }
            AssetDatabase.SaveAssets();report.passed=report.missing.Count==0;Directory.CreateDirectory("../Design/LocalizationV28");File.WriteAllText("../Design/LocalizationV28/fonts.json",JsonUtility.ToJson(report,true));Debug.Log("LOCALE FONT PREPARATION passed="+report.passed);
        }
    }
}
#endif
