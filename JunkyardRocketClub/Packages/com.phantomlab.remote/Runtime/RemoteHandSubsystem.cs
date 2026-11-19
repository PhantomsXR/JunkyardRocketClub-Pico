using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.ProviderImplementation;

namespace PhantomLab.Remote
{
    [Preserve]
    public sealed class RemoteHandProvider : XRHandSubsystemProvider
    {
        public RemoteTracking Tracking;
        public override bool canSurfaceCommonPoseData=>true;
        RemoteHand Hand(Handedness side)=>side==Handedness.Left?Tracking?.left:Tracking?.right;
        bool Valid(Handedness side)=>Hand(side) is RemoteHand hand&&hand.tracked&&!hand.controller&&hand.jointMask!=0;
        public override bool TryGetAimPose(Handedness side,out Pose pose){pose=Hand(side)?.aim??Pose.identity;return Valid(side);}
        public override bool TryGetGripPose(Handedness side,out Pose pose){pose=Hand(side)?.grip??Pose.identity;return Valid(side);}
        public override bool TryGetAimActivateValue(Handedness side,out float value){value=Hand(side)?.trigger??0;return Valid(side);}
        public override bool TryGetAimActivatedState(Handedness side,out bool value){value=(Hand(side)?.trigger??0)>.5f;return Valid(side);}
        public override bool TryGetPinchValue(Handedness side,out float value){value=Hand(side)?.trigger??0;return Valid(side);}
        public override bool TryGetPinchTouchedState(Handedness side,out bool value){value=(Hand(side)?.trigger??0)>.5f;return Valid(side);}
        public override bool TryGetGraspValue(Handedness side,out float value){value=Hand(side)?.squeeze??0;return Valid(side);}
        public override bool TryGetGraspFirmState(Handedness side,out bool value){value=(Hand(side)?.squeeze??0)>.5f;return Valid(side);}
        public override bool TryGetPokePose(Handedness side,out Pose pose)
        {var hand=Hand(side);int index=XRHandJointID.IndexTip.ToIndex();pose=Valid(side)?hand.joints[index]:Pose.identity;return Valid(side)&&(hand.jointMask&(1u<<index))!=0;}
        public override bool TryGetPinchPose(Handedness side,out Pose pose)
        {
            var hand=Hand(side);int thumb=XRHandJointID.ThumbTip.ToIndex(),index=XRHandJointID.IndexTip.ToIndex();pose=Pose.identity;
            if(!Valid(side)||(hand.jointMask&(1u<<thumb))==0||(hand.jointMask&(1u<<index))==0)return false;
            pose=new Pose((hand.joints[thumb].position+hand.joints[index].position)*.5f,hand.joints[index].rotation);return true;
        }
        public override void Start(){}
        public override void Stop(){Tracking=null;}
        public override void Destroy(){Tracking=null;}
        public override void GetHandLayout(NativeArray<bool> layout){for(int i=0;i<layout.Length;i++)layout[i]=true;}
        public override XRHandSubsystem.UpdateSuccessFlags TryUpdateHands(XRHandSubsystem.UpdateType type,ref Pose leftRoot,NativeArray<XRHandJoint> leftJoints,ref Pose rightRoot,NativeArray<XRHandJoint> rightJoints)
        {
            var flags=XRHandSubsystem.UpdateSuccessFlags.None;
            bool Fill(RemoteHand hand,Handedness side,ref Pose root,NativeArray<XRHandJoint> joints)
            {
                bool tracked=hand!=null&&hand.tracked&&!hand.controller&&hand.jointMask!=0;
                if(tracked)root=hand.grip;
                for(int i=0;i<joints.Length;i++)
                {
                    bool valid=tracked&&(hand.jointMask&(1u<<i))!=0;
                    var flags=valid?XRHandJointTrackingState.Pose|XRHandJointTrackingState.Radius:XRHandJointTrackingState.None;
                    if(valid&&(hand.jointTrackingMask&(1u<<i))!=0)flags|=XRHandJointTrackingState.HighFidelityPose;
                    joints[i]=XRHandProviderUtility.CreateJoint(side,flags,
                        XRHandJointIDUtility.FromIndex(i),valid?hand.joints[i]:Pose.identity,valid?hand.radii[i]:0);
                }
                return tracked;
            }
            if(Fill(Tracking?.left,Handedness.Left,ref leftRoot,leftJoints))flags|=XRHandSubsystem.UpdateSuccessFlags.LeftHandRootPose|XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints;
            if(Fill(Tracking?.right,Handedness.Right,ref rightRoot,rightJoints))flags|=XRHandSubsystem.UpdateSuccessFlags.RightHandRootPose|XRHandSubsystem.UpdateSuccessFlags.RightHandJoints;
            return flags;
        }
    }
    [Preserve]
    public sealed class RemoteHandSubsystem : XRHandSubsystem
    {
        const string Id="PhantomLab.Remote.Hands";
        public void Submit(RemoteTracking tracking){((RemoteHandProvider)provider).Tracking=tracking;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()=>XRHandSubsystemDescriptor.Register(new XRHandSubsystemDescriptor.Cinfo{id=Id,providerType=typeof(RemoteHandProvider),subsystemTypeOverride=typeof(RemoteHandSubsystem),
            supportsAimPose=true,supportsAimActivateValue=true,supportsGraspValue=true,supportsGripPose=true,supportsPinchPose=true,supportsPinchValue=true,supportsPokePose=true});
        public static RemoteHandSubsystem CreateRemote()
        {
            var descriptors=new List<XRHandSubsystemDescriptor>();SubsystemManager.GetSubsystemDescriptors(descriptors);
            foreach(var descriptor in descriptors)if(descriptor.id==Id)return (RemoteHandSubsystem)descriptor.Create();
            Register();return CreateRemote();
        }
    }
}
