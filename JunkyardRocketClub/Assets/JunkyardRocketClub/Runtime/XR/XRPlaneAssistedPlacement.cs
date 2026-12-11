using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace JunkyardRocketClub
{
    [DisallowMultipleComponent]
    public sealed class XRPlaneAssistedPlacement:MonoBehaviour
    {
        public IXRPlacementPlaneSource Source {get;set;}
        public bool Scanning {get;private set;}
        public bool RequiresPlane=>Scanning&&!failed&&(Source!=null||providerSupported);
        public bool LastUsedPlane {get;private set;}
        public TrackableId LastPlaneId {get;private set;}
        public string ProviderId {get;private set;}
        public string Diagnostic {get;private set;}
        public int DetectedPlaneCount=>feedback?feedback.VisibleCount:0;
        readonly XRPlacementPlaneSet observations=new();
        readonly List<XRPlacementPlane> planes=new();
        readonly Dictionary<TrackableId,Vector2[]> boundaries=new();
        readonly List<TrackableId> expired=new();
        WorkshopRig rig;ARPlaneManager manager;GameObject ownedSession;XRPlacementPlaneFeedback feedback;
        bool ownsManager,permissionRequested,failed,providerSupported;float sampleAt;
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
        readonly XRPicoTabletopScanner pico = new();
#endif
        TrackableId holdPlane=TrackableId.invalidId;
        public static XRPlaneAssistedPlacement For(WorkshopRig rig)
        {
            if(!rig||!rig.NativeOrigin)return null;
            var service=rig.NativeOrigin.GetComponent<XRPlaneAssistedPlacement>();if(!service)service=rig.NativeOrigin.gameObject.AddComponent<XRPlaneAssistedPlacement>();
            service.rig=rig;return service;
        }
        public void Begin()
        {
            observations.Clear();boundaries.Clear();if(feedback)feedback.Clear();Scanning=true;LastUsedPlane=false;LastPlaneId=holdPlane=TrackableId.invalidId;failed=false;sampleAt=0;providerSupported=HasPlaneProvider();SetDiagnostic("Scanning");
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
            pico.Begin();
#endif
        }
        public void End()
        {
            Scanning=false;observations.Clear();boundaries.Clear();planes.Clear();
            if(feedback)feedback.Clear();
            if(ownsManager&&manager)manager.enabled=false;
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
            pico.End();
#endif
        }
        public Pose Resolve(Pose fallback,Vector3 head)
        {
            var result=fallback;
            LastUsedPlane=Scanning&&observations.TryResolveOnPlane(holdPlane,fallback,head,Time.unscaledTime,out result);
            if(LastUsedPlane){LastPlaneId=holdPlane;SetDiagnostic("Placement used a stable plane");return result;}
            LastPlaneId=TrackableId.invalidId;SetDiagnostic("Placement used palm fallback; no reliable plane at this position");return fallback;
        }
        bool HasPlaneProvider()=>XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRPlaneSubsystem>()?.subsystemDescriptor.supportsHorizontalPlaneDetection==true;
        bool Contact(XRPalmPlacementSample sample,out TrackableId id)
        {
            var pose=SurfacePoint(sample.position);
            return observations.TryResolve(pose,sample.head,Time.unscaledTime,out _,out id,.035f);
        }
        static Pose SurfacePoint(Vector3 palm)=>new Pose(palm-Vector3.up*.018f,Quaternion.identity);
        bool Contact(XRPalmPlacementPair pair,out TrackableId id)
        {
            id=TrackableId.invalidId;
            if(!Contact(pair.Left,out var left)||!Contact(pair.Right,out var right)||left!=right||
                !observations.TryResolveOnPlane(left,SurfacePoint(pair.Centre),pair.Left.head,Time.unscaledTime,out _,.035f))
                return false;
            id=left;return true;
        }
        public bool AdvanceHold(XRPalmPlacementHold hold,bool focused,bool tracked,XRPalmPlacementPair pair,float seconds)
        {
            var id=TrackableId.invalidId;
            bool eligible=focused&&tracked&&XRPalmPlacementHold.Eligible(pair);
            bool contact=eligible&&(!RequiresPlane||Contact(pair,out id));
            if(id!=holdPlane)hold.Reset();
            bool completed=hold.Advance(focused,contact,pair,seconds);
            holdPlane=hold.Active?id:TrackableId.invalidId;
            if(feedback)feedback.SetContact(holdPlane,hold.Elapsed/XRPalmPlacementHold.Duration,hold.LeftCentre,hold.RightCentre);
            return completed;
        }
        void Update()
        {
            if(!Scanning||failed||Time.unscaledTime<sampleAt)return;sampleAt=Time.unscaledTime+.1f;
            if(!rig||!Application.isFocused){observations.Clear();if(feedback)feedback.Clear();SetDiagnostic("Waiting for application focus and XR rig");return;}
            planes.Clear();
            try
            {
                if(Source!=null)Source.Read(planes);
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
                else
                {
                    ProviderId = "PICO OpenXR Scene Capture";
                    pico.Read(rig.NativeOrigin.CameraFloorOffsetObject.transform, planes);
                    // Room Capture can have no tabletop data even on a supported headset.
                    providerSupported = planes.Count > 0;
                }
#else
                else
                {
                    if(!EnsureProvider()){observations.Clear();if(feedback)feedback.Clear();return;}
                    foreach(var plane in manager.trackables)
                    {
                        if(!plane||plane.subsumedBy||plane.trackingState!=TrackingState.Tracking)continue;
                        var boundary=plane.boundary;if(!boundary.IsCreated||boundary.Length<3)continue;
                        if(!boundaries.TryGetValue(plane.trackableId,out var copy)||copy.Length!=boundary.Length){copy=new Vector2[boundary.Length];boundaries[plane.trackableId]=copy;}
                        var scale=plane.transform.lossyScale;for(int i=0;i<copy.Length;i++)copy[i]=new Vector2(boundary[i].x*scale.x,boundary[i].y*scale.z);
                        planes.Add(new XRPlacementPlane{id=plane.trackableId,pose=new Pose(plane.transform.position,plane.transform.rotation),boundary=copy,tracking=true});
                    }
                    expired.Clear();foreach(var pair in boundaries)if(!manager.GetPlane(pair.Key))expired.Add(pair.Key);foreach(var id in expired)boundaries.Remove(id);
                }
#endif
                observations.Observe(planes,Time.unscaledTime);
                if(!feedback)feedback=gameObject.AddComponent<XRPlacementPlaneFeedback>();
                feedback.Present(planes);
                SetDiagnostic(planes.Count==0?"Plane provider running; no tracked boundaries":"Plane provider running; tracked boundaries available");
            }
            catch(Exception error)
            {
                failed=true;observations.Clear();if(feedback)feedback.Clear();if(ownsManager&&manager)manager.enabled=false;SetDiagnostic("Plane provider failed");
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
                pico.End();
#endif
                Debug.LogWarning("Plane-assisted placement unavailable; keeping palm placement. "+error.Message,this);
            }
        }
        bool EnsureProvider()
        {
            // XRI's Editor hand simulator supplies no real-world plane provider.
            // Do not create unsupported managers there.
            if(!XRSettings.isDeviceActive){SetDiagnostic("XR device is not active");return false;}
            var loader=XRGeneralSettings.Instance?.Manager?.activeLoader;
            var subsystem=loader?.GetLoadedSubsystem<XRPlaneSubsystem>();if(subsystem==null){SetDiagnostic("Active XR loader has no plane subsystem");return false;}
            providerSupported=subsystem.subsystemDescriptor.supportsHorizontalPlaneDetection;
            ProviderId=subsystem.subsystemDescriptor.id;
#if UNITY_ANDROID && !UNITY_EDITOR
            string permission=ProviderId=="MetaOpenXR-Plane"?"com.oculus.permission.USE_SCENE":null;
            if(permission!=null&&!Permission.HasUserAuthorizedPermission(permission))
            {
                if(!permissionRequested)
                {
                    permissionRequested=true;var callbacks=new PermissionCallbacks();callbacks.PermissionDenied+=_=>{failed=true;SetDiagnostic("Plane permission denied; palm fallback");};
                    Permission.RequestUserPermission(permission,callbacks);
                }
                SetDiagnostic("Waiting for plane permission: "+permission);
                return false;
            }
#endif
            if(!FindAnyObjectByType<ARSession>())
            {
                // One session shared with the existing Quest passthrough bridge.
                ownedSession=new GameObject("Tabletop · AR placement session");ownedSession.SetActive(false);ownedSession.transform.SetParent(transform,false);
                var session=ownedSession.AddComponent<ARSession>();session.attemptUpdate=false;session.matchFrameRateRequested=false;ownedSession.SetActive(true);
            }
            if(!manager)
            {
                manager=rig.NativeOrigin.GetComponent<ARPlaneManager>();
                if(!manager){manager=rig.NativeOrigin.gameObject.AddComponent<ARPlaneManager>();ownsManager=true;manager.requestedDetectionMode=PlaneDetectionMode.Horizontal;}
                // Boundaries are visualized separately; no colliders or camera background.
            }
            if(ownsManager&&!manager.enabled)manager.enabled=true;
            bool running=manager.enabled&&manager.subsystem!=null&&manager.subsystem.running;
            if(!running)SetDiagnostic("Waiting for plane subsystem to start");return running;
        }
        void SetDiagnostic(string value){if(Diagnostic==value)return;Diagnostic=value;Debug.Log("[XR Plane Placement] "+value+"; provider="+(ProviderId??"none"),this);}
        void OnApplicationFocus(bool focused)
        {
            if(focused)return;
            observations.Clear();if(feedback)feedback.Clear();
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
            pico.ClearSnapshot();
#endif
        }
        void OnApplicationPause(bool paused){if(paused){observations.Clear();if(feedback)feedback.Clear();if(ownsManager&&manager)manager.enabled=false;}}
        void OnDisable()=>End();
        void OnDestroy(){if(feedback)Destroy(feedback);if(ownsManager&&manager)Destroy(manager);if(ownedSession)Destroy(ownedSession);}
    }
}
