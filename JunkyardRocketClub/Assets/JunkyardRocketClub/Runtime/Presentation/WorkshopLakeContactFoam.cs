using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Independent of glass depth writes: capture wet geometry into a tiny local mask.
    // Both the silhouette clip and lake sample the same waves. No readback occurs in gameplay.
    [DefaultExecutionOrder(300)]
    public sealed class WorkshopLakeContactFoam:MonoBehaviour
    {
        sealed class VisualCache {public Transform visual;public MeshFilter[] filters;public Renderer[] renderers;}
        readonly Dictionary<WorkshopPart,VisualCache> cache=new Dictionary<WorkshopPart,VisualCache>();
        readonly List<MeshFilter> draws=new List<MeshFilter>();
        IReadOnlyList<MeshFilter> presentation;
        // A replay supplies disposable visual meshes for this render, then restores live geometry.
        public void UsePresentation(IReadOnlyList<MeshFilter> geometry){presentation=geometry;RefreshContact();}
        WorkshopLakeSurface lake;WorkshopSession session;Material material;RenderTexture raw,horizontal,band;CommandBuffer commands;bool wasActive;
        public int ContributorCount {get;private set;}
        public int DrawCount {get;private set;}
        public Vector4 ContactRect {get;private set;}
        public RenderTexture ContactTexture=>band;
        public RenderTexture SilhouetteTexture=>raw;
        public Material CaptureMaterial=>material;
        public void Setup(WorkshopLakeSurface water,WorkshopSession owner)
        {
            lake=water;session=owner;var source=Resources.Load<Material>("WorldV4/DynamicLakeContact");
            if(!source){enabled=false;Debug.LogWarning("Lake contact material is missing");return;}
            material=new Material(source){name="Dynamic lake contact instance"};
            raw=Target("Submerged rocket silhouette");horizontal=Target("Contact horizontal filter");band=Target("Moving water contact band");material.SetTexture("_ContactSource",raw);material.SetTexture("_ContactBlur",horizontal);
            commands=new CommandBuffer{name="Lake · moving contact foam"};
        }
        static RenderTexture Target(string name)
        {var target=new RenderTexture(256,256,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,useMipMap=false,autoGenerateMips=false};target.Create();return target;}
        VisualCache Visual(WorkshopPart part)
        {
            if(cache.TryGetValue(part,out var found)&&found.visual==part.Visual)return found;
            var filters=part.Visual.GetComponentsInChildren<MeshFilter>(true);var renderers=new Renderer[filters.Length];for(int i=0;i<filters.Length;i++)renderers[i]=filters[i].GetComponent<Renderer>();
            return cache[part]=new VisualCache{visual=part.Visual,filters=filters,renderers=renderers};
        }
        void LateUpdate(){RefreshContact();}
        public void RefreshContact()
        {
            if(!lake||!session||!material||commands==null)return;
            draws.Clear();ContributorCount=DrawCount=0;Bounds combined=default;bool any=false;
            if(presentation!=null)
            {
                foreach(var filter in presentation)
                {
                    if(!filter||!filter.sharedMesh||!filter.gameObject.activeInHierarchy)continue;var renderer=filter.GetComponent<Renderer>();if(!renderer||!renderer.enabled)continue;
                    var bounds=renderer.bounds;if(!lake.Contains(bounds.center))continue;float height=lake.HeightAt(bounds.center,Time.time);if(bounds.min.y>height+.012f||bounds.max.y<height-.012f)continue;
                    ContributorCount++;if(!any){combined=bounds;any=true;}else combined.Encapsulate(bounds);draws.Add(filter);
                }
            }
            else foreach(var part in session.parts)
            {
                if(!part||(!part.attached&&!part.flightDetached)||!part.Visual||!part.Visual.gameObject.activeInHierarchy)continue;
                var data=Visual(part);Bounds bounds=default;bool visible=false;
                for(int i=0;i<data.filters.Length;i++)if(data.filters[i]&&data.renderers[i]&&data.renderers[i].enabled&&data.filters[i].gameObject.activeInHierarchy)
                {if(!visible){bounds=data.renderers[i].bounds;visible=true;}else bounds.Encapsulate(data.renderers[i].bounds);}
                if(!visible||!lake.Contains(bounds.center))continue;float height=lake.HeightAt(bounds.center,Time.time);
                if(bounds.min.y>height+.012f||bounds.max.y<height-.012f)continue;
                ContributorCount++;if(!any){combined=bounds;any=true;}else combined.Encapsulate(bounds);
                for(int i=0;i<data.filters.Length;i++)if(data.filters[i]&&data.filters[i].sharedMesh&&data.renderers[i]&&data.renderers[i].enabled&&data.filters[i].gameObject.activeInHierarchy)draws.Add(data.filters[i]);
            }
            if(!any)
            {
                if(wasActive){commands.Clear();commands.SetRenderTarget(raw);commands.ClearRenderTarget(false,true,Color.clear);commands.SetRenderTarget(band);commands.ClearRenderTarget(false,true,Color.clear);var previousTarget=RenderTexture.active;Graphics.ExecuteCommandBuffer(commands);RenderTexture.active=previousTarget;}
                wasActive=false;lake.SetMovingContact(band,ContactRect,false);return;
            }
            ContactRect=new Vector4(combined.center.x-Mathf.Max(.30f,combined.size.x+.30f)*.5f,combined.center.z-Mathf.Max(.30f,combined.size.z+.30f)*.5f,Mathf.Max(.30f,combined.size.x+.30f),Mathf.Max(.30f,combined.size.z+.30f));
            material.SetVector("_ContactRect",ContactRect);material.SetVectorArray("_LakeImpacts",lake.WaveImpacts);
            commands.Clear();commands.SetRenderTarget(raw);commands.SetViewport(new Rect(0,0,256,256));commands.ClearRenderTarget(false,true,Color.clear);
            foreach(var filter in draws)for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++){commands.DrawMesh(filter.sharedMesh,filter.transform.localToWorldMatrix,material,sub,0);DrawCount++;}
            commands.SetRenderTarget(horizontal);commands.SetViewport(new Rect(0,0,256,256));commands.DrawProcedural(Matrix4x4.identity,material,1,MeshTopology.Triangles,3);
            commands.SetRenderTarget(band);commands.SetViewport(new Rect(0,0,256,256));commands.DrawProcedural(Matrix4x4.identity,material,2,MeshTopology.Triangles,3);
            var previous=RenderTexture.active;Graphics.ExecuteCommandBuffer(commands);RenderTexture.active=previous;wasActive=true;lake.SetMovingContact(band,ContactRect,true);
        }
        void OnDisable(){if(lake)lake.SetMovingContact(band,ContactRect,false);}
        void OnDestroy(){if(commands!=null)commands.Release();if(material)Destroy(material);if(raw){raw.Release();Destroy(raw);}if(horizontal){horizontal.Release();Destroy(horizontal);}if(band){band.Release();Destroy(band);}}
    }
}
