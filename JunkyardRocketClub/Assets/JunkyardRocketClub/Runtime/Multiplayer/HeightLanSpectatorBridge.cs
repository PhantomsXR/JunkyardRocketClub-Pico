using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using XRObserver;
using XRObserver.Security;
namespace JunkyardRocketClub.Multiplayer
{
    // Shared tabletop placement is gameplay state; it is not an observer wire frame.
    [Serializable]public sealed class SharedTabletopAnchor
    {
        public string roomId,referenceId,calibrationId;
        public string playerId;public Vector3 position,scale=Vector3.one;public Quaternion rotation=Quaternion.identity;
        public bool Valid()=>ObserverProtocol.Identifier(roomId)&&ObserverProtocol.Identifier(referenceId)&&ObserverProtocol.Identifier(calibrationId)&&ObserverProtocol.Pose(position,rotation,scale)&&position.sqrMagnitude<400&&scale.x>.0001f&&scale.y>.0001f&&scale.z>.0001f&&scale.x<10&&scale.y<10&&scale.z<10;
        public bool Matches(string room,string reference,string calibration)=>Valid()&&roomId==room&&referenceId==reference&&calibrationId==calibration;
    }
    public sealed partial class HeightLanSession
    {
        string spatialCalibration;
        string SpatialCalibration=>spatialCalibration??(spatialCalibration=XRWorkshopCard.CurrentCalibrationSignature());
        public ObserverHost SpectatorHost{get;private set;}public ObserverPublisher SpectatorPublisher{get;private set;}
        public int SpectatorViewerCount=>IsHost&&SpectatorHost?SpectatorHost.ViewerCount:spectatorViewers;
        public string SpectatorInvite=>SpectatorHost?SpectatorHost.Invite:null;
        public SharedTabletopAnchor SharedTabletopAnchor{get;private set;}
        int spectatorViewers;double anchorAt;ObserverVisualCatalog spectatorCatalog;
        // The host application supplies its existing seat transforms; a guest
        // cannot choose its destination seat or the observer registration frame.
        public Func<int,JrcObserverWorkstation> SpectatorSeatFrame;
        async Task StartSpectatorHosting(string name,string password)
        {
            spectatorCatalog=JrcObserverContent.CreateCatalog(catalog,world);SpectatorPublisher=gameObject.AddComponent<ObserverPublisher>();SpectatorPublisher.publishSourceWorld=true;SpectatorPublisher.SetSourceId(ownerId);
            SpectatorHost=gameObject.AddComponent<ObserverHost>();SpectatorHost.catalog=spectatorCatalog;SpectatorHost.publisher=SpectatorPublisher;SpectatorHost.certificates=gameObject.AddComponent<BouncyCastleObserverCertificateProvider>();SpectatorHost.sessionName=name;
            SpectatorHost.ReferenceIdentity = XRWorkshopCard.CurrentObserverReference();
            await SpectatorHost.StartHosting(password);
        }
        void TickSpectatorBridge()
        {
            if(!SpectatorHost)return;SpectatorHost.Suspended=suspended;
            if(room.State.phase==HeightMatchPhase.Closed){SpectatorHost.StopHosting();return;}
            // Authoritative membership, not a phone's claimed identity, controls upstreams.
            foreach(var id in spectatorSources.Keys.ToArray())if(!room.State.members.Any(m=>m.id==id&&m.connected)){SpectatorHost.RemoveSource(id);spectatorSources.Remove(id);}
        }
        readonly System.Collections.Generic.Dictionary<string,double> spectatorSources=new();
        public bool HasSpectatorAvatar(string id)=>SpectatorHost&&SpectatorHost.TryGetSource(id,out var source)&&source.physicalReference&&source.referenceId==XRWorkshopCard.ReferenceId&&source.entities.Any(e=>e.visualKey==JrcObserverContent.AvatarKey&&e.visible);
        public async Task<bool> SendSpectatorContribution(ObserverSnapshot frame,JrcObserverWorkstation workstation=null)
        {
            if(!Connected||IsHost||SpectatorViewerCount==0||connection==null)return false;
            if(workstation!=null?workstation.roomId!=State?.roomId||!workstation.ValidScene(frame,catalog):!JrcObserverContent.Valid(frame,catalog,false))return false;
            // Image baselines are committed by the sender only after this write.
            // Do not swallow a failed/null connection as a successful send.
            string json=Json(new HeightLanMessage{type="xr-observer-source-v2",spectatorSource=frame,spectatorWorkstation=workstation,spectatorVirtualWorkstation=workstation!=null});
            if(System.Text.Encoding.UTF8.GetByteCount(json)>ObserverProtocol.MaxPacketBytes)return false;
            await connection.Send(json);return true;
        }
        void AcceptSpectatorContribution(Peer peer,ObserverSnapshot frame,JrcObserverWorkstation workstation)
        {
            var member=room.State.members.FirstOrDefault(m=>m.id==peer.id&&m.connected);
            if(peer.id==ownerId||!SpectatorHost||frame?.sourceId!=peer.id||member==null)throw new InvalidDataException("Invalid visual contribution identity");
            if(workstation!=null)
            {
                if(workstation.roomId!=room.State.roomId||!workstation.ValidScene(frame,catalog))throw new InvalidDataException("Invalid virtual workstation contribution");
                if(!SpectatorPublisher||!SpectatorPublisher.HasPhysicalReference)return;
                var seat=SpectatorSeatFrame?.Invoke(member.seat);if(seat?.Valid()!=true)return;
                frame=workstation.Place(frame,seat,SpectatorPublisher.alignment.Alignment.Pose);
                // The host's current scale/bounds can make a transient animation
                // frame unrepresentable. Skip that frame, not the player's session.
                if(!JrcObserverContent.Valid(frame,catalog,false))return;
            }
            if(!JrcObserverContent.Valid(frame,catalog,false)||frame.entities.Any(e=>e.id.StartsWith("flight-",StringComparison.Ordinal)))throw new InvalidDataException("Invalid visual contribution");
            // The gameplay handshake already matched the card fingerprint. Older
            // gameplay clients do not include that value in their observer DTO.
            if (frame.ReferenceIdentity.IsCalibrated && frame.calibrationId != SpatialCalibration)
                throw new InvalidDataException("Invalid spectator reference calibration");
            frame.calibrationId = SpatialCalibration;
            if(frame.entities.Any(e=>e.visualKey==JrcObserverContent.AvatarKey&&JsonUtility.FromJson<JrcObservedAvatar>(e.payload).pose.space.roomId!=room.State.roomId))throw new InvalidDataException("Invalid physical room");
            double now=clock.Elapsed.TotalSeconds;if(spectatorSources.TryGetValue(peer.id,out double at)&&now-at<.08&&frame.entities.All(e=>string.IsNullOrEmpty(e.image?.png)))return;
            frame.sourceId=peer.id;if(SpectatorHost.SubmitSource(frame))spectatorSources[peer.id]=now;
        }
        public async Task SendSharedTabletopAnchor(SharedTabletopAnchor anchor)
        {if(Connected&&ClientId==State?.hostId&&anchor?.Matches(State.roomId,XRWorkshopCard.ReferenceId,SpatialCalibration)==true)await SafeSend(new HeightLanMessage{type="xr-shared-tabletop-v2",tabletopAnchor=anchor});}
        void AcceptSharedTabletopAnchor(Peer peer,SharedTabletopAnchor anchor)
        {
            if(peer.id!=ownerId||anchor?.Matches(room.State.roomId,XRWorkshopCard.ReferenceId,SpatialCalibration)!=true)throw new InvalidDataException("Invalid shared tabletop authority");
            double now=clock.Elapsed.TotalSeconds;if(now-anchorAt<.25)return;anchorAt=now;anchor.playerId=peer.id;SharedTabletopAnchor=anchor;publishAt=0;
        }
        void DisposeSpectatorBridge()
        {if(SpectatorHost)SpectatorHost.StopHosting();if(SpectatorPublisher)SpectatorPublisher.sceneSource=null;spectatorSources.Clear();SpectatorSeatFrame=null;SharedTabletopAnchor=null;if(spectatorCatalog)Destroy(spectatorCatalog);}
    }
}
