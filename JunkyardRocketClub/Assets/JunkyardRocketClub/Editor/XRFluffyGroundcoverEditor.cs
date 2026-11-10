#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static Texture2D PrepareMeadowGroundTexture()
        {
            const string target=VegetationFolder+"/MeadowGround.png";
            const string source="Assets/3D set of stylized nature - GHIBLI style/Art/Textures/Grass_ground_Base_Color.png";
            if(!File.Exists(target))File.Copy(source,target);
            AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(target);
            importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.alphaSource=TextureImporterAlphaSource.None;
            importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.mipMapBias=0;
            importer.wrapMode=TextureWrapMode.Repeat;importer.maxTextureSize=1024;importer.isReadable=false;
            importer.textureCompression=TextureImporterCompression.Compressed;
            foreach(var platform in new[]{"Android","iPhone"})
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name=platform,overridden=true,maxTextureSize=1024,format=TextureImporterFormat.ASTC_6x6});
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Texture2D>(target);
        }
        static void ConfigureFluffyCover(XRAssemblySceneLayout layout,Bounds clubhouse,XRMeadowStyle style)
        {
            // Retain asset GUIDs/references while replacing the rejected shell fur
            // with 84 sparse, opaque grass tufts. No hair arrays or dither masks.
            var verts=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var roots=new List<Vector4>();var indices=new List<int>();
            var random=new System.Random(971146);float R()=>(float)random.NextDouble();int tufts=0;
            for(int attempt=0;tufts<84&&attempt<12000;attempt++)
            {
                float x=(R()*2-1)*.64f,z=(R()*2-1)*.52f,r=new Vector2(x/.59f,z/.475f).magnitude;
                float path=new Vector2(x/.405f,z/.315f).magnitude;
                if(r>1.04f||new Vector2(x/.315f,z/.238f).magnitude<1.17f||Mathf.Abs(path-1)<.085f||clubhouse.Contains(new Vector3(x,clubhouse.center.y,z)))continue;
                float y=r<.985f?.0288f:Mathf.Lerp(.028f,.024f,Mathf.InverseLerp(.985f,1.035f,r));
                var root=new Vector3(x,y,z);float yaw=R()*Mathf.PI*2;
                for(int blade=0;blade<3;blade++)
                {
                    float angle=yaw+blade*2.1f,leafWidth=Mathf.Lerp(.003f,.0048f,R()),height=Mathf.Lerp(.008f,.014f,R());
                    var side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));var forward=new Vector3(-side.z,0,side.x);
                    int first=verts.Count;
                    for(int row=0;row<3;row++)for(int edge=0;edge<2;edge++)
                    {
                        float t=row*.36f,w=row==0?.65f:row==1?1:.60f;
                        verts.Add(root+Vector3.up*(height*t)+forward*(height*t*t*.26f)+side*((edge==0?-1:1)*leafWidth*w*.5f));
                        normals.Add((Vector3.up+forward*.22f).normalized);uv.Add(new Vector2(edge,t));roots.Add(new Vector4(root.x,root.y,root.z,leafWidth));
                    }
                    verts.Add(root+Vector3.up*height+forward*height*.26f);normals.Add((Vector3.up+forward*.22f).normalized);uv.Add(new Vector2(.5f,1));roots.Add(new Vector4(root.x,root.y,root.z,leafWidth));
                    indices.AddRange(new[]{first,first+2,first+1,first+1,first+2,first+3,first+2,first+4,first+3,first+3,first+4,first+5,first+4,first+6,first+5});
                }
                tufts++;
            }
            string meshPath=ParkFolder+"/Meshes/FluffyGroundcover.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh){mesh=new Mesh{name="FluffyGroundcover"};AssetDatabase.CreateAsset(mesh,meshPath);}
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt16;mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(2,roots);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.04f);mesh.bounds=bounds;mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
            var shader=Shader.Find("JRC/XR/Sparse Ground Grass");if(!shader)throw new InvalidOperationException("Sparse grass shader is missing.");
            string materialPath=VegetationFolder+"/FluffyGroundcover.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}material.shader=shader;material.shaderKeywords=Array.Empty<string>();
            // Drop the old fur-volume reference so player startup no longer loads it.
            var serialized=new SerializedObject(material);serialized.FindProperty("m_SavedProperties.m_TexEnvs").ClearArray();serialized.ApplyModifiedPropertiesWithoutUndo();
            material.SetColor("_RootColor",style.ground);material.SetColor("_TipColor",Color.Lerp(style.ground,style.tip,.5f));material.renderQueue=-1;EditorUtility.SetDirty(material);
            var field=layout.GetComponent<XRMeadowField>();var renderer=field.fluffyCover;
            if(!renderer){var go=new GameObject("Meadow · sparse grass");go.layer=2;go.transform.SetParent(layout.diorama.Root,false);go.AddComponent<MeshFilter>();renderer=go.AddComponent<MeshRenderer>();field.fluffyCover=renderer;}
            renderer.GetComponent<MeshFilter>().sharedMesh=mesh;renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.enabled=true;
            if(field.pointGrass)field.pointGrass.enabled=false;if(field.grassRenderer)field.grassRenderer.enabled=false;
            Directory.CreateDirectory(SoftGrassOutput);File.WriteAllText(Path.Combine(SoftGrassOutput,"mesh.json"),"{\"technique\":\"mipmapped ground texture and sparse opaque tufts\",\"shells\":0,\"tufts\":"+tufts+",\"triangles\":"+indices.Count/3+",\"vertices\":"+verts.Count+"}");
        }
    }
}
#endif
