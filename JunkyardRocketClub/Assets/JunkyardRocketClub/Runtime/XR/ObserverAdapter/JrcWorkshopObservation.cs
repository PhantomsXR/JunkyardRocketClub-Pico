using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using XRObserver;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(900)]
    public sealed class JrcWorkshopObservation:ObserverSceneSource
    {
        XRTabletopWorkshop table;JrcWorkshopReference tracker;HeightLanSession connection;ObserverPublisher publisher;XRTabletopPresence presence;ObserverUIDocumentSource uiSource;JrcRemoteWorkstations remote;
        readonly Dictionary<string,string> sentImages=new();
        readonly List<ObserverEntityState> entities=new();float next,nextAnchor;bool sending;int imageRound;string lastFailure;
        public JrcWorkshopReference Tracker=>tracker;
        public bool SharedSpaceEstablished{get;private set;}
        public string PhysicalRoomId{get;private set;}
        public bool ReadyForRoom(HeightLanSession room)=>tracker&&tracker.Ready&&room&&room==connection&&!string.IsNullOrEmpty(PhysicalRoomId)&&PhysicalRoomId==room.State?.roomId;
        Pose lastReference;int lastEpoch,roomSequence;bool lastCapturePhysical;string roomStream=Guid.NewGuid().ToString("N");
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;owner.Effects.Observed+=Effect;var origin=owner.Session.rig.NativeOrigin;
            tracker=origin.GetComponent<JrcWorkshopReference>()??origin.gameObject.AddComponent<JrcWorkshopReference>();tracker.Setup(origin.CameraFloorOffsetObject.transform);
            presence=owner.GetComponent<XRTabletopPresence>();uiSource=gameObject.AddComponent<ObserverUIDocumentSource>();
            remote=gameObject.AddComponent<JrcRemoteWorkstations>();remote.Setup(owner.Session.shop.catalog,owner.Effects,ResolveRoomSeat);
        }
        void LateUpdate()
        {
            var net=table.Session.heightWorkshop.Friends.Network;
            if(net!=connection||PhysicalRoomId!=net?.State?.roomId)
            {
                if(connection&&connection.SpectatorSeatFrame==ResolveVirtualSeat)connection.SpectatorSeatFrame=null;
                if(publisher){publisher.sceneSource=null;if(!connection||!connection.IsHost)Destroy(publisher);}publisher=null;
                connection=net;PhysicalRoomId=net?.State?.roomId;SharedSpaceEstablished=false;tracker.ResetAlignment();sentImages.Clear();roomStream=Guid.NewGuid().ToString("N");roomSequence=0;
            }
            bool active=net&&net.Connected&&net.State?.phase!=HeightMatchPhase.Closed;tracker.Request(active);if(remote)remote.Bind(active?net:null);
            uiSource.Requested=active&&tracker.Ready&&net.SpectatorViewerCount>0;if(!uiSource.Requested)sentImages.Clear();
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            if(!active){SharedSpaceEstablished=false;if(arena)arena.SetSharedCardFrame(default,Vector3.one,false);return;}
            if(!publisher)
            {
                publisher=net.IsHost?net.SpectatorPublisher:gameObject.AddComponent<ObserverPublisher>();if(!publisher)return;
                publisher.SetSourceId(net.ClientId);publisher.publishSourceWorld=true;publisher.RestartStream();publisher.alignment=tracker;publisher.sceneSource=this;publisher.orientationReference=table.Diorama.Root;
            }
            if(net.IsHost)net.SpectatorSeatFrame=ResolveVirtualSeat;
            if(lastEpoch!=tracker.ReferenceEpoch||lastCapturePhysical!=tracker.Ready){publisher.RestartStream();sentImages.Clear();lastEpoch=tracker.ReferenceEpoch;lastCapturePhysical=tracker.Ready;}
            if(!tracker.Ready){PublishWhenDue(net);return;}
            var currentReference=tracker.Alignment.Pose;
            if(SharedSpaceEstablished&&(Vector3.Distance(lastReference.position,currentReference.position)>.00001f||Quaternion.Angle(lastReference.rotation,currentReference.rotation)>.001f))
                table.Relocation.RebasePhysicalReference(lastReference,currentReference);
            lastReference=currentReference;SharedSpaceEstablished=true;
            if(!table.SceneTransition.Running&&net.IsHost&&Time.unscaledTime>=nextAnchor&&table.Diorama.Root.gameObject.activeInHierarchy)
            {
                nextAnchor=Time.unscaledTime+.5f;var stage=table.Diorama.Root;
                _ = net.SendSharedTabletopAnchor(new SharedTabletopAnchor{roomId=net.State.roomId,referenceId=tracker.referenceId,calibrationId=tracker.CalibrationId,position=tracker.Alignment.ToReference(stage.position),rotation=tracker.Alignment.ToReference(stage.rotation),scale=stage.lossyScale});
            }
            var anchor=net.SharedTabletopAnchor;bool common=!table.SceneTransition.Running&&!net.IsHost&&anchor?.Matches(net.State.roomId,tracker.referenceId,tracker.CalibrationId)==true&&net.State.members.Any(m=>m.id==anchor.playerId&&m.connected);
            if(arena)arena.SetSharedCardFrame(common?new Pose(tracker.Alignment.Pose.position+tracker.Alignment.Pose.rotation*anchor.position,tracker.Alignment.Pose.rotation*anchor.rotation):default,common?anchor.scale:Vector3.one,common);
            PublishWhenDue(net);
        }
        void PublishWhenDue(HeightLanSession net)
        {if(sending||Time.unscaledTime<next||((net.IsHost||net.SpectatorViewerCount==0)&&!net.State.members.Any(m=>m.id!=net.ClientId&&m.connected)))return;next=Time.unscaledTime+.1f;_ = Publish(net);}
        JrcObserverWorkstation ResolveVirtualSeat(int seat)
        {
            if(!ReadyForRoom(connection))return null;return ResolveRoomSeat(seat);
        }
        JrcObserverWorkstation ResolveRoomSeat(int seat)
        {
            if(!connection||connection.State==null||!presence)return null;
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();int slot=arena?arena.SlotForSeat(seat):-1;
            if(slot<0||slot>=arena.workstations.Length||!arena.workstations[slot])return null;
            return new JrcObserverWorkstation{roomId=connection.State.roomId,position=arena.workstations[slot].position,rotation=table.Layout.playSpaceAnchor.rotation*arena.SeatRotation(slot),scale=presence.transform.lossyScale};
        }
        JrcObserverWorkstation CaptureLocalWorkstation()=>presence?new JrcObserverWorkstation{roomId=connection.State.roomId,position=table.Layout.assemblyAnchor.position,rotation=table.Layout.playSpaceAnchor.rotation,scale=presence.transform.lossyScale}:null;
        public ObserverSnapshot CaptureWorkstationScene()
        {
            entities.Clear();CaptureOwnParts(Pose.identity);
            return JrcObserverContent.WorkstationFrame(connection.ClientId,roomStream,roomSequence++,entities.ToArray(),table.Session.shop.catalog);
        }
        async Task Publish(HeightLanSession net)
        {
            sending=true;
            try
            {
                var workstation=CaptureLocalWorkstation();
                if(workstation!=null&&net.State.members.Any(m=>m.id!=net.ClientId&&m.connected))await net.SendWorkstationScene(CaptureWorkstationScene(),workstation);
                if(net.IsHost||net.SpectatorViewerCount==0)return;
                var frame=publisher.Capture();if(frame.physicalReference)workstation=null;else if(workstation==null)return;
                var staged=new Dictionary<string,string>(sentImages);int budget=393216;
                var delta=ObserverImageTransfer.Delta(frame,staged,ref budget,imageRound);
                if(await net.SendSpectatorContribution(delta,workstation))
                {sentImages.Clear();foreach(var image in staged)sentImages.Add(image.Key,image.Value);imageRound=imageRound==int.MaxValue?0:imageRound+1;}
                else sentImages.Clear();
                lastFailure=null;
            }
            catch(Exception error){sentImages.Clear();if(lastFailure!=error.Message){lastFailure=error.Message;Debug.LogWarning("Observer publish: "+error.Message);}}
            finally{sending=false;}
        }
        void Effect(string kind,Vector3 position,bool record,string source)
        {if(!publisher||!connection||connection.IsHost&&!tracker.Ready||connection.SpectatorViewerCount==0||source!=null&&!connection.IsHost)return;publisher.Emit(kind,position,Quaternion.identity,record?"record":"normal");}
        public override ObserverEntityState[] CaptureObserverEntities(Pose reference)
        {
            entities.Clear();if(!table||!connection||!connection.Connected||connection.IsHost&&!ReadyForRoom(connection))return entities.ToArray();var s=table.Session;
            CaptureOwnParts(reference);
            if(connection.IsHost)foreach(var flight in table.Flights)for(int i=0;i<flight.ObservationParts.Count;i++)
            {
                var track=flight.Clip.tracks[i];var definition=s.shop.catalog.FirstOrDefault(p=>p.id==track.definitionId);
                if(definition)AddPart(reference,"flight-"+flight.Id+"-"+track.id,definition,flight.ObservationParts[i],track.parentDefinitionId,track.mountHeight,track.mountRadius,reinforced:track.id=="root"&&!string.IsNullOrEmpty(flight.Clip.rootTape),liquid:flight.ObservationLiquid(i),jet:definition.kind==PartKind.Nozzle?flight.JetRate:0);
            }
            if(connection.IsHost)
            {
                var stage=table.Diorama.Root;entities.Add(new ObserverEntityState{id="landscape",visualKey=JrcObserverContent.LandscapeKey,position=Quaternion.Inverse(reference.rotation)*(stage.position-reference.position),rotation=Quaternion.Inverse(reference.rotation)*stage.rotation,scale=stage.lossyScale,visible=stage.gameObject.activeInHierarchy,payload=JsonUtility.ToJson(new JrcObservedLandscape{seats=connection.State.members.Select(m=>m.seat).OrderBy(seat=>seat).ToArray(),theme=connection.State.sceneTheme})});
            }
            var member=connection.State.members.FirstOrDefault(m=>m.id==connection.ClientId);
            if(presence&&member!=null&&ReadyForRoom(connection))
            {
                var pose=presence.Capture();var frame=presence.CaptureReference;
                pose=CapturePhysicalPose(pose,frame);
                AddAvatar(reference,"avatar",member,pose,frame,presence.Voice&&!presence.Voice.Muted&&presence.Voice.LocalSpeaking);
                // Capture remote virtual seats as they appear in this scene.
                // A localized guest's independent source takes priority below.
                if(connection.IsHost)CaptureRemoteAvatars(reference);
            }
            if(!ReadyForRoom(connection))return entities.ToArray();
            var toolkit=table.Workspace?.UI?.Toolkit;
            uiSource.documents=toolkit?toolkit.Surfaces.Where(surface=>surface.Document).Select(surface=>surface.Document).ToArray():Array.Empty<UnityEngine.UIElements.UIDocument>();
            uiSource.canvases=table.Workspace.GetComponentsInChildren<Canvas>(true);
            uiSource.geometryRoots=connection.IsHost?table.Flights.Select(flight=>flight.ApogeeLabel).Where(label=>label&&label.Showing).Select(label=>label.transform).ToArray():Array.Empty<Transform>();
            entities.AddRange(uiSource.CaptureObserverEntities(reference));
            var lines=(toolkit?toolkit.GetComponentsInChildren<LineRenderer>():Array.Empty<LineRenderer>()).Concat(uiSource.geometryRoots.SelectMany(root=>root.GetComponentsInChildren<LineRenderer>()));
            foreach(var line in lines.Where(l=>l.enabled&&l.positionCount>=2&&l.positionCount<=64).Distinct().Take(32))
            {
                var points=new Vector3[line.positionCount];line.GetPositions(points);for(int i=0;i<points.Length;i++)points[i]=Quaternion.Inverse(reference.rotation)*((line.useWorldSpace?points[i]:line.transform.TransformPoint(points[i]))-reference.position);
                float width=line.widthCurve.Evaluate(0)*line.widthMultiplier;var tint=line.sharedMaterial&&line.sharedMaterial.HasProperty("_BaseColor")?line.sharedMaterial.GetColor("_BaseColor"):Color.white;var value=new ObserverLineFrame{points=points,width=width,color=line.startColor*tint};
                if(value.Valid())entities.Add(new ObserverEntityState{id="ui-line-"+line.GetEntityId(),visualKey=ObserverLineFrame.VisualKey,payload=JsonUtility.ToJson(value)});
            }
            return entities.ToArray();
        }
        void AddPart(Pose reference,string id,RocketPartDefinition definition,Transform visual,string parent=null,float mount=0,float radius=0,bool pickup=false,int quantity=1,bool reinforced=false,float liquid=0,float jet=0)
        {
            if(!visual||!visual.gameObject.activeInHierarchy||entities.Count>=96)return;
            var state=new JrcObservedPart{parentDefinitionId=parent,mountHeight=mount,mountRadius=radius,pickup=pickup,quantity=quantity,reinforced=reinforced,liquid=Mathf.Clamp01(liquid),jetRate=jet};
            entities.Add(new ObserverEntityState{id=id,visualKey=definition.id,position=Quaternion.Inverse(reference.rotation)*(visual.position-reference.position),rotation=Quaternion.Inverse(reference.rotation)*visual.rotation,scale=visual.lossyScale,payload=JsonUtility.ToJson(state),variant=definition.id+"/"+parent+"/"+mount.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"/"+radius.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"/"+pickup+"/"+quantity+"/"+reinforced});
        }
        void CaptureOwnParts(Pose reference)
        {
            var s=table.Session;
            if(table.Assembly.DisplayRoot.gameObject.activeInHierarchy)
                foreach(var part in s.parts.Where(p=>p&&p.attached))if(table.Assembly.TryGetObservationVisual(part,out var visual))
                {var parent=s.bottle?XRPartGeometry.ParentBottle(part,s):null;AddPart(reference,"assembly-"+part.GetEntityId(),part.definition,visual,parent?.id,XRPartGeometry.MountHeight(part,s),part.definition.kind==PartKind.Fin&&parent?(s.heightWorkshop.Build.OwnsPart(part)?WorkshopPolishedArt.BottleRadius(parent)+.004f:.067f):0,reinforced:part==s.bottle&&s.reinforced,liquid:s.LiquidFractionFor(part));}
            foreach(var token in table.Spatial.Materials.Tokens)if(token)AddPart(reference,"pickup-"+token.GetEntityId(),token.Definition,token.transform,pickup:true,quantity:Mathf.Clamp(token.AssemblyQuantity,1,10));
        }
        XRTabletopPose CapturePhysicalPose(XRTabletopPose gameplay,Transform frame)
        {
            if(gameplay==null||gameplay.reference!=1||!frame||!ReadyForRoom(connection))return null;
            return gameplay.WithSpatialFrame(XRSharedPoseFrame.Capture(connection.State.roomId,tracker.referenceId,tracker.CalibrationId,
                tracker.Alignment.Pose,new Pose(frame.position,frame.rotation),frame.lossyScale));
        }
        void AddAvatar(Pose reference,string id,HeightMatchMember person,XRTabletopPose pose,Transform frame,bool speaking)
        {
            if(pose?.Valid()!=true||!frame||pose.space?.Matches(connection.State.roomId,tracker.referenceId,tracker.CalibrationId)!=true)return;
            entities.Add(new ObserverEntityState{id=id,visualKey=JrcObserverContent.AvatarKey,position=Quaternion.Inverse(reference.rotation)*(frame.position-reference.position),rotation=Quaternion.Inverse(reference.rotation)*frame.rotation,scale=frame.lossyScale,variant=pose.avatarId,payload=JsonUtility.ToJson(new JrcObservedAvatar{id=person.id,name=person.name,seat=person.seat,pose=pose,speaking=speaking})});
        }
        void CaptureRemoteAvatars(Pose reference)
        {
            if(!ReadyForRoom(connection))return;
            foreach(var remote in connection.State.members.Where(m=>m.id!=connection.ClientId&&m.connected&&!connection.HasSpectatorAvatar(m.id)))
                if(presence.Avatars.TryGetValue(remote.id,out var avatar)&&avatar&&avatar.Fresh)
                {
                    // The ordinary gameplay pose is workstation-local and does
                    // not require image registration. Its rendered transform is
                    // authoritative for this host scene's virtual remote seat.
                    // Attach observer metadata to a copy, never to gameplay data.
                    var pose=CapturePhysicalPose(avatar.Target,avatar.transform);
                    AddAvatar(reference,"avatar-"+remote.id,remote,pose,avatar.transform,presence.Voice&&presence.Voice.IsSpeaking(remote.id));
                }
        }
        void OnDestroy(){if(connection&&connection.SpectatorSeatFrame==ResolveVirtualSeat)connection.SpectatorSeatFrame=null;if(table&&table.Effects)table.Effects.Observed-=Effect;if(publisher)publisher.sceneSource=null;if(tracker)tracker.Request(false);}
    }
}
