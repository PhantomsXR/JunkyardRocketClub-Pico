using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopFontBuilder
    {
        public static string Bake()
        {
            WorkshopEditorTextEvents.PurgeDestroyedTargets();
            const string path="Assets/JunkyardRocketClub/Art/Fonts/ClubChinese.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));AssetDatabase.Refresh();
            var asset=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if(!asset)
            {
                var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Noto/NotoSansCJKsc-Regular.otf");
                asset=TMP_FontAsset.CreateFontAsset(font,64,7,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,false);asset.name="Club Chinese";
                AssetDatabase.CreateAsset(asset,path);AssetDatabase.AddObjectToAsset(asset.material,asset);
                foreach(var texture in asset.atlasTextures)AssetDatabase.AddObjectToAsset(texture,asset);
            }
            var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Noto/NotoSansCJKsc-Regular.otf");
            typeof(TMP_FontAsset).GetProperty("SourceFont_EditorRef",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(asset,source);
            asset.atlasPopulationMode=AtlasPopulationMode.Dynamic;
            var text=string.Join("",Directory.GetFiles("Assets/JunkyardRocketClub","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText));
            text=new string(text.Where(c=>c>=' '&&c!='\u007f').Distinct().ToArray());
            text=new string(text.Where(c=>!asset.HasCharacter(c)).ToArray());string missing="";
            if(text.Length>0)asset.TryAddCharacters(text,out missing);asset.atlasPopulationMode=AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);EditorUtility.SetDirty(asset.material);foreach(var texture in asset.atlasTextures)EditorUtility.SetDirty(texture);AssetDatabase.SaveAssets();
            return "Chinese atlas: "+asset.characterTable.Count+" characters; missing: "+missing;
        }
    }
}
