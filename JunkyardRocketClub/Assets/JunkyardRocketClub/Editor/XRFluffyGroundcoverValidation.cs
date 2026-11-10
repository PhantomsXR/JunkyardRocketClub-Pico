#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void VerifyFluffyGroundcover(XRMeadowField field,Action<bool,string> check)
        {
            var cover=field.fluffyCover;Directory.CreateDirectory(SoftGrassOutput);
            check(cover&&cover.enabled&&cover.gameObject.layer==2&&!cover.GetComponent<Collider>()&&cover.sharedMaterial.shader.name=="JRC/XR/Sparse Ground Grass","The decorative cover is sparse opaque grass; the shell-fur shader is not rendered");
            if(!cover)return;
            check(!field.grassRenderer.enabled&&(!field.pointGrass||!field.pointGrass.enabled),"Dense point grass and the legacy grass fallback are disabled");
            var mesh=cover.GetComponent<MeshFilter>().sharedMesh;int triangles=mesh.triangles.Length/3;
            int triangleBudget=mesh.name=="LayeredMeadowGrass"?6500:1500;
            check(triangles<=triangleBudget,"Authored sparse tufts stay within their triangle budget ("+triangleBudget+"): "+triangles);
            check(!AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(cover.sharedMaterial),true).Any(p=>p.Contains("CurvedFurVolume")||p.Contains("ShortPileDensity")),"The active material no longer references the fur texture arrays");
            var material=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Meadow.mat");var texture=material.GetTexture("_GroundMap") as Texture2D;
            check(texture&&texture.mipmapCount>1&&texture.filterMode==FilterMode.Trilinear&&texture.anisoLevel==4&&!texture.isReadable,"Ground colour uses mipmaps, trilinear filtering, 4x anisotropy and no CPU texture copy");
            var importer=texture?AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter:null;
            var mobile=importer?importer.GetPlatformTextureSettings("Android"):new TextureImporterPlatformSettings();
            check(importer&&mobile.overridden&&mobile.maxTextureSize==1024&&mobile.format==TextureImporterFormat.ASTC_6x6,"Android ground texture is limited to 1024 pixels and ASTC 6x6");
            var shader=Shader.Find("JRC/XR/Sparse Ground Grass");
            string source=File.ReadAllText(AssetDatabase.GetAssetPath(shader));
            check(!source.Contains("clip(")&&!source.Contains("discard")&&!source.Contains("AlphaToMask")&&!source.Contains("PileHash"),"Grass contains no alpha cutout, dither, stochastic coverage or fur volume sampling");
            File.WriteAllText(Path.Combine(SoftGrassOutput,"textured-meadow-budget.json"),"{\"grassTriangles\":"+triangles+",\"grassVertices\":"+mesh.vertexCount+",\"furShells\":0,\"groundTextureWidth\":"+(texture?texture.width:0)+",\"groundTextureMips\":"+(texture?texture.mipmapCount:0)+",\"editorGroundTextureMemoryBytes\":"+(texture?Profiler.GetRuntimeMemorySizeLong(texture):0)+",\"headsetTimingMeasured\":false}");
        }
    }
}
#endif
