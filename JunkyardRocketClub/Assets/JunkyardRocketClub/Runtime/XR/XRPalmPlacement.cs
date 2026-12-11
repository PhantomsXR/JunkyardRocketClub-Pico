using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Samples.Hands;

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

    public readonly struct XRPalmPlacementPair
    {
        public readonly XRPalmPlacementSample Left,Right;
        public Vector3 Centre=>(Left.position+Right.position)*.5f;
        public XRPalmPlacementPair(XRPalmPlacementSample left,XRPalmPlacementSample right){Left=left;Right=right;}
        public static bool TryRead(XRPalmPlacementSource source,out XRPalmPlacementPair pair)
        {
            pair=default;
            if(!source.TryRead(Handedness.Left,out var left)||!source.TryRead(Handedness.Right,out var right))return false;
            pair=new XRPalmPlacementPair(left,right);return true;
        }
    }
    // Joint positions are relative to the XR Origin's Camera Offset, not scene world space.
    public sealed class XRTrackedPalmPlacementSource:XRPalmPlacementSource
    {
        static readonly XRHandJointID[] Bases={XRHandJointID.IndexProximal,XRHandJointID.MiddleProximal,XRHandJointID.RingProximal,XRHandJointID.LittleProximal};
        static readonly XRHandJointID[] Tips={XRHandJointID.IndexTip,XRHandJointID.MiddleTip,XRHandJointID.RingTip,XRHandJointID.LittleTip};
        readonly WorkshopRig rig;readonly List<XRHandSubsystem> systems=new List<XRHandSubsystem>();
        readonly XRPalmPoseFilter leftFilter=new(),rightFilter=new();
        public XRTrackedPalmPlacementSource(WorkshopRig owner){rig=owner;}
        public bool Focused
        {
            get
            {
                bool focused=rig.NativePresentation&&rig.NativePresentation.TrackingSource.Read().focused;
                if(!focused&&XRDisplayPolicy.PicoDevice){leftFilter.Reset();rightFilter.Reset();}
                return focused;
            }
        }
        public bool TryRead(Handedness side,out XRPalmPlacementSample sample)
        {
            sample=default;if(!Focused)return false;
            var filter=side==Handedness.Left?leftFilter:rightFilter;
            if(XRDisplayPolicy.PicoDevice&&!rig.NativePresentation.TrackingSource.Read().Tracked(side==Handedness.Left,true))
            {
                filter.Reset();
                return false;
            }
            SubsystemManager.GetSubsystems(systems);
            foreach(var system in systems)
            {
                if(!system.running)continue;
                var hand=side==Handedness.Left?system.leftHand:system.rightHand;
                if(TrySample(hand,out sample))
                {
                    if(XRDisplayPolicy.PicoDevice)filter.Apply(ref sample,Time.unscaledTime);
                    var space=rig.NativeOrigin.CameraFloorOffsetObject.transform;
                    sample.position=space.TransformPoint(sample.position);
                    sample.normal=space.TransformDirection(sample.normal);
                    sample.head=rig.view.transform.position;
                    return true;
                }
                if(XRDisplayPolicy.PicoDevice)break;
            }
            if(XRDisplayPolicy.PicoDevice)filter.Reset();
            return false;
        }
        static bool TrySample(XRHand hand,out XRPalmPlacementSample sample)
        {
            sample=default;
            if(!hand.isTracked||!Position(hand,XRHandJointID.Palm,out var palm)||!Position(hand,XRHandJointID.Wrist,out var wrist)||
                !Position(hand,XRHandJointID.IndexProximal,out var index)||!Position(hand,XRHandJointID.MiddleProximal,out var middle)||
                !Position(hand,XRHandJointID.LittleProximal,out var little))return false;
            var normal=Vector3.Cross(index-little,middle-wrist);
            if(hand.handedness==Handedness.Left)normal=-normal;
            if(normal.sqrMagnitude<.0000001f)return false;
            int extended=0;var forward=(middle-wrist).normalized;
            for(int i=0;i<Bases.Length;i++)
                if(Position(hand,Bases[i],out var a)&&Position(hand,Tips[i],out var b)&&
                    Vector3.Distance(b,palm)>Vector3.Distance(a,palm)+.025f&&Vector3.Dot((b-a).normalized,forward)>.45f)extended++;
            sample=new XRPalmPlacementSample{hand=hand.handedness,position=palm,normal=normal.normalized,open=extended>=3};
            return true;
        }
        static bool Position(XRHand hand,XRHandJointID id,out Vector3 value)
        {value=default;if(!hand.GetJoint(id).TryGetPose(out var pose))return false;value=pose.position;return float.IsFinite(value.sqrMagnitude);}
    }

    // Per-hand placement filtering uses the same adaptive filter as the XRI sample.
    // A missing pose is never substituted with cached joints.
    internal sealed class XRPalmPoseFilter
    {
        readonly OneEuroFilterVector3 position=new(Vector3.zero,8,15);
        readonly OneEuroFilterVector3 normal=new(Vector3.up,8,10);
        float lastTime=float.NegativeInfinity;

        public void Reset()=>lastTime=float.NegativeInfinity;
        public void Apply(ref XRPalmPlacementSample sample,float time)
        {
            float elapsed=time-lastTime;
            if(elapsed>.10f||!sample.open)
            {
                position.Initialize(sample.position);
                normal.Initialize(sample.normal);
            }
            else
            {
                sample.position=position.Filter(sample.position,elapsed);
                sample.normal=normal.Filter(sample.normal,elapsed).normalized;
            }
            lastTime=time;
        }
    }
    // Both hands must remain stable, even when their midpoint does not move.
    public sealed class XRPalmPlacementHold
    {
        public const float Duration=3f,Radius=.025f;
        public float Elapsed {get;private set;}
        public bool Confirmed {get;private set;}
        public bool Active=>count>0;
        public Vector3 Centre=>(LeftCentre+RightCentre)*.5f;
        public Vector3 LeftCentre {get;private set;}
        public Vector3 RightCentre {get;private set;}
        Vector3 leftStart,rightStart;int count;
        static bool Eligible(XRPalmPlacementSample sample)
            =>sample.open&&float.IsFinite(sample.position.sqrMagnitude)&&float.IsFinite(sample.normal.sqrMagnitude)&&sample.normal.sqrMagnitude>.5f&&Vector3.Dot(sample.normal.normalized,Vector3.up)>=Mathf.Cos(15*Mathf.Deg2Rad)&&sample.head.y-sample.position.y>=.15f&&sample.head.y-sample.position.y<=1.15f;
        public static bool Eligible(XRPalmPlacementPair pair)
        {
            if(pair.Left.hand!=Handedness.Left||pair.Right.hand!=Handedness.Right||!Eligible(pair.Left)||!Eligible(pair.Right))return false;
            var separation=pair.Right.position-pair.Left.position;
            return Mathf.Abs(separation.y)<=.05f&&separation.x*separation.x+separation.z*separation.z>=.12f*.12f;
        }
        public void Reset(){if(Confirmed)return;Elapsed=0;count=0;}
        public bool Advance(bool focused,bool tracked,XRPalmPlacementPair pair,float seconds)
        {
            if(Confirmed)return true;
            if(!focused||!tracked||!Eligible(pair)||!float.IsFinite(seconds)||seconds<0||seconds>.15f){Reset();return false;}
            if(!Active||Vector3.Distance(leftStart,pair.Left.position)>Radius||Vector3.Distance(rightStart,pair.Right.position)>Radius)
            {Reset();LeftCentre=leftStart=pair.Left.position;RightCentre=rightStart=pair.Right.position;count=1;return false;}
            count++;LeftCentre+=(pair.Left.position-LeftCentre)/count;RightCentre+=(pair.Right.position-RightCentre)/count;
            Elapsed=Mathf.Min(Duration,Elapsed+seconds);
            Confirmed=Elapsed>=Duration-.00001f;return Confirmed;
        }
    }
}
