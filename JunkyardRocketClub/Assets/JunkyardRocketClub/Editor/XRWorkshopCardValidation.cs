#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using XRObserver;
using XRObserver.ARFoundation;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    // Invoked explicitly in an isolated Editor, never from a runtime UI or build.
    public static class XRWorkshopCardValidation
    {
        [Serializable]sealed class Report{public bool passed;public string failure;public List<string> checks=new List<string>();}
        public static void Run()
        {
            var report=new Report();
            void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);}
            try
            {
                var card=Resources.Load<XRWorkshopCard>(XRWorkshopCard.Resource);
                Check(card&&card.images,"The authored card and image library load");
                var ids=card.images.Select(i=>i.guid).ToArray();
                var widths=card.images.Select(i=>i.size.x).ToArray();
                XRObserverSetup.PrepareCardAssets();
                Check(card.images.Select(i=>i.guid).SequenceEqual(ids),"Card-only preparation preserves both image GUIDs");
                Check(card.images.Select(i=>i.size.x).SequenceEqual(widths),"Card-only preparation preserves authored physical widths");
                Check(card.images.dataStore.TryGetValue("com.rokid.openxr.arfoundation",out var db)&&db.Length>1000,"The regenerated official Rokid database contains both reference images");
                var preferred=card.images.First(i=>i.name==XRWorkshopCard.PreferredImageName);
                Check(preferred.specifySize&&Mathf.Abs(preferred.size.x-.15f)<.00001f&&Mathf.Abs(preferred.size.y/preferred.size.x-996f/1578f)<.00001f,"The new card is 150 mm wide with its original 1578:996 aspect ratio");
                var references=card.ImageReferences();
                Check(references.Length==2&&references[0].imageName==XRWorkshopCard.PreferredImageName&&references[1].imageName==XRWorkshopCard.ReferenceId,"The new card has priority while the legacy reference stays compatible");
                var random=new System.Random(5107);
                foreach(var reference in references)
                {
                    var image=card.images.First(i=>i.name==reference.imageName);
                    var qrAxes=reference.imageName==XRWorkshopCard.PreferredImageName?Quaternion.Euler(0,card.preferredQrYaw,0):Quaternion.identity;
                    var uv=reference.imageName==XRWorkshopCard.PreferredImageName?card.preferredQrCenter:new Vector2(2f/3f,.5f);
                    var qrOffset=new Vector3((uv.x-.5f)*image.size.x,0,(.5f-uv.y)*image.size.y);
                    for(int i=0;i<100;i++)
                    {
                        float Next()=>((float)random.NextDouble()-.5f)*4;
                        var imagePose=new Pose(new Vector3(Next(),Next(),Next()),Quaternion.Euler(Next()*60,Next()*90,Next()*60));
                        var ar=reference.ToReference(imagePose);
                        var qrWorld=new Pose(imagePose.position+imagePose.rotation*qrOffset,imagePose.rotation*qrAxes*Quaternion.Inverse(card.questQrAxes));
                        var quest=card.FromQuestQr(qrWorld);
                        Check(Vector3.Distance(ar.position,quest.position)<.00001f&&Quaternion.Angle(ar.rotation,quest.rotation)<.06f,reference.imageName+": full-image and QR tracking agree at pose "+i);
                        var point=new Vector3(.3f,.2f,-.1f);var local=Quaternion.Inverse(ar.rotation)*(point-ar.position);
                        Check(Vector3.Distance(quest.position+quest.rotation*local,point)<.00001f,reference.imageName+": metric world reconstruction agrees at pose "+i);
                    }
                }
                VerifySelection(card,references,Check);
                VerifyRokidImageRecords(Check);
                VerifyRokidImageBasis(card,Check);
                bool? prior=XRDisplayPolicy.RokidOverride;var go=new GameObject("Card provider policy fixture");
                try
                {
                    XRDisplayPolicy.RokidOverride=true;var tracker=go.AddComponent<JrcWorkshopReference>();tracker.enabled=false;tracker.Setup(go.transform);
                    Check(tracker.Alignment.ValidationInterval==.05f,"Rokid limits expensive image window validation to 20 Hz without dropping pose samples");
                    Check(tracker.Alignment.UseRobustWindow&&tracker.Alignment.MinimumSeconds==.45f,"Rokid uses a bounded robust 0.45 second acquisition window");
                    var anchorPolicy=typeof(JrcWorkshopReference).GetProperty("NativeAnchorsAllowed",BindingFlags.NonPublic|BindingFlags.Instance);
                    Check(!(bool)anchorPolicy.GetValue(tracker),"Rokid cannot start the native anchor poller that crashed on stationPro 3.30.003");
                    tracker.Setup(go.transform,true);Check(tracker.Alignment.ValidationInterval==.05f,"Phone uses the same 20 Hz statistics budget and retains the original pose tolerances");Check(tracker.Alignment.UseRobustWindow&&tracker.Alignment.MinimumSeconds==.45f,"Phone acquisition rejects isolated jitter without repeatedly restarting a strict baseline");
                    Check((bool)anchorPolicy.GetValue(tracker),"ARCore phone retains its native spatial anchor integration");
                    tracker.Alignment.Reset();for(int i=0;i<13;i++)tracker.Alignment.Observe(new Pose(new Vector3(i%2==0?.008f:-.008f,.7f,.4f),Quaternion.Euler(0,i%2==0?1.5f:-1.5f,0)),i*.05f);
                    Check(tracker.Ready,"A stationary phone card with bounded translation and rotation noise acquires within 0.6 seconds");
                    tracker.ResetReference();tracker.Alignment.MinimumSeconds=0;tracker.Alignment.UseRobustWindow=false;
                    var maintenance=(ObserverReferenceMaintenance)typeof(MaintainedImageObserverAlignment).GetProperty("Maintenance",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(tracker);
                    maintenance.KeepSessionReference=true;for(int i=0;i<4;i++)maintenance.Tick(i*.1f,true,true,new Pose(new Vector3(.2f,.8f,.3f),Quaternion.Euler(90,31,0)),false,Pose.identity,Pose.identity);
                    tracker.Request(true);Check(tracker.Ready&&tracker.HasSessionReference&&!tracker.TryGetObservation(out _),"Once localized, the application stops querying images and retains its tracked-session registration");
                    tracker.ResetReference();Check(!tracker.Ready&&!tracker.HasSessionReference,"Tracking recovery clears the one-shot registration so image acquisition can resume");
                    XRDisplayPolicy.RokidOverride=false;tracker.Setup(go.transform);Check(tracker.Alignment.ValidationInterval==0,"Quest retains its existing per-observation validation policy");Check(!tracker.Alignment.UseRobustWindow,"Quest keeps the original strict stability policy");
                }
                finally{XRDisplayPolicy.RokidOverride=prior;UnityEngine.Object.DestroyImmediate(go);}
                VerifyViewerAlignment(Check);
                VerifyRoomAvatars(Check);
                VerifyVirtualWorkstations(Check);
                VerifyPhysicalSpaceFrames(card,Check);
                report.passed=true;
            }
            catch(Exception error){report.failure=error.ToString();throw;}
            finally{File.WriteAllText("/private/tmp/jrc-card-editor-validation.json",JsonUtility.ToJson(report,true));}
        }
        static void VerifyViewerAlignment(Action<bool,string> check)
        {
            var root=new GameObject("Independent SLAM origins fixture");var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();
            try
            {
                catalog.proceduralKeys=new[]{"test-object"};
                var host=root.AddComponent<ExternalObserverAlignment>();host.enabled=false;host.referenceId="card";host.Alignment.MinimumSeconds=0;
                var hostCard=new Pose(new Vector3(2,1,-3),Quaternion.Euler(17,33,9));for(int i=0;i<4;i++)host.Alignment.Observe(hostCard,i*.1f);
                var item=new GameObject("Physical object").AddComponent<ObservableEntity>();item.transform.SetParent(root.transform,false);item.entityId="object";item.visualKey="test-object";item.transform.SetPositionAndRotation(new Vector3(2.4f,.6f,-2.7f),Quaternion.Euler(0,22,0));
                var publisher=root.AddComponent<ObserverPublisher>();publisher.alignment=host;publisher.entities=new[]{item};publisher.orientationReference=item.transform;
                var frame=publisher.Capture();
                var phone=root.AddComponent<ExternalObserverAlignment>();phone.enabled=false;phone.referenceId="card";phone.Alignment.MinimumSeconds=0;
                var between=new Pose(new Vector3(5,-2,1),Quaternion.Euler(5,120,12));
                var phoneCard=new Pose(between.position+between.rotation*hostCard.position,between.rotation*hostCard.rotation);for(int i=0;i<4;i++)phone.Alignment.Observe(phoneCard,i*.1f);
                var viewer=root.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new CardTestVisualFactory();viewer.alignment=phone;viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.Prepare();viewer.World.InterpolationSeconds=0;
                ((Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[frame.sourceId]=frame;
                typeof(ObserverViewer).GetField("primarySource",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(viewer,frame.sourceId);
                var present=typeof(ObserverViewer).GetMethod("Present",BindingFlags.Instance|BindingFlags.NonPublic);
                check(!viewer.followReferenceRotation,"The reusable viewer defaults to physical alignment rather than facing content toward the card");
                present.Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                var observed=viewer.presentationRoot.GetChild(0);var expected=between.position+between.rotation*item.transform.position;
                check(Vector3.Distance(observed.position,expected)<.00001f&&Quaternion.Angle(observed.rotation,between.rotation*item.transform.rotation)<.08f,"Default observer mode physically aligns objects across two different SLAM origins and yaw angles");
                viewer.followReferenceRotation=true;present.Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                check(Quaternion.Angle(observed.rotation,phoneCard.rotation)<.08f,"The explicit card-direction setting aligns the primary content axes to the card");
                viewer.followReferenceRotation=false;present.Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                check(Vector3.Distance(observed.position,expected)<.00001f,"Disabling card direction restores physical placement without moving the native camera origin");
                var copied=ObserverImageTransfer.Restore(ObserverImageTransfer.Delta(frame,new Dictionary<string,string>()),frame);
                check(copied.hasContentOrientation&&Quaternion.Angle(copied.contentRotationInReference,frame.contentRotationInReference)<.08f,"Image delta/restore preserves the content-orientation calibration");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(catalog);}
        }
        static void VerifyRokidImageRecords(Action<bool,string> check)
        {
            var provider=typeof(UnityEngine.XR.OpenXR.Features.RokidImageTrackingSubsystem);
            var record=provider.GetNestedType("NativeImageRecord",BindingFlags.NonPublic);
            var copy=provider.GetMethod("CopyImageChanges",BindingFlags.Static|BindingFlags.NonPublic);
            int bytes=System.Runtime.InteropServices.Marshal.SizeOf(record);
            check(bytes==80,"The Rokid adapter matches the bundled native 80-byte image record, rather than its reported 192-byte context stride");
            var memory=System.Runtime.InteropServices.Marshal.AllocHGlobal(bytes*2);
            try
            {
                var guid=Guid.NewGuid();
                for(int i=0;i<2;i++)
                {
                    var value=Activator.CreateInstance(record);record.GetField("id").SetValue(value,new TrackableId((ulong)i+1,9));record.GetField("source").SetValue(value,guid);
                    record.GetField("pose").SetValue(value,new Pose(new Vector3(.2f+i,.8f,-.3f),Quaternion.Euler(90,31*i,0)));
                    record.GetField("size").SetValue(value,new Vector2(.15f,.09467681f));record.GetField("tracking").SetValue(value,TrackingState.Tracking);
                    System.Runtime.InteropServices.Marshal.StructureToPtr(value,IntPtr.Add(memory,i*bytes),false);
                }
                using(var changes=(TrackableChanges<XRTrackedImage>)copy.Invoke(null,new object[]{memory,2,memory,2,memory,2,192,Allocator.Temp}))
                    for(int i=0;i<2;i++)
                    {
                        check(changes.added[i].trackableId==new TrackableId((ulong)i+1,9)&&changes.updated[i].sourceImageId==guid,"Two native image records keep their own identities without reading beyond the source array");
                        check(Vector3.Distance(changes.added[i].pose.position,new Vector3(.2f+i,.8f,-.3f))<.00001f&&Quaternion.Angle(changes.updated[i].pose.rotation,Quaternion.Euler(90,31*i,0)*Quaternion.Euler(-90,0,0))<.08f,"Image decoding retains the measured position and converts the native XY image basis into AR Foundation XZ axes");
                        check(changes.removed[i]==new TrackableId((ulong)i+1,9),"Removed native image records use the actual native layout");
                    }
                bool rejected=false;try{copy.Invoke(null,new object[]{IntPtr.Zero,0,IntPtr.Zero,0,IntPtr.Zero,0,80,Allocator.Temp});}catch(TargetInvocationException error){rejected=error.InnerException is NotSupportedException;}
                check(rejected,"An unexpected future native ABI is rejected rather than silently decoded with the old workaround");
            }
            finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(memory);}
        }
        static void VerifyRokidImageBasis(XRWorkshopCard card,Action<bool,string> check)
        {
            var provider=typeof(UnityEngine.XR.OpenXR.Features.RokidImageTrackingSubsystem);
            var record=provider.GetNestedType("NativeImageRecord",BindingFlags.NonPublic);
            var root=new GameObject("Real Rokid image basis regression");var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();catalog.proceduralKeys=new[]{"test-object"};
            try
            {
                var sender=root.AddComponent<ExternalObserverAlignment>();sender.enabled=false;sender.referenceId="card";sender.Alignment.MinimumSeconds=0;
                var phone=root.AddComponent<ExternalObserverAlignment>();phone.enabled=false;phone.referenceId="card";phone.Alignment.MinimumSeconds=0;
                var item=new GameObject("Measured horizontal headset scene").AddComponent<ObservableEntity>();item.transform.SetParent(root.transform,false);item.entityId="landscape";item.visualKey="test-object";
                var publisher=root.AddComponent<ObserverPublisher>();publisher.alignment=sender;publisher.publishSourceWorld=true;publisher.entities=new[]{item};
                var viewer=root.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new CardTestVisualFactory();viewer.alignment=phone;viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.Prepare();viewer.World.InterpolationSeconds=0;
                // Native pose actually logged on stationPro, 2026-11-14 19:59:53.
                // Native code already reflects world handedness before this record.
                var observedRotation=new Quaternion(-.034176f,-.061772f,-.010886f,.997446f).normalized;
                var observedPosition=new Vector3(-.071513f,1.563433f,.358018f);
                var receiverFromSender=new Pose(new Vector3(2,-.8f,-1),Quaternion.Euler(0,-53,0));
                var registration=card.ImageReferences()[0];
                void Lock(ExternalObserverAlignment target,Pose pose){target.ResetReference();for(int i=0;i<4;i++)target.Alignment.Observe(pose,i*.1f);}
                foreach(var imageRotation in new[]{observedRotation,Quaternion.Euler(90,0,0),Quaternion.Euler(37,153,11)})
                {
                    var value=Activator.CreateInstance(record);record.GetField("id").SetValue(value,new TrackableId(1,1));record.GetField("source").SetValue(value,Guid.NewGuid());record.GetField("pose").SetValue(value,new Pose(observedPosition,imageRotation));record.GetField("tracking").SetValue(value,TrackingState.Tracking);
                    var nativeImage=(XRTrackedImage)record.GetProperty("Image").GetValue(value);
                    // Native XY plane: +X right, +Y image top, +Z into image.
                    // AR Foundation image: +X right, +Z image top, +Y outward.
                    var standardImage=new Pose(observedPosition,imageRotation*Quaternion.Euler(-90,0,0));
                    Lock(sender,registration.ToReference(nativeImage.pose));Lock(phone,registration.ToReference(ObserverReferenceMaintenance.Compose(receiverFromSender,standardImage)));
                    foreach(var sceneRotation in new[]{new Quaternion(0,.0025594342f,0,.99999672f),Quaternion.Euler(23,37,-9)})
                    {
                        var scene=new Pose(new Vector3(.0016178265f,1.1720028f,1.2058982f),sceneRotation);item.transform.SetPositionAndRotation(scene.position,scene.rotation);
                        var snapshot=JsonUtility.FromJson<ObserverSnapshot>(JsonUtility.ToJson(publisher.Capture()));((Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[snapshot.sourceId]=snapshot;
                        typeof(ObserverViewer).GetMethod("Present",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                        var actual=viewer.World.SourceFrame(publisher.SourceId).GetChild(0);var expected=ObserverReferenceMaintenance.Compose(receiverFromSender,scene);
                        Debug.Log("ROKID_NATIVE_IMAGE_BASIS_ERROR position="+Vector3.Distance(actual.position,expected.position).ToString("R")+" angle="+Quaternion.Angle(actual.rotation,expected.rotation).ToString("R"));
                        check(Vector3.Distance(actual.position,expected.position)<.0001f&&Quaternion.Angle(actual.rotation,expected.rotation)<.08f,"Real native Rokid image basis reconstructs the original scene pose through source-world transport and the ARCore image convention");
                        check(Quaternion.Angle(viewer.World.SourceFrame(publisher.SourceId).rotation,receiverFromSender.rotation)<.08f,"The restored headset world origin retains its original axes instead of inheriting vertical image axes");
                    }
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(catalog);}
        }
        static void VerifyPhysicalSpaceFrames(XRWorkshopCard card,Action<bool,string> check)
        {
            var roomReference=new Pose(new Vector3(.4f,.8f,-1),Quaternion.Euler(90,23,0));
            var playerFrame=new Pose(new Vector3(1,.75f,.6f),Quaternion.Euler(0,72,0));
            var head=new Vector3(1.1f,1.65f,.3f);var left=new Vector3(.8f,1.1f,.5f);var right=new Vector3(1.3f,1.05f,.6f);
            var devices=new[]{new Pose(new Vector3(2,.2f,-3),Quaternion.Euler(0,117,0)),new Pose(new Vector3(-4,-.5f,1),Quaternion.Euler(0,-63,0)),new Pose(new Vector3(1,1,4),Quaternion.Euler(0,33,0))};
            var calibration=card.CalibrationSignature();XRSharedPoseFrame first=null;
            var parent=new GameObject("Unrelated viewer hierarchy").transform;parent.SetPositionAndRotation(new Vector3(3,-2,1),Quaternion.Euler(4,13,2));parent.localScale=Vector3.one*.7f;
            try
            {
                foreach(var device in devices)
                {
                    var localReference=ObserverReferenceMaintenance.Compose(device,roomReference);var localPlayer=ObserverReferenceMaintenance.Compose(device,playerFrame);
                    var shared=XRSharedPoseFrame.Capture("room",XRWorkshopCard.ReferenceId,calibration,localReference,localPlayer);
                    check(shared.Valid(),"Physical frame is valid in an independent tracked origin");
                    if(first!=null)check(Vector3.Distance(first.origin,shared.origin)<.00005f&&Quaternion.Angle(first.rotation,shared.rotation)<.08f,"Changing which device publishes does not change the common physical coordinates");else first=shared;
                    foreach(var receiver in devices)
                    {
                        var root=new GameObject("Measured avatar frame").transform;root.SetParent(parent,false);
                        shared.ApplyTo(root,ObserverReferenceMaintenance.Compose(receiver,roomReference));
                        foreach(var point in new[]{head,left,right})
                        {
                            var captureLocal=Quaternion.Inverse(playerFrame.rotation)*(point-playerFrame.position);var expected=receiver.position+receiver.rotation*point;
                            check(Vector3.Distance(root.TransformPoint(captureLocal),expected)<.00005f,"Head/hand stays at the same real position across sender/viewer origins and an upright card");
                        }
                        UnityEngine.Object.DestroyImmediate(root.gameObject);
                    }
                }
                check(!first.Matches("another-room",XRWorkshopCard.ReferenceId,calibration)&&!first.Matches("room",XRWorkshopCard.ReferenceId,"another-calibration"),"A different room or physical calibration cannot reuse a shared pose frame");
                var clone=UnityEngine.Object.Instantiate(card);clone.preferredQrYaw+=1;check(clone.CalibrationSignature()!=calibration,"Changing physical reference calibration changes its compatibility identity");UnityEngine.Object.DestroyImmediate(clone);
                var invalid=new XRTabletopPose{avatarId="crew",reference=1,space=first};first.origin.x=float.NaN;check(!invalid.Valid(),"Non-finite shared physical coordinates are rejected with the pose");
            }
            finally{UnityEngine.Object.DestroyImmediate(parent.gameObject);}
        }
        static void VerifyVirtualWorkstations(Action<bool,string> check)
        {
            var part=ScriptableObject.CreateInstance<RocketPartDefinition>();part.id="workstation-test-part";
            try
            {
                var wire=JsonUtility.FromJson<HeightLanMessage>(JsonUtility.ToJson(new HeightLanMessage{type="xr-observer-source-v2"}));
                Debug.Log("[JRC Virtual Workstation] serialized_null_restored_nonnull="+(wire.spectatorWorkstation!=null));
                check(!wire.spectatorVirtualWorkstation,"The explicit wire mode distinguishes a registered source even if Unity materializes a null inline workstation object");
                var virtualWire=JsonUtility.FromJson<HeightLanMessage>(JsonUtility.ToJson(new HeightLanMessage{type="xr-observer-source-v2",spectatorVirtualWorkstation=true,spectatorWorkstation=new JrcObserverWorkstation{roomId="room"}}));
                check(virtualWire.spectatorVirtualWorkstation&&virtualWire.spectatorWorkstation?.roomId=="room","Virtual workstation mode and room identity survive the actual Unity message serialization");
                var definitions=new[]{part};
                var playerFrame=JrcObserverContent.WorkstationFrame("player","room-stream",1,new[]{new ObserverEntityState{id="pickup",visualKey=part.id},new ObserverEntityState{id="flight-foreign",visualKey=part.id},new ObserverEntityState{id="ui",visualKey=ObserverUIDocumentSource.VisualKey},new ObserverEntityState{id="avatar",visualKey=JrcObserverContent.AvatarKey},new ObserverEntityState{id="landscape",visualKey=JrcObserverContent.LandscapeKey}},definitions);
                check(playerFrame.entities.Length==1&&playerFrame.entities[0].id=="pickup"&&playerFrame.events.Length==0&&!playerFrame.physicalReference&&playerFrame.referenceId=="virtual-world","Player workstation snapshots exclude UI, avatars, public terrain, authoritative flights and duplicate effects");
                var local=new Vector3(.2f,.15f,-.3f);var localTurn=Quaternion.Euler(15,38,0);
                foreach(float guestScale in new[]{.7f,1f})foreach(float hostScale in new[]{.7f,1.1f})foreach(float tilt in new[]{0f,90f})for(int seat=1;seat<=3;seat++)
                {
                    var guest=new JrcObserverWorkstation{roomId="room",position=new Vector3(4,1,-2),rotation=Quaternion.Euler(0,113,0),scale=Vector3.one*guestScale};
                    var target=new JrcObserverWorkstation{roomId="room",position=new Vector3(seat,.8f,-seat),rotation=Quaternion.Euler(0,seat*90,0),scale=Vector3.one*hostScale};
                    var reference=new Pose(new Vector3(.4f,1.2f,.6f),Quaternion.Euler(tilt,27,0));
                    var raw=new ObserverSnapshot{sourceId="guest",streamId="virtual",referenceId="virtual-world",sourceWorldSpace=true,entities=new[]{new ObserverEntityState{id="pickup",visualKey=part.id,position=guest.position+guest.rotation*(local*guestScale),rotation=guest.rotation*localTurn,scale=Vector3.one*.15f*guestScale,payload=JsonUtility.ToJson(new JrcObservedPart{pickup=true,quantity=3})}},events=new[]{new ObserverVisualEvent{key="BURST",position=guest.position+guest.rotation*(local*guestScale)}}};
                    check(guest.ValidScene(raw,definitions),"An unregistered workstation accepts its own material/assembly scene without an image pose");
                    var placed=guest.Place(raw,target,reference);var expected=target.position+target.rotation*(local*hostScale);
                    check(JrcObserverContent.Valid(placed,definitions,false)&&Vector3.Distance(placed.entities[0].position,expected)<.00001f&&Quaternion.Angle(placed.entities[0].rotation,target.rotation*localTurn)<.08f&&(placed.entities[0].scale-Vector3.one*.15f*hostScale).sqrMagnitude<.000001f,"Virtual workstation mapping preserves seat, model scale and orientation across device workspace sizes");
                    check(Vector3.Distance(placed.events[0].position,expected)<.00001f&&!raw.physicalReference&&raw.referenceId=="virtual-world"&&placed.entities[0]!=raw.entities[0],"Effects use the same seat mapping without modifying the sender's unlocalized scene");
                    var between=new Pose(new Vector3(-2,.2f,3),Quaternion.Euler(0,71,0));var phoneReference=ObserverReferenceMaintenance.Compose(between,reference);
                    var phonePoint=phoneReference.position+phoneReference.rotation*(placed.worldOriginPosition+placed.worldOriginRotation*placed.entities[0].position);
                    check(Vector3.Distance(phonePoint,between.position+between.rotation*expected)<.00001f,"A horizontal or upright registration card restores the host-world seat offset instead of attaching virtual materials to the image");
                    raw.entities[0].id="flight-forged";check(!guest.ValidScene(raw,definitions),"Unregistered guests cannot publish authoritative flight entities");raw.entities[0].id="pickup";
                    raw.entities[0].visualKey=JrcObserverContent.LandscapeKey;check(!guest.ValidScene(raw,definitions),"Unregistered guests cannot overwrite the shared landscape or publish another player's avatar");
                    guest.scale=new Vector3(1,2,1);check(!guest.Valid(),"Nonuniform workstation scales cannot silently produce a distorted placement");
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(part);}
        }
        static void VerifyRoomAvatars(Action<bool,string> check)
        {
            var root=new GameObject("Four-player observer avatar fixture");var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();
            try
            {
                catalog.proceduralKeys=new[]{JrcObserverContent.AvatarKey};
                var session=root.AddComponent<HeightLanSession>();session.enabled=false;
                var host=root.AddComponent<ObserverHost>();host.enabled=false;host.catalog=catalog;
                typeof(HeightLanSession).GetProperty("SpectatorHost").GetSetMethod(true).Invoke(session,new object[]{host});
                typeof(HeightLanSession).GetProperty("ClientId").GetSetMethod(true).Invoke(session,new object[]{"host"});
                var state=new HeightMatchSnapshot{roomId="physical-room",hostId="host",members=Enumerable.Range(0,4).Select(i=>new HeightMatchMember{id=i==0?"host":"player-"+i,name="Player "+i,seat=i+1,connected=true}).ToList()};
                typeof(HeightLanSession).GetProperty("State").GetSetMethod(true).Invoke(session,new object[]{state});
                var presence=root.AddComponent<XRTabletopPresence>();presence.enabled=false;
                var avatars=(Dictionary<string,XRTabletopAvatar>)presence.Avatars;
                var joints=new Vector3[26];XRAvatarHand.Neutral(true,joints);string packed=XRAvatarHandCodec.Encode(joints,XRAvatarHandCodec.AllJoints);
                for(int i=1;i<4;i++)
                {
                    var avatar=new GameObject("Player "+i).AddComponent<XRTabletopAvatar>();avatar.enabled=false;avatar.transform.SetParent(root.transform,false);avatar.transform.SetPositionAndRotation(new Vector3(i,.7f,-i),Quaternion.Euler(0,i*90,0));avatar.transform.localScale=Vector3.one*(.5f+i*.1f);avatar.SetConnected(true);
                    avatar.Apply(new XRTabletopPose{avatarId="crew",reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,.5f,0),left=new Vector3(-.2f,.2f,.1f),right=new Vector3(.2f,.2f,.1f),leftJoints=packed,rightJoints=packed,leftJointMask=XRAvatarHandCodec.AllJoints,rightJointMask=XRAvatarHandCodec.AllJoints});avatars.Add("player-"+i,avatar);
                }
                var source=root.AddComponent<JrcWorkshopObservation>();source.enabled=false;
                typeof(JrcWorkshopObservation).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(source,session);typeof(JrcWorkshopObservation).GetField("presence",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(source,presence);
                var entities=(List<ObserverEntityState>)typeof(JrcWorkshopObservation).GetField("entities",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(source);
                var capture=typeof(JrcWorkshopObservation).GetMethod("CaptureRemoteAvatars",BindingFlags.Instance|BindingFlags.NonPublic);var reference=new Pose(new Vector3(.2f,.1f,.3f),Quaternion.Euler(0,37,0));
                var tracker=root.AddComponent<JrcWorkshopReference>();tracker.enabled=false;tracker.Setup(root.transform);tracker.Alignment.UseRobustWindow=false;tracker.Alignment.MinimumSeconds=0;for(int i=0;i<4;i++)tracker.Alignment.Observe(reference,i*.1f);
                typeof(JrcWorkshopObservation).GetField("tracker",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(source,tracker);
                typeof(JrcWorkshopObservation).GetProperty("PhysicalRoomId").GetSetMethod(true).Invoke(source,new object[]{state.roomId});
                void Capture(){entities.Clear();capture.Invoke(source,new object[]{reference});}
                Capture();check(entities.Count==3,"All three unlocalized remote guests are captured from the host scene's existing virtual seats");
                check(avatars.Values.All(a=>a.Target.space==null),"Observer capture never adds physical-registration metadata to ordinary gameplay poses");
                var value=JsonUtility.FromJson<JrcObservedAvatar>(entities[0].payload);
                check(value.Valid()&&value.pose.leftJointMask==XRAvatarHandCodec.AllJoints&&value.pose.rightJointMask==XRAvatarHandCodec.AllJoints&&value.pose.leftJoints==packed&&value.pose.rightJoints==packed,"Virtual-seat observation retains identity, head, hands and packed finger joints");
                foreach(var entity in entities)
                {
                    var payload=JsonUtility.FromJson<JrcObservedAvatar>(entity.payload);var displayed=avatars[payload.id].transform;
                    check(Vector3.Distance(reference.position+reference.rotation*entity.position,displayed.position)<.00001f&&Quaternion.Angle(reference.rotation*entity.rotation,displayed.rotation)<.08f&&(entity.scale-displayed.lossyScale).sqrMagnitude<.000001f,"Observed remote avatar matches its rendered host scene position, rotation and scale: "+payload.id);
                    check(Vector3.Distance(payload.pose.space.ToWorld(reference).position,displayed.position)<.00001f,"Observer-only metadata describes the rendered scene frame without requiring a guest card scan: "+payload.id);
                }
                // Both coordinate capture modes must carry the same virtual seats.
                entities.Clear();capture.Invoke(source,new object[]{Pose.identity});
                var worldEntities=entities.ToArray();
                var worldFrame=new ObserverSnapshot{sourceId="host",streamId="world",referenceId=XRWorkshopCard.ReferenceId,physicalReference=true,sourceWorldSpace=true,worldOriginPosition=Quaternion.Inverse(reference.rotation)*(-reference.position),worldOriginRotation=Quaternion.Inverse(reference.rotation),entities=worldEntities};
                check(JrcObserverContent.Valid(worldFrame,Array.Empty<RocketPartDefinition>(),true),"The host's source-world snapshot accepts all unlocalized virtual-seat avatars");
                var viewer=root.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new CardTestVisualFactory();viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.requireSourceWorld=true;
                var phone=root.AddComponent<ExternalObserverAlignment>();phone.enabled=false;phone.referenceId=tracker.referenceId;phone.Alignment.MinimumSeconds=0;
                var between=new Pose(new Vector3(-3,.2f,2),Quaternion.Euler(0,-71,0));var phoneReference=ObserverReferenceMaintenance.Compose(between,reference);
                for(int i=0;i<4;i++)phone.Alignment.Observe(phoneReference,i*.1f);
                viewer.alignment=phone;viewer.Prepare();viewer.World.InterpolationSeconds=0;
                var decoded=JsonUtility.FromJson<ObserverSnapshot>(JsonUtility.ToJson(worldFrame));
                ((Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[decoded.sourceId]=decoded;typeof(ObserverViewer).GetField("primarySource",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(viewer,decoded.sourceId);
                typeof(ObserverViewer).GetMethod("Present",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                check(viewer.World.Count==3,"The phone viewer restores all three remote seats from the host's serialized scene snapshot");
                var restored=viewer.World.SourceFrame("host");
                foreach(var entity in decoded.entities)
                {
                    var payload=JsonUtility.FromJson<JrcObservedAvatar>(entity.payload);var observed=restored.Find(entity.id);var displayed=avatars[payload.id].transform;
                    check(observed&&Vector3.Distance(observed.position,between.position+between.rotation*displayed.position)<.00001f&&Quaternion.Angle(observed.rotation,between.rotation*displayed.rotation)<.08f,"Phone registration preserves each remote seat instead of placing it on the card: "+payload.id);
                    foreach(var joint in new[]{payload.pose.head,payload.pose.left,payload.pose.right})
                        check(Vector3.Distance(observed.TransformPoint(joint),between.position+between.rotation*displayed.TransformPoint(joint))<.00001f,"Head and hand points keep the host scene's orientation and scale: "+payload.id);
                }
                Capture();
                var upstream=new ObserverSnapshot{sourceId=value.id,streamId="one",referenceId=XRWorkshopCard.ReferenceId,physicalReference=true,entities=new[]{new ObserverEntityState{id="avatar",visualKey=JrcObserverContent.AvatarKey,position=value.pose.space.origin,rotation=value.pose.space.rotation,scale=value.pose.space.scale,payload=JsonUtility.ToJson(value)}}};
                check(JrcObserverContent.Valid(upstream,Array.Empty<RocketPartDefinition>(),false)&&host.SubmitSource(upstream),"A localized guest's independently authenticated source remains valid");
                Capture();check(entities.Count==2&&!entities.Any(e=>JsonUtility.FromJson<JrcObservedAvatar>(e.payload).id==value.id),"A full guest source replaces its virtual-seat fallback instead of showing two avatars");
                host.sourceTimeout=-1;Capture();check(entities.Count==3,"A stalled independent source falls back to the still-present remote virtual seat");host.sourceTimeout=1.5f;host.RemoveSource(value.id);
                avatars[value.id].Target.space=new XRSharedPoseFrame{roomId="stale-room",referenceId=tracker.referenceId,calibrationId="stale-calibration",origin=Vector3.one};Capture();
                check(entities.Count==3&&JsonUtility.FromJson<JrcObservedAvatar>(entities.First(e=>JsonUtility.FromJson<JrcObservedAvatar>(e.payload).id==value.id).payload).pose.space.roomId==state.roomId,"Stale optional gameplay metadata cannot hide or relocate a rendered virtual seat");
                check(avatars[value.id].Target.space.roomId=="stale-room","Replacing observer metadata does not mutate the gameplay pose or its previous metadata");avatars[value.id].Target.space=null;
                state.members[3].connected=false;Capture();check(entities.Count==2,"Disconnected members are removed from the observed room");
                avatars["player-2"].ClearPose();Capture();check(entities.Count==1,"An avatar with no current tracked pose is excluded without hiding other seats");
                upstream.entities[0].payload=JsonUtility.ToJson(new JrcObservedAvatar{id="someone-else",name="Spoof",seat=2,pose=value.pose});
                check(!JrcObserverContent.Valid(upstream,Array.Empty<RocketPartDefinition>(),false),"Untrusted guest frames cannot impersonate another player");
                value.pose.space.calibrationId="another-calibration";upstream.entities[0].payload=JsonUtility.ToJson(value);
                check(!JrcObserverContent.Valid(upstream,Array.Empty<RocketPartDefinition>(),false),"An independent source with incompatible physical calibration is still rejected");
                tracker.ResetReference();Capture();check(entities.Count==0,"The host still needs a valid observer registration to publish physically aligned scene content");
            }
            finally{if(root.GetComponent<XRTabletopPresence>() is XRTabletopPresence presence)((Dictionary<string,XRTabletopAvatar>)presence.Avatars).Clear();UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(catalog);}
        }
        sealed class CardTestVisualFactory:IObserverVisualFactory
        {
            public bool Knows(string key)=>key=="test-object"||key==JrcObserverContent.AvatarKey;
            public ObserverVisualInstance Create(ObserverEntityState state,Transform parent){var root=new GameObject(state.id).transform;root.SetParent(parent,false);return new ObserverVisualInstance{Root=root};}
        }
        static void VerifySelection(XRWorkshopCard card,ObserverImageReference[] references,Action<bool,string> check)
        {
            XRImageTrackingSubsystemDescriptor.Register(new XRImageTrackingSubsystemDescriptor.Cinfo{id="jrc-card-validation",providerType=typeof(CardTestImageSubsystem.TestProvider),subsystemTypeOverride=typeof(CardTestImageSubsystem)});
            var descriptors=new List<XRImageTrackingSubsystemDescriptor>();SubsystemManager.GetSubsystemDescriptors(descriptors);
            var subsystem=descriptors.First(d=>d.id=="jrc-card-validation").Create();subsystem.imageLibrary=new CardTestImageSubsystem.TestLibrary(card.images);subsystem.Start();
            var root=new GameObject("Image selection fixture");root.AddComponent<Unity.XR.CoreUtils.XROrigin>();
            try
            {
                var manager=root.AddComponent<ARTrackedImageManager>();
                var lifecycle=typeof(ARTrackedImageManager).BaseType.BaseType;
                lifecycle.GetProperty("subsystem").GetSetMethod(true).Invoke(manager,new object[]{subsystem});
                var trackables=(Dictionary<TrackableId,ARTrackedImage>)typeof(ARTrackedImageManager).BaseType.GetField("m_Trackables",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(manager);
                ARTrackedImage Add(string name,ulong id,TrackingState state)
                {
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);var tracked=go.AddComponent<ARTrackedImage>();
                    var image=card.images.First(i=>i.name==name);var data=new XRTrackedImage(new TrackableId(id,1),image.guid,Pose.identity,image.size,state,IntPtr.Zero);
                    typeof(ARTrackedImage).BaseType.GetMethod("SetSessionRelativeData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(tracked,new object[]{data});
                    typeof(ARTrackedImage).GetProperty("referenceImage").GetSetMethod(true).Invoke(tracked,new object[]{image});trackables.Add(data.trackableId,tracked);return tracked;
                }
                Add(XRWorkshopCard.ReferenceId,1,TrackingState.Tracking);var preferred=Add(XRWorkshopCard.PreferredImageName,2,TrackingState.Tracking);
                var adapter=root.AddComponent<TrackedImageObserverAlignment>();adapter.enabled=false;adapter.imageManager=manager;adapter.references=references;
                check(adapter.TryGetObservation(out var pose)&&adapter.SelectedImageName==XRWorkshopCard.PreferredImageName,"The real AR Foundation adapter chooses the new card even when the old card was enumerated first");
                check(Vector3.Distance(pose.position,references[0].ToReference(Pose.identity).position)<.00001f,"The selected image receives its calibrated reference offset");
                var data=new XRTrackedImage(preferred.trackableId,preferred.referenceImage.guid,Pose.identity,preferred.size,TrackingState.Limited,IntPtr.Zero);
                typeof(ARTrackedImage).BaseType.GetMethod("SetSessionRelativeData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(preferred,new object[]{data});
                check(adapter.TryGetObservation(out _)&&adapter.SelectedImageName==XRWorkshopCard.ReferenceId,"Limited tracking on the new card falls back to the fully tracked legacy card");
                trackables.Remove(new TrackableId(1,1));check(!adapter.TryGetObservation(out _),"Limited tracking alone cannot establish alignment");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);subsystem.Destroy();}
        }
    }
    public sealed class CardTestImageSubsystem:XRImageTrackingSubsystem
    {
        public sealed class TestProvider:Provider
        {
            public override void Start(){}public override void Stop(){}public override void Destroy(){}
            public override RuntimeReferenceImageLibrary imageLibrary{set{}}
            public override RuntimeReferenceImageLibrary CreateRuntimeLibrary(XRReferenceImageLibrary library)=>new TestLibrary(library);
            public override TrackableChanges<XRTrackedImage> GetChanges(XRTrackedImage image,Allocator allocator)=>new TrackableChanges<XRTrackedImage>(0,0,0,allocator);
        }
        public sealed class TestLibrary:RuntimeReferenceImageLibrary
        {
            readonly XRReferenceImageLibrary images;
            public TestLibrary(XRReferenceImageLibrary library){images=library;}
            public override int count=>images.count;
            protected override XRReferenceImage GetReferenceImageAt(int index)=>images[index];
        }
    }
}
#endif
