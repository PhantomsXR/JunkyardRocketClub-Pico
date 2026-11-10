#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string ShortPileFolder=ParkFolder+"/ShortPile";
        const int PileShells=24;
        static Mesh BuildShortPile(bool field,Bounds building)
        {
            int nx=field?64:18,nz=field?52:14;
            float width=field?1.46f:.30f,depth=field?1.18f:.24f;
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var layers=new List<Vector2>();var indices=new List<int>();
            float Height(float x,float z)
            {
                if(!field)return 0;
                float r=new Vector2(x/.59f,z/.475f).magnitude;
                return r<.985f?.0292f:r<1.035f?Mathf.Lerp(.0284f,.0242f,Mathf.InverseLerp(.985f,1.035f,r)):r<1.12f?Mathf.Lerp(.0242f,.0122f,Mathf.InverseLerp(1.035f,1.12f,r)):Mathf.Lerp(.0122f,.0042f,Mathf.InverseLerp(1.12f,1.22f,r));
            }
            Vector3 Point(int x,int z){float px=-width*.5f+width*x/nx,pz=-depth*.5f+depth*z/nz;return new Vector3(px,Height(px,pz),pz);}
            bool Keep(int x,int z)
            {
                if(!field)return true;
                var p=(Point(x,z)+Point(x+1,z+1))*.5f;
                return new Vector2(p.x/.59f,p.z/.475f).magnitude<1.21f&&new Vector2(p.x/.315f,p.z/.238f).magnitude>1.08f&&Mathf.Abs(new Vector2(p.x/.405f,p.z/.315f).magnitude-1)>.025f&&!building.Contains(new Vector3(p.x,building.center.y,p.z));
            }
            int Add(Vector3 p,float t,bool fin){int i=vertices.Count;vertices.Add(p);normals.Add(Vector3.up);layers.Add(new Vector2(t,fin?1:0));return i;}
            for(int shell=0;shell<=PileShells;shell++)
            {
                int start=vertices.Count;
                for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)Add(Point(x,z),shell/(float)PileShells,false);
                for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
                {
                    if(!Keep(x,z))continue;int a=start+z*(nx+1)+x,b=a+nx+1;
                    indices.AddRange(new[]{a,b,a+1,a+1,b,b+1});
                }
            }
            // Prebuilt fins supply vertical cross sections at grazing angles.
            // They share the same strand field as the shells and use no GS stage.
            void Fin(Vector3 a,Vector3 b)
            {
                int i=Add(a,0,true);Add(b,0,true);Add(a,1,true);Add(b,1,true);
                indices.AddRange(new[]{i,i+2,i+1,i+1,i+2,i+3});
            }
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
            {
                if(!Keep(x,z))continue;
                if(x%2==0)Fin(Point(x,z),Point(x,z+1));
                if(z%2==0)Fin(Point(x,z),Point(x+1,z));
            }
            var mesh=new Mesh{name=field?"ShortPileField":"ShortPilePrototype",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,layers);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.08f);mesh.bounds=bounds;return mesh;
        }
        static Texture2DArray BuildFurVolume()
        {
            const int size=256;string path=ShortPileFolder+"/CurvedFurVolume.asset";
            var volume=AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);if(volume)return volume;
            volume=new Texture2DArray(size,size,PileShells+1,TextureFormat.RGBA32,true,true){name="CurvedFurVolume",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            // Each slice is a cross-section of the same bent, fine cylindrical
            // hairs. Unlike a height field, the centres move as each hair curls.
            const int count=5200;var random=new System.Random(581903);float R()=>(float)random.NextDouble();
            var fibres=new (float x,float z,float radius,float height,float angle,float curl,float seed)[count];
            for(int i=0;i<count;i++)
            {
                float x=R()*size,z=R()*size;
                float angle=Mathf.PerlinNoise(x/53+7,z/53+19)*Mathf.PI*4+(R()-.5f)*1.5f;
                fibres[i]=(x,z,Mathf.Lerp(.65f,1.15f,R()),Mathf.Lerp(.58f,1,R()),angle,Mathf.Lerp(-2.5f,2.5f,R()),R());
            }
            for(int slice=0;slice<=PileShells;slice++)
            {
                float t=slice/(float)PileShells;var pixels=new Color[size*size];
                for(int i=0;i<pixels.Length;i++)pixels[i]=new Color(0,.5f,.5f,.5f);
                foreach(var f in fibres)
                {
                    float u=t/f.height;if(u>=1)continue;
                    var direction=new Vector2(Mathf.Cos(f.angle),Mathf.Sin(f.angle));var side=new Vector2(-direction.y,direction.x);
                    var offset=direction*(1.5f*u+5*u*u)+side*(Mathf.Sin(u*Mathf.PI)*f.curl);
                    var derivative=direction*(1.5f+10*u)+side*(Mathf.Cos(u*Mathf.PI)*Mathf.PI*f.curl);
                    var tangent=new Vector3(derivative.x/(size*14f),.0038f*f.height,derivative.y/(size*14f)).normalized;
                    float radius=f.radius*Mathf.Pow(1-u,.28f),x=f.x+offset.x,z=f.z+offset.y;
                    for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)
                    {
                        int px=Mathf.FloorToInt(x)+dx,pz=Mathf.FloorToInt(z)+dz;
                        float ox=(px+.5f-x)/radius,oz=(pz+.5f-z)/radius,d=ox*ox+oz*oz;
                        if(d>=1)continue;int index=((pz+size)%size)*size+(px+size)%size;
                        float opacity=(1-d)*Mathf.SmoothStep(0,1,(1-u)*7);
                        if(opacity>pixels[index].r)pixels[index]=new Color(opacity,.5f+tangent.x*.5f,.5f+tangent.z*.5f,f.seed);
                    }
                }
                volume.SetPixels(pixels,slice);
            }
            volume.Apply(true,false);AssetDatabase.CreateAsset(volume,path);return volume;
        }
        static void ReviewShortPilePrototype()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before reviewing the grass prototype.");
            Directory.CreateDirectory(SoftGrassOutput);
            var shader=Shader.Find("JRC/XR/Short Pile Fur");
            if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Short pile shader does not compile.");
            var material=new Material(shader);material.SetTexture("_FurVolume",BuildFurVolume());var mesh=BuildShortPile(false,new Bounds());
            var patch=new GameObject("Temporary continuous pile prototype");patch.layer=31;
            patch.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=patch.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            float time=Shader.GetGlobalFloat("_JRCMeadowTime"),motion=Shader.GetGlobalFloat("_JRCMeadowMotion");var contacts=Shader.GetGlobalVectorArray("_JRCMeadowContacts");var pads=Shader.GetGlobalVectorArray("_JRCMeadowPads");var shade=Shader.GetGlobalVector("_JRCContactStrength");
            try
            {
                Shader.SetGlobalFloat("_JRCMeadowTime",0);Shader.SetGlobalFloat("_JRCMeadowMotion",1);Shader.SetGlobalVectorArray("_JRCMeadowContacts",new Vector4[9]);Shader.SetGlobalVectorArray("_JRCMeadowPads",new Vector4[4]);Shader.SetGlobalVector("_JRCContactStrength",Vector4.zero);
                RenderPilePrototype(patch.transform,new Vector3(.10f,.24f,-.29f),"pile-prototype-top");
                RenderPilePrototype(patch.transform,new Vector3(.055f,.09f,-.13f),"pile-prototype-close");
                RenderPilePrototype(patch.transform,new Vector3(.05f,.04f,-.23f),"pile-prototype-low");
                File.WriteAllText(Path.Combine(SoftGrassOutput,"pile-prototype.json"),JsonUtility.ToJson(new PileReport{shells=PileShells,triangles=mesh.triangles.Length/3,shader=shader.name,graphics=SystemInfo.graphicsDeviceType.ToString()},true));
            }
            finally
            {
                Shader.SetGlobalFloat("_JRCMeadowTime",time);Shader.SetGlobalFloat("_JRCMeadowMotion",motion);Shader.SetGlobalVectorArray("_JRCMeadowContacts",contacts);Shader.SetGlobalVectorArray("_JRCMeadowPads",pads);Shader.SetGlobalVector("_JRCContactStrength",shade);
                UnityEngine.Object.DestroyImmediate(patch);UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(material);
            }
        }
        [Serializable]sealed class PileReport{public int shells,triangles;public string shader,graphics;}
        static void RenderPilePrototype(Transform root,Vector3 delta,string name)
        {
            var go=new GameObject("Temporary pile camera");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;camera.nearClipPlane=.001f;camera.farClipPlane=3;camera.fieldOfView=40;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.17f,.14f);
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            camera.transform.SetPositionAndRotation(root.position+delta,Quaternion.LookRotation(-delta));
            var texture=new RenderTexture(1400,1000,24){antiAliasing=4};var previous=RenderTexture.active;camera.targetTexture=texture;
            try
            {
                camera.Render();RenderTexture.active=texture;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(SoftGrassOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
            }
            finally{RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
