using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using PhantomLab.Remote;
using PhantomLab.Remote.Native;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using RemoteSettings=PhantomLab.Remote.RemoteSettings;
namespace JunkyardRocketClub
{
    // Reuse the authored XRI rig. Only its tracking ownership changes while hosting.
    public sealed class JrcRemoteWorkshopHost : MonoBehaviour
    {
        public NativeRemoteHost Host {get;private set;}
        X509Certificate2 certificate;RemoteDiscovery discovery;WorkshopRig rig;
        readonly Dictionary<Renderer,bool> streamHidden=new Dictionary<Renderer,bool>();
        readonly List<Behaviour> suspended=new List<Behaviour>();
        IXRLocalTrackingSource previousTracking;bool previousDesktop,prepared,driverEnabled;TrackedPoseDriver driver;Pose previousCamera;
        Func<Camera,List<XRUIFieldOfView.View>,bool> previousViews,remoteViews;
        sealed class RemotePresentation : IXRLocalTrackingSource
        {
            readonly JrcRemoteWorkshopHost owner;public RemotePresentation(JrcRemoteWorkshopHost value){owner=value;}
            public XRLocalTrackingState Read()
            {
                var h=owner.Host;if(!h||!h.TrackingFresh)return default;var t=h.Tracking;
                return new XRLocalTrackingState{focused=true,leftHand=t.left.tracked&&!t.left.controller&&t.left.jointMask!=0,rightHand=t.right.tracked&&!t.right.controller&&t.right.jointMask!=0,leftController=t.left.tracked&&t.left.controller,rightController=t.right.tracked&&t.right.controller};
            }
        }
        void Suspend(Behaviour component){if(component&&component.enabled){suspended.Add(component);component.enabled=false;}}
        public void Begin(WorkshopRig rig,RemoteSettings settings)
        {
            if(Host||prepared)throw new InvalidOperationException("Remote host already attached.");
            if(!rig||!rig.view||!rig.NativeOrigin)throw new InvalidOperationException("Open the authored XR workshop and enter Play Mode first.");
            this.rig=rig;prepared=true;previousDesktop=rig.desktop;previousCamera=new Pose(rig.view.transform.localPosition,rig.view.transform.localRotation);driver=rig.view.GetComponent<TrackedPoseDriver>();driverEnabled=driver&&driver.enabled;
            previousTracking=rig.NativePresentation?rig.NativePresentation.TrackingSource:null;previousViews=XRUIFieldOfView.ExternalViews;
            try
            {
                foreach(var simulator in FindObjectsByType<XRInteractionSimulator>(FindObjectsInactive.Include))Suspend(simulator);
#pragma warning disable CS0618
                foreach(var simulator in FindObjectsByType<XRDeviceSimulator>(FindObjectsInactive.Include))Suspend(simulator);
#pragma warning restore CS0618
                foreach(var lifecycle in FindObjectsByType<SimulatedDeviceLifecycleManager>(FindObjectsInactive.Include))Suspend(lifecycle);
                rig.desktop=false;if(driver)driver.enabled=false;
                certificate=XRObserver.Security.BouncyCastleObserverCertificate.Create();Host=gameObject.AddComponent<NativeRemoteHost>();
                Host.width=settings.eyeWidth;Host.height=settings.eyeHeight;Host.bitrateMbps=settings.bitrateMbps;
                Host.ConfigureCaptureCamera=(source,target)=>{var data=target.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;};
                Host.TrackingReceived+=OnTracking;Host.CaptureVisibility=CaptureVisibility;
                if(rig.NativePresentation)rig.NativePresentation.TrackingSource=new RemotePresentation(this);
                remoteViews=ReadViews;XRUIFieldOfView.ExternalViews=remoteViews;
                Host.StartHosting(rig.view,rig.view.transform.parent,certificate);discovery=new RemoteDiscovery(new RemoteOffer{name=SystemInfo.deviceName,port=Host.Port,fingerprint=Host.Fingerprint});
            }
            catch{End();throw;}
        }
        void CaptureVisibility(Camera camera,bool hide)
        {
            if(!hide){foreach(var item in streamHidden)if(item.Key)item.Key.forceRenderingOff=item.Value;streamHidden.Clear();return;}
            if(!rig||!rig.NativeOrigin)return;
            void Hide(Renderer renderer){if(!renderer||streamHidden.ContainsKey(renderer))return;streamHidden.Add(renderer,renderer.forceRenderingOff);renderer.forceRenderingOff=true;}
            foreach(var controller in rig.NativeOrigin.GetComponentsInChildren<XRHandMeshController>(true))Hide(controller.handMeshRenderer);
            if(rig.NativePresentation)foreach(var style in rig.NativePresentation.Contours)if(style){Hide(style.Source);Hide(style.Contour);Hide(style.Halo);}
            foreach(var root in new[]{rig.NativeLeft,rig.NativeRight})if(root)foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                if(!renderer.GetComponentInParent<XRBaseInteractable>())Hide(renderer);
        }
        void OnTracking(RemoteTracking state)
        {
            if(state!=null&&state.headTracked&&rig&&rig.view){var origin=rig.view.transform.parent;rig.view.transform.SetPositionAndRotation(origin.TransformPoint(state.head.position),origin.rotation*state.head.rotation);}
            if(rig&&rig.NativePresentation)rig.NativePresentation.RefreshNow();
        }
        bool ReadViews(Camera camera,List<XRUIFieldOfView.View> views)
        {
            if(!rig||camera!=rig.view||!Host||!Host.TrackingFresh||Host.Capabilities==null)return previousViews?.Invoke(camera,views)??false;
            var origin=rig.view.transform.parent;var head=Host.Tracking.head;var caps=Host.Capabilities;
            void Eye(Pose eye,Matrix4x4 projection){var pose=new Pose(origin.TransformPoint(head.position+head.rotation*eye.position),origin.rotation*head.rotation*eye.rotation);views.Add(new XRUIFieldOfView.View(projection,Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(pose.position,pose.rotation,Vector3.one).inverse));}
            Eye(caps.leftEye,caps.leftProjection);Eye(caps.rightEye,caps.rightProjection);return true;
        }
        void Update(){try{discovery?.Tick(Time.realtimeSinceStartupAsDouble);}catch(Exception e){Debug.LogWarning("Remote discovery: "+e.Message);discovery?.Dispose();discovery=null;}}
        public void End()
        {
            CaptureVisibility(null,false);discovery?.Dispose();discovery=null;if(Host){Host.StopHosting();Host.TrackingReceived-=OnTracking;Destroy(Host);Host=null;}certificate?.Dispose();certificate=null;
            if(!prepared)return;prepared=false;
            if(XRUIFieldOfView.ExternalViews==remoteViews)XRUIFieldOfView.ExternalViews=previousViews;
            if(rig){rig.desktop=previousDesktop;if(rig.NativePresentation){rig.NativePresentation.TrackingSource=previousTracking;rig.NativePresentation.RefreshNow();}if(rig.view)rig.view.transform.SetLocalPositionAndRotation(previousCamera.position,previousCamera.rotation);}
            if(driver)driver.enabled=driverEnabled;for(int i=suspended.Count-1;i>=0;i--)if(suspended[i])suspended[i].enabled=true;suspended.Clear();rig=null;
        }
        void OnDestroy()=>End();
    }
}
