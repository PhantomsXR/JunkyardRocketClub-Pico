using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    public struct XRLocalTrackingState
    {
        public bool focused,leftHand,rightHand,leftController,rightController;
        public bool Tracked(bool left,bool hand)=>focused&&(hand?(left?leftHand:rightHand):(left?leftController:rightController));
    }
    public interface IXRLocalTrackingSource {XRLocalTrackingState Read();}
    public sealed class XRDeviceTrackingSource:IXRLocalTrackingSource
    {
        int cachedFrame=-1;XRLocalTrackingState cached;
        readonly WorkshopRig rig;readonly List<XRHandSubsystem> subsystems=new List<XRHandSubsystem>();
        public XRDeviceTrackingSource(WorkshopRig owner){rig=owner;}
        public static bool ValidHand(XRHand hand)=>hand.isTracked&&hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out _);
        public static bool ValidController(UnityEngine.InputSystem.XR.XRController controller)
        {
            const InputTrackingState pose=InputTrackingState.Position|InputTrackingState.Rotation;
            return controller!=null&&controller.added&&controller.enabled&&controller.isTracked.isPressed&&((InputTrackingState)controller.trackingState.ReadValue()&pose)==pose;
        }
        static bool Controller(XRNode node)
        {
            var control=node==XRNode.LeftHand?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;
            if(ValidController(control))return true;
            var device=InputDevices.GetDeviceAtXRNode(node);const InputTrackingState pose=InputTrackingState.Position|InputTrackingState.Rotation;
            return device.isValid&&device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&tracked&&device.TryGetFeatureValue(CommonUsages.trackingState,out InputTrackingState state)&&(state&pose)==pose;
        }
        public XRLocalTrackingState Read()
        {
            bool focused=Application.isFocused&&(rig.Simulated||XRSettings.isDeviceActive);
            if(cachedFrame==Time.frameCount&&cached.focused==focused)return cached;cachedFrame=Time.frameCount;
            var state=new XRLocalTrackingState{focused=focused};
            if(!state.focused)return cached=state;
            SubsystemManager.GetSubsystems(subsystems);
            foreach(var subsystem in subsystems)if(subsystem.running){state.leftHand|=ValidHand(subsystem.leftHand);state.rightHand|=ValidHand(subsystem.rightHand);}
            state.leftController=Controller(XRNode.LeftHand);state.rightController=Controller(XRNode.RightHand);return cached=state;
        }
    }
    // Lives outside modality groups, so it keeps enforcing tracking loss even while
    // XRI switches controllers/hands or re-enables visuals in BeforeRender callbacks.
    [DefaultExecutionOrder(10000)]
    public sealed class XRLocalHandPresentation:MonoBehaviour
    {
        sealed class Visual {public Renderer renderer;public bool left,hand,known,originalOff;}
        sealed class Interaction {public XRBaseInteractor interactor;public TrackingFilter filter;public bool left,hand,known,gated,restoreEnabled;}
        sealed class TrackingFilter:IXRHoverFilter,IXRSelectFilter
        {
            readonly XRLocalHandPresentation owner;
            public TrackingFilter(XRLocalHandPresentation value){owner=value;}
            public bool canProcess=>true;
            bool Allowed(Transform source)=>owner&&owner.isActiveAndEnabled&&owner.IsTracked(source);
            public bool Process(IXRHoverInteractor interactor,IXRHoverInteractable interactable)=>Allowed(interactor.transform);
            public bool Process(IXRSelectInteractor interactor,IXRSelectInteractable interactable)=>Allowed(interactor.transform);
        }
        readonly List<Visual> visuals=new List<Visual>();readonly List<Interaction> interactions=new List<Interaction>();
        readonly List<XRHandContourVisual> contours=new List<XRHandContourVisual>();readonly HashSet<Renderer> seen=new HashSet<Renderer>();
        readonly List<Behaviour> farVisuals=new List<Behaviour>();readonly List<Material> owned=new List<Material>();
        readonly Dictionary<Transform,bool> handMeshes=new Dictionary<Transform,bool>();
        WorkshopRig rig;Material mask,line,halo;float discoverAt;
        XRHandVisualMeshes visualMeshes;
        public IXRLocalTrackingSource TrackingSource {get;set;}
        public IReadOnlyList<XRHandContourVisual> Contours=>contours;
        public XRLocalTrackingState State {get;private set;}
        public Material OutlineMaterial=>line;
        public Material HaloMaterial=>halo;
        public void Setup(WorkshopRig owner)
        {
            rig=owner;TrackingSource=new XRDeviceTrackingSource(rig);
            visualMeshes=Resources.Load<XRHandVisualMeshes>("XRHandVisuals/HandVisualMeshes");
            var shader=Resources.Load<Shader>("XRHandContour");if(!shader){Debug.LogError("XR hand contour shader is missing",this);return;}
            mask=NewMaterial(shader,"XR hand silhouette mask",3100);mask.SetFloat("_OutlinePixels",0);mask.SetFloat("_ColorMask",0);mask.SetFloat("_Cull",2);mask.SetFloat("_StencilComp",8);mask.SetFloat("_StencilPass",2);mask.SetFloat("_StencilWriteMask",128);
            // A low-opacity outer shell softens the one-pixel core. Both draws
            // use the same silhouette mask, so the palm stays fully transparent.
            // This is intentionally independent of post-processing/Bloom.
            halo=NewMaterial(shader,"XR subtle white contour halo",3101);halo.SetColor("_OutlineColor",new Color(.88f,.96f,1,.16f));halo.SetFloat("_OutlinePixels",2.6f);
            line=NewMaterial(shader,"XR fine white contour",3102);line.SetColor("_OutlineColor",new Color(1,1,1,.94f));line.SetFloat("_OutlinePixels",1.05f);
            Discover();RefreshNow();Application.onBeforeRender+=BeforeRender;
        }
        Material NewMaterial(Shader shader,string label,int queue)
        {var material=new Material(shader){name=label,renderQueue=queue,enableInstancing=true};owned.Add(material);return material;}
        bool Classify(Transform t,out bool left,out bool hand)
        {
            foreach(var mesh in handMeshes)if(mesh.Key&&t.IsChildOf(mesh.Key)){left=mesh.Value;hand=true;return true;}
            var events=t.GetComponentInParent<XRHandTrackingEvents>();
            if(events){left=events.handedness==Handedness.Left;hand=true;return true;}
            if(rig.NativeLeftHand&&t.IsChildOf(rig.NativeLeftHand)){left=true;hand=true;return true;}
            if(rig.NativeRightHand&&t.IsChildOf(rig.NativeRightHand)){left=false;hand=true;return true;}
            if(rig.NativeLeft&&t.IsChildOf(rig.NativeLeft)){left=true;hand=false;return true;}
            if(rig.NativeRight&&t.IsChildOf(rig.NativeRight)){left=false;hand=false;return true;}
            left=hand=false;return false;
        }
        void Discover()
        {
            if(!rig||!rig.NativeOrigin)return;
            foreach(var controller in rig.NativeOrigin.GetComponentsInChildren<XRHandMeshController>(true))
                if(controller.handMeshRenderer&&controller.handTrackingEvents&&controller.handTrackingEvents.handedness!=Handedness.Invalid)
                    handMeshes[controller.handMeshRenderer.transform]=controller.handTrackingEvents.handedness==Handedness.Left;
            foreach(var renderer in rig.NativeOrigin.GetComponentsInChildren<Renderer>(true))
            {
                var style=renderer.GetComponentInParent<XRHandContourVisual>();if(style&&(style.Contour==renderer||style.Halo==renderer))continue;
                if(!seen.Add(renderer))continue;
                bool known=Classify(renderer.transform,out bool left,out bool hand);
                visuals.Add(new Visual{renderer=renderer,left=left,hand=hand,known=known,originalOff=renderer.forceRenderingOff});
            }
            foreach(var controller in rig.NativeOrigin.GetComponentsInChildren<XRHandMeshController>(true))
            {
                var renderer=controller.handMeshRenderer;if(!renderer||renderer.GetComponent<XRHandContourVisual>())continue;
                var visual=visualMeshes&&renderer is SkinnedMeshRenderer skin?visualMeshes.Resolve(skin.sharedMesh):null;
                var style=renderer.gameObject.AddComponent<XRHandContourVisual>();style.Setup(renderer,mask,line,halo,visual);contours.Add(style);
            }
            foreach(var interactor in rig.NativeOrigin.GetComponentsInChildren<XRBaseInteractor>(true))
            {
                if(interactions.Exists(i=>i.interactor==interactor))continue;
                bool known=Classify(interactor.transform,out bool left,out bool hand);
                var filter=new TrackingFilter(this);interactor.hoverFilters.Add(filter);interactor.selectFilters.Add(filter);
                interactions.Add(new Interaction{interactor=interactor,filter=filter,left=left,hand=hand,known=known,restoreEnabled=interactor.enabled});
            }
            foreach(var behaviour in rig.NativeOrigin.GetComponentsInChildren<MonoBehaviour>(true))
            {if(!behaviour)continue;var name=behaviour.GetType().Name;if((name=="XRInteractorLineVisual"||name=="CurveVisualController")&&!farVisuals.Contains(behaviour)){farVisuals.Add(behaviour);behaviour.enabled=false;}}
        }
        bool Allowed(XRLocalTrackingState state,bool left,bool hand,bool known)
        {
            if(!known||!state.Tracked(left,hand))return false;
            var group=hand?(left?rig.NativeLeftHand:rig.NativeRightHand):(left?rig.NativeLeft:rig.NativeRight);
            return !group||group.gameObject.activeInHierarchy;
        }
        public bool IsTracked(Transform source)
        {
            if(source.GetComponentInParent<XRRayInteractor>())return false;
            var near=source.GetComponentInParent<NearFarInteractor>();if(near&&near.selectionRegion.Value==NearFarInteractor.Region.Far)return false;
            return Classify(source,out bool left,out bool hand)&&Allowed(TrackingSource.Read(),left,hand,true);
        }
        public void RefreshNow()
        {
            if(!rig||TrackingSource==null)return;State=TrackingSource.Read();
            foreach(var v in visuals)if(v.renderer)
                v.renderer.forceRenderingOff=v.originalOff||!Allowed(State,v.left,v.hand,v.known)||v.renderer is LineRenderer||v.renderer.GetComponentInParent<XRRayInteractor>();
            foreach(var style in contours)if(style&&style.Source)
            {bool known=Classify(style.Source.transform,out bool left,out bool hand);style.ApplyVisibility(Allowed(State,left,hand,known));}
            foreach(var entry in interactions)
            {
                var interactor=entry.interactor;if(!interactor)continue;
                if(interactor is NearFarInteractor near)
                {
                    near.enableFarCasting=false;near.enableNearCasting=true;
                    if(near.hasSelection&&near.selectionRegion.Value==NearFarInteractor.Region.Far&&near.interactionManager)near.interactionManager.CancelInteractorSelection((IXRSelectInteractor)near);
                }
                bool tracked=Allowed(State,entry.left,entry.hand,entry.known)&&interactor is not XRRayInteractor;
                if(!tracked){if(!entry.gated){entry.restoreEnabled=interactor.enabled;entry.gated=true;}interactor.enabled=false;}
                else if(entry.gated){interactor.enabled=entry.restoreEnabled;entry.gated=false;}
            }
            foreach(var visual in farVisuals)if(visual)visual.enabled=false;
        }
        void Update(){if(!rig)return;if(Time.unscaledTime>=discoverAt){discoverAt=Time.unscaledTime+.25f;Discover();}RefreshNow();}
        void LateUpdate()=>RefreshNow();
        [BeforeRenderOrder(10000)]void BeforeRender(){if(isActiveAndEnabled)RefreshNow();}
        void OnApplicationFocus(bool focused){if(!focused)RefreshNow();}
        void OnDisable()
        {foreach(var visual in visuals)if(visual.renderer)visual.renderer.forceRenderingOff=true;foreach(var contour in contours)if(contour)contour.ApplyVisibility(false);}
        void OnDestroy()
        {
            Application.onBeforeRender-=BeforeRender;
            foreach(var entry in interactions)if(entry.interactor){entry.interactor.hoverFilters.Remove(entry.filter);entry.interactor.selectFilters.Remove(entry.filter);}
            foreach(var visual in visuals)if(visual.renderer)visual.renderer.forceRenderingOff=visual.originalOff;
            foreach(var contour in contours)if(contour)Destroy(contour);
            foreach(var material in owned)if(material)Destroy(material);
        }
    }
}
