using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using XRObserver;
using XRObserver.ARFoundation;
namespace JunkyardRocketClub
{
    // Owns only this application's provider/library selection and Quest calibration.
    // AR image observations and stability are provided by the reusable packages.
    [DefaultExecutionOrder(-100)]
    public sealed class JrcWorkshopReference:MaintainedImageObserverAlignment
    {
        public bool Requested{get;private set;}public string Failure{get;private set;}public string Diagnostic{get;private set;}
        Transform trackingSpace;ARTrackedImageManager manager;XRWorkshopCard card;bool ownsManager,phone;float next,libraryRetryAt,nextStartAttempt;string reportedState;
        float requestAt=-1,providerAt=-1,firstImageAt=-1,firstPoseAt=-1,nextAcquisitionReport;
        TrackedImageObserverAlignment images;ExternalObserverAlignment external;
        XRImageTrackingSubsystem librarySubsystem;RuntimeReferenceImageLibrary runtimeLibrary;
        readonly List<XRSessionSubsystem> providerSessions=new List<XRSessionSubsystem>();
        protected override bool ReferenceRequested=>Requested;
        protected override bool RetainInTrackedSession=>true;
        public string CalibrationId{get;private set;}
        public override ObserverReferenceIdentity ReferenceIdentity => new ObserverReferenceIdentity(referenceId, CalibrationId);
        // stationPro 3.30.003: two captured native crashes in libxrbi-sdk's
        // compareAnchorArray/anchorAcquireChanges. Do not start that subsystem
        // through an ARAnchorManager until the vendor runtime is validated.
        protected override bool NativeAnchorsAllowed=>phone||!XRDisplayPolicy.RokidDevice;
        bool UsesTrackedImages=>phone||XRDisplayPolicy.RokidDevice||XRDisplayPolicy.PicoDevice;
        protected override bool ContinuousReference=>UsesTrackedImages&&(!Application.isEditor||XRSettings.isDeviceActive||XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRImageTrackingSubsystem>()!=null);
        protected override bool TrackingAvailable
        {
            get
            {
                bool session=base.TrackingAvailable;if(!session||phone)return session;
                var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if(head.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked)return false;
                var full=InputTrackingState.Position|InputTrackingState.Rotation;
                return !head.TryGetFeatureValue(CommonUsages.trackingState,out InputTrackingState state)||(state&full)==full;
            }
        }
        public void Setup(Transform space,bool isPhone=false)
        {
            trackingSpace=space;phone=isPhone;card=Resources.Load<XRWorkshopCard>(XRWorkshopCard.Resource);referenceId=XRWorkshopCard.ReferenceId;horizontalOnly=false;
            CalibrationId=card?card.CalibrationSignature():string.Empty;
            bool rokid=!phone&&XRDisplayPolicy.RokidDevice;
            Alignment.ValidationInterval=rokid||phone ? .05f : 0;Alignment.UseRobustWindow=rokid||phone;Alignment.MinimumSeconds=rokid||phone ? .45f : .75f;Alignment.MaximumGap=rokid||phone ? .25f : .5f;
            Alignment.PositionTolerance=rokid ? .018f : phone ? .015f : .012f;Alignment.AngleTolerance=rokid ? 4 : phone ? 2.5f : 2;
        }
        public void Request(bool active)
        {
            if(Requested==active)return;Requested=active;
            if(active){nextStartAttempt=0;ResetAcquisitionTiming();}
            if(!active){ResetReference();if(ownsManager&&manager)manager.enabled=false;XRQuestCardFeature.Request(false);}
        }
        void ResetAcquisitionTiming(){requestAt=Time.unscaledTime;providerAt=firstImageAt=firstPoseAt=-1;nextAcquisitionReport=0;reportedState=null;}
        public void ResetAlignment(){ResetReference();Failure=null;next=0;ResetAcquisitionTiming();}
        public override bool TryGetObservation(out Pose pose)
        {
            pose=default;if(!Requested||!ContinuousReference&&Ready||Ready&&HasSessionReference)return false;if(!card||!card.images){Failure="定位卡资源缺失";return false;}
            if(UsesTrackedImages||!XRSettings.isDeviceActive)
            {
                if(!images)PrepareObservationProvider();if(!images)return false;
                bool found=images.TryGetObservation(out pose);
                if(images.ProviderRunning&&providerAt<0)providerAt=Time.unscaledTime;
                if(images.TrackedImages+images.LimitedImages>0&&firstImageAt<0)firstImageAt=Time.unscaledTime;
                if(found&&firstPoseAt<0)firstPoseAt=Time.unscaledTime;
                Diagnostic=found?"Card tracked; waiting for stable pose":"Image provider running; no tracked card";return found&&pose.position.sqrMagnitude<400;
            }
            XRQuestCardFeature.Request(true);Failure=XRQuestCardFeature.Failure;
            if(!external){external=gameObject.AddComponent<ExternalObserverAlignment>();external.enabled=false;}
            if(!XRQuestCardFeature.TryRead(out var marker))return false;
            var reference=card.FromQuestQr(new Pose(trackingSpace.TransformPoint(marker.position),trackingSpace.rotation*marker.rotation));
            external.SubmitUnityWorldPose(reference);return external.TryGetObservation(out pose)&&pose.position.sqrMagnitude<400;
        }
        protected override void PrepareObservationProvider()
        {
            if(!Requested||Ready&&HasSessionReference||!card||!card.images||!(UsesTrackedImages||!XRSettings.isDeviceActive))return;
            // Start feature detection while SLAM is initializing, but never before
            // its native session runs. TickReference still rejects untracked poses.
            SubsystemManager.GetSubsystems(providerSessions);bool running=false;
            foreach(var session in providerSessions)if(session.running){running=true;break;}
            if(!running)return;
            var subsystem=XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRImageTrackingSubsystem>();
            if(subsystem==null){Diagnostic="Active XR loader has no image tracking subsystem";return;}
            if(!manager)
            {
                // Use the existing XR Origin; do not create another coordinate frame.
                manager=GetComponent<ARTrackedImageManager>();
                if(!manager){manager=gameObject.AddComponent<ARTrackedImageManager>();ownsManager=true;manager.enabled=false;}
                images=gameObject.AddComponent<TrackedImageObserverAlignment>();images.enabled=false;images.imageManager=manager;images.imageName=XRWorkshopCard.ReferenceId;images.references=card.ImageReferences();observations=images;
            }
            // Subscribe before enabling: the first Added event may arrive before
            // world tracking qualifies, and is still a fresh native observation.
            images.RefreshObservationSubscription();
            if(!ownsManager)return;
            if(librarySubsystem!=subsystem)
            {
                if(Time.unscaledTime<libraryRetryAt)return;
                manager.enabled=false;libraryRetryAt=Time.unscaledTime+1;
                try
                {
                    runtimeLibrary=subsystem.CreateRuntimeLibrary(card.images);
                    manager.referenceLibrary=runtimeLibrary;manager.requestedMaxNumberOfMovingImages=0;
                    librarySubsystem=subsystem;nextStartAttempt=0;Failure=null;
                }
                catch(System.Exception error){Failure=error.Message;Diagnostic="Image library initialization failed";return;}
            }
            if(!manager.enabled||manager.subsystem!=subsystem)
            {
                if(Time.unscaledTime<nextStartAttempt)return;
                nextStartAttempt=Time.unscaledTime+1;manager.enabled=false;manager.enabled=true;
            }
            // An enabled manager owns TryStartAsync. Do not cancel and restart
            // it once a second merely because running is not true yet.
            if(subsystem.running&&providerAt<0)providerAt=Time.unscaledTime;
        }
        protected override void Update()
        {
            if(!Requested)return;
            if(ContinuousReference)
            {
                base.Update();
                // Registration is complete. Keep session/anchor tracking, but
                // stop our image polling; the card no longer drives content.
                // Tracking loss resets Ready and the acquisition path re-enables
                // the owned manager, retaining the existing recovery flow.
                if(Ready&&HasSessionReference&&ownsManager&&manager&&manager.enabled)manager.enabled=false;
                Diagnostic=Ready?(HasTrackedAnchor?"Shared space held by spatial anchor":HasSessionReference?"Shared space held in tracked session":"Reference maintained by tracked image"):AcquisitionStage+(AcquisitionStage=="PoseStability"?"/"+Alignment.AcquisitionStatus:"");ReportState();return;
            }
            if(Ready||Time.unscaledTime<next)return;next=Time.unscaledTime+.1f;base.Update();
            if(Ready){Diagnostic="Card aligned: Quest QR";XRQuestCardFeature.Request(false);ReportState();}
        }
        void ReportState()
        {
            if(Ready&&reportedState==Diagnostic||!Ready&&Time.unscaledTime<nextAcquisitionReport)return;
            nextAcquisitionReport=Time.unscaledTime+2;reportedState=Diagnostic;
            Debug.Log("[XR Shared Space] "+Diagnostic+"; epoch="+ReferenceEpoch+"; calibration="+CalibrationId+"; reference="+Alignment.Pose.position.ToString("F4"),this);
            float Elapsed(float stamp)=>stamp<0||requestAt<0?-1:stamp-requestAt;
            Debug.Log("[XR Image Acquisition] "+JsonUtility.ToJson(new AcquisitionSample{device=phone?"phone":XRDisplayPolicy.RokidDevice?"rokid":XRDisplayPolicy.PicoDevice?"pico":"quest",stage=Diagnostic,elapsed=Elapsed(Time.unscaledTime),provider=Elapsed(providerAt),firstImage=Elapsed(firstImageAt),firstTrackedPose=Elapsed(firstPoseAt),stableStatus=Alignment.AcquisitionStatus,samples=Alignment.WindowSamples,window=Alignment.WindowSeconds,frameGapResets=Alignment.GapResets,validationPasses=Alignment.ValidationPasses,epoch=ReferenceEpoch,lastReset=LastResetReason,nativeIdChanges=NativeIdChanges,trackedImages=images?images.TrackedImages:0,limitedImages=images?images.LimitedImages:0}),this);
        }
        [System.Serializable]sealed class AcquisitionSample
        {
            public string device,stage,stableStatus,lastReset;
            public float elapsed,provider,firstImage,firstTrackedPose,window;
            public int samples,frameGapResets,validationPasses,epoch,nativeIdChanges,trackedImages,limitedImages;
        }
        protected override void OnDisable(){Request(false);base.OnDisable();}
        protected override void OnDestroy(){base.OnDestroy();if(ownsManager&&manager)Destroy(manager);if(images)Destroy(images);if(external)Destroy(external);}
    }
}
