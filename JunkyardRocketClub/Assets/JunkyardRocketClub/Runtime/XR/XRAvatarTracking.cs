using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub
{
    // Wrist-local millimetres: 156 bytes per hand, independent of table/room placement.
    public static class XRAvatarHandCodec
    {
        public const int JointCount=26,ByteCount=JointCount*6,AllJoints=(1<<JointCount)-1;
        public static string Encode(Vector3[] joints,int mask)
        {
            if(joints==null||joints.Length!=JointCount||(mask&~AllJoints)!=0)return null;
            var bytes=new byte[ByteCount];
            for(int i=0;i<JointCount;i++)if((mask&(1<<i))!=0&&(!float.IsFinite(joints[i].sqrMagnitude)||joints[i].sqrMagnitude>.35f*.35f))return null;
            for(int i=0;i<JointCount;i++)for(int axis=0;axis<3;axis++)
            {
                float value=(mask&(1<<i))!=0?joints[i][axis]:0;
                if(!float.IsFinite(value)||Mathf.Abs(value)>.35f)return null;
                short n=(short)Mathf.RoundToInt(value*1000);int at=i*6+axis*2;bytes[at]=(byte)n;bytes[at+1]=(byte)(n>>8);
            }
            return Convert.ToBase64String(bytes);
        }
        public static bool Decode(string packed,int mask,Vector3[] joints=null)
        {
            if((mask&~AllJoints)!=0||mask<0)return false;
            if(string.IsNullOrEmpty(packed))return mask==0;
            if(packed.Length!=208||joints!=null&&joints.Length!=JointCount)return false;
            Span<byte> bytes=stackalloc byte[ByteCount];
            if(!Convert.TryFromBase64String(packed,bytes,out int count)||count!=ByteCount)return false;
            for(int i=0;i<JointCount;i++)
            {
                Vector3 point=default;
                for(int axis=0;axis<3;axis++){int at=i*6+axis*2;point[axis]=(short)(bytes[at]|bytes[at+1]<<8)*.001f;}
                if(point.sqrMagnitude>.35f*.35f)return false;
                if(joints!=null)joints[i]=point;
            }
            return true;
        }
    }
    public interface IXRAvatarPoseSource {XRTabletopPose Read(Transform reference,int sequence);}
    public sealed class XRNativeAvatarPoseSource:IXRAvatarPoseSource
    {
        readonly WorkshopRig rig;readonly List<XRHandSubsystem> systems=new();
        readonly Vector3[] joints=new Vector3[XRAvatarHandCodec.JointCount];
        public XRNativeAvatarPoseSource(WorkshopRig value){rig=value;}
        static bool HeadTracked()
        {
            var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return head.isValid&&head.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&tracked;
        }
        public XRTabletopPose Read(Transform reference,int sequence)
        {
            var result=new XRTabletopPose{sequence=sequence,reference=1};
            if(!rig||!rig.NativeOrigin||!rig.NativePresentation||!reference)return result;
            var state=rig.NativePresentation.TrackingSource.Read();if(!state.focused)return result;
            Quaternion inverse=Quaternion.Inverse(reference.rotation);
            void World(Transform value,out Vector3 position,out Quaternion rotation)
            {position=reference.InverseTransformPoint(value.position);rotation=inverse*value.rotation;}
            if(rig.view&&(rig.Simulated||HeadTracked())){result.headTracked=true;World(rig.view.transform,out result.head,out result.headRotation);}
            SubsystemManager.GetSubsystems(systems);var space=rig.NativeOrigin.CameraFloorOffsetObject.transform;
            void Hand(bool left,out bool tracked,out Vector3 position,out Quaternion rotation,out bool controller,out string packed,out int mask)
            {
                tracked=false;position=Vector3.zero;rotation=Quaternion.identity;controller=false;packed=null;mask=0;
                if(state.Tracked(left,true))foreach(var system in systems)if(system.running)
                {
                    var hand=left?system.leftHand:system.rightHand;
                    if(!hand.isTracked||!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist))continue;
                    position=reference.InverseTransformPoint(space.TransformPoint(wrist.position));rotation=inverse*space.rotation*wrist.rotation;
                    var wristInverse=Quaternion.Inverse(wrist.rotation);
                    for(int i=0;i<joints.Length;i++)
                    {
                        joints[i]=Vector3.zero;
                        if(!hand.GetJoint(XRHandJointIDUtility.FromIndex(i)).TryGetPose(out var joint))continue;
                        var point=wristInverse*(joint.position-wrist.position);
                        if(!float.IsFinite(point.sqrMagnitude)||point.sqrMagnitude>.35f*.35f)continue;
                        joints[i]=point;mask|=1<<i;
                    }
                    packed=XRAvatarHandCodec.Encode(joints,mask);tracked=true;return;
                }
                var source=left?rig.NativeLeft:rig.NativeRight;
                if(source&&source.gameObject.activeInHierarchy&&state.Tracked(left,false))
                {tracked=controller=true;World(source,out position,out rotation);}
            }
            Hand(true,out result.leftTracked,out result.left,out result.leftRotation,out result.leftController,out result.leftJoints,out result.leftJointMask);
            Hand(false,out result.rightTracked,out result.right,out result.rightRotation,out result.rightController,out result.rightJoints,out result.rightJointMask);
            return result;
        }
    }
}
