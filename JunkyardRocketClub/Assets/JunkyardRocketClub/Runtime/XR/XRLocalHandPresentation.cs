using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.OpenXR;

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
        XRHandSubsystem picoSubsystem;
        XRPicoHandTrackingState picoHandState;
        PicoHandSample leftDynamic,rightDynamic,leftRender,rightRender;
#if DEVELOPMENT_BUILD || JRC_PICO_DEVICE_TEST
        bool? leftPresented,rightPresented;
#endif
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
            return cached=ReadCurrent(focused);
        }
        public XRLocalTrackingState ReadBeforeRender()
        {
            var state=Read();
            if(!XRDisplayPolicy.PicoDevice)return state;
            // The skeleton driver consumes BeforeRender joints. A dynamic pose alone
            // cannot make a hand with an old rendered skeleton visible.
            double now=Time.realtimeSinceStartupAsDouble;
            bool passthrough=XRPassthrough.PicoRequested(rig.view);
            state.leftHand&=leftRender.IsFresh(now)&&(!passthrough||leftRender.HasRecentMotion(now));
            state.rightHand&=rightRender.IsFresh(now)&&(!passthrough||rightRender.HasRecentMotion(now));
#if DEVELOPMENT_BUILD || JRC_PICO_DEVICE_TEST
            ReportPresentation(true,state.leftHand,ref leftPresented);
            ReportPresentation(false,state.rightHand,ref rightPresented);
#endif
            return state;
        }
        internal XRLocalTrackingState ReadForInteraction()
        {
            var state=Read();
            if(!XRPassthrough.PicoRequested(rig.view))return state;
            double now=Time.realtimeSinceStartupAsDouble;
            state.leftHand&=leftDynamic.HasRecentMotion(now);
            state.rightHand&=rightDynamic.HasRecentMotion(now);
            return state;
        }
#if DEVELOPMENT_BUILD || JRC_PICO_DEVICE_TEST
        static void ReportPresentation(bool left,bool visible,ref bool? previous)
        {
            if(previous==visible)return;
            previous=visible;
            Debug.Log($"[PICO Hands] {(left?"left":"right")} presentation visible={visible}");
        }
#endif
        XRLocalTrackingState ReadCurrent(bool focused)
        {
            var state=new XRLocalTrackingState{focused=focused};
            if(!focused)
            {
                if(XRDisplayPolicy.PicoDevice)DetachPicoSubsystem();
                return state;
            }
            SubsystemManager.GetSubsystems(subsystems);
            if(XRDisplayPolicy.PicoDevice)
            {
                AttachPicoSubsystem();
                double now=Time.realtimeSinceStartupAsDouble;
                state.leftHand=leftDynamic.IsFresh(now);
                state.rightHand=rightDynamic.IsFresh(now);
            }
            else foreach(var subsystem in subsystems)
                if(subsystem.running){state.leftHand|=ValidHand(subsystem.leftHand);state.rightHand|=ValidHand(subsystem.rightHand);}
            state.leftController=Controller(XRNode.LeftHand);state.rightController=Controller(XRNode.RightHand);return state;
        }
        void AttachPicoSubsystem()
        {
            if(picoSubsystem!=null&&picoSubsystem.running)return;
            DetachPicoSubsystem();
            foreach(var subsystem in subsystems)
            {
                if(!subsystem.running)continue;
                picoSubsystem=subsystem;
                picoHandState=OpenXRSettings.Instance?.GetFeature<XRPicoHandTrackingState>();
                picoSubsystem.updatedHands+=OnPicoHandsUpdated;
                picoSubsystem.trackingLost+=OnPicoHandLost;
                break;
            }
        }
        internal void DetachPicoSubsystem()
        {
            if(picoSubsystem!=null)
            {
                picoSubsystem.updatedHands-=OnPicoHandsUpdated;
                picoSubsystem.trackingLost-=OnPicoHandLost;
            }
            picoSubsystem=null;
            picoHandState=null;
            leftDynamic=rightDynamic=leftRender=rightRender=default;
            cachedFrame=-1;
        }
        void OnPicoHandLost(XRHand hand)
        {
            if(hand.handedness==Handedness.Left){leftDynamic.Invalidate();leftRender.Invalidate();}
            else if(hand.handedness==Handedness.Right){rightDynamic.Invalidate();rightRender.Invalidate();}
            cachedFrame=-1;
        }
        void OnPicoHandsUpdated(XRHandSubsystem subsystem,XRHandSubsystem.UpdateSuccessFlags flags,XRHandSubsystem.UpdateType phase)
        {
            bool dynamic=phase==XRHandSubsystem.UpdateType.Dynamic;
            double now=Time.realtimeSinceStartupAsDouble;
            ref var left=ref (dynamic?ref leftDynamic:ref leftRender);
            ref var right=ref (dynamic?ref rightDynamic:ref rightRender);
            ReadSample(ref left,subsystem.leftHand,flags,XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints,true,now);
            ReadSample(ref right,subsystem.rightHand,flags,XRHandSubsystem.UpdateSuccessFlags.RightHandJoints,false,now);
            if(dynamic)cachedFrame=-1;
        }
        void ReadSample(ref PicoHandSample sample,XRHand hand,XRHandSubsystem.UpdateSuccessFlags flags,
            XRHandSubsystem.UpdateSuccessFlags jointFlag,bool left,double now)
        {
            if((flags&jointFlag)==0||!hand.isTracked||(picoHandState&&!picoHandState.AllowsTracking(left))||
                !hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist))
            {
                sample.Invalidate();
                return;
            }
            bool indexValid=hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var index);
            bool middleValid=hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out var middle);
            sample.Observe(wrist,indexValid?index:(Pose?)null,middleValid?middle:(Pose?)null,now);
        }
        internal struct PicoHandSample
        {
            bool valid;
            double lastReported,lastChanged;
            Pose wrist;
            Pose? index,middle;
            bool hasMotionAnchor;
            double lastMeaningfulMotion;
            Pose wristAnchor;
            Vector3? indexAnchor,middleAnchor;
            const float MotionThresholdSquared=.0025f*.0025f;

            internal void Observe(Pose nextWrist,Pose? nextIndex,Pose? nextMiddle,double now)
            {
                if(!valid||!wrist.Equals(nextWrist)||!System.Nullable.Equals(index,nextIndex)||!System.Nullable.Equals(middle,nextMiddle))
                    lastChanged=now;
                // Pico can mark a held pose tracked and keep changing its low
                // bits. Compare against the last meaningful pose so jitter
                // cannot renew the visible hand, but slow motion accumulates.
                if(!hasMotionAnchor||(wristAnchor.position-nextWrist.position).sqrMagnitude>MotionThresholdSquared||
                    Quaternion.Angle(wristAnchor.rotation,nextWrist.rotation)>2||
                    FingerMoved(indexAnchor,nextIndex)||FingerMoved(middleAnchor,nextMiddle))
                {
                    wristAnchor=nextWrist;
                    indexAnchor=nextIndex?.position;
                    middleAnchor=nextMiddle?.position;
                    lastMeaningfulMotion=now;
                    hasMotionAnchor=true;
                }
                indexAnchor??=nextIndex?.position;
                middleAnchor??=nextMiddle?.position;
                wrist=nextWrist;
                index=nextIndex;
                middle=nextMiddle;
                lastReported=now;
                valid=true;
            }
            static bool FingerMoved(Vector3? anchor,Pose? pose)=>
                anchor.HasValue&&pose.HasValue&&(anchor.Value-pose.Value.position).sqrMagnitude>MotionThresholdSquared;
            internal void Invalidate()=>valid=false;
            internal bool IsFresh(double now)=>valid&&now-lastReported<=.10&&now-lastChanged<=.30;
            internal bool HasRecentMotion(double now)=>valid&&hasMotionAnchor&&now-lastMeaningfulMotion<=.65;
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
        XRDeviceTrackingSource deviceTracking;
        XRHandVisualMeshes visualMeshes;
        public IXRLocalTrackingSource TrackingSource {get;set;}
        public IReadOnlyList<XRHandContourVisual> Contours=>contours;
        public XRLocalTrackingState State {get;private set;}
        public Material OutlineMaterial=>line;
        public Material HaloMaterial=>halo;
        public void Setup(WorkshopRig owner)
        {
            rig=owner;TrackingSource=deviceTracking=new XRDeviceTrackingSource(rig);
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
                if(XRDisplayPolicy.PicoDevice&&renderer.transform.IsChildOf(rig.view.transform))continue;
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
            return Classify(source,out bool left,out bool hand)&&Allowed(ReadForInteraction(),left,hand,true);
        }
        XRLocalTrackingState ReadForInteraction()=>
            TrackingSource is XRDeviceTrackingSource device?device.ReadForInteraction():TrackingSource.Read();
        public void RefreshNow()
        {
            if(!rig||TrackingSource==null)return;State=ReadForInteraction();
            RefreshVisuals(State);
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
        }
        void RefreshVisuals(XRLocalTrackingState state)
        {
            foreach(var v in visuals)if(v.renderer)
                v.renderer.forceRenderingOff=v.originalOff||!Allowed(state,v.left,v.hand,v.known)||v.renderer is LineRenderer||v.renderer.GetComponentInParent<XRRayInteractor>();
            foreach(var style in contours)if(style&&style.Source)
            {bool known=Classify(style.Source.transform,out bool left,out bool hand);style.ApplyVisibility(Allowed(state,left,hand,known));}
            foreach(var visual in farVisuals)if(visual)visual.enabled=false;
        }
        void Update(){if(!rig)return;if(Time.unscaledTime>=discoverAt){discoverAt=Time.unscaledTime+.25f;Discover();}RefreshNow();}
        void LateUpdate()=>RefreshNow();
        [BeforeRenderOrder(10000)]
        void BeforeRender()
        {
            if(!isActiveAndEnabled||!rig)return;
            if(XRDisplayPolicy.PicoDevice&&TrackingSource is XRDeviceTrackingSource source)
                RefreshVisuals(source.ReadBeforeRender());
            else RefreshNow();
        }
        void OnApplicationFocus(bool focused){if(!focused)RefreshNow();}
        void OnDisable()
        {deviceTracking?.DetachPicoSubsystem();foreach(var visual in visuals)if(visual.renderer)visual.renderer.forceRenderingOff=true;foreach(var contour in contours)if(contour)contour.ApplyVisibility(false);}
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
