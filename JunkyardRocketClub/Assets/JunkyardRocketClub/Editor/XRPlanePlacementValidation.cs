#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Unity.XR.OpenXR.Features.PICOSupport;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Meta;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void ValidatePlanePlacement(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before validating plane placement.");
            var snapshot=XRAndroidFeatures.Capture();var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            try
            {
                XRPicoSetup.Apply();
                var pico=XRAndroidFeatures.Capture();
                bool picoReady=XRPicoSetup.FeaturesEnabled&&settings.GetFeature<PICOSceneCapture>().enabled&&
                    !settings.GetFeature<ARPlaneFeature>().enabled;
                XRAndroidFeatures.RestoreQuest();XRQuestPassthroughSetup.EnsurePlaneSupport(settings);var quest=XRAndroidFeatures.Capture();
                bool questReady=settings.GetFeature<ARPlaneFeature>().enabled&&!settings.GetFeature<PICOSceneCapture>().enabled&&
                    !XRPicoSetup.FeaturesEnabled;
                if(!picoReady||!questReady)throw new InvalidOperationException("Device-specific plane feature configuration is incomplete.");
                string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRPlanePlacement"));Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"provider-configuration.json"),JsonUtility.ToJson(new PlaneProviderConfiguration{passed=true,pico=pico,quest=quest},true));
            }
            finally{XRAndroidFeatures.Restore(snapshot);}
            SessionState.SetBool("JRC.XR.PlanePlacementOnly",true);ValidatePalmEntrance(id);
        }
        [Serializable]sealed class PlaneProviderConfiguration {public bool passed;public XRAndroidFeatures.FeatureSnapshot pico,quest;}
        sealed class PlacementPlaneFixture:IXRPlacementPlaneSource
        {
            public bool available=true;public XRPlacementPlane plane;
            public void Read(List<XRPlacementPlane> output){if(available)output.Add(plane);}
        }
        static XRPlacementPlane TestPlane(Vector3 point,ulong id)=>new XRPlacementPlane{id=new TrackableId(id,1),pose=new Pose(point,Quaternion.identity),tracking=true,boundary=new[]{new Vector2(-.6f,-.6f),new Vector2(.6f,-.6f),new Vector2(.6f,.6f),new Vector2(-.6f,.6f)}};
        static void VerifyPlaneSelection(Action<bool,string> check)
        {
            VerifyPicoTabletop(check);
            var fallback=new Pose(new Vector3(.3f,.82f,.4f),Quaternion.Euler(0,47,0));var head=new Vector3(0,1.5f,0);var table=TestPlane(new Vector3(.3f,.90f,.4f),1);
            var set=new XRPlacementPlaneSet();
            bool Resolve(out Pose result,float time=1)=>set.TryResolve(fallback,head,time,out result,out _);
            void Stable(params XRPlacementPlane[] planes){set.Clear();for(int i=0;i<=10;i++)set.Observe(planes,i*.1f);}
            check(!Resolve(out var result)&&result==fallback,"No plane data returns the exact original palm pose");
            set.Observe(new[]{table},0);set.Observe(new[]{table},.5f);check(!Resolve(out result,.5f)&&result==fallback,"A newly detected plane is not accepted before its stability interval");
            Stable(table);check(Resolve(out result)&&Mathf.Abs(result.position.y-.90f)<.0001f&&result.position.x==fallback.position.x&&result.position.z==fallback.position.z&&result.rotation==fallback.rotation,"A stable tabletop corrects only height, preserving original X/Z and yaw");
            check(!Resolve(out result,1.31f)&&result==fallback,"A stale plane immediately falls back without extending the palm hold");
            var floor=TestPlane(new Vector3(.3f,0,.4f),2);Stable(floor,table);check(Resolve(out result)&&result.position.y>.89f,"A large floor cannot win over the nearby tabletop");
            void Reject(XRPlacementPlane candidate,string message){Stable(candidate);check(!Resolve(out var p)&&p==fallback,message);}
            var wall=table;wall.pose.rotation=Quaternion.Euler(90,0,0);Reject(wall,"Vertical surfaces cannot become a tabletop");
            var underside=table;underside.pose.rotation=Quaternion.Euler(180,0,0);Reject(underside,"A downward-facing surface cannot become a tabletop");
            var tilted=table;tilted.pose.rotation=Quaternion.Euler(12,0,0);Reject(tilted,"Strongly tilted planes retain the original level placement");
            var small=table;small.boundary=new[]{new Vector2(-.1f,-.1f),new Vector2(.1f,-.1f),new Vector2(.1f,.1f),new Vector2(-.1f,.1f)};Reject(small,"Small incidental planes do not replace the tabletop");
            var lost=table;lost.tracking=false;Reject(lost,"Limited or lost plane tracking is not treated as reliable");
            var merged=table;merged.subsumed=true;Reject(merged,"Subsumed planes cannot be selected");
            var malformed=table;malformed.pose.position.x=float.NaN;Reject(malformed,"Non-finite provider data retains the original palm pose");
            var outside=table;outside.pose.position.x+=1;Reject(outside,"A palm outside the detected polygon is not snapped sideways onto it");
            var edge=table;edge.pose.position.x+=.59f;Reject(edge,"An ambiguous position on the plane boundary retains the fallback");
            var raised=table;raised.pose.position.y=1.1f;Reject(raised,"A correction exceeding twelve centimetres is rejected");
            var duplicate=table;duplicate.id=new TrackableId(3,1);var conflict=TestPlane(new Vector3(.3f,.74f,.4f),4);Stable(table,duplicate,conflict);
            check(!Resolve(out result)&&result==fallback,"Conflicting heights fall back even when duplicate planes otherwise agree");
            set.Clear();for(int i=0;i<=10;i++){var jitter=table;jitter.pose.position.y+=i*.002f;set.Observe(new[]{jitter},i*.1f);}check(!Resolve(out result),"Slow accumulated vertical drift cannot masquerade as a stable plane");
            Stable(table);set.Observe(new[]{lost},1.1f);check(!Resolve(out result,1.1f),"An explicit tracking loss invalidates previously stable data immediately");
            Stable(table);set.Observe(Array.Empty<XRPlacementPlane>(),1.1f);check(!Resolve(out result,1.1f),"A plane absent from the current provider snapshot is rejected immediately");
            var concave=table;concave.boundary=new[]{new Vector2(-.6f,-.6f),new Vector2(.6f,-.6f),new Vector2(.6f,-.1f),new Vector2(-.1f,-.1f),new Vector2(-.1f,.6f),new Vector2(-.6f,.6f)};Reject(concave,"Concave plane boundaries use polygon containment rather than their bounding rectangle");
            VerifyPlaneFill(concave.boundary,check);
            var rotated=TestPlane(new Vector3(.3f,.9f,.4f),5);rotated.pose.rotation=Quaternion.Euler(0,70,0);Stable(rotated);check(Resolve(out result)&&Mathf.Abs(result.position.y-.9f)<.0001f,"World-space plane poses support translated and rotated XR tracking frames");
        }
        static void VerifyPlaneFill(Vector2[] boundary,Action<bool,string> check)
        {
            const BindingFlags methods=BindingFlags.NonPublic|BindingFlags.Static;
            var feedback=typeof(XRPlacementPlaneFeedback);
            var triangles=new List<int>();
            feedback.GetMethod("Triangulate",methods).Invoke(null,new object[]{boundary,new List<int>(),triangles});
            float area=0;
            for(int i=0;i<triangles.Count;i+=3)
            {
                var a=boundary[triangles[i+1]]-boundary[triangles[i]];
                var b=boundary[triangles[i+2]]-boundary[triangles[i]];
                area+=Mathf.Abs(a.x*b.y-a.y*b.x)*.5f;
            }
            check(triangles.Count==12&&Mathf.Abs(area-.95f)<.0001f,"The dot mesh covers the whole detected polygon and excludes its concave notch");
            var strip=new[]{new Vector2(-1,-.1f),new Vector2(1,-.1f),new Vector2(1,.1f),new Vector2(-1,.1f)};
            float reach=(float)feedback.GetMethod("FillDistance",methods).Invoke(null,new object[]{strip,Vector2.left,Vector2.right});
            check(Mathf.Abs(reach-Mathf.Sqrt(1.01f))<.0001f,"Two waves reach the edge between the palms as well as the corners");
        }
        static void VerifyPicoTabletop(Action<bool,string> check)
        {
            var adapter=typeof(XRPlacementPlaneSet).Assembly.GetType("JunkyardRocketClub.XRPicoTabletopScanner");
            var convert=adapter.GetMethod("TryCreateTabletop",BindingFlags.NonPublic|BindingFlags.Static);
            var rig=new GameObject("Pico tracking space fixture");
            try
            {
                var space=rig.transform;
                space.SetPositionAndRotation(new Vector3(4,.2f,-3),Quaternion.Euler(0,70,0));
                var uuid=Guid.NewGuid();
                var anchor=new Pose(new Vector3(.1f,.6f,.3f),Quaternion.Euler(0,30,0));
                var box=new Pose(new Vector3(.2f,.12f,-.4f),Quaternion.Euler(0,25,0));
                var size=new Vector3(1.2f,.1f,.8f);
                bool Create(Pose pose,Vector3 extent,out XRPlacementPlane plane)
                {
                    object[] args={space,uuid,anchor,pose,extent,null};
                    bool success=(bool)convert.Invoke(null,args);
                    plane=(XRPlacementPlane)args[5];
                    return success;
                }
                check(Create(box,size,out var table),"A captured Pico table produces a valid tabletop observation");
                var expected=space.TransformPoint(anchor.position+anchor.rotation*new Vector3(.2f,.17f,.4f));
                check(Vector3.Distance(table.pose.position,expected)<.0001f&&
                      Quaternion.Angle(table.pose.rotation,Quaternion.Euler(0,75,0))<.05f&&
                      table.boundary[2]==new Vector2(.6f,.4f),
                    "Pico Box3D converts raw OpenXR handedness, tabletop height, footprint and tracking origin");
                check(Create(box,size,out var repeat)&&repeat.id==table.id,"The same Pico UUID preserves the table identity between queries");
                var fallback=new Pose(table.pose.position-Vector3.up*.02f,Quaternion.Euler(0,42,0));
                var samples=new XRPlacementPlaneSet();
                for(int i=0;i<=10;i++)samples.Observe(new[]{table},i*.1f);
                check(samples.TryResolve(fallback,expected+Vector3.up*.65f,1,out var resolved,out _)&&
                      Mathf.Approximately(resolved.position.y,expected.y)&&resolved.rotation==fallback.rotation,
                    "A stable Pico observation corrects height through the original palm placement logic");
                check(!Create(new Pose(box.position,Quaternion.Euler(20,0,0)),size,out _)&&
                      !Create(box,new Vector3(float.NaN,.1f,.8f),out _),
                    "Pico discards tilted and invalid captured geometry");
            }
            finally{UnityEngine.Object.DestroyImmediate(rig);}
        }
        static async Task VerifyPlaneRelocation(WorkshopSession s,PalmFixture palm,PlacementPlaneFixture planes,Action<bool,string> check)
        {
            var table=s.Tabletop;var mode=table.Relocation;var oldSource=mode.Source;var assist=XRPlaneAssistedPlacement.For(s.rig);var frame=table.Layout.playSpaceAnchor;
            var original=new Pose(frame.position,frame.rotation);var camera=new Pose(s.rig.view.transform.position,s.rig.view.transform.rotation);var origin=new Pose(s.rig.NativeOrigin.transform.position,s.rig.NativeOrigin.transform.rotation);
            try
            {
                // Changing the provider after the commit must not move content.
                planes.plane.pose.position.y+=.3f;await Frames(8);check(Vector3.Distance(original.position,frame.position)<.0001f,"Plane changes after startup cannot move the placed scene");
                mode.Source=palm;palm.tracked=false;check(mode.Begin(),"The existing relocation action can start plane-assisted placement without a new control");
                var point=camera.position+new Vector3(.32f,-.5f,.62f);palm.sample=new XRPalmPlacementSample{hand=Handedness.Left,position=point,normal=Vector3.up,head=camera.position,open=true};
                planes.plane=TestPlane(point+Vector3.up*(.015f-.018f),6);palm.tracked=true;
                await Until(()=>mode.Hold.Elapsed>2.5f,"Relocation did not advance its original palm hold",8);
                check(Vector3.Distance(original.position,frame.position)<.0001f&&mode.HasPreview,"A reliable plane only changes the passive preview before the three-second confirmation");
                await Until(()=>!mode.Active,"Plane-assisted relocation did not confirm",8);
                check(assist.LastUsedPlane&&!assist.Scanning&&Mathf.Abs(frame.position.y-(point.y-.018f+.015f))<.001f,"Confirmed relocation requires surface contact and uses its reliable plane height once");
                check(Vector3.Distance(camera.position,s.rig.view.transform.position)<.0001f&&Vector3.Distance(origin.position,s.rig.NativeOrigin.transform.position)<.0001f&&Quaternion.Angle(origin.rotation,s.rig.NativeOrigin.transform.rotation)<.01f,"Plane assistance never adjusts the tracked camera or XR Origin");
                palm.tracked=false;planes.available=false;check(mode.Begin(),"Relocation can restart when no plane is available");palm.tracked=true;
                float waiting=Time.unscaledTime;await Until(()=>Time.unscaledTime-waiting>3.2f,"Waiting for a detected relocation plane",6);
                check(mode.Active&&mode.Hold.Elapsed==0&&!mode.HasPreview,"A supported provider with no tracked plane blocks relocation instead of confirming in mid-air");
                assist.Source=null;
                var yaw=Vector3.ProjectOnPlane(s.rig.view.transform.forward,Vector3.up).normalized;var fallback=table.Layout.ResolvePalmPlacement(new Pose(point-Vector3.up*.018f,Quaternion.LookRotation(yaw)));
                await Until(()=>!mode.Active,"Fallback relocation did not confirm",8);
                check(!assist.LastUsedPlane&&Vector3.Distance(frame.position,fallback.position)<.001f&&Quaternion.Angle(frame.rotation,fallback.rotation)<.01f,"An unsupported plane provider retains the exact original three-second palm relocation");
                palm.tracked=false;check(mode.Begin(),"A cancellation test can begin");palm.focused=false;await Frames(4);check(!mode.Active&&!assist.Scanning,"Cancelling or losing focus stops the optional plane scan");
                var previousFrame=new Pose(frame.position,frame.rotation);var assemblyLocal=frame.InverseTransformPoint(table.Layout.assemblyAnchor.position);int commits=mode.CommitCount;
                var correction=new Pose(new Vector3(.04f,.02f,-.03f),Quaternion.Euler(0,17,0));
                typeof(XRTabletopRelocation).GetMethod("RebasePhysicalReference",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(mode,new object[]{Pose.identity,correction});
                var expected=XRObserver.ObserverReferenceMaintenance.Compose(correction,previousFrame);
                check(Vector3.Distance(frame.position,expected.position)<.0001f&&Quaternion.Angle(frame.rotation,expected.rotation)<.03f&&(frame.InverseTransformPoint(table.Layout.assemblyAnchor.position)-assemblyLocal).sqrMagnitude<.000001f,"Tracking-space correction rebases the existing presentation without changing local functional layout");
                check(mode.CommitCount==commits&&Vector3.Distance(origin.position,s.rig.NativeOrigin.transform.position)<.0001f&&Vector3.Distance(camera.position,s.rig.view.transform.position)<.0001f,"Shared-space rebasing does not move the tracked camera/origin or execute the user's relocation action");
                VerifyPhysicalPoseCapture(s,check);
            }
            finally{palm.focused=true;mode.Cancel();mode.Source=oldSource;assist.Source=null;assist.End();table.Layout.Place(original);}
        }
        static void VerifyPhysicalPoseCapture(WorkshopSession session,Action<bool,string> check)
        {
            var table=session.Tabletop;var presence=table.GetComponent<XRTabletopPresence>();var tracker=table.GetComponent<JrcWorkshopObservation>().Tracker;var friends=session.heightWorkshop.Friends;
            var observation=table.GetComponent<JrcWorkshopObservation>();var connectionField=typeof(JrcWorkshopObservation).GetField("connection",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);var oldConnection=connectionField.GetValue(observation);var oldRoom=observation.PhysicalRoomId;
            var oldNetwork=friends.Network;var capture=presence.CaptureReference;var oldParent=capture.parent;var oldPose=new Pose(capture.position,capture.rotation);var oldScale=capture.localScale;
            float seconds=tracker.Alignment.MinimumSeconds;bool robust=tracker.Alignment.UseRobustWindow,ready=tracker.Ready;var oldReference=tracker.Alignment.Pose;
            var fixture=new GameObject("Physical capture fixture");fixture.transform.localScale=Vector3.one*.7f;var net=fixture.AddComponent<HeightLanSession>();net.enabled=false;
            var reference=new Pose(new Vector3(.2f,.8f,.3f),Quaternion.Euler(90,31,0));
            var networkProperty=typeof(HeightFriendMatch).GetProperty("Network");
            try
            {
                typeof(HeightLanSession).GetProperty("State").GetSetMethod(true).Invoke(net,new object[]{new HeightMatchSnapshot{roomId="runtime-physical-space"}});
                networkProperty.GetSetMethod(true).Invoke(friends,new object[]{net});capture.SetParent(fixture.transform,false);
                connectionField.SetValue(observation,net);typeof(JrcWorkshopObservation).GetProperty("PhysicalRoomId").GetSetMethod(true).Invoke(observation,new object[]{net.State.roomId});
                tracker.ResetAlignment();tracker.Alignment.UseRobustWindow=false;tracker.Alignment.MinimumSeconds=0;for(int i=0;i<4;i++)tracker.Alignment.Observe(reference,i*.1f);
                var gameplay=presence.Capture();
                var pose=(XRTabletopPose)typeof(JrcWorkshopObservation).GetMethod("CapturePhysicalPose",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(observation,new object[]{gameplay,capture});
                check(gameplay.Valid()&&gameplay.space==null&&!ReferenceEquals(gameplay,pose),"Ordinary multiplayer capture is independent of localization and observer metadata is attached to a separate payload");
                check(pose.Valid()&&pose.space?.Matches(net.State.roomId,tracker.referenceId,tracker.CalibrationId)==true&&Vector3.Distance(pose.space.scale,capture.lossyScale)<.0001f,"Observer capture records the actual workstation scale under a scaled presentation parent");
                var world=pose.space.ToWorld(reference);check(Vector3.Distance(world.position,table.Layout.assemblyAnchor.position)<.0001f&&Quaternion.Angle(world.rotation,table.Layout.playSpaceAnchor.rotation)<.05f,"Runtime physical pose capture reconstructs its measured workstation independently of the image orientation");
            }
            finally
            {
                networkProperty.GetSetMethod(true).Invoke(friends,new object[]{oldNetwork});capture.SetParent(oldParent,false);capture.SetPositionAndRotation(oldPose.position,oldPose.rotation);capture.localScale=oldScale;
                connectionField.SetValue(observation,oldConnection);typeof(JrcWorkshopObservation).GetProperty("PhysicalRoomId").GetSetMethod(true).Invoke(observation,new object[]{oldRoom});
                tracker.ResetAlignment();if(ready)for(int i=0;i<4;i++)tracker.Alignment.Observe(oldReference,i*.1f);tracker.Alignment.MinimumSeconds=seconds;tracker.Alignment.UseRobustWindow=robust;UnityEngine.Object.Destroy(fixture);
            }
        }
    }
}
#endif
