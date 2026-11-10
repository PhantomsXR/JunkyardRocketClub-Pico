#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string TerrainGroundOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTerrainGround"));
        [Serializable]sealed class TerrainProbeResult
        {public float authoredHeight,identityHeight,scaledHeight,rotatedHeight;public bool scaleSupported,rotationSupported;public string unity;}
        [Serializable]sealed class TerrainPart{public string name,parent;public Vector3 min,max;}
        [Serializable]sealed class TerrainParts{public TerrainPart[] parts;}
        static void InspectTerrainSource()
        {
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();if(!layout)throw new InvalidOperationException("Open the authored XR scene.");
            var root=layout.diorama.Root;var parts=new System.Collections.Generic.List<TerrainPart>();
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r.transform.parent||(!r.transform.parent.name.Contains("Authored cartoon")&&!r.transform.parent.name.Contains("Turquoise pond")))continue;
                var b=r.localBounds;var local=new Bounds();bool first=true;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    var p=root.InverseTransformPoint(r.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
                    if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);
                }
                parts.Add(new TerrainPart{name=r.name,parent=r.transform.parent.name,min=local.min,max=local.max});
            }
            Directory.CreateDirectory(TerrainGroundOutput);File.WriteAllText(Path.Combine(TerrainGroundOutput,"source-parts.json"),JsonUtility.ToJson(new TerrainParts{parts=parts.ToArray()},true));
        }
        static void ProbeTerrainTransform()
        {
            InspectTerrainSource();
            var data=new TerrainData{heightmapResolution=33,size=new Vector3(1,.2f,1)};var heights=new float[33,33];
            for(int z=0;z<33;z++)for(int x=0;x<33;x++)heights[z,x]=.12f+.7f*Mathf.Exp(-Mathf.Pow((x/32f-.25f)*7,2)-Mathf.Pow((z/32f-.65f)*7,2));
            data.SetHeights(0,0,heights);var parent=new GameObject("Temporary native Terrain transform probe");parent.transform.position=new Vector3(30,0,30);
            var go=Terrain.CreateTerrainGameObject(data);go.transform.SetParent(parent.transform,false);go.layer=31;var terrain=go.GetComponent<Terrain>();terrain.drawHeightmap=false;
            var sample=new Vector3(.25f,0,.65f);var result=new TerrainProbeResult{authoredHeight=data.GetInterpolatedHeight(sample.x,sample.z),unity=Application.unityVersion};
            try
            {
                result.identityHeight=terrain.SampleHeight(go.transform.TransformPoint(sample));
                parent.transform.localScale=Vector3.one*1.5f;result.scaledHeight=terrain.SampleHeight(go.transform.TransformPoint(sample));
                parent.transform.localScale=Vector3.one;parent.transform.rotation=Quaternion.Euler(0,90,0);result.rotatedHeight=terrain.SampleHeight(go.transform.TransformPoint(sample));
                result.scaleSupported=Mathf.Abs(result.scaledHeight-result.authoredHeight*1.5f)<.002f;
                result.rotationSupported=Mathf.Abs(result.rotatedHeight-result.authoredHeight)<.002f;
                Directory.CreateDirectory(TerrainGroundOutput);File.WriteAllText(Path.Combine(TerrainGroundOutput,"native-terrain-transform-probe.json"),JsonUtility.ToJson(result,true));
            }
            finally{UnityEngine.Object.DestroyImmediate(parent);UnityEngine.Object.DestroyImmediate(data);}
        }

        const string TerrainGroundFolder="Assets/JunkyardRocketClub/Art/Terrain/LakePark";
        static readonly Vector3 GroundOrigin=new Vector3(-.8f,-.04f,-.68f);
        static readonly Vector3 GroundSize=new Vector3(1.6f,.20f,1.36f);
        static readonly Color[] GroundGrays={new Color(.52f,.52f,.52f),new Color(.44f,.44f,.44f),new Color(.62f,.62f,.62f)};
        static Bounds RootBounds(Renderer renderer,Transform root)
        {
            var b=renderer.localBounds;var result=new Bounds();bool first=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var p=root.InverseTransformPoint(renderer.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
                if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);
            }
            return result;
        }
        static float GroundRadius(float x,float z)
        {
            float a=Mathf.Atan2(z,x),outline=1+.035f*Mathf.Sin(a*3)+.025f*Mathf.Cos(a*5);
            return new Vector2(x/.76f,z/.62f).magnitude/outline;
        }
        static float TerrainDesignHeight(float x,float z,float water,Bounds building)
        {
            float lake=new Vector2(x/.315f,z/.238f).magnitude;
            float Hill(float cx,float cz,float sx,float sz,float amount)=>amount*Mathf.Exp(-Mathf.Pow((x-cx)/sx,2)-Mathf.Pow((z-cz)/sz,2));
            float hills=Hill(-.32f,.37f,.24f,.17f,.110f)+Hill(.57f,.02f,.24f,.32f,.078f)+Hill(-.55f,-.12f,.18f,.24f,.070f)+Hill(-.20f,-.48f,.28f,.15f,.045f);
            float land=.030f+hills;
            float shore=water+Mathf.Clamp(lake-1,-.36f,.55f)*.080f;
            float y=Mathf.Lerp(shore,land,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.06f,1.52f,lake)));
            // Preserve the house's existing footprint and foundation elevation.
            var min=building.min;var max=building.max;
            float dx=Mathf.Max(min.x-x,0,x-max.x),dz=Mathf.Max(min.z-z,0,z-max.z);
            float platform=1-Mathf.SmoothStep(0,1,Mathf.Sqrt(dx*dx+dz*dz)/.14f);
            y=Mathf.Lerp(y,.027f,platform);
            // The existing road route is graded gently into the same heightfield.
            float path=new Vector2(x/.405f,z/.315f).magnitude;
            float road=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.11f,Mathf.Abs(path-1)));
            y=Mathf.Lerp(y,.031f+.003f*Mathf.Sin(Mathf.Atan2(z,x)*3),road*.18f*(1-platform));
            float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.79f,1,GroundRadius(x,z)));
            return Mathf.Lerp(y,.0005f,edge);
        }
        static Vector3 TerrainWeights(float x,float z,float water,float height)
        {
            float lake=new Vector2(x/.315f,z/.238f).magnitude,path=new Vector2(x/.405f,z/.315f).magnitude;
            float road=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.065f,Mathf.Abs(path-1)));
            float sand=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.08f,1.27f,lake));sand=Mathf.Max(sand,road);
            float wet=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(water+.003f,water+.015f,height));
            float soil=Mathf.Max(wet*.8f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.105f,height))*.45f)*(1-road);
            var result=new Vector3((1-sand)*(1-soil),soil,sand*(1-soil));return result/Mathf.Max(.001f,result.x+result.y+result.z);
        }
        static Material GrayTerrainMaterial(string name,TerrainData data,bool holes)
        {
            string path=TerrainGroundFolder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")){name=name};AssetDatabase.CreateAsset(material,path);}
            material.shader=Shader.Find(holes?"Universal Render Pipeline/Terrain/Lit":"JRC/XR/Terrain Gray Study");material.enableInstancing=false;
            material.SetTexture("_Control",data.alphamapTextures[0]);
            if(holes)
            {
                material.SetFloat("_EnableHeightBlend",0);material.SetFloat("_EnableInstancedPerPixelNormal",0);material.DisableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");material.SetFloat("_NumLayersCount",3);
                material.EnableKeyword("_ALPHATEST_ON");material.SetTexture("_TerrainHolesTexture",data.holesTexture);
            }
            else
            {
                material.shaderKeywords=Array.Empty<string>();material.SetFloat("_UseSurfaceMap",0);material.SetColor("_Ground",GroundGrays[0]);material.SetColor("_Soil",GroundGrays[1]);material.SetColor("_Path",GroundGrays[2]);
            }
            EditorUtility.SetDirty(material);return material;
        }
        static Mesh BakeContinuousTerrain(TerrainData data)
        {
            const int segments=192,rings=64;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            void Add(float x,float z)
            {
                float u=(x-GroundOrigin.x)/GroundSize.x,v=(z-GroundOrigin.z)/GroundSize.z;
                vertices.Add(new Vector3(x,GroundOrigin.y+data.GetInterpolatedHeight(u,v),z));normals.Add(data.GetInterpolatedNormal(u,v));uv.Add(new Vector2(u,v));
            }
            Add(0,0);
            for(int ring=1;ring<=rings;ring++)for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments,x=.76f*Mathf.Cos(a),z=.62f*Mathf.Sin(a),angle=Mathf.Atan2(z,x),outline=1+.035f*Mathf.Sin(angle*3)+.025f*Mathf.Cos(angle*5);
                Add(x*outline*ring/rings,z*outline*ring/rings);
            }
            for(int i=0;i<segments;i++)indices.AddRange(new[]{0,1+(i+1)%segments,1+i});
            for(int ring=0;ring<rings-1;ring++)for(int i=0;i<segments;i++)
            {int a=1+ring*segments+i,b=1+ring*segments+(i+1)%segments,c=a+segments,d=b+segments;indices.AddRange(new[]{a,b,c,b,d,c});}
            var mesh=new Mesh{name="LakeParkContinuousTerrain",indexFormat=IndexFormat.UInt16};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();return mesh;
        }
        static void BuildTerrainGraybox()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before creating Terrain authoring assets.");
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();if(!layout)throw new InvalidOperationException("Open the XR assembly scene first.");
            Directory.CreateDirectory(TerrainGroundFolder);Directory.CreateDirectory(TerrainGroundOutput);AssetDatabase.Refresh();
            var root=layout.diorama.Root;var house=root.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Park · Cedar");var building=RootBounds(house,root);building.Expand(new Vector3(.025f,0,.025f));
            var pond=root.GetComponentsInChildren<MeshRenderer>().First(r=>r.transform.name.Contains("Turquoise pond")||r.transform.parent&&r.transform.parent.name.Contains("Turquoise pond"));
            float water=RootBounds(pond,root).center.y;
            string dataPath=TerrainGroundFolder+"/LakeParkTerrain.asset";var data=AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if(!data){data=new TerrainData{name="LakeParkTerrain"};AssetDatabase.CreateAsset(data,dataPath);}
            data.heightmapResolution=129;data.size=GroundSize;data.alphamapResolution=256;data.baseMapResolution=256;
            var heights=new float[129,129];
            for(int z=0;z<129;z++)for(int x=0;x<129;x++)
            {float px=GroundOrigin.x+GroundSize.x*x/128f,pz=GroundOrigin.z+GroundSize.z*z/128f;heights[z,x]=Mathf.Clamp01((TerrainDesignHeight(px,pz,water,building)-GroundOrigin.y)/GroundSize.y);}
            data.SetHeights(0,0,heights);var holes=new bool[128,128];
            for(int z=0;z<128;z++)for(int x=0;x<128;x++)holes[z,x]=GroundRadius(GroundOrigin.x+GroundSize.x*(x+.5f)/128f,GroundOrigin.z+GroundSize.z*(z+.5f)/128f)<1;
            data.SetHoles(0,0,holes);
            var layers=new TerrainLayer[3];
            for(int i=0;i<3;i++)
            {
                string texturePath=TerrainGroundFolder+"/GrayLayer"+i+".asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if(!texture){texture=new Texture2D(2,2,TextureFormat.RGBA32,false){name="GrayLayer"+i};AssetDatabase.CreateAsset(texture,texturePath);}
                var gray=GroundGrays[i];gray.a=0;texture.SetPixels(Enumerable.Repeat(gray,4).ToArray());texture.Apply();EditorUtility.SetDirty(texture);
                string layerPath=TerrainGroundFolder+"/GrayLayer"+i+".terrainlayer";var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
                if(!layer){layer=new TerrainLayer{name="GrayLayer"+i};AssetDatabase.CreateAsset(layer,layerPath);}layer.diffuseTexture=texture;layer.tileSize=new Vector2(.25f,.25f);layer.smoothness=0;layer.metallic=0;layers[i]=layer;EditorUtility.SetDirty(layer);
            }
            data.terrainLayers=layers;var weights=new float[256,256,3];
            for(int z=0;z<256;z++)for(int x=0;x<256;x++)
            {
                float u=x/255f,v=z/255f,px=GroundOrigin.x+GroundSize.x*u,pz=GroundOrigin.z+GroundSize.z*v;
                var w=TerrainWeights(px,pz,water,data.GetInterpolatedHeight(u,v)+GroundOrigin.y);weights[z,x,0]=w.x;weights[z,x,1]=w.y;weights[z,x,2]=w.z;
            }
            data.SetAlphamaps(0,0,weights);EditorUtility.SetDirty(data);
            string meshPath=TerrainGroundFolder+"/LakeParkContinuousTerrain.asset";var generated=BakeContinuousTerrain(data);var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh){mesh=generated;AssetDatabase.CreateAsset(mesh,meshPath);}else{mesh.Clear();mesh.indexFormat=IndexFormat.UInt16;mesh.SetVertices(generated.vertices);mesh.SetNormals(generated.normals);mesh.SetUVs(0,generated.uv);mesh.SetTriangles(generated.triangles,0);mesh.bounds=generated.bounds;mesh.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(mesh);}
            var nativeMaterial=GrayTerrainMaterial("NativeTerrainGray",data,true);var runtimeMaterial=GrayTerrainMaterial("TabletopTerrainGray",data,false);
            AssetDatabase.SaveAssets();CreateTerrainGrayScene(layout,data,mesh,nativeMaterial,runtimeMaterial,water);
        }

        static void CaptureTerrainGray(Transform root,string name,Vector3 offset,string outputDirectory=null,Vector3? focus=null)
        {
            var go=new GameObject("Terrain review camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;camera.fieldOfView=43;camera.nearClipPlane=.005f;camera.farClipPlane=8;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.16f,.18f);camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
            var target=root.TransformPoint(focus??new Vector3(0,.025f,0));var delta=root.TransformVector(offset);camera.transform.SetPositionAndRotation(target+delta,Quaternion.LookRotation(-delta,root.up));
            var rt=new RenderTexture(1600,1100,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=rt;
            try{camera.Render();RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(outputDirectory??TerrainGroundOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{RenderTexture.active=previous;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}
        }
        static void CreateTerrainGrayScene(XRAssemblySceneLayout layout,TerrainData data,Mesh mesh,Material nativeMaterial,Material runtimeMaterial,float water,string outputDirectory=null)
        {
            var output=outputDirectory??TerrainGroundOutput;Directory.CreateDirectory(output);
            string scenePath="Assets/JunkyardRocketClub/Scenes/XRTerrainGroundAuthoring.unity";
            string prefabPath=TerrainGroundFolder+"/LakeParkTerrainPreview.prefab";
            var originalScene=SceneManager.GetActiveScene();var sourceBytes=File.ReadAllBytes(AssemblyScene);var originalFrame=layout.diorama.Root.localToWorldMatrix;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                var context=UnityEngine.Object.Instantiate(layout.diorama.Root.gameObject);context.name="LakePark · continuous Terrain context";context.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);context.transform.localScale=Vector3.one;
                foreach(var node in context.GetComponentsInChildren<Transform>(true))
                {
                    node.gameObject.layer=31;
                    if(node.name.Contains("Rooted grass")||node.name.Contains("Point Grass")||node.name.Contains("fluffy groundcover")||node.name.Contains("Meadow apron"))node.gameObject.SetActive(false);
                }
                foreach(var renderer in context.GetComponentsInChildren<MeshRenderer>(true))
                    if(renderer.name=="Park · Meadow"||renderer.name=="Park · Sand")renderer.enabled=false;
                // Replant existing vegetation vertically on the heightfield. Its
                // horizontal composition and the game's anchors are unchanged.
                var trees=context.transform.Find("Meadow · vendor trees and bushes");
                if(trees)foreach(Transform plant in trees)
                {
                    var rs=plant.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=RootBounds(rs[0],context.transform);foreach(var r in rs.Skip(1))b.Encapsulate(RootBounds(r,context.transform));
                    float u=(b.center.x-GroundOrigin.x)/GroundSize.x,v=(b.center.z-GroundOrigin.z)/GroundSize.z;
                    plant.localPosition+=Vector3.up*(data.GetInterpolatedHeight(u,v)+GroundOrigin.y-b.min.y-.001f);
                }
                string waterPath=TerrainGroundFolder+"/GrayWater.mat";var waterMaterial=AssetDatabase.LoadAssetAtPath<Material>(waterPath);
                if(!waterMaterial){waterMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="GrayWater"};AssetDatabase.CreateAsset(waterMaterial,waterPath);}waterMaterial.SetColor("_BaseColor",new Color(.24f,.29f,.31f));waterMaterial.SetFloat("_Smoothness",.05f);EditorUtility.SetDirty(waterMaterial);
                var pond=context.GetComponentsInChildren<MeshRenderer>().First(r=>r.name.Contains("Turquoise pond")||r.transform.parent&&r.transform.parent.name.Contains("Turquoise pond"));
                pond.sharedMaterials=Enumerable.Repeat(waterMaterial,pond.sharedMaterials.Length).ToArray();pond.transform.localScale=Vector3.Scale(pond.transform.localScale,new Vector3(1.04f,1,1.04f));
                var proxy=new GameObject("Continuous ground · baked from TerrainData");proxy.layer=31;proxy.transform.SetParent(context.transform,false);proxy.AddComponent<MeshFilter>().sharedMesh=mesh;var proxyRenderer=proxy.AddComponent<MeshRenderer>();proxyRenderer.sharedMaterial=runtimeMaterial;proxyRenderer.shadowCastingMode=ShadowCastingMode.On;proxy.SetActive(false);
                var native=Terrain.CreateTerrainGameObject(data);native.name="Editable Unity Terrain · LakePark";native.layer=31;native.transform.position=GroundOrigin;var terrain=native.GetComponent<Terrain>();terrain.materialTemplate=nativeMaterial;terrain.drawInstanced=true;terrain.heightmapPixelError=3;terrain.detailObjectDensity=0;terrain.drawTreesAndFoliage=false;terrain.basemapDistance=20;
                var lightObject=new GameObject("Terrain study · directional light");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.15f;light.shadows=LightShadows.Soft;light.shadowBias=.035f;light.shadowNormalBias=.025f;light.transform.rotation=Quaternion.Euler(48,-32,0);RenderSettings.sun=light;
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.36f,.36f);RenderSettings.fog=false;
                var enabled=context.GetComponentsInChildren<Renderer>(true).ToDictionary(r=>r,r=>r.enabled);
                foreach(var r in enabled.Keys)if(r!=pond)r.enabled=false;
                CaptureTerrainGray(context.transform,"01-native-terrain-gray",new Vector3(.82f,1.03f,-1.30f),output);
                CaptureTerrainGray(context.transform,"02-native-terrain-shore",new Vector3(.65f,.32f,-.85f),output);
                foreach(var entry in enabled)entry.Key.enabled=entry.Value;
                CaptureTerrainGray(context.transform,"03-native-terrain-context",new Vector3(.82f,1.03f,-1.30f),output);
                native.SetActive(false);proxy.SetActive(true);
                var runtimeEnabled=context.GetComponentsInChildren<Renderer>(true).ToDictionary(r=>r,r=>r.enabled);
                foreach(var r in runtimeEnabled.Keys)if(r!=proxyRenderer)r.enabled=false;
                CaptureTerrainGray(context.transform,"06-tabletop-heightfield-only",new Vector3(.65f,.72f,-1.16f),output);
                if(outputDirectory!=null)
                {
                    pond.enabled=true;
                    CaptureTerrainGray(context.transform,"07-sand-grass-transition",new Vector3(.12f,.38f,-.38f),output,new Vector3(-.26f,.035f,-.20f));
                    pond.enabled=false;
                }
                foreach(var entry in runtimeEnabled)entry.Key.enabled=entry.Value;
                var checks=new List<string>();
                void Check(bool passed,string message){checks.Add((passed?"PASS ":"FAIL ")+message);}
                Check(data.heightmapResolution==129&&data.terrainLayers.Length==3,"Native TerrainData uses a 129x129 heightfield and three paintable Terrain Layers");
                Check(terrain.isActiveAndEnabled==false&&proxy.activeInHierarchy,"Authoring Terrain and tabletop proxy are never drawn on top of each other");
                Check(data.GetInterpolatedHeight(.5f,.5f)+GroundOrigin.y<water-.020f,"The lake is a basin below the existing water level");
                Check(mesh.vertices.Max(v=>v.y)>.080f,"Broad landforms rise above the former flat ground plane");
                Check(mesh.triangles.Length/3<30000,"One continuous tabletop ground mesh stays below 30,000 triangles: "+mesh.triangles.Length/3);
                var vertices=mesh.vertices;float maxHeightError=0;
                var texcoords=mesh.uv;for(int i=0;i<vertices.Length;i+=13)maxHeightError=Mathf.Max(maxHeightError,Mathf.Abs(vertices[i].y-(GroundOrigin.y+data.GetInterpolatedHeight(texcoords[i].x,texcoords[i].y))));
                Check(maxHeightError<.0001f,"Baked ground vertices match the editable TerrainData heightfield");
                var collider=proxy.AddComponent<MeshCollider>();collider.sharedMesh=mesh;float maxPoseError=0;
                foreach(var pose in new[]{new Vector3(1,0,0),new Vector3(1.3f,57,.3f),new Vector3(.7f,134,-.2f)})
                {
                    context.transform.SetPositionAndRotation(new Vector3(pose.z,.12f,pose.z*.5f),Quaternion.Euler(0,pose.y,0));context.transform.localScale=Vector3.one*pose.x;Physics.SyncTransforms();
                    foreach(var uv in new[]{new Vector2(.25f,.70f),new Vector2(.50f,.50f),new Vector2(.75f,.30f)})
                    {
                        var expected=context.transform.TransformPoint(GroundOrigin+new Vector3(uv.x*GroundSize.x,data.GetInterpolatedHeight(uv.x,uv.y),uv.y*GroundSize.z));
                        bool hit=collider.Raycast(new Ray(expected+Vector3.up,Vector3.down),out var contact,2);Check(hit,"Continuous surface raycast follows tabletop pose "+pose+" at "+uv);if(hit)maxPoseError=Mathf.Max(maxPoseError,Vector3.Distance(expected,contact.point));
                    }
                }
                Check(maxPoseError<.002f,"Rotation/translation/scale preserve surface alignment; max error "+maxPoseError.ToString("F6")+" m");UnityEngine.Object.DestroyImmediate(collider);
                context.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);context.transform.localScale=Vector3.one;
                CaptureTerrainGray(context.transform,"04-tabletop-terrain-context",new Vector3(.82f,1.03f,-1.30f),output);
                CaptureTerrainGray(context.transform,"05-tabletop-terrain-low",new Vector3(.48f,.29f,-.86f),output);
                Check(!context.GetComponentsInChildren<Collider>(true).Any(),"Runtime preview introduces no interaction-blocking colliders");
                PrefabUtility.SaveAsPrefabAsset(context,prefabPath);
                proxy.SetActive(false);native.SetActive(true);
                var cameraObject=new GameObject("Authoring preview camera");var camera=cameraObject.AddComponent<Camera>();camera.fieldOfView=43;camera.nearClipPlane=.005f;camera.cullingMask=1<<31;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
                camera.transform.SetPositionAndRotation(new Vector3(.82f,1.055f,-1.30f),Quaternion.LookRotation(new Vector3(-.82f,-1.03f,1.30f)));
                EditorSceneManager.SaveScene(scene,scenePath);AssetDatabase.SaveAssets();
                Check(File.ReadAllBytes(AssemblyScene).SequenceEqual(sourceBytes)&&layout.diorama.Root.localToWorldMatrix==originalFrame,"Production scene file and tabletop placement remain unchanged during graybox authoring");
                File.WriteAllLines(Path.Combine(output,"validation.txt"),checks);
                File.WriteAllText(Path.Combine(output,"graybox-summary.json"),"{\"heightmapResolution\":129,\"terrainLayers\":3,\"triangles\":"+mesh.triangles.Length/3+",\"waterHeight\":"+water.ToString(System.Globalization.CultureInfo.InvariantCulture)+",\"nativeTerrainAuthoringScene\":\""+scenePath+"\",\"tabletopPreviewPrefab\":\""+prefabPath+"\",\"productionSceneModified\":false,\"buildProduced\":false}");
                if(checks.Any(c=>c.StartsWith("FAIL ")))throw new InvalidOperationException("Terrain graybox checks failed; see "+output);
            }
            finally{SceneManager.SetActiveScene(originalScene);EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
#endif
