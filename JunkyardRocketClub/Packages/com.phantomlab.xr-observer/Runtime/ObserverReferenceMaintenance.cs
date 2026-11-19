using UnityEngine;
namespace XRObserver
{
    // Deterministic tracking policy; native providers own anchors and observations.
    // Rigid anchor/map corrections apply immediately. Only image residual noise
    // is filtered, in anchor-local coordinates rather than frozen world axes.
    public sealed class ObserverReferenceMaintenance
    {
        public readonly StableObserverReference Reference;
        readonly StableObserverReference correction=new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.25f,MaximumGap=.25f};
        public bool HasAnchor{get;private set;}
        public bool KeepSessionReference;
        public bool HasSessionReference{get;private set;}
        Pose referenceInSession;
        public Pose ReferenceInAnchor{get;private set;}=Pose.identity;
        Pose target=Pose.identity;bool hasTarget;float lastImage=-100,last=-100;
        public float ImageGraceSeconds=.35f,CorrectionSeconds=.16f;
        public ObserverReferenceMaintenance(StableObserverReference reference){Reference=reference;}
        public void Reset(){Reference.Reset();correction.Reset();HasAnchor=HasSessionReference=false;hasTarget=false;lastImage=last=-100;ReferenceInAnchor=Pose.identity;}
        public bool BindAnchor(Pose pose)
        {
            if(!Reference.Ready||!Valid(pose))return false;
            ReferenceInAnchor=Relative(pose,Reference.Pose);target=ReferenceInAnchor;HasAnchor=true;hasTarget=false;correction.Reset();return true;
        }
        public void FollowAnchor(Pose pose,Pose? sessionFrame=null)
        {
            if(!Reference.Ready||!HasAnchor||!Valid(pose))return;
            Reference.ApplyTrackedPose(Compose(pose,ReferenceInAnchor));
            if(KeepSessionReference&&sessionFrame.HasValue&&Valid(sessionFrame.Value)){referenceInSession=Relative(sessionFrame.Value,Reference.Pose);HasSessionReference=true;}
        }
        public void FollowSession(Pose session)
        {if(Reference.Ready&&HasSessionReference&&Valid(session)&&!HasAnchor)Reference.ApplyTrackedPose(Compose(session,referenceInSession));}
        public bool Tick(float now,bool sessionTracked,bool imageTracked,Pose image,bool anchorTracked,Pose anchor,Pose? sessionFrame=null)
        {
            if(!sessionTracked||!ObserverProtocol.Finite(now)){Reset();return false;}
            bool sessionValid=KeepSessionReference&&sessionFrame.HasValue&&Valid(sessionFrame.Value);
            if(KeepSessionReference&&!sessionValid){Reset();return false;}
            if(HasAnchor&&(!anchorTracked||!Valid(anchor)))
            {
                if(sessionValid&&HasSessionReference){HasAnchor=false;hasTarget=false;correction.Reset();}
                else Reset();
            }
            float delta=last<0?0:Mathf.Clamp(now-last,0,.1f);last=now;
            imageTracked&=Valid(image);anchorTracked&=Valid(anchor);
            if(imageTracked)lastImage=now;
            if(!Reference.Ready)
            {
                if(imageTracked)Reference.Observe(image,now);
                if(Reference.Ready&&sessionValid){referenceInSession=Relative(sessionFrame.Value,Reference.Pose);HasSessionReference=true;}
                return Reference.Ready;
            }
            if(sessionValid&&HasSessionReference)
            {
                // The image establishes the common physical frame. Once locked,
                // tracked space holds it; reacquiring or moving the image cannot
                // reposition the shared world while world tracking remains valid.
                if(HasAnchor)FollowAnchor(anchor,sessionFrame);
                else FollowSession(sessionFrame.Value);
                correction.Reset();hasTarget=false;return true;
            }
            if(!HasAnchor&&!imageTracked&&now-lastImage>ImageGraceSeconds){Reset();return false;}
            if(imageTracked)
            {
                var residual=HasAnchor?Relative(anchor,image):image;
                var current=HasAnchor?ReferenceInAnchor:Reference.Pose;
                correction.PositionTolerance=Reference.PositionTolerance;correction.AngleTolerance=Reference.AngleTolerance;
                // A large discrepancy requires a complete stable window again;
                // a single planar flip or false positive cannot move the scene.
                correction.MinimumSeconds=Vector3.Distance(residual.position,current.position)>.15f||Quaternion.Angle(residual.rotation,current.rotation)>15?Reference.MinimumSeconds:.25f;
                if(correction.Observe(residual,now)){target=correction.Pose;hasTarget=true;correction.Reset();}
            }
            else correction.Reset();
            if(hasTarget)
            {
                float t=CorrectionSeconds<=0?1:1-Mathf.Exp(-delta/CorrectionSeconds);
                var current=HasAnchor?ReferenceInAnchor:Reference.Pose;
                var filtered=new Pose(Vector3.Lerp(current.position,target.position,t),Quaternion.Slerp(current.rotation,target.rotation,t));
                if(HasAnchor)ReferenceInAnchor=filtered;else Reference.ApplyTrackedPose(filtered);
            }
            if(HasAnchor)FollowAnchor(anchor);
            return Reference.Ready;
        }
        public bool NeedsAnchorRefresh=>HasAnchor&&(ReferenceInAnchor.position.sqrMagnitude>.0025f||Quaternion.Angle(ReferenceInAnchor.rotation,Quaternion.identity)>5);
        public static Pose Compose(Pose a,Pose b)=>new Pose(a.position+a.rotation*b.position,a.rotation*b.rotation);
        public static Pose Relative(Pose a,Pose b)=>new Pose(Quaternion.Inverse(a.rotation)*(b.position-a.position),Quaternion.Inverse(a.rotation)*b.rotation);
        static bool Valid(Pose pose)=>ObserverProtocol.Pose(pose.position,pose.rotation,Vector3.one);
    }
}
