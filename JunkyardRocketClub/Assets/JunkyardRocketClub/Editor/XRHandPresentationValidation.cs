#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        sealed class TrackingFixture:IXRLocalTrackingSource
        {public XRLocalTrackingState state;public XRLocalTrackingState Read()=>state;}
        static void QueueTracked(UnityEngine.InputSystem.XR.XRController device,bool tracked)
        {
            using(UnityEngine.InputSystem.LowLevel.StateEvent.From(device,out var evt))
            {device.isTracked.WriteValueIntoEvent(tracked?1f:0f,evt);InputSystem.QueueEvent(evt);}
        }
        static void ApplyNearHandPrefab()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before saving the local rig policy.");
            var prefab=PrefabUtility.LoadPrefabContents(RigPath);
            try
            {
                foreach(var near in prefab.GetComponentsInChildren<NearFarInteractor>(true)){near.enableFarCasting=false;near.enableNearCasting=true;}
                foreach(var ray in prefab.GetComponentsInChildren<XRRayInteractor>(true))ray.enabled=false;
                foreach(var behaviour in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                    if(behaviour&&(behaviour.GetType().Name=="XRInteractorLineVisual"||behaviour.GetType().Name=="CurveVisualController"))behaviour.enabled=false;
                PrefabUtility.SaveAsPrefabAsset(prefab,RigPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        static Color32[] CaptureHand(Camera camera,string name)
        {
            var rt=new RenderTexture(1024,1024,24){antiAliasing=4};camera.targetTexture=rt;var previous=RenderTexture.active;
            try
            {
                camera.Render();RenderTexture.active=rt;var image=new Texture2D(1024,1024,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1024,1024),0,0);image.Apply();var pixels=image.GetPixels32();
                File.WriteAllBytes(Path.Combine(MobileOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);return pixels;
            }
            finally{RenderTexture.active=previous;camera.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);}
        }
        static void VerifyHandShader(WorkshopSession s,Action<bool,string> check)
        {
            var style=s.rig.NativePresentation;var source=style.Contours.Select(c=>c.Source).OfType<SkinnedMeshRenderer>().First();
            var baked=new Mesh{name="Native XRI hand · validation pose"};source.BakeMesh(baked);
            var go=new GameObject("Hand shader visual proof");go.layer=30;go.AddComponent<MeshFilter>().sharedMesh=baked;var renderer=go.AddComponent<MeshRenderer>();
            var solid=new Material(Shader.Find("Universal Render Pipeline/Unlit"));solid.SetColor("_BaseColor",Color.white);renderer.sharedMaterial=solid;
            var cameraObject=new GameObject("Hand shader evidence camera");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<30;camera.stereoTargetEye=StereoTargetEyeMask.None;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.04f,.055f);camera.nearClipPlane=.001f;camera.farClipPlane=10;camera.orthographic=true;camera.orthographicSize=Mathf.Max(.05f,baked.bounds.extents.magnitude*1.15f);
            var direction=new Vector3(.12f,.50f,-.85f).normalized;camera.transform.SetPositionAndRotation(baked.bounds.center+direction,Quaternion.LookRotation(-direction));
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            try
            {
                int White(Color32[] pixels)=>pixels.Count(c=>c.r>210&&c.g>210&&c.b>210);
                var solidImage=CaptureHand(camera,"11-hand-solid-reference");int solidPixels=White(solidImage);
                var contour=go.AddComponent<XRHandContourVisual>();contour.Setup(renderer,style.Contours.First().Source.sharedMaterial,style.OutlineMaterial);renderer.enabled=true;contour.ApplyVisibility(true);
                var outlineImage=CaptureHand(camera,"12-hand-thin-white-contour");int outlinePixels=White(outlineImage);
                bool Lit(Color32 c)=>c.r>100&&c.g>100&&c.b>100;
                int boundary=0,covered=0,interior=0,filled=0;
                for(int y=4;y<1020;y++)for(int x=4;x<1020;x++)
                {
                    int i=y*1024+x;if(!Lit(solidImage[i]))continue;
                    bool edge=!Lit(solidImage[i-1])||!Lit(solidImage[i+1])||!Lit(solidImage[i-1024])||!Lit(solidImage[i+1024]);
                    if(edge){boundary++;bool found=false;for(int dy=-3;dy<=3&&!found;dy++)for(int dx=-3;dx<=3;dx++)if(Lit(outlineImage[i+dy*1024+dx])){found=true;break;}if(found)covered++;}
                    else if(Lit(solidImage[i-4])&&Lit(solidImage[i+4])&&Lit(solidImage[i-4096])&&Lit(solidImage[i+4096])){interior++;if(Lit(outlineImage[i]))filled++;}
                }
                float coverage=boundary>0?(float)covered/boundary:0;
                File.WriteAllText(Path.Combine(MobileOutput,"hand-shader-pixels.json"),JsonUtility.ToJson(new HandPixels{solid=solidPixels,outline=outlinePixels,widthPixels=style.OutlineMaterial.GetFloat("_OutlinePixels"),boundaryCoverage=coverage,interiorFilled=filled,interiorSamples=interior},true));
                check(solidPixels>1000&&outlinePixels>100&&outlinePixels<solidPixels*.25f,"Actual native hand mesh renders a thin contour with transparent interior instead of a solid fill");
                check(coverage>.85f&&filled<interior*.01f,"The white contour covers the native hand silhouette continuously while its interior stays transparent");
                check(!ShaderUtil.GetShaderMessages(style.OutlineMaterial.shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),"URP hand contour shader renders without compiler errors");
            }
            finally{UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(cameraObject);UnityEngine.Object.Destroy(solid);UnityEngine.Object.Destroy(baked);}
        }
        [Serializable]sealed class HandPixels {public int solid,outline,interiorFilled,interiorSamples;public float widthPixels,boundaryCoverage;}
        static async Task VerifyHandPresentation(WorkshopSession s,Action<bool,string> check)
        {
            var rig=s.rig;var policy=rig.NativePresentation;
            check(policy&&policy.Contours.Count>=2,"Native hand meshes are bound to the contour shader, including meshes outside the interactor groups");
            var root=rig.NativeOrigin;var near=root.GetComponentsInChildren<NearFarInteractor>(true);var rays=root.GetComponentsInChildren<XRRayInteractor>(true);
            check(near.Length>=2&&near.All(i=>!i.enableFarCasting&&i.enableNearCasting)&&rays.All(i=>!i.enabled),"Hands and controllers forbid far casting while preserving native near casting");
            var previous=policy.TrackingSource;var fixture=new TrackingFixture();var modality=root.GetComponent<XRInputModalityManager>();bool modalityEnabled=modality&&modality.enabled;
            var groups=new[]{rig.NativeLeftHand,rig.NativeRightHand,rig.NativeLeft,rig.NativeRight}.Where(t=>t).ToArray();var active=groups.Select(t=>t.gameObject.activeSelf).ToArray();
            var source=root.GetComponentsInChildren<XRHandMeshController>(true).First(c=>c.handTrackingEvents&&c.handTrackingEvents.handedness==Handedness.Left).handMeshRenderer;bool sourceEnabled=source.enabled;
            UnityEngine.InputSystem.XR.XRController device=null;var visualRoots=new System.Collections.Generic.List<GameObject>();
            try
            {
                if(modality)modality.enabled=false;foreach(var group in groups)group.gameObject.SetActive(true);
                // The SDK chooses Quest/generic hand variants from connected hardware.
                // With no automatic simulator, test the currently active native variant.
                var activeMesh=root.GetComponentsInChildren<XRHandMeshController>(true).FirstOrDefault(c=>c.handTrackingEvents&&c.handTrackingEvents.handedness==Handedness.Left&&c.handMeshRenderer&&c.handMeshRenderer.gameObject.activeInHierarchy);
                if(activeMesh){source=activeMesh.handMeshRenderer;sourceEnabled=source.enabled;}
                else for(var node=source.transform;node&&node!=root.transform;node=node.parent)if(!node.gameObject.activeSelf){visualRoots.Add(node.gameObject);node.gameObject.SetActive(true);}
                policy.TrackingSource=fixture;
                fixture.state=new XRLocalTrackingState{focused=true};source.enabled=true;policy.RefreshNow();
                check(root.GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff||!r.enabled),"With neither hands nor controllers tracked, all local rig visuals stay hidden");
                check(root.GetComponentsInChildren<XRBaseInteractor>(true).All(i=>!i.enabled),"Missing tracking disables interaction as well as the visible meshes");
                var latePoke=root.GetComponentsInChildren<XRPokeInteractor>(true).First(i=>i.transform.IsChildOf(rig.NativeLeftHand));
                var probe=new GameObject("Untracked hand input probe",typeof(BoxCollider),typeof(XRSimpleInteractable));
                var surface=probe.GetComponent<XRSimpleInteractable>();latePoke.enabled=true;
                try{check(!((IXRHoverInteractor)latePoke).CanHover(surface)&&!((IXRSelectInteractor)latePoke).CanSelect(surface),"A late SDK interactor re-enable cannot hover or select an object without a currently tracked hand");}
                finally{UnityEngine.Object.Destroy(probe);}
                latePoke.enabled=false;policy.RefreshNow();
                fixture.state=new XRLocalTrackingState{focused=true,leftHand=true};source.enabled=true;policy.RefreshNow();
                File.WriteAllText(Path.Combine(MobileOutput,"tracking-restore-diagnostics.txt"),"source="+source.name+" enabled="+source.enabled+" off="+source.forceRenderingOff+" hierarchy="+source.gameObject.activeInHierarchy+" parents="+string.Join(" / ",source.GetComponentsInParent<Transform>(true).Select(t=>t.name+":"+t.gameObject.activeSelf))+" contours="+string.Join(";",policy.Contours.Where(c=>c.Source==source).Select(c=>"enabled="+c.Contour.enabled+" off="+c.Contour.forceRenderingOff+" originalOff="+typeof(XRHandContourVisual).GetField("originalOff",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(c))));
                check(!source.forceRenderingOff&&policy.Contours.Any(c=>c.Source==source&&!c.Contour.forceRenderingOff),"A valid left-hand pose restores its contour without requiring a scene restart");
                check(near.Where(i=>i.transform.IsChildOf(rig.NativeLeftHand)).All(i=>i.enableNearCasting&&!i.enableFarCasting),"Restoring hand tracking keeps far rays forbidden");
                fixture.state=new XRLocalTrackingState{focused=true};source.enabled=true;policy.RefreshNow();
                check(source.forceRenderingOff&&policy.Contours.All(c=>c.Contour.forceRenderingOff),"A late sample renderer re-enable cannot leave a phantom hand after tracking is lost");
                check(!rig.IsInteractorTracked(rig.NativeLeftHand),"Tracked rig sources fail the assembly release check after tracking loss, even in simulation mode");
                bool desktop=rig.desktop;rig.desktop=true;
                try{check(!rig.IsInteractorTracked(rig.NativeLeftHand),"Editor mouse fallback cannot mark an untracked native XR hand as tracked");}finally{rig.desktop=desktop;}
                fixture.state=new XRLocalTrackingState{focused=true,leftController=true};policy.RefreshNow();
                check(policy.Contours.All(c=>c.Contour.forceRenderingOff)&&rays.All(i=>!i.enabled),"Controller-only input does not leave tracked-hand meshes or far-ray objects visible");
                fixture.state=new XRLocalTrackingState{focused=false,leftHand=true,rightHand=true,leftController=true,rightController=true};policy.RefreshNow();
                check(root.GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff||!r.enabled),"Focus loss hides local hand/controller visuals even if device tracking flags remain set");
                check(root.GetComponentsInChildren<LineRenderer>(true).All(r=>r.forceRenderingOff||!r.enabled),"Ray beams stay hidden across every hand/controller/focus transition");
                device=InputSystem.AddDevice<UnityEngine.InputSystem.XR.XRController>();InputSystem.SetDeviceUsage(device,UnityEngine.InputSystem.CommonUsages.LeftHand);
                QueueTracked(device,true);InputSystem.QueueDeltaStateEvent(device.trackingState,1);await Frames(3);
                check(!XRDeviceTrackingSource.ValidController(device),"A controller with an incomplete pose cannot render at a stale/default location");
                InputSystem.QueueDeltaStateEvent(device.trackingState,3);await Frames(3);
                check(XRDeviceTrackingSource.ValidController(device),"A connected controller with tracked position and rotation is accepted");
                QueueTracked(device,false);await Frames(3);
                check(!XRDeviceTrackingSource.ValidController(device),"Explicit controller tracking loss overrides a cached pose");
                InputSystem.RemoveDevice(device);check(!XRDeviceTrackingSource.ValidController(device),"A disconnected controller is rejected even while its old state object still exists");device=null;
                VerifyHandShader(s,check);
            }
            finally
            {
                if(device!=null&&device.added)InputSystem.RemoveDevice(device);source.enabled=sourceEnabled;policy.TrackingSource=previous;
                foreach(var node in visualRoots)if(node)node.SetActive(false);
                for(int i=0;i<groups.Length;i++)if(groups[i])groups[i].gameObject.SetActive(active[i]);if(modality)modality.enabled=modalityEnabled;policy.RefreshNow();
            }
            await Frames(5);
        }
    }
}
#endif
