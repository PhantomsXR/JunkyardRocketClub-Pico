using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace JunkyardRocketClub
{
    // Preserve the prefab's native pinch action and add whole-hand closure to the
    // same XRI select stream. Switching gestures must never drop the held part.
    public sealed class XRHandGrabSelect:MonoBehaviour,IXRInputButtonReader
    {
        readonly List<XRHandSubsystem> subsystems=new();
        static readonly XRHandJointID[] roots={XRHandJointID.IndexProximal,XRHandJointID.MiddleProximal,XRHandJointID.RingProximal,XRHandJointID.LittleProximal};
        static readonly XRHandJointID[] tips={XRHandJointID.IndexTip,XRHandJointID.MiddleTip,XRHandJointID.RingTip,XRHandJointID.LittleTip};
        WorkshopRig rig;bool left,closed,pressed,started,completed;float value;int frame=-1;
        XRInputButtonReader input;IXRInputButtonReader previous;
        // The Editor fixture supplies joint-derived strength without replacing
        // native casting, selection, tracking policy, or the raw pinch reader.
        public Func<float> GripStrengthSource {get;set;}
        public void Setup(WorkshopRig owner,bool isLeft){rig=owner;left=isLeft;Install();}
        void OnEnable(){if(rig)Install();}
        void Install()
        {
            var reader=GetComponent<NearFarInteractor>().selectInput;
            if(ReferenceEquals(reader.bypass,this))return;
            input=reader;previous=input.bypass;input.bypass=this;frame=-1;pressed=closed=false;
        }
        void OnDisable()
        {if(input!=null&&ReferenceEquals(input.bypass,this))input.bypass=previous;frame=-1;pressed=closed=false;}
        public static float FingerCurl(Vector3 wrist,Vector3 proximal,Vector3 tip)
        {
            var axis=proximal-wrist;var finger=tip-proximal;
            if(axis.sqrMagnitude<.000001f||finger.sqrMagnitude<.000001f)return 0;
            return Mathf.InverseLerp(.7f,-.1f,Vector3.Dot(axis.normalized,finger.normalized));
        }
        float ReadGrip()
        {
            if(GripStrengthSource!=null)return Mathf.Clamp01(GripStrengthSource());
            SubsystemManager.GetSubsystems(subsystems);
            foreach(var subsystem in subsystems)
            {
                if(!subsystem.running)continue;var hand=left?subsystem.leftHand:subsystem.rightHand;
                if(!hand.isTracked||!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist))continue;
                float index=0,sum=0;
                for(int i=0;i<4;i++)
                {
                    // Missing joints release the grip rather than guessing a fist.
                    if(!hand.GetJoint(roots[i]).TryGetPose(out var root)||!hand.GetJoint(tips[i]).TryGetPose(out var tip))return 0;
                    float curl=FingerCurl(wrist.position,root.position,tip.position);if(i==0)index=curl;sum+=curl;
                }
                // An extended index while the other fingers curl is UI pointing.
                return Mathf.Min(index,sum/4);
            }
            return 0;
        }
        void Sample()
        {
            if(frame==Time.frameCount)return;frame=Time.frameCount;
            bool before=pressed;bool tracked=rig&&rig.IsInteractorTracked(transform);
            float grip=tracked?ReadGrip():0;closed=tracked&&grip>=(closed?.45f:.72f);
            // XRInputButtonReader's bypass scope makes these calls read its raw
            // configured action, so no action asset or controller binding changes.
            bool pinch=previous?.ReadIsPerformed()??input.ReadIsPerformed();
            float raw=previous?.ReadValue()??input.ReadValue();
            pressed=tracked&&(pinch||closed);value=pressed?Mathf.Max(raw,closed?grip:0):0;
            started=pressed&&!before;completed=!pressed&&before;
        }
        public bool ReadIsPerformed(){Sample();return pressed;}
        public bool ReadWasPerformedThisFrame(){Sample();return started;}
        public bool ReadWasCompletedThisFrame(){Sample();return completed;}
        public float ReadValue(){Sample();return value;}
        public bool TryReadValue(out float result){Sample();result=value;return pressed;}
    }
}
