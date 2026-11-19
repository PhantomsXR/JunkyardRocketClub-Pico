using System;
using System.Linq;
using UnityEngine;
using XRObserver;
namespace JunkyardRocketClub
{
    [Serializable]public sealed class JrcObservedPart
    {
        public string parentDefinitionId;public float liquid,mountHeight,mountRadius,jetRate;public int quantity=1;public bool pickup,reinforced;
        public bool Valid(RocketPartDefinition[] parts)=>quantity>=1&&quantity<=10&&float.IsFinite(liquid)&&liquid>=0&&liquid<=1&&float.IsFinite(jetRate)&&jetRate>=0&&jetRate<=200&&float.IsFinite(mountHeight)&&Mathf.Abs(mountHeight)<5&&float.IsFinite(mountRadius)&&Mathf.Abs(mountRadius)<2&&(string.IsNullOrEmpty(parentDefinitionId)||parts.Any(p=>p.id==parentDefinitionId));
    }
    [Serializable]public sealed class JrcObservedLandscape{public int[] seats=Array.Empty<int>();public string theme;}
    // A scene capture frame, not a claim that this device scanned the room card.
    [Serializable]public sealed class JrcObserverWorkstation
    {
        public string roomId;public Vector3 position,scale=Vector3.one;public Quaternion rotation=Quaternion.identity;
        public bool Valid()=>ObserverProtocol.Identifier(roomId)&&ObserverProtocol.Pose(position,rotation,scale)&&position.sqrMagnitude<400&&scale.x>.0001f&&scale.x<10&&Mathf.Abs(scale.y/scale.x-1)<.001f&&Mathf.Abs(scale.z/scale.x-1)<.001f;
        public bool ValidScene(ObserverSnapshot frame,RocketPartDefinition[] parts)=>Valid()&&frame?.Valid()==true&&!frame.physicalReference&&frame.sourceWorldSpace&&frame.referenceId=="virtual-world"&&frame.entities.Length<=96&&frame.entities.All(e=>e.position.sqrMagnitude<400&&parts.Any(p=>p.id==e.visualKey)&&JsonUtility.FromJson<JrcObservedPart>(e.payload)?.Valid(parts)==true&&!e.id.StartsWith("flight-",StringComparison.Ordinal))&&frame.events.All(e=>e.position.sqrMagnitude<400&&(e.key=="TELEPORT"||e.key=="BURST"||e.key=="WATER_CONTACT"||e.key=="GROUND_CONTACT"));
        public ObserverSnapshot Place(ObserverSnapshot frame,JrcObserverWorkstation seat,Pose hostReference)
        {
            if(!Valid()||seat?.Valid()!=true||roomId!=seat.roomId)throw new ArgumentException("Invalid virtual workstation placement");
            var turn=seat.rotation*Quaternion.Inverse(rotation);float ratio=seat.scale.x/scale.x;
            Vector3 Point(Vector3 value)=>seat.position+turn*(value-position)*ratio;
            var inverse=Quaternion.Inverse(hostReference.rotation);
            return new ObserverSnapshot
            {
                sourceId=frame.sourceId,streamId=frame.streamId,sequence=frame.sequence,hasCaptureTime=frame.hasCaptureTime,captureTime=frame.captureTime,referenceId=XRWorkshopCard.ReferenceId,physicalReference=true,
                sourceWorldSpace=true,sourceReferenceRotation=hostReference.rotation,worldOriginPosition=inverse*(-hostReference.position),worldOriginRotation=inverse,
                hasContentOrientation=frame.hasContentOrientation,contentRotationInReference=inverse*turn*frame.contentRotationInReference,
                entities=frame.entities.Select(e=>new ObserverEntityState{id=e.id,visualKey=e.visualKey,variant=e.variant,payload=e.payload,visible=e.visible,position=Point(e.position),rotation=turn*e.rotation,scale=e.scale*ratio,image=e.image}).ToArray(),
                events=frame.events.Select(e=>new ObserverVisualEvent{sequence=e.sequence,key=e.key,payload=e.payload,position=Point(e.position),rotation=turn*e.rotation}).ToArray()
            };
        }
    }
    [Serializable]public sealed class JrcObservedAvatar
    {
        public string id,name;public int seat;public bool speaking;public XRTabletopPose pose;
        public bool Valid()=>ObserverProtocol.Identifier(id)&&name!=null&&name.Length<=64&&!name.Any(char.IsControl)&&seat>=1&&seat<=4&&pose!=null&&pose.Valid()&&pose.space!=null;
    }
    public static class JrcObserverContent
    {
        public const string LandscapeKey="jrc-landscape",AvatarKey="jrc-avatar",Revision="jrc-package-observer-4-source-world-origin-1";
        public static ObserverVisualCatalog CreateCatalog(RocketPartDefinition[] parts,JunkyardRocketClub.Verification.HeightVerificationWorld world)
        {
            var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();catalog.applicationId="club.junkyardrocket.workshop";catalog.contentRevision=ObserverProtocol.Hash(Revision+"/"+Multiplayer.HeightLanSession.CompatibilitySignature(world));catalog.proceduralKeys=parts.Select(p=>p.id).Concat(new[]{LandscapeKey,AvatarKey,ObserverUIDocumentSource.VisualKey,ObserverLineFrame.VisualKey}).ToArray();catalog.Validate();return catalog;
        }
        public static ObserverSnapshot WorkstationFrame(string source,string stream,int sequence,ObserverEntityState[] visuals,RocketPartDefinition[] parts)=>new ObserverSnapshot
        {
            sourceId=source,streamId=stream,sequence=sequence,hasCaptureTime=true,captureTime=Time.realtimeSinceStartupAsDouble,referenceId="virtual-world",sourceWorldSpace=true,
            entities=visuals.Where(e=>!e.id.StartsWith("flight-",StringComparison.Ordinal)&&parts.Any(p=>p.id==e.visualKey)).ToArray()
        };
        public static bool Valid(ObserverSnapshot frame,RocketPartDefinition[] parts,bool allowLandscape)
        {
            if(frame==null||!frame.Valid()||frame.referenceId!=XRWorkshopCard.ReferenceId||!frame.physicalReference||frame.entities.Length>194)return false;
            foreach(var entity in frame.entities)
            {
                if(entity.position.sqrMagnitude>=400||entity.scale.x<=.0001f||entity.scale.y<=.0001f||entity.scale.z<=.0001f||entity.scale.x>=10||entity.scale.y>=10||entity.scale.z>=10)return false;
                if(entity.visualKey==LandscapeKey)
                {if(!allowLandscape)return false;var landscape=JsonUtility.FromJson<JrcObservedLandscape>(entity.payload);if(landscape?.seats==null||landscape.seats.Length>4||landscape.seats.Any(s=>s<1||s>4)||landscape.seats.Distinct().Count()!=landscape.seats.Length)return false;}
                else if(entity.visualKey==AvatarKey)
                {
                    var avatar=JsonUtility.FromJson<JrcObservedAvatar>(entity.payload);if(avatar?.Valid()!=true||!allowLandscape&&avatar.id!=frame.sourceId)return false;
                    var point=frame.sourceWorldSpace?frame.worldOriginPosition+frame.worldOriginRotation*entity.position:entity.position;
                    var rotation=frame.sourceWorldSpace?frame.worldOriginRotation*entity.rotation:entity.rotation;
                    var space=avatar.pose.space;if(space.referenceId!=frame.referenceId||space.calibrationId!=XRWorkshopCard.CurrentCalibrationSignature()||Vector3.Distance(point,space.origin)>.001f||Quaternion.Angle(rotation,space.rotation)>.1f||(entity.scale-space.scale).sqrMagnitude>.000001f)return false;
                }
                else if(entity.visualKey==ObserverUIDocumentSource.VisualKey){if(entity.image!=null&&!entity.image.Empty&&!entity.image.Valid())return false;}
                else if(entity.visualKey==ObserverLineFrame.VisualKey){if(JsonUtility.FromJson<ObserverLineFrame>(entity.payload)?.Valid()!=true)return false;}
                else if(!parts.Any(p=>p.id==entity.visualKey)||string.IsNullOrEmpty(entity.payload)||JsonUtility.FromJson<JrcObservedPart>(entity.payload)?.Valid(parts)!=true)return false;
            }
            return frame.events.All(e=>(e.key=="APOGEE"||e.key=="BURST"||e.key=="TELEPORT"||e.key=="WATER_CONTACT"||e.key=="GROUND_CONTACT")&&e.position.sqrMagnitude<400);
        }
    }
}
