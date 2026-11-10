#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        // These patterns are evaluated only while authoring. The headset samples
        // a mipmapped albedo atlas; there is no procedural fragment noise.
        static float SurfaceNoise(float x,float z,float frequency,float seed)
            =>Mathf.PerlinNoise(x*frequency+seed,z*frequency+seed*.731f);

        static float EllipseEdgeDistance(float x,float z,float a,float b)
        {
            float r=new Vector2(x/a,z/b).magnitude;
            if(r<.001f)return -Mathf.Min(a,b);
            float gradient=new Vector2(x/(a*a*r),z/(b*b*r)).magnitude;
            return (r-1)/Mathf.Max(.001f,gradient);
        }

        static Vector3 SandGrassWeights(float x,float z,float water,float height)
        {
            float broad=SurfaceNoise(x,z,6,21.4f),patch=SurfaceNoise(x,z,18,63.2f);
            float warp=(broad-.5f)*.014f;
            float halfWidth=.010f+.008f*SurfaceNoise(x,z,9,17.8f);
            // A wide zone of interleaving patches with short local gradients,
            // rather than one uniformly blurred stripe. Small shapes remain
            // baked into mipmaps and never become alpha-tested geometry.
            float breakup=(patch-.5f)*.030f+(SurfaceNoise(x,z,48,42.7f)-.5f)*.044f;
            float roadDistance=Mathf.Abs(EllipseEdgeDistance(x,z,.405f,.315f)+warp);
            float roadEdge=roadDistance-halfWidth;
            float road=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.001f,.008f,roadEdge+breakup));
            float clearTrack=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.003f,.008f,roadDistance));road=Mathf.Max(road,clearTrack);
            float shoreEdge=EllipseEdgeDistance(x,z,.315f,.238f)+warp+breakup;
            float shore=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.043f,.056f,shoreEdge));
            float sand=Mathf.Max(road,shore);
            // Sparse grassy soil occupies the mixing zone, without drawing a
            // separate brown outline around the road.
            float fringe=4*sand*(1-sand);
            float wet=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(water-.003f,water+.010f,height));
            float soil=fringe*.19f+wet*.12f*(1-road);
            return new Vector3((1-sand)*(1-soil),soil,sand*(1-soil));
        }

        static void SurfaceLayerColors(float x,float z,out Color grass,out Color sparse,out Color sand)
        {
            float broad=SurfaceNoise(x,z,4,91.3f)-.5f;
            float medium=SurfaceNoise(x,z,16,37.9f)-.5f;
            float soft=SurfaceNoise(x,z,32,14.1f)-.5f;
            float grassTone=broad*.12f+medium*.045f+soft*.012f;
            float sandTone=broad*.035f+medium*.018f;
            grass=new Color(.535f+grassTone,.622f+grassTone*.87f,.312f+grassTone*.65f,0);
            sparse=new Color(.650f+grassTone*.5f,.658f+grassTone*.5f,.401f+grassTone*.4f,0);
            sand=new Color(.835f+sandTone,.730f+sandTone,.522f+sandTone*.85f,0);
        }

        static Texture2D SaveSurfaceTexture(string name,int resolution,Color[] pixels)
        {
            string path=TerrainGroundFolder+"/"+name+".png";
            var texture=new Texture2D(resolution,resolution,TextureFormat.RGBA32,false);
            try{texture.SetPixels(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());}
            finally{UnityEngine.Object.DestroyImmediate(texture);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.mipmapEnabled=true;
            importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.wrapMode=TextureWrapMode.Clamp;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=false;importer.isReadable=false;
            importer.maxTextureSize=resolution;importer.textureCompression=TextureImporterCompression.Uncompressed;
            foreach(string platform in new[]{"Android","iPhone"})
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name=platform,overridden=true,maxTextureSize=resolution,format=TextureImporterFormat.ASTC_6x6,compressionQuality=75});
            importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material TerrainSurfaceMaterial(string name,string shader)
        {
            string path=TerrainGroundFolder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find(shader)){name=name};AssetDatabase.CreateAsset(material,path);}
            material.shader=Shader.Find(shader);material.shaderKeywords=Array.Empty<string>();EditorUtility.SetDirty(material);return material;
        }

        static void BuildTerrainSurfaceBlend()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before editing Terrain layers.");
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();
            var data=AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainGroundFolder+"/LakeParkTerrain.asset");
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(TerrainGroundFolder+"/LakeParkContinuousTerrain.asset");
            if(!layout||!data||!mesh)throw new InvalidOperationException("Open the assembly scene and generate the Terrain study first.");
            string output=Path.Combine(TerrainGroundOutput,"SurfaceBlend");Directory.CreateDirectory(output);
            var root=layout.diorama.Root;
            var pond=root.GetComponentsInChildren<MeshRenderer>().First(r=>r.name.Contains("Turquoise pond")||r.transform.parent&&r.transform.parent.name.Contains("Turquoise pond"));
            float water=RootBounds(pond,root).center.y;
            var originalHeights=data.GetHeights(0,0,data.heightmapResolution,data.heightmapResolution);
            var originalVertices=mesh.vertices;var originalTriangles=mesh.triangles;

            const int resolution=512,atlasResolution=1024;
            var layerPixels=new[]{new Color[resolution*resolution],new Color[resolution*resolution],new Color[resolution*resolution]};
            var weights=new float[resolution,resolution,3];int mixed=0;float maxSumError=0;
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
            {
                float u=x/(resolution-1f),v=z/(resolution-1f),px=GroundOrigin.x+u*GroundSize.x,pz=GroundOrigin.z+v*GroundSize.z;
                SurfaceLayerColors(px,pz,out layerPixels[0][z*resolution+x],out layerPixels[1][z*resolution+x],out layerPixels[2][z*resolution+x]);
                var w=SandGrassWeights(px,pz,water,GroundOrigin.y+data.GetInterpolatedHeight(u,v));
                for(int i=0;i<3;i++)weights[z,x,i]=w[i];
                maxSumError=Mathf.Max(maxSumError,Mathf.Abs(w.x+w.y+w.z-1));
                if(w.x>.15f&&w.z>.15f&&GroundRadius(px,pz)<.95f)mixed++;
            }
            var names=new[]{"Grass","SparseGrass","Sand"};var layers=new TerrainLayer[3];
            for(int i=0;i<3;i++)
            {
                var texture=SaveSurfaceTexture(names[i]+"Paint",resolution,layerPixels[i]);
                string path=TerrainGroundFolder+"/"+names[i]+".terrainlayer";
                var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if(!layer){layer=new TerrainLayer{name=names[i]};AssetDatabase.CreateAsset(layer,path);}
                layer.diffuseTexture=texture;layer.normalMapTexture=null;layer.maskMapTexture=null;
                layer.tileSize=new Vector2(GroundSize.x,GroundSize.z);layer.tileOffset=Vector2.zero;
                layer.metallic=0;layer.smoothness=0;layers[i]=layer;EditorUtility.SetDirty(layer);
            }
            data.alphamapResolution=resolution;data.baseMapResolution=resolution;data.terrainLayers=layers;data.SetAlphamaps(0,0,weights);EditorUtility.SetDirty(data);
            // Resample the same layer colors and splat weights into one albedo
            // atlas for the tabletop, blending in linear space like Terrain Lit.
            var composite=new Color[atlasResolution*atlasResolution];
            Color Pixel(int layer,int x,int z)=>layerPixels[layer][z*resolution+x];
            for(int z=0;z<atlasResolution;z++)for(int x=0;x<atlasResolution;x++)
            {
                float fx=x/(atlasResolution-1f)*(resolution-1),fz=z/(atlasResolution-1f)*(resolution-1);
                int x0=(int)fx,z0=(int)fz,x1=Mathf.Min(x0+1,resolution-1),z1=Mathf.Min(z0+1,resolution-1);float tx=fx-x0,tz=fz-z0;
                Color color=Color.clear;
                for(int i=0;i<3;i++)
                {
                    float w=Mathf.Lerp(Mathf.Lerp(weights[z0,x0,i],weights[z0,x1,i],tx),Mathf.Lerp(weights[z1,x0,i],weights[z1,x1,i],tx),tz);
                    var c=Color.Lerp(Color.Lerp(Pixel(i,x0,z0).linear,Pixel(i,x1,z0).linear,tx),Color.Lerp(Pixel(i,x0,z1).linear,Pixel(i,x1,z1).linear,tx),tz);
                    color+=c*w;
                }
                color=color.gamma;color.a=1;composite[z*atlasResolution+x]=color;
            }
            var atlas=SaveSurfaceTexture("SandGrassSurface",atlasResolution,composite);
            var native=TerrainSurfaceMaterial("NativeTerrainSurface","Universal Render Pipeline/Terrain/Lit");
            native.SetFloat("_EnableHeightBlend",0);native.SetFloat("_EnableInstancedPerPixelNormal",0);native.SetFloat("_NumLayersCount",3);
            native.EnableKeyword("_ALPHATEST_ON");native.SetTexture("_TerrainHolesTexture",data.holesTexture);
            var runtime=TerrainSurfaceMaterial("TabletopTerrainSurface","JRC/XR/Terrain Gray Study");
            runtime.SetFloat("_UseSurfaceMap",1);runtime.SetTexture("_SurfaceMap",atlas);
            AssetDatabase.SaveAssets();
            var checks=new List<string>();
            void Check(bool passed,string message){checks.Add((passed?"PASS ":"FAIL ")+message);}
            Check(originalHeights.Cast<float>().SequenceEqual(data.GetHeights(0,0,data.heightmapResolution,data.heightmapResolution).Cast<float>()),"Painting preserves every existing Terrain height sample");
            Check(originalVertices.SequenceEqual(mesh.vertices)&&originalTriangles.SequenceEqual(mesh.triangles),"Painting preserves the continuous mesh geometry and road layout");
            Check(maxSumError<.00001f&&mixed>1000,"Terrain weights are normalized and contain a continuous mixed sand/grass band; mixed texels "+mixed);
            Check(atlas.mipmapCount>1&&atlas.filterMode==FilterMode.Trilinear,"Tabletop atlas has mipmaps and trilinear filtering");
            Check(runtime.GetFloat("_UseSurfaceMap")>.5f&&runtime.GetTexture("_SurfaceMap")==atlas,"Runtime uses one baked albedo atlas without procedural noise or alpha clipping");
            File.WriteAllLines(Path.Combine(output,"surface-validation.txt"),checks);
            if(checks.Any(c=>c.StartsWith("FAIL ")))throw new InvalidOperationException("Surface blend checks failed; see "+output);
            CreateTerrainGrayScene(layout,data,mesh,native,runtime,water,output);
        }
    }
}
#endif
