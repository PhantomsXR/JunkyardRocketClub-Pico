using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub
{
    // Separate mask/core/halo renderers make all URP draws explicit. The invisible
    // mask writes only one stencil bit, never scene depth or a solid hand colour.
    public sealed class XRHandContourVisual:MonoBehaviour
    {
        public Renderer Source {get;private set;}
        public Renderer Contour {get;private set;}
        public Renderer Halo {get;private set;}
        public Mesh OriginalMesh {get;private set;}
        public bool WristFadeAvailable=>wrist&&palm;
        Material[] originalMaterials;ShadowCastingMode originalShadow;bool originalReceive,originalOff;
        Material maskMaterial,lineMaterial;
        Transform wrist,palm;
        MaterialPropertyBlock properties;
        static readonly int WristOrigin=Shader.PropertyToID("_WristOrigin"),WristAxis=Shader.PropertyToID("_WristAxis"),WristFade=Shader.PropertyToID("_WristFade");
        public void Setup(Renderer source,Material mask,Material line,Material halo=null,Mesh visualMesh=null)
        {
            if(Source)return;Source=source;maskMaterial=mask;lineMaterial=line;properties=new MaterialPropertyBlock();
            originalMaterials=source.sharedMaterials;originalShadow=source.shadowCastingMode;originalReceive=source.receiveShadows;originalOff=source.forceRenderingOff;
            if(source is SkinnedMeshRenderer native){OriginalMesh=native.sharedMesh;if(visualMesh)native.sharedMesh=visualMesh;}
            Contour=CopyRenderer(source,"Thin white hand contour");
            if(halo)Halo=CopyRenderer(source,"Soft white hand halo");
            var skeleton=FindSkeleton(source);
            if(skeleton&&skeleton.jointTransformReferences!=null)
                foreach(var joint in skeleton.jointTransformReferences)
                {if(joint.xrHandJointID==XRHandJointID.Wrist)wrist=joint.jointTransform;else if(joint.xrHandJointID==XRHandJointID.Palm)palm=joint.jointTransform;}
            if(!palm&&skeleton&&skeleton.jointTransformReferences!=null)
                foreach(var joint in skeleton.jointTransformReferences)if(joint.xrHandJointID==XRHandJointID.MiddleProximal)palm=joint.jointTransform;
            int slots=source is SkinnedMeshRenderer skin&&skin.sharedMesh?skin.sharedMesh.subMeshCount:source.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount??1;
            // XRI affordance receivers may address an extra material slot even
            // when the hand mesh has only one submesh. Preserve those indices.
            var masks=new Material[Mathf.Max(Mathf.Max(1,slots),originalMaterials.Length)];var lines=new Material[Mathf.Max(1,slots)];
            for(int i=0;i<masks.Length;i++)masks[i]=mask;for(int i=0;i<lines.Length;i++)lines[i]=line;
            source.sharedMaterials=masks;Contour.sharedMaterials=lines;
            if(Halo){var halos=new Material[lines.Length];for(int i=0;i<halos.Length;i++)halos[i]=halo;Halo.sharedMaterials=halos;}
            source.shadowCastingMode=ShadowCastingMode.Off;source.receiveShadows=false;
            ApplyVisibility(false);
        }
        static XRHandSkeletonDriver FindSkeleton(Renderer source)
        {
            var parent=source.GetComponentInParent<XRHandSkeletonDriver>();if(parent)return parent;
            // The official Quest visual and its skeleton driver can be siblings.
            // Match actual bone references rather than assuming a hierarchy or
            // a left/right naming convention shared by every native variant.
            if(source is SkinnedMeshRenderer skin)
            {
                var bones=skin.bones;
                foreach(var candidate in source.transform.root.GetComponentsInChildren<XRHandSkeletonDriver>(true))
                    if(candidate.jointTransformReferences!=null)
                        foreach(var joint in candidate.jointTransformReferences)
                            if(joint.xrHandJointID==XRHandJointID.Wrist&&joint.jointTransform&&System.Array.IndexOf(bones,joint.jointTransform)>=0)return candidate;
            }
            return null;
        }
        static Renderer CopyRenderer(Renderer source,string name)
        {
            var go=new GameObject(name);go.layer=source.gameObject.layer;go.transform.SetParent(source.transform,false);
            Renderer copy;
            if(source is SkinnedMeshRenderer skin)
            {
                var skinned=go.AddComponent<SkinnedMeshRenderer>();skinned.sharedMesh=skin.sharedMesh;skinned.bones=skin.bones;skinned.rootBone=skin.rootBone;
                skinned.localBounds=skin.localBounds;skinned.quality=skin.quality;skinned.updateWhenOffscreen=skin.updateWhenOffscreen;copy=skinned;
            }
            else
            {
                var mesh=source.GetComponent<MeshFilter>();go.AddComponent<MeshFilter>().sharedMesh=mesh?mesh.sharedMesh:null;
                copy=go.AddComponent<MeshRenderer>();
            }
            copy.shadowCastingMode=ShadowCastingMode.Off;copy.receiveShadows=false;copy.lightProbeUsage=LightProbeUsage.Off;copy.reflectionProbeUsage=ReflectionProbeUsage.Off;copy.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return copy;
        }
        public void ApplyVisibility(bool tracked)
        {
            if(!Source||!Contour)return;
            // Native mesh controllers still own Renderer.enabled. This additional
            // gate cannot be undone by a late tracking/affordance callback.
            Source.forceRenderingOff=originalOff||!tracked;
            Contour.enabled=Source.enabled;Contour.forceRenderingOff=originalOff||!tracked||!Source.gameObject.activeInHierarchy;
            if(Halo){Halo.enabled=Source.enabled;Halo.forceRenderingOff=Contour.forceRenderingOff;}
            if(tracked&&WristFadeAvailable)
            {
                var axis=palm.position-wrist.position;float length=axis.magnitude;
                if(length>.001f)
                {
                    properties.SetVector(WristOrigin,wrist.position);properties.SetVector(WristAxis,axis/length);
                    properties.SetVector(WristFade,new Vector4(0,length*.9f,1,0));
                    Contour.SetPropertyBlock(properties);if(Halo)Halo.SetPropertyBlock(properties);
                }
            }
            if(Source.sharedMaterial!=maskMaterial)
            {var materials=Source.sharedMaterials;for(int i=0;i<materials.Length;i++)materials[i]=maskMaterial;Source.sharedMaterials=materials;}
        }
        void OnDestroy()
        {
            if(Source){Source.sharedMaterials=originalMaterials;Source.shadowCastingMode=originalShadow;Source.receiveShadows=originalReceive;Source.forceRenderingOff=originalOff;if(Source is SkinnedMeshRenderer native&&OriginalMesh)native.sharedMesh=OriginalMesh;}
            if(Contour)Destroy(Contour.gameObject);
            if(Halo)Destroy(Halo.gameObject);
        }
    }
}
