#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopWorldTools
    {
        [MenuItem("Junkyard Rocket Club/Polish/Configure atmospheric sky lookups")]
        public static void ConfigureAtmosphere()
        {
            AssetDatabase.Refresh();
            foreach(string name in new[]{"DaylightLow","DaylightHigh"})
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/JunkyardRocketClub/Resources/Atmosphere/"+name+".hdr");
                if(!importer)throw new System.InvalidOperationException("Bake the atmospheric sky lookups first.");
                importer.textureShape=TextureImporterShape.Texture2D;importer.textureType=TextureImporterType.Default;importer.sRGBTexture=false;importer.isReadable=true;
                importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=512;importer.SaveAndReimport();
            }
        }
    }
}
#endif
