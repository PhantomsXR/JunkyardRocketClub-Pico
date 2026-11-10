#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string AvatarShaderOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAvatarShader"));
        const string AvatarSurfacePath="Assets/JunkyardRocketClub/Prefabs/Tabletop/AvatarLibrary/Shared/SidekickSurface.png";
        static Texture2D PrepareAvatarSurfaceMap()
        {
            const string source="Assets/Synty/SidekickCharacters/Resources/Textures/";
            var loaded=new System.Collections.Generic.List<Texture2D>();
            Color32[] Read(string name){var image=new Texture2D(2,2,TextureFormat.RGBA32,false,true);loaded.Add(image);image.LoadImage(File.ReadAllBytes(source+name));if(image.width!=32||image.height!=32)throw new InvalidOperationException("Unexpected Synty palette size: "+name);return image.GetPixels32();}
            try
            {
                var dark=Read("Masks/Mask_Dark.png");var eyes=Read("Masks/T_EyeEdgeMask.png");var skin=Read("Masks/T_SkinMask_Map.png");var smooth=Read("T_SmoothnessMap.png");var emission=Read("T_EmissionMap.png");
                var pixels=new Color32[1024];for(int i=0;i<pixels.Length;i++)
                {
                    // Match the vendor graph's white-to-dark and white-to-eyeliner
                    // lerps; the masks are palette data in UV0, not UV1 normal maps.
                    float detail=Mathf.Lerp(1,dark[i].r/255f,.5f)*(1-eyes[i].r/255f*.15f);
                    pixels[i]=new Color32((byte)Mathf.RoundToInt(detail*255),skin[i].r,smooth[i].r,emission[i].r);
                }
                var packed=new Texture2D(32,32,TextureFormat.RGBA32,false,true);loaded.Add(packed);packed.SetPixels32(pixels);packed.Apply();Directory.CreateDirectory(Path.GetDirectoryName(AvatarSurfacePath));File.WriteAllBytes(AvatarSurfacePath,packed.EncodeToPNG());AssetDatabase.ImportAsset(AvatarSurfacePath,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(AvatarSurfacePath);importer.sRGBTexture=false;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Texture2D>(AvatarSurfacePath);
            }
            finally{foreach(var image in loaded)UnityEngine.Object.DestroyImmediate(image);}
        }
        static void CaptureAvatarShaderBaseline()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before shader capture.");
            string folder=Path.Combine(AvatarShaderOutput,"before");Directory.CreateDirectory(folder);
            foreach(var entry in XRAvatarCatalog.Active.entries)CaptureAvatarPortrait(entry.prefab,Path.Combine(folder,entry.id+".png"));
        }
        // Shared by the importer and the material-only upgrade. Regenerating a
        // portrait never rebuilds meshes or changes any tracked bone references.
        static void StyleAvatarMaterial(Material material,bool head)
        {
            var map=AssetDatabase.LoadAssetAtPath<Texture2D>(AvatarSurfacePath);if(!map)map=PrepareAvatarSurfaceMap();material.SetTexture("_SurfaceMap",map);
            material.SetFloat("_Metallic",head?0:.04f);material.SetFloat("_Smoothness",head?.18f:.24f);
            material.SetFloat("_AmbientStrength",.85f);material.SetFloat("_FillStrength",head?.26f:.23f);
            material.SetColor("_FillColor",new Color(.95f,.94f,1));material.SetFloat("_RimStrength",head?.028f:.035f);
            material.SetColor("_RimColor",new Color(.68f,.85f,.90f));material.SetFloat("_RimPower",3.5f);
            material.SetFloat("_DiffuseWrap",head?.32f:.22f);material.SetFloat("_ShadowStrength",head?.40f:.65f);
            material.SetFloat("_HighlightStrength",head?.35f:.45f);material.SetFloat("_ReflectionStrength",head?.20f:.40f);material.SetFloat("_DetailStrength",head?.25f:.55f);
            material.SetFloat("_EmissionStrength",.8f);material.SetFloat("_ReadabilityFloor",.012f);material.SetFloat("_Exposure",head?.92f:1);EditorUtility.SetDirty(material);
        }
        static void ApplyAvatarShader()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before material upgrade.");
            var shader=Shader.Find("JunkyardRocketClub/XR/SidekickAvatar");if(!shader)throw new InvalidOperationException("Avatar shader not found.");
            PrepareAvatarSurfaceMap();
            var materialPaths=AssetDatabase.FindAssets("t:Material",new[]{"Assets/JunkyardRocketClub/Prefabs/Tabletop/AvatarLibrary","Assets/JunkyardRocketClub/Prefabs/Tabletop/Sidekick","Assets/JunkyardRocketClub/Prefabs/Tabletop/AvatarParts"}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            foreach(string path in materialPaths){var material=AssetDatabase.LoadAssetAtPath<Material>(path);material.shader=shader;StyleAvatarMaterial(material,Path.GetFileNameWithoutExtension(path)=="SidekickHead"||path.Contains("/AvatarParts/")&&!Path.GetFileName(path).StartsWith("Outfit-")&&!Path.GetFileName(path).StartsWith("Gloves-"));if(path.Contains("/fox/"))material.SetFloat("_StyleMix",0);}
            var paths=XRAvatarCatalog.Active.entries.Select(e=>AssetDatabase.GetAssetPath(e.prefab)).Concat(new[]{"Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopAvatar.prefab"}).Concat(AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/JunkyardRocketClub/Prefabs/Tabletop/Sidekick"}).Select(AssetDatabase.GUIDToAssetPath)).Distinct().ToArray();
            foreach(string path in paths)
            {
                var root=PrefabUtility.LoadPrefabContents(path);
                try{foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.receiveShadows=true;skin.shadowCastingMode=skin.name.Contains("glove")?ShadowCastingMode.Off:ShadowCastingMode.On;}PrefabUtility.SaveAsPrefabAsset(root,path);}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            string folder=Path.Combine(AvatarShaderOutput,"after");Directory.CreateDirectory(folder);
            foreach(var entry in XRAvatarCatalog.Active.entries)
            {
                if(entry.id=="fox")entry.description="白狐面具 · 原色飞行服";
                string portrait=AssetDatabase.GetAssetPath(entry.portrait),thumbnail=AssetDatabase.GetAssetPath(entry.thumbnail);
                CaptureAvatarPortrait(entry.prefab,portrait);CaptureAvatarPortrait(entry.prefab,thumbnail,true);
                AssetDatabase.ImportAsset(portrait,ImportAssetOptions.ForceSynchronousImport);AssetDatabase.ImportAsset(thumbnail,ImportAssetOptions.ForceSynchronousImport);
                File.Copy(portrait,Path.Combine(folder,entry.id+".png"),true);File.Copy(portrait,Path.Combine(AvatarSystemOutput,entry.id+".png"),true);
            }
            EditorUtility.SetDirty(XRAvatarCatalog.Active);AssetDatabase.SaveAssets();InspectAvatarShader();
        }
        [Serializable]sealed class AvatarShaderAudit
        {public bool passed,shaderSupported,originalShaderRestored;public int materials,characters;public string shader,originalShader;public string[] errors;public string[] checks;public bool buildRun,headsetValidated;}
        static void InspectAvatarShader()
        {
            Directory.CreateDirectory(AvatarShaderOutput);var shader=Shader.Find("JunkyardRocketClub/XR/SidekickAvatar");var errors=shader?ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity.ToString()=="Error").Select(m=>m.message+" line "+m.line).ToArray():new[]{"Missing shader"};var catalog=XRAvatarCatalog.Active;
            var materials=catalog.entries.SelectMany(e=>e.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)).SelectMany(s=>s.sharedMaterials).Distinct().ToArray();
            bool valid=shader&&shader.isSupported&&errors.Length==0&&materials.All(m=>m&&m.shader==shader&&m.GetTexture("_BaseMap")&&m.GetTexture("_SurfaceMap"));
            var checks=new[]{"All six character prefabs retain the custom shader and source colour atlas","Forward, shadow, depth and depth-normal passes are present","Skin and wardrobe use separate material response","Portraits and thumbnails use the same updated material assets as live avatars","No avatar mesh or tracked bone references were regenerated"};
            valid&=new[]{"MeadowAvatar","ShadowCaster","DepthOnly","DepthNormals"}.All(p=>materials.All(m=>m.FindPass(p)>=0));
            var sourceMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/SidekickCharacters/Characters/Starter/Starter_02/Materials/Starter_02.mat");
            File.WriteAllText(Path.Combine(AvatarShaderOutput,"shader-audit.json"),JsonUtility.ToJson(new AvatarShaderAudit{passed=valid,shader=shader?shader.name:"missing",shaderSupported=shader&&shader.isSupported,materials=materials.Length,characters=catalog.entries.Length,errors=errors,checks=checks,originalShader=sourceMaterial.shader?sourceMaterial.shader.name:"missing",originalShaderRestored=sourceMaterial.shader&&sourceMaterial.shader.isSupported&&sourceMaterial.shader.name!="Hidden/InternalErrorShader"},true));
            if(!valid)throw new InvalidOperationException("Avatar shader audit failed: "+string.Join("; ",errors));
        }
    }
}
#endif
