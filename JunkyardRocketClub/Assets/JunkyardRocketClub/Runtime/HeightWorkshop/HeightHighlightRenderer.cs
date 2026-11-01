using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    public sealed class HeightHighlightRenderer:IDisposable
    {
        readonly HeightHighlightCapture.Clip clip;readonly Camera camera;readonly GameObject actors;
        readonly List<GameObject> copies=new List<GameObject>();readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<Renderer> originals=new List<Renderer>();readonly List<bool> hidden=new List<bool>();
        readonly List<MeshFilter> foamGeometry=new List<MeshFilter>();readonly WorkshopLakeContactFoam foam;
        readonly ParticleSystem.Particle[] particleBuffer=new ParticleSystem.Particle[512];readonly Dictionary<uint,ParticleSystem.Particle> nextParticles=new Dictionary<uint,ParticleSystem.Particle>();
        bool disposed;
#if UNITY_EDITOR
        public bool EditorSkipPET {get;set;}
#endif
        public RenderTexture Texture {get;private set;}
        public HeightHighlightRenderer(HeightHighlightCapture.Clip recording,Camera source,int width=960,int height=540)
        {
            clip=recording;foam=UnityEngine.Object.FindAnyObjectByType<WorkshopLakeContactFoam>();actors=new GameObject("Highlights · presentation only");actors.SetActive(false);
            camera=new GameObject("Highlights · clean camera").AddComponent<Camera>();camera.CopyFrom(source);camera.stereoTargetEye=StereoTargetEyeMask.None;camera.enabled=false;camera.cullingMask&=~(1<<29);camera.fieldOfView=42;
            var data=camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();data.allowXRRendering=false;data.requiresDepthTexture=true;data.requiresColorTexture=true;
            var sourceData=source.GetComponent<UniversalAdditionalCameraData>();if(sourceData){data.renderPostProcessing=sourceData.renderPostProcessing;data.volumeLayerMask=sourceData.volumeLayerMask;data.volumeTrigger=sourceData.volumeTrigger;data.renderShadows=sourceData.renderShadows;var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;if(pipeline)for(int i=0;i<pipeline.rendererDataList.Length;i++)if(pipeline.rendererDataList[i]&&pipeline.GetRenderer(i)==sourceData.scriptableRenderer){data.SetRenderer(i);break;}}
            data.antialiasing=AntialiasingMode.None;camera.allowDynamicResolution=false;camera.allowMSAA=true;
            Texture=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name="Highlights full-resolution scene",useDynamicScale=false};var descriptor=Texture.descriptor;descriptor.msaaSamples=4;Texture.antiAliasing=SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);Texture.Create();camera.targetTexture=Texture;camera.aspect=width/(float)height;
            foreach(var t in clip.tracks)
            {
                var go=new GameObject("Recorded actor");go.transform.SetParent(actors.transform,false);copies.Add(go);originals.Add(t.source);
                if(t.particle)
                {
                    var ps=go.AddComponent<ParticleSystem>();var main=ps.main;main.playOnAwake=false;main.maxParticles=512;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;main.gravityModifier=0;main.loop=false;
                    var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterials=t.materials;r.renderMode=t.particleMode;if(t.mesh)r.mesh=t.mesh;ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);meshes.Add(null);
                }
                else
                {
                    bool repair=!t.dynamic&&t.mesh.isReadable&&!t.mesh.HasVertexAttribute(VertexAttribute.Tangent)&&Array.Exists(t.materials,m=>m&&m.shader&&m.shader.name=="JunkyardRocketClub/Polished PET");
                    var mesh=t.dynamic?new Mesh{name="Replay dynamic surface"}:repair?UnityEngine.Object.Instantiate(t.mesh):t.mesh;
                    if(repair){if(!mesh.HasVertexAttribute(VertexAttribute.Normal))mesh.RecalculateNormals();mesh.RecalculateTangents();}
                    meshes.Add(t.dynamic||repair?mesh:null);var filter=go.AddComponent<MeshFilter>();filter.sharedMesh=mesh;if(!t.line)foamGeometry.Add(filter);var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=t.materials;r.shadowCastingMode=t.source?t.source.shadowCastingMode:ShadowCastingMode.On;if(t.source){go.layer=t.source.gameObject.layer;r.renderingLayerMask=t.source.renderingLayerMask;r.receiveShadows=t.source.receiveShadows;r.lightProbeUsage=t.source.lightProbeUsage;r.reflectionProbeUsage=t.source.reflectionProbeUsage;}
                }
            }
        }
        public Vector3 Render(float time,bool wide=false)
        {
            int index=clip.FrameIndex(time),next=Mathf.Min(index+1,clip.frames.Count-1);float blend=Mathf.InverseLerp(clip.frames[index].time,clip.frames[next].time,time);var focus=Vector3.Lerp(clip.frames[index].focus,clip.frames[next].focus,blend);
            actors.SetActive(true);hidden.Clear();var bounds=new Bounds();bool bounded=false;
            try
            {
                for(int i=0;i<copies.Count;i++)
                {
                    var t=clip.tracks[i];var a=t.poses[index];var b=t.poses[next];var go=copies[i];go.SetActive(a!=null&&a.visible);if(a==null||!a.visible)continue;
                    bool smooth=b!=null&&b.visible;go.transform.SetPositionAndRotation(smooth?Vector3.Lerp(a.position,b.position,blend):a.position,smooth?Quaternion.Slerp(a.rotation,b.rotation,blend):a.rotation);go.transform.localScale=a.scale;
                    if(t.particle)
                    {
                        nextParticles.Clear();if(b?.particles!=null)foreach(var particle in b.particles)nextParticles[particle.randomSeed]=particle;
                        for(int j=0;j<a.particles.Length;j++){var particle=a.particles[j];if(nextParticles.TryGetValue(particle.randomSeed,out var future)){particle.position=Vector3.Lerp(particle.position,future.position,blend);particle.startColor=Color32.Lerp(particle.startColor,future.startColor,blend);particle.startSize3D=Vector3.Lerp(particle.startSize3D,future.startSize3D,blend);}else{Color color=particle.startColor;color.a*=1-blend;particle.startColor=color;}particleBuffer[j]=particle;}
                        go.GetComponent<ParticleSystem>().SetParticles(particleBuffer,a.particles.Length);continue;
                    }
                    var r=go.GetComponent<MeshRenderer>();r.SetPropertyBlock(a.block);
#if UNITY_EDITOR
                    r.forceRenderingOff=EditorSkipPET&&Array.Exists(t.materials,m=>m&&m.shader&&m.shader.name=="JunkyardRocketClub/Polished PET");
#endif
                    if(t.dynamic&&a.vertices!=null){var mesh=meshes[i];mesh.Clear();mesh.vertices=a.vertices;mesh.triangles=a.triangles;if(a.normals.Length==a.vertices.Length)mesh.normals=a.normals;if(a.uv.Length==a.vertices.Length)mesh.uv=a.uv;if(a.colors.Length==a.vertices.Length)mesh.colors=a.colors;mesh.RecalculateBounds();}
                    if(!t.line&&Vector3.Distance(a.position,focus)<4){if(!bounded){bounds=r.bounds;bounded=true;}else bounds.Encapsulate(r.bounds);}
                }
                float distance=2;if(bounded){focus=bounds.center;float extent=Mathf.Max(bounds.extents.y,bounds.extents.x/camera.aspect)+bounds.extents.z*.5f;distance=Mathf.Clamp(extent/Mathf.Tan(21*Mathf.Deg2Rad)*1.25f+bounds.extents.z,.75f,9);}
                if(wide){focus=Vector3.Lerp(clip.origin,focus,.5f);distance=Mathf.Max(distance,Vector3.Distance(clip.origin,clip.frames[index].focus)*1.5f+4);}
                camera.transform.position=focus+new Vector3(1.1f,.55f,-2).normalized*distance;camera.transform.position=new Vector3(camera.transform.position.x,Mathf.Max(.4f,camera.transform.position.y),camera.transform.position.z);camera.transform.LookAt(focus);
                foreach(var original in originals){hidden.Add(original&&original.forceRenderingOff);if(original)original.forceRenderingOff=true;}
                if(foam)foam.UsePresentation(foamGeometry);RenderFullResolution(camera,Texture);return focus;
            }
            finally{for(int i=0;i<hidden.Count;i++)if(originals[i])originals[i].forceRenderingOff=hidden[i];actors.SetActive(false);if(foam)foam.UsePresentation(null);}
        }
        public static void RenderFullResolution(Camera view,RenderTexture target)
        {
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;float previous=pipeline?pipeline.renderScale:1;
            try
            {
                if(pipeline)pipeline.renderScale=1;
                var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
                if(RenderPipeline.SupportsRenderRequest(view,request))RenderPipeline.SubmitRenderRequest(view,request);else view.Render();
            }
            finally{if(pipeline)pipeline.renderScale=previous;}
        }
        public Texture2D Read()
        {var active=RenderTexture.active;try{RenderTexture.active=Texture;var result=new Texture2D(Texture.width,Texture.height,TextureFormat.RGBA32,false);result.ReadPixels(new Rect(0,0,Texture.width,Texture.height),0,0);result.Apply();return result;}finally{RenderTexture.active=active;}}
        public void Dispose(){if(disposed)return;disposed=true;foreach(var mesh in meshes)if(mesh)UnityEngine.Object.Destroy(mesh);if(actors)UnityEngine.Object.Destroy(actors);if(camera)UnityEngine.Object.Destroy(camera.gameObject);if(Texture){Texture.Release();UnityEngine.Object.Destroy(Texture);}}
    }
}
