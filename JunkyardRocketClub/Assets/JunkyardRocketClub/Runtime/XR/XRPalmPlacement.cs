using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub
{
    public struct XRPalmPlacementSample
    {
        public Handedness hand;
        public Vector3 position,normal,head;
        public bool open;
    }
    public interface XRPalmPlacementSource
    {
        bool Focused {get;}
        bool TryRead(Handedness hand,out XRPalmPlacementSample sample);
    }
    // Joint positions are relative to the XR Origin's Camera Offset, not scene world space.
    public sealed class XRTrackedPalmPlacementSource:XRPalmPlacementSource
    {
        static readonly XRHandJointID[] Bases={XRHandJointID.IndexProximal,XRHandJointID.MiddleProximal,XRHandJointID.RingProximal,XRHandJointID.LittleProximal};
        static readonly XRHandJointID[] Tips={XRHandJointID.IndexTip,XRHandJointID.MiddleTip,XRHandJointID.RingTip,XRHandJointID.LittleTip};
        readonly WorkshopRig rig;readonly List<XRHandSubsystem> systems=new List<XRHandSubsystem>();
        public XRTrackedPalmPlacementSource(WorkshopRig owner){rig=owner;}
        public bool Focused=>rig.NativePresentation&&rig.NativePresentation.TrackingSource.Read().focused;
        public bool TryRead(Handedness side,out XRPalmPlacementSample sample)
        {
            sample=default;if(!Focused)return false;SubsystemManager.GetSubsystems(systems);
            foreach(var system in systems)if(system.running)
            {
                var hand=side==Handedness.Left?system.leftHand:system.rightHand;
                if(!hand.isTracked||!Position(hand,XRHandJointID.Palm,out var palm)||!Position(hand,XRHandJointID.Wrist,out var wrist)||!Position(hand,XRHandJointID.IndexProximal,out var index)||!Position(hand,XRHandJointID.MiddleProximal,out var middle)||!Position(hand,XRHandJointID.LittleProximal,out var little))continue;
                var normal=Vector3.Cross(index-little,middle-wrist);if(normal.sqrMagnitude<.0000001f)continue;
                int extended=0;var forward=(middle-wrist).normalized;
                for(int i=0;i<4;i++)if(Position(hand,Bases[i],out var a)&&Position(hand,Tips[i],out var b)&&Vector3.Distance(b,palm)>Vector3.Distance(a,palm)+.025f&&Vector3.Dot((b-a).normalized,forward)>.45f)extended++;
                var space=rig.NativeOrigin.CameraFloorOffsetObject.transform;
                sample=new XRPalmPlacementSample{hand=side,position=space.TransformPoint(palm),normal=space.TransformDirection(normal.normalized),head=rig.view.transform.position,open=extended>=3};return true;
            }
            return false;
        }
        static bool Position(XRHand hand,XRHandJointID id,out Vector3 value)
        {value=default;if(!hand.GetJoint(id).TryGetPose(out var pose))return false;value=pose.position;return float.IsFinite(value.sqrMagnitude);}
    }
    // A continuous hold, never accumulated across lost tracking or different hands.
    public sealed class XRPalmPlacementHold
    {
        public const float Duration=3f,Radius=.025f;
        public float Elapsed {get;private set;}
        public bool Confirmed {get;private set;}
        public Handedness Hand {get;private set;}
        public Vector3 Centre {get;private set;}
        Vector3 start;int count;
        public static bool Eligible(XRPalmPlacementSample sample)
            =>sample.hand!=Handedness.Invalid&&sample.open&&float.IsFinite(sample.position.sqrMagnitude)&&float.IsFinite(sample.normal.sqrMagnitude)&&sample.normal.sqrMagnitude>.5f&&Mathf.Abs(Vector3.Dot(sample.normal.normalized,Vector3.up))>=Mathf.Cos(15*Mathf.Deg2Rad)&&sample.head.y-sample.position.y>=.15f&&sample.head.y-sample.position.y<=1.15f;
        public void Reset(){if(Confirmed)return;Elapsed=0;Hand=Handedness.Invalid;count=0;}
        public bool Advance(bool focused,bool tracked,XRPalmPlacementSample sample,float seconds)
        {
            if(Confirmed)return true;
            if(!focused||!tracked||!Eligible(sample)||!float.IsFinite(seconds)||seconds<0||seconds>.15f){Reset();return false;}
            if(Hand==Handedness.Invalid||Hand!=sample.hand||Vector3.Distance(start,sample.position)>Radius)
            {Reset();Hand=sample.hand;start=Centre=sample.position;count=1;return false;}
            Centre+=(sample.position-Centre)/++count;Elapsed=Mathf.Min(Duration,Elapsed+seconds);
            Confirmed=Elapsed>=Duration-.00001f;return Confirmed;
        }
    }
}
