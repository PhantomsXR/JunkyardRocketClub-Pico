using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;
namespace XRObserver.ARFoundation
{
    [DefaultExecutionOrder(-100)]
    public class MaintainedImageObserverAlignment:ObserverAlignmentProvider
    {
        public TrackedImageObserverAlignment observations;public ARAnchorManager anchorManager;public bool requested=true;
        public bool retainInTrackedSession;
        ObserverReferenceIdentity currentObservationIdentity;
        public override ObserverReferenceIdentity ReferenceIdentity =>
            observations && observations.ReferenceProfile ? observations.ReferenceIdentity : base.ReferenceIdentity;
        public bool HasSessionReference=>Maintenance.HasSessionReference;
        public string AnchorFailure{get;private set;}
        public bool HasTrackedAnchor=>anchorManager&&anchorManager.isActiveAndEnabled&&anchorManager.subsystem!=null&&anchorManager.subsystem.running&&anchor&&anchor.trackingState==TrackingState.Tracking&&ObserverProtocol.Pose(anchor.transform.position,anchor.transform.rotation,Vector3.one);
        public int ReferenceEpoch{get;private set;}
        public string AcquisitionStage{get;private set;}="Idle";
        public string LastResetReason{get;private set;}="None";
        public int NativeIdChanges{get;private set;}
        public ARAnchor CurrentAnchor=>anchor;
        ObserverReferenceMaintenance maintenance;ARAnchor anchor;bool ownsManager,pending,disposed,hadSession,haveImage,wasTracking,paused,focused=true;
        int generation;float nextAnchor;Guid sessionId,imageReferenceId;TrackableId imageId;float anchorCreated,nextInputScan;
        bool requireFreshImage=true;ulong imageRevisionAtReset;
        readonly List<XRSessionSubsystem> sessions=new List<XRSessionSubsystem>();readonly List<XRInputSubsystem> inputs=new List<XRInputSubsystem>(),inputScan=new List<XRInputSubsystem>();
        protected virtual bool ReferenceRequested=>requested;
        protected virtual bool ContinuousReference=>true;
        protected virtual bool RetainInTrackedSession=>retainInTrackedSession;
        protected virtual Pose? TrackingFrame
        {
            get
            {
                var owner=observations&&observations.imageManager?observations.imageManager.gameObject:gameObject;
                var origin=owner.GetComponent<XROrigin>();var frame=origin?origin.TrackablesParent:null;
                return frame?new Pose(frame.position,frame.rotation):(Pose?)null;
            }
        }
        // Some vendor runtimes advertise anchors but crash in native GetChanges.
        // Gate before creating/enabling a manager: a native SIGSEGV cannot be caught.
        protected virtual bool NativeAnchorsAllowed=>true;
        // Provider initialization can overlap session localization. Observation
        // acceptance below remains gated by full world tracking and freshness.
        protected virtual void PrepareObservationProvider(){}
        protected virtual bool TrackingAvailable
        {
            get
            {
                SubsystemManager.GetSubsystems(sessions);
                foreach(var session in sessions)if(session.running)
                {
                    if(hadSession&&sessionId!=session.sessionId){ResetFor("SessionChanged");}
                    sessionId=session.sessionId;hadSession=true;return session.trackingState==TrackingState.Tracking;
                }
                return false;
            }
        }
        ObserverReferenceMaintenance Maintenance=>maintenance??(maintenance=new ObserverReferenceMaintenance(Alignment));
        public override bool TryGetObservation(out Pose pose)
        {
            pose = default;
            if (!observations) return false;
            if (ReferenceProfile && !base.ReferenceIdentity.Matches(observations.ReferenceIdentity))
            {
                AnchorFailure = "Assign the same reference profile to the tracked image provider";
                return false;
            }
            return observations.TryGetObservation(out pose);
        }

        bool RefreshReferenceIdentity()
        {
            var identity = ReferenceIdentity;
            if (currentObservationIdentity.Matches(identity)) return true;
            bool changed = !currentObservationIdentity.IsEmpty;
            currentObservationIdentity = identity;
            if (changed) ResetFor("ReferenceCalibrationChanged");
            return !changed;
        }
        protected override void Update()
        {
            if(!ContinuousReference){base.Update();return;}
            TickReference(Time.unscaledTime);
        }
        // Public for deterministic provider/anchor fixtures without starting a
        // second XR session. Normal applications let Update drive this method.
        public void TickReference(float now)
        {
            if(!ReferenceRequested){AcquisitionStage="NotRequested";return;}
            if(paused||!focused){if(Ready||anchor)ResetFor(paused?"Paused":"Unfocused");AcquisitionStage=paused?"Paused":"Unfocused";return;}
            PrepareObservationProvider();
            if (!RefreshReferenceIdentity()) return;
            if(now>=nextInputScan){nextInputScan=now+1;RefreshInputs();}
            if(!TrackingAvailable){if(wasTracking||Ready||anchor)ResetFor("WorldTrackingLost");wasTracking=false;AcquisitionStage="WorldTracking";return;}wasTracking=true;
            bool observed=TryGetObservation(out var pose);
            AcquisitionStage=observed?"PoseStability":observations&&!observations.ProviderRunning?"ImageProvider":observations&&observations.LimitedImages>0?"ImageLimited":"ImageDetection";
            if(observed&&observations&&requireFreshImage)
            {
                observed=observations.SelectedObservationRevision>imageRevisionAtReset;
                if(observed)requireFreshImage=false;else AcquisitionStage="FreshImageUpdate";
            }
            if(observed&&observations)
            {
                if(haveImage&&imageId!=observations.SelectedTrackableId)
                {
                    NativeIdChanges++;
                    // A native instance ID is not the reference-image identity.
                    // Recreating the same known image must not repeatedly erase
                    // its stable window. Pose/time/outlier checks still apply.
                    bool sameReference=imageReferenceId!=Guid.Empty&&imageReferenceId==observations.SelectedReferenceImageId;
                    if(!sameReference&&!(RetainInTrackedSession&&Ready))ResetFor("ReferenceImageChanged");
                }
                imageId=observations.SelectedTrackableId;imageReferenceId=observations.SelectedReferenceImageId;haveImage=true;
            }
            bool tracked=HasTrackedAnchor;
            if(anchor&&!Maintenance.HasAnchor&&tracked)Maintenance.BindAnchor(AnchorPose());
            bool wasReady=Ready;
            Maintenance.KeepSessionReference=RetainInTrackedSession;
            Maintenance.Tick(now,true,observed,pose,tracked,tracked?AnchorPose():Pose.identity,TrackingFrame);
            if(Ready)AcquisitionStage="Ready";
            if(wasReady&&!Ready){generation++;ReleaseAnchor();ReferenceEpoch++;haveImage=false;nextAnchor=0;RequireFreshImage();}
            if(anchor&&!tracked&&now-anchorCreated>2){ReleaseAnchor();}
            if(Ready&&!NativeAnchorsAllowed)AnchorFailure=HasSessionReference?"Native anchors disabled for this runtime; using tracked session":"Native anchors disabled for this runtime; using tracked image";
            else if(Ready&&!pending&&now>=nextAnchor&&(!anchor||Maintenance.NeedsAnchorRefresh))CreateAnchor(now);
        }
        Pose AnchorPose()=>new Pose(anchor.transform.position,anchor.transform.rotation);
        protected virtual void EnsureAnchorManager()
        {
            if(anchorManager)
            {
                if(ownsManager&&(!anchorManager.enabled||anchorManager.subsystem==null||!anchorManager.subsystem.running)){anchorManager.enabled=false;anchorManager.enabled=true;}
                return;
            }
            var owner=observations&&observations.imageManager?observations.imageManager.gameObject:gameObject;
            anchorManager=owner.GetComponent<ARAnchorManager>();if(!anchorManager){anchorManager=owner.AddComponent<ARAnchorManager>();ownsManager=true;}
        }
        async void CreateAnchor(float now)
        {
            nextAnchor=now+2;EnsureAnchorManager();
            if(!anchorManager||!anchorManager.isActiveAndEnabled||anchorManager.subsystem==null||!anchorManager.subsystem.running){AnchorFailure="Anchor provider unavailable; using tracked image";return;}
            pending=true;int ticket=generation;var manager=anchorManager;ARAnchor created=null;
            try
            {
                var result=await manager.TryAddAnchorAsync(Alignment.Pose);
                if(result.status.IsSuccess())created=result.value;
                if(disposed||ticket!=generation||!this||!ReferenceRequested){Remove(manager,created);return;}
                if(!created){AnchorFailure="Anchor creation failed; using tracked image";return;}
                var old=anchor;anchor=created;anchorCreated=Time.unscaledTime;
                if(HasTrackedAnchor)Maintenance.BindAnchor(AnchorPose());
                Remove(manager,old);AnchorFailure=null;
            }
            catch(Exception e){Remove(manager,created);if(!disposed&&ticket==generation)AnchorFailure=e.Message;}
            finally{pending=false;}
        }
        static void Remove(ARAnchorManager manager,ARAnchor value)
        {
            if(!value)return;
            if(manager&&manager.isActiveAndEnabled&&manager.subsystem!=null&&manager.subsystem.running)
                try{if(manager.TryRemoveAnchor(value))return;}catch(InvalidOperationException){}
            UnityEngine.Object.Destroy(value.gameObject);
        }
        void ReleaseAnchor(){var previous=anchor;anchor=null;Remove(anchorManager,previous);}
        void RequireFreshImage(){requireFreshImage=true;imageRevisionAtReset=observations?observations.ObservationRevision:0;}
        public override void ResetReference()
        {generation++;ReferenceEpoch++;Maintenance.Reset();haveImage=false;wasTracking=false;nextAnchor=0;LastResetReason="Explicit";AcquisitionStage="Idle";RequireFreshImage();ReleaseAnchor();}
        void ResetFor(string reason){ResetReference();LastResetReason=reason;}
        void BeforeRender()
        {
            if (ContinuousReference && ReferenceRequested && !RefreshReferenceIdentity()) return;
            if(ContinuousReference&&ReferenceRequested&&Ready&&!TrackingAvailable){ResetFor("WorldTrackingLost");return;}
            if(ContinuousReference&&ReferenceRequested&&Ready&&HasTrackedAnchor)Maintenance.FollowAnchor(AnchorPose(),RetainInTrackedSession?TrackingFrame:null);
            else if(ContinuousReference&&ReferenceRequested&&Ready&&RetainInTrackedSession&&TrackingFrame is Pose frame)Maintenance.FollowSession(frame);
        }
        void SessionChanged(ARSessionStateChangedEventArgs args)
        {if(ContinuousReference&&ReferenceRequested&&args.state!=ARSessionState.SessionTracking)ResetFor("SessionState:"+args.state);}
        void OriginChanged(XRInputSubsystem subsystem){if(ContinuousReference&&ReferenceRequested)ResetFor("TrackingOriginChanged");}
        void RefreshInputs()
        {
            SubsystemManager.GetSubsystems(inputScan);
            for(int i=inputs.Count-1;i>=0;i--)if(!inputScan.Contains(inputs[i])){inputs[i].trackingOriginUpdated-=OriginChanged;inputs.RemoveAt(i);}
            foreach(var input in inputScan)if(!inputs.Contains(input)){inputs.Add(input);input.trackingOriginUpdated+=OriginChanged;}
        }
        protected virtual void OnEnable()
        {
            disposed=false;paused=false;focused=Application.isFocused;ARSession.stateChanged+=SessionChanged;Application.onBeforeRender+=BeforeRender;
            RefreshInputs();
        }
        protected virtual void OnDisable()
        {
            ARSession.stateChanged-=SessionChanged;Application.onBeforeRender-=BeforeRender;
            foreach(var input in inputs)input.trackingOriginUpdated-=OriginChanged;inputs.Clear();ResetReference();
        }
        protected virtual void OnDestroy(){disposed=true;ResetReference();if(ownsManager&&anchorManager)Destroy(anchorManager);}
        protected virtual void OnApplicationPause(bool pause){bool changed=paused!=pause;paused=pause;if(changed&&ContinuousReference&&ReferenceRequested)ResetFor(pause?"Paused":"Resumed");}
        protected virtual void OnApplicationFocus(bool focus){bool changed=focused!=focus;focused=focus;if(changed&&ContinuousReference&&ReferenceRequested)ResetFor(focus?"Focused":"Unfocused");}
    }
}
