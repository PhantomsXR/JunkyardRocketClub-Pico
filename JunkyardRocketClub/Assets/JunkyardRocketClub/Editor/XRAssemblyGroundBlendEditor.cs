#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string AssemblyGroundBlendOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAssemblyGroundBlend"));
        static readonly Vector4 AssemblyBlendRect=new Vector4(-.8f,-.68f,1.6f,1.36f);
        const string AssemblyBlendTexture=ParkFolder+"/MeadowVegetation/SandGrassBlend.png";

        static bool[] RasterAssemblySand(MeshRenderer renderer,Transform root,int size)
        {
            var shape=renderer.GetComponent<MeshFilter>().sharedMesh;var covered=new bool[size*size];
            var toRoot=root.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
            using(var snapshot=MeshUtility.AcquireReadOnlyMeshData(shape))
            using(var vertices=new NativeArray<Vector3>(shape.vertexCount,Allocator.Temp))
            {
                var data=snapshot[0];data.GetVertices(vertices);var points=new Vector2[vertices.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=toRoot.MultiplyPoint3x4(vertices[i]);
                    points[i]=new Vector2((p.x-AssemblyBlendRect.x)/AssemblyBlendRect.z*size-.5f,(p.z-AssemblyBlendRect.y)/AssemblyBlendRect.w*size-.5f);
                }
                bool wide=data.indexFormat==IndexFormat.UInt32;
                var narrowIndices=wide?default:data.GetIndexData<ushort>();var wideIndices=wide?data.GetIndexData<uint>():default;
                float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
                for(int slot=0;slot<data.subMeshCount;slot++)
                {
                    var sub=data.GetSubMesh(slot);if(sub.topology!=MeshTopology.Triangles)continue;
                    int Index(int i)=>sub.baseVertex+(wide?(int)wideIndices[i]:narrowIndices[i]);
                    for(int t=sub.indexStart;t<sub.indexStart+sub.indexCount;t+=3)
                    {
                        var a=points[Index(t)];var b=points[Index(t+1)];var c=points[Index(t+2)];float area=Cross(b-a,c-a);if(Mathf.Abs(area)<.00001f)continue;
                        int x0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,b.x,c.x)),0,size-1),x1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,b.x,c.x)),0,size-1);
                        int z0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,b.y,c.y)),0,size-1),z1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y,b.y,c.y)),0,size-1);
                        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                        {
                            var p=new Vector2(x,z);float u=Cross(b-p,c-p)/area,v=Cross(c-p,a-p)/area;
                            if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)covered[z*size+x]=true;
                        }
                    }
                }
            }
            return covered;
        }

        static float[] AssemblyEdgeDistance(bool[] coverage,int size,bool toSand)
        {
            var distance=new float[coverage.Length];float dx=AssemblyBlendRect.z/size,dz=AssemblyBlendRect.w/size,diagonal=Mathf.Sqrt(dx*dx+dz*dz);
            for(int i=0;i<distance.Length;i++)distance[i]=coverage[i]==toSand?0:100;
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                int i=z*size+x;float d=distance[i];
                if(x>0)d=Mathf.Min(d,distance[i-1]+dx);
                if(z>0)
                {
                    d=Mathf.Min(d,distance[i-size]+dz);
                    if(x>0)d=Mathf.Min(d,distance[i-size-1]+diagonal);
                    if(x+1<size)d=Mathf.Min(d,distance[i-size+1]+diagonal);
                }
                distance[i]=d;
            }
            for(int z=size-1;z>=0;z--)for(int x=size-1;x>=0;x--)
            {
                int i=z*size+x;float d=distance[i];
                if(x+1<size)d=Mathf.Min(d,distance[i+1]+dx);
                if(z+1<size)
                {
                    d=Mathf.Min(d,distance[i+size]+dz);
                    if(x>0)d=Mathf.Min(d,distance[i+size-1]+diagonal);
                    if(x+1<size)d=Mathf.Min(d,distance[i+size+1]+diagonal);
                }
                distance[i]=d;
            }
            return distance;
        }

        static Texture2D BakeAssemblySandBlend(MeshRenderer sand,Transform root)
        {
            const int size=1024;var coverage=RasterAssemblySand(sand,root,size);
            if(coverage.Count(v=>v)<1000)throw new InvalidOperationException("The walking path projection is empty.");
            var toSand=AssemblyEdgeDistance(coverage,size,true);var toGrass=AssemblyEdgeDistance(coverage,size,false);
            var colors=new Color32[size*size];float halfPixel=Mathf.Min(AssemblyBlendRect.z,AssemblyBlendRect.w)/size*.5f;
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                int i=z*size+x;float px=AssemblyBlendRect.x+(x+.5f)/size*AssemblyBlendRect.z,pz=AssemblyBlendRect.y+(z+.5f)/size*AssemblyBlendRect.w;
                float d=coverage[i]?-toGrass[i]+halfPixel:toSand[i]-halfPixel;
                // Store distance, not a cutout or a sharpened coverage mask.
                // The shader controls the continuous feather width in metres.
                // Broad, subtle variation bends the gradient without fragments
                // of high-contrast grass interrupting the clear walking strip.
                float patches=(Mathf.PerlinNoise(px*12+31.2f,pz*12+8.6f)-.5f)*.005f
                    +(Mathf.PerlinNoise(px*28+11.7f,pz*28+53.4f)-.5f)*.003f;
                byte value=(byte)Mathf.RoundToInt(Mathf.Clamp01(.5f+(d+patches)/.128f)*255);colors[i]=new Color32(value,value,value,255);
            }
            var image=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try{image.SetPixels32(colors);image.Apply();File.WriteAllBytes(AssemblyBlendTexture,image.EncodeToPNG());}
            finally{UnityEngine.Object.DestroyImmediate(image);}
            AssetDatabase.ImportAsset(AssemblyBlendTexture,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(AssemblyBlendTexture);
            importer.textureType=TextureImporterType.Default;importer.sRGBTexture=false;importer.alphaSource=TextureImporterAlphaSource.None;
            importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.mipMapBias=0;importer.wrapMode=TextureWrapMode.Clamp;
            importer.maxTextureSize=size;importer.isReadable=false;importer.textureCompression=TextureImporterCompression.CompressedHQ;
            foreach(string platform in new[]{"Android","iPhone"})
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name=platform,overridden=true,maxTextureSize=size,format=TextureImporterFormat.ASTC_6x6,compressionQuality=100});
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AssemblyBlendTexture);
        }

        static Material AssemblyBlendedMaterial(string name,Material meadow,Color sand,Texture2D blend)
        {
            string path=ParkFolder+"/Materials/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(meadow){name=name};AssetDatabase.CreateAsset(material,path);}
            material.shader=Shader.Find("JRC/XR/Meadow Surface");material.shaderKeywords=Array.Empty<string>();
            material.SetColor("_BaseColor",meadow.GetColor("_BaseColor"));material.SetColor("_LightColor",meadow.GetColor("_LightColor"));
            material.SetTexture("_GroundMap",meadow.GetTexture("_GroundMap"));material.SetFloat("_GroundTiling",meadow.GetFloat("_GroundTiling"));material.SetFloat("_GroundDetail",meadow.GetFloat("_GroundDetail"));
            material.SetTexture("_SandBlendMap",blend);material.SetVector("_SandBlendRect",AssemblyBlendRect);material.SetColor("_SandColor",sand);material.SetFloat("_SandBlend",1);
            material.SetFloat("_SandInnerFeather",.006f);material.SetFloat("_SandOuterFeather",.018f);
            material.SetFloat("_Feather",0);material.SetFloat("_ZWrite",1);material.renderQueue=2010;material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }

        static void SetAssemblyGroundMaterials(Transform root,Material grass,Material sand)
        {
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material=r.name=="Park · Meadow"?grass:r.name=="Park · Sand"?sand:null;if(!material)continue;
                r.sharedMaterials=Enumerable.Repeat(material,r.sharedMaterials.Length).ToArray();EditorUtility.SetDirty(r);
                if(PrefabUtility.IsPartOfPrefabInstance(r))PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        static void ApplyAssemblyGroundBlend()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before changing the assembly ground materials.");
            if(EditorSceneManager.GetActiveScene().path!=AssemblyScene)throw new InvalidOperationException("Open XRAssemblyWorkshop first.");
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();var root=layout.diorama.Root;
            var field=layout.GetComponent<XRMeadowField>();
            var transforms=root.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
            var meshes=root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f=>f,f=>f.sharedMesh);
            string Hash(string path){using var sha=SHA256.Create();return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}
            var terrainFiles=Directory.GetFiles("Assets/JunkyardRocketClub/Art/Terrain/LakePark","*",SearchOption.AllDirectories)
                .Concat(new[]{"Assets/JunkyardRocketClub/Scenes/XRTerrainGroundAuthoring.unity"}).ToDictionary(p=>p,p=>Hash(p));
            Directory.CreateDirectory(AssemblyGroundBlendOutput);
            float oldTime=field.previewTime;field.previewTime=0;field.RefreshPreview();
            try
            {
                var meadow=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Meadow.mat");
                var originalSand=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Sand.mat");
                var before=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Park · Meadow"||r.name=="Park · Sand").ToDictionary(r=>r,r=>r.sharedMaterials);
                try
                {
                    foreach(var r in before.Keys)r.sharedMaterials=Enumerable.Repeat(r.name=="Park · Meadow"?meadow:originalSand,r.sharedMaterials.Length).ToArray();
                    CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"01-before-overview",AssemblyGroundBlendOutput);
                    CaptureSoftGrass(field,root,new Vector3(-.29f,.032f,-.22f),new Vector3(.06f,.25f,-.30f),"02-before-transition",AssemblyGroundBlendOutput);
                }
                finally{foreach(var entry in before)entry.Key.sharedMaterials=entry.Value;}
                var sandRenderer=root.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="Park · Sand");
                var blend=BakeAssemblySandBlend(sandRenderer,root);
                var sandColor=originalSand.GetColor("_BaseColor");
                var grassMaterial=AssemblyBlendedMaterial("MeadowGroundBlend",meadow,sandColor,blend);
                var sandMaterial=AssemblyBlendedMaterial("SandGroundBlend",meadow,sandColor,blend);
                grassMaterial.SetFloat("_RoadGrounding",0);sandMaterial.SetFloat("_RoadGrounding",1);
                var sandToGround=root.worldToLocalMatrix*sandRenderer.transform.localToWorldMatrix;
                sandMaterial.SetVector("_SandRootY",sandToGround.GetRow(1));
                sandMaterial.SetVector("_SandUpOS",sandToGround.inverse.MultiplyVector(Vector3.up));
                SetAssemblyGroundMaterials(root,grassMaterial,sandMaterial);
                var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
                try{SetAssemblyGroundMaterials(prefab.GetComponent<XRAssemblySceneLayout>().diorama.Root,grassMaterial,sandMaterial);PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);EditorSceneManager.SaveScene(layout.gameObject.scene);
                field.RefreshPreview();
                CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"03-after-overview",AssemblyGroundBlendOutput);
                CaptureSoftGrass(field,root,new Vector3(-.29f,.032f,-.22f),new Vector3(.06f,.25f,-.30f),"04-after-transition",AssemblyGroundBlendOutput);
                CaptureSoftGrass(field,root,new Vector3(-.29f,.032f,-.22f),new Vector3(.04f,.07f,-.25f),"05-after-low-angle",AssemblyGroundBlendOutput);
                var checks=new List<string>();void Check(bool pass,string message)=>checks.Add((pass?"PASS ":"FAIL ")+message);
                Check(transforms.Count==root.GetComponentsInChildren<Transform>(true).Length&&transforms.All(p=>p.Key&&p.Key.localPosition==p.Value.localPosition&&p.Key.localRotation==p.Value.localRotation&&p.Key.localScale==p.Value.localScale),"All existing landscape objects and transforms are preserved");
                Check(meshes.All(p=>p.Key&&p.Key.sharedMesh==p.Value),"All existing meshes are preserved; no geometry or grass was added");
                Check(terrainFiles.All(p=>Hash(p.Key)==p.Value),"Terrain authoring scene and all Terrain assets are unchanged");
                Check(blend.mipmapCount>1&&blend.filterMode==FilterMode.Trilinear&&!blend.isReadable,"Blend mask is mipmapped, trilinear and has no CPU copy");
                Check(grassMaterial.GetTexture("_SandBlendMap")==sandMaterial.GetTexture("_SandBlendMap")&&grassMaterial.GetColor("_BaseColor")==sandMaterial.GetColor("_BaseColor"),"Road and grass sample the same local mask, colors and illumination across their mesh seam");
                Check(grassMaterial.GetFloat("_RoadGrounding")==0&&sandMaterial.GetFloat("_RoadGrounding")==1,"Only the raised sand surface is grounded by the vertex shader; source meshes stay intact");
                var shader=grassMaterial.shader;Check(shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Blended ground shader compiles on "+SystemInfo.graphicsDeviceType);
                var prefabRoot=AssetDatabase.LoadAssetAtPath<GameObject>(StagePrefab);
                Check(prefabRoot.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Park · Sand").All(r=>r.sharedMaterial==sandMaterial),"Production stage prefab retains the same blended road material");
                File.WriteAllLines(Path.Combine(AssemblyGroundBlendOutput,"validation.txt"),checks);
                if(checks.Any(c=>c.StartsWith("FAIL ")))throw new InvalidOperationException("Assembly material blend checks failed; see "+AssemblyGroundBlendOutput);
            }
            finally{field.previewTime=oldTime;field.RefreshPreview();}
        }
    }
}
#endif
