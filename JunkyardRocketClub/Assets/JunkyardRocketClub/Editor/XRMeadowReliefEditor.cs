#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string ReliefOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMeadowRelief"));
        const string ReliefFolder=ParkFolder+"/Relief";
        static readonly List<Vector2> ReliefPoleRoots=new List<Vector2>();
        static readonly Vector2[] ReliefPads={new Vector2(0,-.355f),new Vector2(.435f,0),new Vector2(0,.355f),new Vector2(-.435f,0)};
        // All distances are in the existing artwork coordinates, before the
        // roster's uniform tabletop scaling. No simulation geometry is changed.
        static float MeadowRelief(float x,float z)
        {
            float Hill(float cx,float cz,float sx,float sz,float amplitude)
                =>amplitude*Mathf.Exp(-Mathf.Pow((x-cx)/sx,2)-Mathf.Pow((z-cz)/sz,2));
            float radius=new Vector2(x/.59f,z/.475f).magnitude;
            float lake=new Vector2(x/.315f,z/.238f).magnitude;
            float path=new Vector2(x/.405f,z/.315f).magnitude;
            float protect=1;
            foreach(var pad in ReliefPads)protect*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.113f,.170f,Vector2.Distance(new Vector2(x,z),pad)));
            float dx=Mathf.Max(.135f-x,0,x-.44f),dz=Mathf.Max(.09f-z,0,z-.425f);
            protect*=Mathf.SmoothStep(0,1,Mathf.Sqrt(dx*dx+dz*dz)/.060f);
            float outside=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.90f,1.015f,radius));
            float road=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.045f,.155f,Mathf.Abs(path-1)));
            float land=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,1.65f,lake));
            float rolling=Hill(-.405f,.225f,.13f,.15f,.027f)+Hill(.395f,-.235f,.13f,.14f,.025f)+Hill(-.255f,-.37f,.18f,.10f,.022f);
            // A shallow swale and a shorter shoulder interrupt the uniformly
            // rounded silhouette, without a tall island rim or sheer cliffs.
            rolling-=Hill(-.43f,.07f,.095f,.065f,.004f);
            rolling+=Hill(-.34f,.28f,.060f,.065f,.006f);
            float a=Mathf.Atan2(z,x);
            float shore=(.0038f+.0027f*Mathf.Sin(a*3+.7f)+.0015f*Mathf.Cos(a*5))*Mathf.Exp(-Mathf.Pow((lake-1.24f)/.12f,2));
            // Keep the original inner mesh boundary submerged. Starting the
            // bank farther inland prevents a raised hard lip over fading water.
            shore*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.12f,1.24f,lake));
            return (rolling*land*road+shore)*outside*protect;
        }

        static Mesh ReadReliefSource(Mesh source)
        {
            var mesh=new Mesh{name=source.name,indexFormat=source.indexFormat};
            using(var snapshot=MeshUtility.AcquireReadOnlyMeshData(source))
            {
                var data=snapshot[0];int n=source.vertexCount;
                using(var values=new NativeArray<Vector3>(n,Allocator.Temp)){data.GetVertices(values);mesh.SetVertices(values);if(data.HasVertexAttribute(VertexAttribute.Normal)){data.GetNormals(values);mesh.SetNormals(values);}}
                using(var values=new NativeArray<Vector4>(n,Allocator.Temp))
                {
                    for(int c=0;c<8;c++)if(data.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0+c))){data.GetUVs(c,values);mesh.SetUVs(c,values);}
                    if(data.HasVertexAttribute(VertexAttribute.Tangent)){data.GetTangents(values);mesh.SetTangents(values);}
                }
                if(data.HasVertexAttribute(VertexAttribute.Color))using(var values=new NativeArray<Color32>(n,Allocator.Temp)){data.GetColors(values);mesh.SetColors(values);}
                bool wide=data.indexFormat==IndexFormat.UInt32;var shortIds=wide?default:data.GetIndexData<ushort>();var longIds=wide?data.GetIndexData<uint>():default;
                mesh.subMeshCount=data.subMeshCount;
                for(int s=0;s<data.subMeshCount;s++)
                {
                    var sub=data.GetSubMesh(s);var ids=new int[sub.indexCount];
                    for(int i=0;i<ids.Length;i++)ids[i]=sub.baseVertex+(wide?(int)longIds[sub.indexStart+i]:shortIds[sub.indexStart+i]);
                    mesh.SetIndices(ids,sub.topology,s);
                }
            }
            mesh.bounds=source.bounds;return mesh;
        }

        static Mesh SaveReliefMesh(Mesh generated,string name)
        {
            string path=ReliefFolder+"/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);generated.name=name;
            if(!mesh){mesh=generated;AssetDatabase.CreateAsset(mesh,path);}
            else{EditorUtility.CopySerialized(generated,mesh);UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(mesh);}
            mesh.UploadMeshData(false);return mesh;
        }

        // Split shared edges together: no T junctions or cracks on hill crests.
        static Mesh TessellateReliefGround(Mesh source,Matrix4x4 toRoot,bool sand)
        {
            var copy=ReadReliefSource(source);var vertices=copy.vertices.Select(toRoot.MultiplyPoint3x4).ToList();var uv=copy.uv.ToList();
            // Reproduce the original vertex grounding BEFORE subdivision.
            // Flattening newly interpolated vertices would leave a .0295m
            // ridge between .027m shore and .02835m road, clipping the water.
            if(sand)for(int i=0;i<vertices.Count;i++){var p=vertices[i];if(p.y>.0295f&&p.y<.0345f){p.y=.02835f;vertices[i]=p;}}
            if(uv.Count!=vertices.Count)uv=vertices.Select(v=>new Vector2(v.x,v.z)).ToList();
            var triangles=copy.triangles.ToList();UnityEngine.Object.DestroyImmediate(copy);
            ulong Key(int a,int b)=>(ulong)(uint)Mathf.Min(a,b)<<32|(uint)Mathf.Max(a,b);
            for(int pass=0;pass<10;pass++)
            {
                var midpoints=new Dictionary<ulong,int>();
                int Mid(int a,int b)
                {
                    if((vertices[a]-vertices[b]).sqrMagnitude<=.022f*.022f)return -1;
                    var key=Key(a,b);if(midpoints.TryGetValue(key,out int id))return id;
                    id=vertices.Count;vertices.Add((vertices[a]+vertices[b])*.5f);uv.Add((uv[a]+uv[b])*.5f);midpoints.Add(key,id);return id;
                }
                var next=new List<int>(triangles.Count*2);
                void Tri(int a,int b,int c)=>next.AddRange(new[]{a,b,c});
                for(int i=0;i<triangles.Count;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2],ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
                    int count=(ab>=0?1:0)+(bc>=0?1:0)+(ca>=0?1:0);
                    if(count==0)Tri(a,b,c);
                    else if(count==3){Tri(a,ab,ca);Tri(ab,b,bc);Tri(ca,bc,c);Tri(ab,bc,ca);}
                    else if(count==1)
                    {
                        if(ab>=0){Tri(a,ab,c);Tri(ab,b,c);}else if(bc>=0){Tri(b,bc,a);Tri(bc,c,a);}else{Tri(c,ca,b);Tri(ca,a,b);}
                    }
                    else
                    {
                        if(ca<0){Tri(b,bc,ab);Tri(a,ab,c);Tri(ab,bc,c);}
                        else if(ab<0){Tri(c,ca,bc);Tri(b,bc,a);Tri(bc,ca,a);}
                        else{Tri(a,ab,ca);Tri(c,ca,b);Tri(ca,ab,b);}
                    }
                }
                triangles=next;if(midpoints.Count==0)break;
            }
            for(int i=0;i<vertices.Count;i++)
            {
                var p=vertices[i];
                p.y+=MeadowRelief(p.x,p.z);vertices[i]=toRoot.inverse.MultiplyPoint3x4(p);
            }
            var result=new Mesh{indexFormat=vertices.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};result.SetVertices(vertices);result.SetUVs(0,uv);result.SetTriangles(triangles,0);result.RecalculateNormals();result.RecalculateBounds();return result;
        }

        static Mesh LiftReliefProps(Mesh source,Matrix4x4 toRoot,bool shoreStones)
        {
            var mesh=ReadReliefSource(source);var vertices=mesh.vertices;var rootPoints=vertices.Select(toRoot.MultiplyPoint3x4).ToArray();
            var parent=Enumerable.Range(0,vertices.Length).ToArray();
            int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            void Union(int a,int b){a=Find(a);b=Find(b);if(a!=b)parent[b]=a;}
            var welded=new Dictionary<Vector3,int>();
            for(int i=0;i<vertices.Length;i++){if(welded.TryGetValue(vertices[i],out int j))Union(i,j);else welded.Add(vertices[i],i);}
            foreach(var ids in Enumerable.Range(0,mesh.subMeshCount).Select(mesh.GetTriangles))for(int i=0;i<ids.Length;i+=3){Union(ids[i],ids[i+1]);Union(ids[i],ids[i+2]);}
            foreach(var group in Enumerable.Range(0,vertices.Length).GroupBy(Find))
            {
                var bounds=new Bounds(rootPoints[group.First()],Vector3.zero);foreach(int i in group)bounds.Encapsulate(rootPoints[i]);
                var c=bounds.center;float delta=MeadowRelief(c.x,c.z),size=1;
                if(source.name=="Park · Cream"&&bounds.size.y>.09f&&bounds.size.x<.010f&&bounds.size.z<.010f)ReliefPoleRoots.Add(new Vector2(c.x,c.z));
                float r=new Vector2(c.x/.315f,c.z/.238f).magnitude;
                if(shoreStones&&r>1.015f&&r<1.19f&&bounds.size.magnitude<.06f)
                {
                    float a=Mathf.Atan2(c.z,c.x);size=.82f+.22f*Mathf.Sin(a*7+.3f)+.13f*Mathf.Cos(a*11);
                    delta-=.0015f*(1+Mathf.Sin(a*4));
                }
                foreach(int i in group){var p=c+(rootPoints[i]-c)*size;p.y+=delta;vertices[i]=toRoot.inverse.MultiplyPoint3x4(p);}
            }
            mesh.vertices=vertices;mesh.RecalculateBounds();return mesh;
        }

        static Texture2D ReliefShoreBlend(MeshRenderer sand,Transform root)
        {
            const int size=1024;var coverage=RasterAssemblySand(sand,root,size);
            var toSand=AssemblyEdgeDistance(coverage,size,true);var toGrass=AssemblyEdgeDistance(coverage,size,false);
            var pixels=new Color32[size*size];float halfPixel=Mathf.Min(AssemblyBlendRect.z,AssemblyBlendRect.w)/size*.5f;
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                int i=z*size+x;float px=AssemblyBlendRect.x+(x+.5f)/size*AssemblyBlendRect.z,pz=AssemblyBlendRect.y+(z+.5f)/size*AssemblyBlendRect.w;
                float d=coverage[i]?-toGrass[i]+halfPixel:toSand[i]-halfPixel;
                float lake=new Vector2(px/.315f,pz/.238f).magnitude,a=Mathf.Atan2(pz,px);
                float shore=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.19f,1.43f,lake));
                float variation=(.010f*Mathf.Sin(a*3+.7f)+.006f*Mathf.Cos(a*5-.6f))*shore;
                float patches=(Mathf.PerlinNoise(px*12+31.2f,pz*12+8.6f)-.5f)*.005f+(Mathf.PerlinNoise(px*28+11.7f,pz*28+53.4f)-.5f)*.003f;
                byte value=(byte)Mathf.RoundToInt(Mathf.Clamp01(.5f+(d+variation+patches)/.128f)*255);pixels[i]=new Color32(value,value,value,255);
            }
            string path=ReliefFolder+"/ReliefShoreDistance.png";var image=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try{image.SetPixels32(pixels);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}finally{UnityEngine.Object.DestroyImmediate(image);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;importer.alphaSource=TextureImporterAlphaSource.None;importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.wrapMode=TextureWrapMode.Clamp;importer.isReadable=false;importer.maxTextureSize=size;
            foreach(string platform in new[]{"Android","iPhone"})importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name=platform,overridden=true,maxTextureSize=size,format=TextureImporterFormat.ASTC_6x6,compressionQuality=100});
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material ReliefMaterial(string name,Material source)
        {
            string path=ReliefFolder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(source){name=name};AssetDatabase.CreateAsset(m,path);}else m.CopyPropertiesFromMaterial(source);
            EditorUtility.SetDirty(m);return m;
        }

        static Mesh ConformReliefGrass(Mesh source,Matrix4x4 toRoot,bool rooted)
        {
            var mesh=ReadReliefSource(source);var vertices=mesh.vertices;var roots=new List<Vector4>();if(rooted)mesh.GetUVs(1,roots);
            for(int i=0;i<vertices.Length;i++)
            {
                var root=rooted?toRoot.MultiplyPoint3x4(roots[i]):toRoot.MultiplyPoint3x4(vertices[i]);
                var delta=toRoot.inverse.MultiplyVector(Vector3.up*MeadowRelief(root.x,root.z));vertices[i]+=delta;
                if(rooted){var r=roots[i];r.x+=delta.x;r.y+=delta.y;r.z+=delta.z;roots[i]=r;}
            }
            mesh.vertices=vertices;if(rooted)mesh.SetUVs(1,roots);else mesh.RecalculateNormals();mesh.RecalculateBounds();var b=mesh.bounds;if(rooted)b.Expand(.12f);mesh.bounds=b;return mesh;
        }

        static Mesh LayeredReliefGrass(XRMeadowStyle style)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var roots=new List<Vector4>();var triangles=new List<int>();
            var random=new System.Random(971146);float R()=>(float)random.NextDouble();int count=0;
            for(int attempt=0;count<420&&attempt<30000;attempt++)
            {
                float x=(R()*2-1)*.68f,z=(R()*2-1)*.54f;
                float radius=new Vector2(x/.59f,z/.475f).magnitude,lake=new Vector2(x/.315f,z/.238f).magnitude,path=new Vector2(x/.405f,z/.315f).magnitude;
                if(radius>1.12f||lake<1.14f||Mathf.Abs(path-1)<.073f||x>.13f&&z>.09f)continue;
                if(ReliefPads.Any(p=>Vector2.Distance(p,new Vector2(x,z))<.119f))continue;
                float edge=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,1.12f,radius));
                float cluster=Mathf.PerlinNoise(x*21+17,z*21+31);
                if(R()>edge*Mathf.Lerp(.12f,.95f,Mathf.SmoothStep(.32f,.70f,cluster)))continue;
                float y=radius<.985f?.0287f:radius<1.035f?Mathf.Lerp(.0282f,.024f,Mathf.InverseLerp(.985f,1.035f,radius)):Mathf.Lerp(.024f,.012f,Mathf.InverseLerp(1.035f,1.12f,radius));
                var root=new Vector3(x,y+MeadowRelief(x,z),z);float yaw=R()*Mathf.PI*2;
                for(int blade=0;blade<3;blade++)
                {
                    float angle=yaw+blade*2.1f,width=Mathf.Lerp(.0027f,.0046f,R()),height=Mathf.Lerp(.005f,.017f,R())*Mathf.Lerp(.40f,1,edge)*Mathf.Lerp(.65f,1.12f,cluster);
                    var side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));var forward=new Vector3(-side.z,0,side.x);int first=vertices.Count;
                    for(int row=0;row<3;row++)for(int edgeIndex=0;edgeIndex<2;edgeIndex++)
                    {
                        float t=row*.36f,w=row==0?.65f:row==1?1:.60f;
                        vertices.Add(root+Vector3.up*(height*t)+forward*(height*t*t*.26f)+side*((edgeIndex==0?-1:1)*width*w*.5f));
                        normals.Add((Vector3.up+forward*.3f).normalized);uv.Add(new Vector2(edgeIndex,t));roots.Add(new Vector4(root.x,root.y,root.z,width));
                    }
                    vertices.Add(root+Vector3.up*height+forward*height*.26f);normals.Add((Vector3.up+forward*.3f).normalized);uv.Add(new Vector2(.5f,1));roots.Add(new Vector4(root.x,root.y,root.z,width));
                    triangles.AddRange(new[]{first,first+2,first+1,first+1,first+2,first+3,first+2,first+4,first+3,first+3,first+4,first+5,first+4,first+6,first+5});
                }
                count++;
            }
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(2,roots);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();var b=mesh.bounds;b.Expand(.04f);mesh.bounds=b;return mesh;
        }

        [Serializable]sealed class ReliefTreeBases {public float[] heights;}
        static void AssignMeadowRelief(XRAssemblySceneLayout layout,Dictionary<string,Mesh> props,Material ground,Material sand,Mesh grass,Material grassMaterial,ReliefTreeBases bases)
        {
            var root=layout.diorama.Root;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))if(props.TryGetValue(f.name,out var mesh))
            {
                f.sharedMesh=mesh;EditorUtility.SetDirty(f);if(PrefabUtility.IsPartOfPrefabInstance(f))PrefabUtility.RecordPrefabInstancePropertyModifications(f);
            }
            var field=layout.GetComponent<XRMeadowField>();field.fluffyCover.GetComponent<MeshFilter>().sharedMesh=grass;field.fluffyCover.sharedMaterial=grassMaterial;
            SetAssemblyGroundMaterials(root,ground,sand);
            var trees=root.Find("Meadow · vendor trees and bushes");
            for(int i=0;i<trees.childCount;i++)
            {
                var t=trees.GetChild(i);var p=root.InverseTransformPoint(t.position);float delta=MeadowRelief(p.x,p.z);
                var local=t.localPosition;local.y=bases.heights[i]+delta/Mathf.Max(.001f,(root.worldToLocalMatrix*trees.localToWorldMatrix).MultiplyVector(Vector3.up).y);t.localPosition=local;
                if(PrefabUtility.IsPartOfPrefabInstance(t))PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            EditorUtility.SetDirty(field.fluffyCover);EditorUtility.SetDirty(field.fluffyCover.GetComponent<MeshFilter>());
            if(PrefabUtility.IsPartOfPrefabInstance(field.fluffyCover)){PrefabUtility.RecordPrefabInstancePropertyModifications(field.fluffyCover);PrefabUtility.RecordPrefabInstancePropertyModifications(field.fluffyCover.GetComponent<MeshFilter>());}
        }

        static void ApplyMeadowRelief()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().path!=AssemblyScene)throw new InvalidOperationException("Open the assembly scene outside Play Mode.");
            Directory.CreateDirectory(ReliefFolder);Directory.CreateDirectory(ReliefOutput);AssetDatabase.Refresh();
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();var root=layout.diorama.Root;var field=layout.GetComponent<XRMeadowField>();
            var transforms=layout.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale));
            var sourceMeshes=AssetDatabase.LoadAllAssetsAtPath(ParkFolder+"/LaunchPark.fbx").OfType<Mesh>().ToDictionary(m=>m.name);
            var props=new Dictionary<string,Mesh>();ReliefPoleRoots.Clear();
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true).Where(f=>sourceMeshes.ContainsKey(f.name)))
            {
                var matrix=root.worldToLocalMatrix*f.transform.localToWorldMatrix;Mesh generated;
                if(f.name=="Park · Meadow"||f.name=="Park · Sand")generated=TessellateReliefGround(sourceMeshes[f.name],matrix,f.name=="Park · Sand");
                else generated=LiftReliefProps(sourceMeshes[f.name],matrix,f.name=="Park · Stone");
                props[f.name]=SaveReliefMesh(generated,f.name.Replace("Park · ","ParkRelief-"));
            }
            foreach(var source in AssetDatabase.LoadAllAssetsAtPath(ParkFolder+"/WindProps.fbx").OfType<Mesh>())
            {
                var target=root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f=>f.name==source.name);if(!target)continue;
                var matrix=root.worldToLocalMatrix*target.transform.localToWorldMatrix;var mesh=ReadReliefSource(source);var b=RootBounds(target.GetComponent<Renderer>(),root);
                var pole=ReliefPoleRoots.OrderBy(p=>Vector2.Distance(p,new Vector2(b.center.x,b.center.z))).FirstOrDefault();
                if(ReliefPoleRoots.Count==0||Vector2.Distance(pole,new Vector2(b.center.x,b.center.z))>.08f)throw new InvalidOperationException("Cannot find the original windsock support.");
                var delta=matrix.inverse.MultiplyVector(Vector3.up*MeadowRelief(pole.x,pole.y));mesh.vertices=mesh.vertices.Select(v=>v+delta).ToArray();mesh.RecalculateBounds();props[source.name]=SaveReliefMesh(mesh,"ParkRelief-"+source.name);
            }
            foreach(var entry in new[]{(field.grassRenderer,"InteractiveMeadow",true),(field.edgeRenderer,"MeadowFeather",false)})
            {
                var source=AssetDatabase.LoadAssetAtPath<Mesh>(ParkFolder+"/Meshes/"+entry.Item2+".asset");var matrix=root.worldToLocalMatrix*entry.Item1.transform.localToWorldMatrix;
                props[entry.Item1.name]=SaveReliefMesh(ConformReliefGrass(source,matrix,entry.Item3),"Relief-"+entry.Item2);
            }
            var grass=SaveReliefMesh(LayeredReliefGrass(field.style),"LayeredMeadowGrass");
            var ground=ReliefMaterial("MeadowRelief",AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/MeadowGroundBlend.mat"));
            var sand=ReliefMaterial("ShoreRelief",AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/SandGroundBlend.mat"));
            var shoreBlend=ReliefShoreBlend(root.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="Park · Sand"),root);
            foreach(var m in new[]{ground,sand}){m.SetFloat("_RoadGrounding",0);m.SetFloat("_ReliefShading",1);m.SetFloat("_GroundDetail",.26f);m.SetTexture("_SandBlendMap",shoreBlend);}
            var grassMaterial=ReliefMaterial("LayeredGrass",field.fluffyCover.sharedMaterial);
            grassMaterial.SetVector("_VisibilityPixels",new Vector4(.65f,1.55f,0,0));grassMaterial.SetColor("_RootColor",field.style.ground);grassMaterial.SetColor("_TipColor",Color.Lerp(field.style.ground,field.style.tip,.58f));
            string basesPath=Path.Combine(ReliefOutput,"vegetation-base.json");var trees=root.Find("Meadow · vendor trees and bushes");
            var bases=File.Exists(basesPath)?JsonUtility.FromJson<ReliefTreeBases>(File.ReadAllText(basesPath)):new ReliefTreeBases{heights=trees.Cast<Transform>().Select(t=>t.localPosition.y).ToArray()};
            if(bases.heights.Length!=trees.childCount)throw new InvalidOperationException("Vegetation roster changed; review the stored base heights.");
            File.WriteAllText(basesPath,JsonUtility.ToJson(bases,true));
            AssignMeadowRelief(layout,props,ground,sand,grass,grassMaterial,bases);
            var prefab=PrefabUtility.LoadPrefabContents(StagePrefab);
            try{AssignMeadowRelief(prefab.GetComponent<XRAssemblySceneLayout>(),props,ground,sand,grass,grassMaterial,bases);PrefabUtility.SaveAsPrefabAsset(prefab,StagePrefab);}
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);EditorSceneManager.SaveScene(layout.gameObject.scene);
            var checks=new List<string>();void Check(bool value,string message){checks.Add((value?"PASS ":"FAIL ")+message);}
            Check(transforms.All(p=>p.Key&&p.Key.localRotation==p.Value.localRotation&&p.Key.localScale==p.Value.localScale&&Mathf.Approximately(p.Key.localPosition.x,p.Value.localPosition.x)&&Mathf.Approximately(p.Key.localPosition.z,p.Value.localPosition.z)),"All existing XZ positions, rotations, scales, functional areas and UI layout transforms are preserved");
            Check(transforms.Where(p=>!p.Key.IsChildOf(trees)).All(p=>p.Key.localPosition==p.Value.localPosition),"Only decorative vegetation foundations follow the hills; every other object transform is unchanged");
            Check(ReliefPads.All(p=>Mathf.Abs(MeadowRelief(p.x,p.y))<.000001f),"All four launch anchors remain on their original flat ground");
            var sandRenderer=root.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="Park · Sand");var sandMatrix=root.worldToLocalMatrix*sandRenderer.transform.localToWorldMatrix;
            Check(props["Park · Sand"].vertices.Select(sandMatrix.MultiplyPoint3x4).Where(p=>new Vector2(p.x/.315f,p.z/.238f).magnitude<1.10f).All(p=>p.y<.0285f),"The inner shoreline stays below the water, with no ridge introduced by tessellation");
            Check(!root.GetComponentsInChildren<Collider>(true).Any()&&!root.GetComponentsInChildren<Rigidbody>(true).Any(),"The landscape remains collider-free and cannot intercept hands or change flight physics");
            foreach(var shader in new[]{ground.shader,grassMaterial.shader})Check(shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"Supported relief shader without compile errors: "+shader.name);
            float max=0;for(int z=0;z<120;z++)for(int x=0;x<140;x++)max=Mathf.Max(max,MeadowRelief(-.7f+x*.01f,-.6f+z*.01f));
            Check(max>.014f&&max<.032f,"Decorative relief maximum in artwork metres: "+max.ToString("F5"));
            File.WriteAllLines(Path.Combine(ReliefOutput,"authoring-validation.txt"),checks);
            if(checks.Any(c=>c.StartsWith("FAIL")))throw new InvalidOperationException("Meadow relief validation failed; inspect authoring-validation.txt");
            float oldTime=field.previewTime;field.previewTime=0;field.RefreshPreview();
            CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"01-after-overview",ReliefOutput);
            CaptureSoftGrass(field,root,new Vector3(-.36f,.04f,.16f),new Vector3(-.12f,.22f,-.38f),"02-after-hills",ReliefOutput);
            CaptureSoftGrass(field,root,new Vector3(-.20f,.03f,-.18f),new Vector3(-.06f,.17f,-.36f),"03-after-shore",ReliefOutput);
            field.previewTime=oldTime;field.RefreshPreview();
        }
        static async Task VerifyMeadowRelief(WorkshopSession s,Action<bool,string> check)
        {
            var layout=s.Tabletop.Layout;var root=layout.diorama.Root;var arena=layout.GetComponent<XRSharedArenaLayout>();var field=layout.GetComponent<XRMeadowField>();
            var anchors=arena.launchPads.Select(t=>(t.localPosition,t.localRotation,t.localScale)).ToArray();
            var assembly=(layout.assemblyAnchor.localPosition,layout.assemblyAnchor.localRotation,layout.assemblyAnchor.localScale);
            check(root.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh.name=="ParkRelief-Meadow"),"Production runtime loads the baked relief mesh");
            check(field.fluffyCover.sharedMaterial.GetVector("_VisibilityPixels").x<1,"Grass remains visible at tabletop viewing distances with smooth geometric fade");
            VerifyFluffyGroundcover(field,check);
            int totalTriangles=root.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh&&f.sharedMesh.name!="TextMeshPro Mesh").Sum(f=>Enumerable.Range(0,f.sharedMesh.subMeshCount).Sum(i=>(int)f.sharedMesh.GetIndexCount(i))/3);
            check(totalTriangles<200000,"All stored landscape meshes including inactive pads and fallback grass stay below 200k triangles: "+totalTriangles);
            for(int count=1;count<=4;count++)
            {
                arena.SetParticipants(Enumerable.Range(1,count).ToArray());await Frames(3);field.RefreshPreview();
                check(arena.PlayerCount==count&&Enumerable.Range(0,4).All(i=>arena.padVisuals[i].gameObject.activeSelf==(i<count)),count+" player roster retains the correct launch pads");
                check(Enumerable.Range(0,4).All(i=>
                {
                    var direction=arena.SeatRotation(i)*Vector3.back;var expected=new Vector3(direction.x*.435f,.081f,direction.z*.355f);
                    return Vector3.Distance(arena.launchPads[i].localPosition,expected)<.00001f&&arena.launchPads[i].localRotation==anchors[i].localRotation&&arena.launchPads[i].localScale==anchors[i].localScale;
                }),count+" player roster retains the existing cardinal launch positions and opposite two-player seating");
                check(layout.assemblyAnchor.localPosition==assembly.localPosition&&layout.assemblyAnchor.localRotation==assembly.localRotation&&layout.assemblyAnchor.localScale==assembly.localScale,count+" player roster preserves the assembly area");
                check(!root.GetComponentsInChildren<Collider>(true).Any()&&root.GetComponentsInChildren<Renderer>(true).All(r=>r.gameObject.layer==2),count+" player landscape never blocks hand targeting");
                CaptureSoftGrass(field,root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"runtime-"+count+"-players",ReliefOutput);
            }
            arena.SetParticipants(new[]{1});await Frames(2);
            check(AssemblyPond(root).sharedMaterial.shader.name=="JunkyardRocketClub/Lakeside Water","The existing mobile water shader is retained");
            check(s.Tabletop.FreeRoom.Choose(true),"Free MR mode can still be entered");await Frames(35);
            check(!root.gameObject.activeInHierarchy,"Free MR hides the entire decorative relief and vegetation with the existing scene transition");
            check(s.Tabletop.FreeRoom.Choose(false),"Tabletop mode can be restored");await Frames(35);
            check(root.gameObject.activeInHierarchy,"The Meadow scenery returns through the original transition");
        }

        static void InspectMeadowRelief()
        {
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();
            var root=layout.diorama.Root;Directory.CreateDirectory(ReliefOutput);
            var lines=new List<string>();
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r=f.GetComponent<Renderer>();var m=f.sharedMesh;
                lines.Add($"{AnimationUtility.CalculateTransformPath(f.transform,root)} | active={f.gameObject.activeInHierarchy} enabled={(r?r.enabled:false)} | mesh={AssetDatabase.GetAssetPath(m)} : {m.name} vertices={m.vertexCount} | bounds={(r?RootBounds(r,root):default)} | materials={string.Join(",",r?r.sharedMaterials.Select(a=>a?a.name+":"+a.shader.name:"null"):Array.Empty<string>())}");
            }
            File.WriteAllLines(Path.Combine(ReliefOutput,"source-geometry.txt"),lines);
            CaptureSoftGrass(layout.GetComponent<XRMeadowField>(),root,new Vector3(0,.035f,0),new Vector3(.60f,1.10f,-1.35f),"00-before-overview",ReliefOutput);
        }
    }
}
#endif
