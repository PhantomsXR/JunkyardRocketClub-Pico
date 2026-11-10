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
        static readonly string WaterShoreOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAssemblyWaterShore"));
        const string PondBedMeshPath=ParkFolder+"/Meshes/PondShallowBed.asset";

        static Mesh BuildPondShallowBed(MeshRenderer renderer,Transform root,out int originalCount,out int bedTriangles)
        {
            // Always read the original imported water, so regeneration cannot
            // append another bed. Imported geometry and shoreline UVs stay intact.
            var source=AssetDatabase.LoadAllAssetsAtPath(ParkFolder+"/Pond.fbx").OfType<Mesh>().Single(m=>m.vertexCount>4);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var waterIndices=new List<int>();
            using(var snapshot=MeshUtility.AcquireReadOnlyMeshData(source))
            using(var points=new NativeArray<Vector3>(source.vertexCount,Allocator.Temp))
            using(var texcoords=new NativeArray<Vector2>(source.vertexCount,Allocator.Temp))
            {
                var data=snapshot[0];data.GetVertices(points);data.GetUVs(0,texcoords);
                vertices.AddRange(points);uv.AddRange(texcoords);bool wide=data.indexFormat==IndexFormat.UInt32;
                var narrowIndices=wide?default:data.GetIndexData<ushort>();var wideIndices=wide?data.GetIndexData<uint>():default;
                for(int s=0;s<data.subMeshCount;s++)
                {
                    var sub=data.GetSubMesh(s);
                    for(int i=sub.indexStart;i<sub.indexStart+sub.indexCount;i++)waterIndices.Add(sub.baseVertex+(wide?(int)wideIndices[i]:narrowIndices[i]));
                }
            }
            originalCount=vertices.Count;
            var toRoot=root.worldToLocalMatrix*renderer.transform.localToWorldMatrix;var fromRoot=toRoot.inverse;
            int centre=Enumerable.Range(0,uv.Count).OrderBy(i=>(uv[i]-Vector2.one*.5f).sqrMagnitude).First();var origin=toRoot.MultiplyPoint3x4(vertices[centre]);
            var boundary=Enumerable.Range(0,uv.Count).Where(i=>(uv[i]-Vector2.one*.5f).magnitude>.49f)
                .GroupBy(i=>Mathf.RoundToInt(Mathf.Atan2(uv[i].y-.5f,uv[i].x-.5f)*100000)).Select(g=>g.First())
                .OrderBy(i=>Mathf.Atan2(uv[i].y-.5f,uv[i].x-.5f)).ToArray();
            if(boundary.Length<64)throw new InvalidOperationException("The original pond shoreline UV ring is missing.");
            var bedIndices=new List<int>();var radii=new[]{.76f,.90f,1.035f};var heights=new[]{.020f,.024f,.0265f};
            for(int ring=0;ring<radii.Length;ring++)foreach(int i in boundary)
            {
                var edge=toRoot.MultiplyPoint3x4(vertices[i]);var p=origin+(edge-origin)*radii[ring];p.y=heights[ring];
                vertices.Add(fromRoot.MultiplyPoint3x4(p));uv.Add(Vector2.one*.5f+(uv[i]-Vector2.one*.5f)*radii[ring]);
            }
            void Triangle(int a,int b,int c)
            {
                var pa=toRoot.MultiplyPoint3x4(vertices[a]);var pb=toRoot.MultiplyPoint3x4(vertices[b]);var pc=toRoot.MultiplyPoint3x4(vertices[c]);
                if(Vector3.Cross(pb-pa,pc-pa).y<0){int swap=b;b=c;c=swap;}bedIndices.AddRange(new[]{a,b,c});
            }
            for(int ring=0;ring<radii.Length-1;ring++)for(int i=0;i<boundary.Length;i++)
            {
                int a=originalCount+ring*boundary.Length+i,b=originalCount+ring*boundary.Length+(i+1)%boundary.Length,c=a+boundary.Length,d=b+boundary.Length;
                Triangle(a,b,c);Triangle(b,d,c);
            }
            bedTriangles=bedIndices.Count/3;
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(PondBedMeshPath);
            if(!mesh){mesh=new Mesh{name="Pond · original water and shallow sand bed"};AssetDatabase.CreateAsset(mesh,PondBedMeshPath);}
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt16;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=2;
            mesh.SetTriangles(waterIndices,0);mesh.SetTriangles(bedIndices,1);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);return mesh;
        }

        static Material PondShoreMaterial()
        {
            string path=ParkFolder+"/Materials/PondShoreBlend.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Pond.mat")){name="PondShoreBlend"};AssetDatabase.CreateAsset(material,path);}
            material.SetFloat("_TabletopMode",1);material.SetFloat("_TabletopShoreBlend",1);material.SetFloat("_TabletopShoreWidth",.022f);
            material.SetVector("_TabletopShoreAxes",new Vector4(.315f,.238f,0,0));material.SetColor("_TabletopShoreTint",new Color(.77f,.71f,.55f));
            EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);return material;
        }

        static Material PondSandBedMaterial()
        {
            string path=ParkFolder+"/Materials/PondWetSand.mat";
            var original=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/SandGroundBlend.mat");
            if(!original)throw new InvalidOperationException("Apply the assembly sand/grass material blend first.");
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(original){name="PondWetSand"};AssetDatabase.CreateAsset(material,path);}
            var dry=original.GetColor("_SandColor");var wet=dry*.92f;wet.a=1;
            material.SetColor("_BaseColor",wet);material.SetColor("_LightColor",Color.Lerp(wet,dry,.35f));material.SetColor("_SandColor",dry);
            material.SetTexture("_GroundMap",original.GetTexture("_GroundMap"));material.SetFloat("_GroundTiling",original.GetFloat("_GroundTiling"));material.SetFloat("_GroundDetail",.08f);
            material.SetTexture("_SandBlendMap",original.GetTexture("_SandBlendMap"));material.SetVector("_SandBlendRect",original.GetVector("_SandBlendRect"));
            material.SetFloat("_SandInnerFeather",.006f);material.SetFloat("_SandOuterFeather",.018f);material.SetFloat("_SandBlend",1);material.SetFloat("_RoadGrounding",0);
            material.SetFloat("_Feather",0);material.SetFloat("_ZWrite",1);material.renderQueue=2010;
            EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);return material;
        }

        static MeshRenderer AssemblyPond(Transform root)=>root.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name.Contains("Turquoise pond")||r.transform.parent&&r.transform.parent.name.Contains("Turquoise pond"));
        static void AssignPondShore(Transform root,Mesh mesh,Material water,Material bed)
        {
            var r=AssemblyPond(root);var f=r.GetComponent<MeshFilter>();f.sharedMesh=mesh;r.sharedMaterials=new[]{water,bed};
            EditorUtility.SetDirty(f);EditorUtility.SetDirty(r);
            if(PrefabUtility.IsPartOfPrefabInstance(f))PrefabUtility.RecordPrefabInstancePropertyModifications(f);
            if(PrefabUtility.IsPartOfPrefabInstance(r))PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        static void ApplyAssemblyWaterShoreBlend()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().path!=AssemblyScene)throw new InvalidOperationException("Open XRAssemblyWorkshop outside Play Mode first.");
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();var root=layout.diorama.Root;var field=layout.GetComponent<XRMeadowField>();var pond=AssemblyPond(root);
            Directory.CreateDirectory(WaterShoreOutput);
            var transforms=root.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
            string Hash(string path){using var sha=SHA256.Create();return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}
            var protectedFiles=Directory.GetFiles("Assets/JunkyardRocketClub/Art/Terrain/LakePark","*",SearchOption.AllDirectories)
                .Concat(new[]{"Assets/JunkyardRocketClub/Scenes/XRTerrainGroundAuthoring.unity",ParkFolder+"/Materials/MeadowGroundBlend.mat",ParkFolder+"/Materials/SandGroundBlend.mat",ParkFolder+"/Materials/Pond.mat","Assets/JunkyardRocketClub/Art/Materials/Lakeside/Lake.mat"}).ToDictionary(p=>p,p=>Hash(p));
            float oldTime=field.previewTime;field.previewTime=0;field.RefreshPreview();
            void Capture(string name,Vector3 delta)=>CaptureSoftGrass(field,root,new Vector3(-.27f,.029f,-.145f),delta,name,WaterShoreOutput);
            try
            {
                var oldMesh=pond.GetComponent<MeshFilter>().sharedMesh;var oldMaterials=pond.sharedMaterials;
                try
                {
                    pond.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAllAssetsAtPath(ParkFolder+"/Pond.fbx").OfType<Mesh>().Single(m=>m.vertexCount>4);
                    pond.sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Pond.mat")};
                    Capture("01-before-shore",new Vector3(.08f,.22f,-.27f));
                }
                finally{pond.GetComponent<MeshFilter>().sharedMesh=oldMesh;pond.sharedMaterials=oldMaterials;}
                var mesh=BuildPondShallowBed(pond,root,out int sourceVertices,out int bedTriangles);var water=PondShoreMaterial();var bed=PondSandBedMaterial();
                AssignPondShore(root,mesh,water,bed);
                var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
                try{AssignPondShore(prefab.GetComponent<XRAssemblySceneLayout>().diorama.Root,mesh,water,bed);PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);EditorSceneManager.SaveScene(layout.gameObject.scene);field.RefreshPreview();
                Capture("02-after-shore",new Vector3(.08f,.22f,-.27f));Capture("03-after-low-angle",new Vector3(.04f,.07f,-.25f));
                CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"04-after-overview",WaterShoreOutput);
                var checks=new List<string>();void Check(bool pass,string message)=>checks.Add((pass?"PASS ":"FAIL ")+message);
                Check(transforms.Count==root.GetComponentsInChildren<Transform>(true).Length&&transforms.All(p=>p.Key&&p.Key.localPosition==p.Value.localPosition&&p.Key.localRotation==p.Value.localRotation&&p.Key.localScale==p.Value.localScale),"Existing objects, positions, rotations and scales are unchanged; bed shares the pond renderer");
                Check(protectedFiles.All(p=>Hash(p.Key)==p.Value),"Terrain, sand/grass materials, original pond material and mobile lake material are unchanged");
                Check(mesh.subMeshCount==2&&mesh.GetTriangles(0).All(i=>i<sourceVertices)&&mesh.GetTriangles(1).All(i=>i>=sourceVertices),"Original water and new underwater sand bed occupy separate submeshes");
                Check(bedTriangles<=768,"One extra opaque bed draw, "+bedTriangles+" triangles; no extra camera color/depth copy requested");
                Check(water.GetFloat("_TabletopShoreBlend")==1&&water.GetFloat("_TabletopMode")==1&&water.GetFloat("_TabletopShoreWidth")>.015f,"Tabletop shoreline has a continuous 22 mm opacity and shallow-color transition");
                Check(water.shader.isSupported&&!ShaderUtil.ShaderHasError(water.shader),"Water shader compiles on "+SystemInfo.graphicsDeviceType);
                Check(pond.sharedMaterials.Length==2&&pond.sharedMaterials[0]==water&&pond.sharedMaterials[1]==bed,"Production pond uses transparent water over an opaque sand bed");
                Check(!root.GetComponentsInChildren<Collider>(true).Any(),"No interaction-blocking colliders were introduced");
                File.WriteAllLines(Path.Combine(WaterShoreOutput,"validation.txt"),checks);
                if(checks.Any(c=>c.StartsWith("FAIL ")))throw new InvalidOperationException("Water shore checks failed; see "+WaterShoreOutput);
            }
            finally{field.previewTime=oldTime;field.RefreshPreview();}
        }
    }
}
#endif
