using System;
using UnityEngine;
using XRObserver;
namespace JunkyardRocketClub
{
    // Sender's capture frame expressed in one room's physical reference, in metres.
    // The existing head/hand/joint payload remains local to this capture frame.
    [Serializable]
    public sealed class XRSharedPoseFrame
    {
        public string roomId,referenceId,calibrationId;
        public Vector3 origin;
        public Vector3 scale=Vector3.one;
        public Quaternion rotation=Quaternion.identity;
        public bool Valid()=>ObserverProtocol.Identifier(roomId)&&ObserverProtocol.Identifier(referenceId)&&ObserverProtocol.Identifier(calibrationId)&&ObserverProtocol.Pose(origin,rotation,scale)&&origin.sqrMagnitude<400&&scale.x>.0001f&&scale.y>.0001f&&scale.z>.0001f&&scale.x<10&&scale.y<10&&scale.z<10;
        public bool Matches(string room,string reference,string calibration)=>Valid()&&roomId==room&&referenceId==reference&&calibrationId==calibration;
        public Pose ToWorld(Pose sharedInLocal)=>new Pose(sharedInLocal.position+sharedInLocal.rotation*origin,sharedInLocal.rotation*rotation);
        public void ApplyTo(Transform target,Pose sharedInLocal)
        {
            var pose=ToWorld(sharedInLocal);target.SetPositionAndRotation(pose.position,pose.rotation);
            var parent=target.parent?target.parent.lossyScale:Vector3.one;
            target.localScale=new Vector3(scale.x/parent.x,scale.y/parent.y,scale.z/parent.z);
        }
        public static XRSharedPoseFrame Capture(string room,string reference,string calibration,Pose sharedInLocal,Pose captureInLocal,Vector3? captureScale=null)
        {
            var local=ObserverReferenceMaintenance.Relative(sharedInLocal,captureInLocal);
            return new XRSharedPoseFrame{roomId=room,referenceId=reference,calibrationId=calibration,origin=local.position,rotation=local.rotation,scale=captureScale??Vector3.one};
        }
    }
}
