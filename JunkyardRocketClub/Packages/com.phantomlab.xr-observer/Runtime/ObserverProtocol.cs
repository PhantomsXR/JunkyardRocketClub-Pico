using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace XRObserver
{
    public static class ObserverProtocol
    {
        public const int Version=3,MaxEntities=512,MaxEvents=32,MaxPayload=16384,MaxPacketBytes=2*1024*1024;
        public static string Hash(string text){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text??""))).Replace("-","").ToLowerInvariant();}
        public static bool Identifier(string text,int maximum=96,bool allowSlash=false)=>!string.IsNullOrEmpty(text)&&text.Length<=maximum&&!text.Any(char.IsControl)&&(allowSlash||!text.Contains("/"));
        public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static bool Pose(Vector3 position,Quaternion rotation,Vector3 scale)
        {
            float n=rotation.x*rotation.x+rotation.y*rotation.y+rotation.z*rotation.z+rotation.w*rotation.w;
            return Finite(position.sqrMagnitude)&&position.sqrMagnitude<1e12f&&Finite(n)&&Mathf.Abs(n-1)<.02f&&Finite(scale.sqrMagnitude)&&
                Mathf.Abs(scale.x)>.000001f&&Mathf.Abs(scale.y)>.000001f&&Mathf.Abs(scale.z)>.000001f&&scale.sqrMagnitude<1e8f;
        }
    }
    [Serializable]public sealed class ObserverEntityState
    {
        public string id,visualKey,variant,payload;public bool visible=true;public Vector3 position,scale=Vector3.one;public Quaternion rotation=Quaternion.identity;public ObserverImageFrame image;
        public bool Valid()=>ObserverProtocol.Identifier(id,128,true)&&ObserverProtocol.Identifier(visualKey)&&(variant==null||variant.Length<=256)&&(payload==null||payload.Length<=ObserverProtocol.MaxPayload)&&(image==null||image.Empty||image.Valid())&&ObserverProtocol.Pose(position,rotation,scale);
    }
    [Serializable]public sealed class ObserverVisualEvent
    {
        public int sequence;public string key,payload;public Vector3 position;public Quaternion rotation=Quaternion.identity;
        public bool Valid()=>sequence>=0&&ObserverProtocol.Identifier(key)&&(payload==null||payload.Length<=2048)&&ObserverProtocol.Pose(position,rotation,Vector3.one);
    }
    [Serializable]public sealed class ObserverSnapshot
    {
        public string sourceId,streamId,referenceId;public int sequence;public bool physicalReference;
        public string calibrationId;
        public ObserverReferenceIdentity ReferenceIdentity => new ObserverReferenceIdentity(referenceId, calibrationId);
        // Optional protocol-3 extension. Seconds on the source's monotonic
        // capture clock, never UTC and never compared directly across devices.
        public bool hasCaptureTime;public double captureTime;
        public Quaternion sourceReferenceRotation=Quaternion.identity;
        // Explicit source-world coordinates. This is the source's world origin
        // expressed in the calibrated reference; entity/event poses stay in the
        // source world. The image is only used to register this origin.
        public bool sourceWorldSpace;
        public Vector3 worldOriginPosition;
        public Quaternion worldOriginRotation=Quaternion.identity;
        public bool hasContentOrientation;public Quaternion contentRotationInReference=Quaternion.identity;
        public ObserverEntityState[] entities=Array.Empty<ObserverEntityState>();public ObserverVisualEvent[] events=Array.Empty<ObserverVisualEvent>();
        internal bool SameStream(ObserverSnapshot other) => other != null &&
            sourceId == other.sourceId && streamId == other.streamId &&
            physicalReference == other.physicalReference && sourceWorldSpace == other.sourceWorldSpace &&
            ReferenceIdentity.Matches(other.ReferenceIdentity);
        public bool Valid()=>ObserverProtocol.Identifier(sourceId)&&ObserverProtocol.Identifier(streamId)&&ReferenceIdentity.Valid&&(physicalReference||!ReferenceIdentity.IsCalibrated)&&sequence>=0&&
            (!hasCaptureTime||!double.IsNaN(captureTime)&&!double.IsInfinity(captureTime)&&captureTime>=0)&&
            ObserverProtocol.Pose(Vector3.zero,sourceReferenceRotation,Vector3.one)&&(!sourceWorldSpace||ObserverProtocol.Pose(worldOriginPosition,worldOriginRotation,Vector3.one))&&(!hasContentOrientation||ObserverProtocol.Pose(Vector3.zero,contentRotationInReference,Vector3.one))&&entities!=null&&entities.Length<=ObserverProtocol.MaxEntities&&entities.All(e=>e!=null&&e.Valid())&&entities.Select(e=>e.id).Distinct().Count()==entities.Length&&
            events!=null&&events.Length<=ObserverProtocol.MaxEvents&&events.All(e=>e!=null&&e.Valid())&&events.Select(e=>e.sequence).Distinct().Count()==events.Length;
    }
}
