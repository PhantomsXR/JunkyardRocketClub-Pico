using System;
using System.Collections.Generic;
using UnityEngine;
namespace XRObserver
{
    // Provider-neutral metric reference. It never moves a tracking origin or app UI.
    public sealed class StableObserverReference
    {
        public bool Ready{get;private set;}public Pose Pose{get;private set;}
        public string AcquisitionStatus{get;private set;}="Idle";
        public int WindowSamples{get;private set;}public float WindowSeconds{get;private set;}
        public int GapResets{get;private set;}
        public int ValidationPasses{get;private set;}
        // Zero preserves the per-sample evaluation contract. An opt-in interval
        // limits expensive window statistics without dropping pose samples.
        public float ValidationInterval;
        float nextValidation=float.NegativeInfinity;
        public float MinimumSeconds=.75f,MaximumGap=.5f,PositionTolerance=.012f,AngleTolerance=2;
        public bool HorizontalOnly;Pose baseline;float since,last=-100;int samples;
        // Opt-in for noisy image providers. The original strict path remains the
        // default for existing package consumers and phone/Quest tracking.
        public bool UseRobustWindow;
        readonly List<TimedPose> window=new List<TimedPose>(64);
        readonly float[] x=new float[64],y=new float[64],z=new float[64];
        struct TimedPose{public Pose pose;public float time;}
        public void Reset(){Ready=false;samples=0;last=-100;window.Clear();AcquisitionStatus="Idle";WindowSamples=0;WindowSeconds=0;GapResets=0;ValidationPasses=0;nextValidation=float.NegativeInfinity;}
        bool Waiting(string reason){AcquisitionStatus=reason;return false;}
        public bool Observe(Pose candidate,float now)
        {
            if(Ready)return true;
            if(!ObserverProtocol.Finite(now)||!ObserverProtocol.Pose(candidate.position,candidate.rotation,Vector3.one))return Waiting("InvalidPose");
            if(HorizontalOnly&&Vector3.Dot(candidate.rotation*Vector3.up,Vector3.up)<.96f)return Waiting("Orientation");
            if(UseRobustWindow)return ObserveWindow(candidate,now);
            if(samples==0||now<last||now-last>MaximumGap||Vector3.Distance(candidate.position,baseline.position)>PositionTolerance||Quaternion.Angle(candidate.rotation,baseline.rotation)>AngleTolerance)
            {baseline=candidate;since=now;samples=0;}
            last=now;samples++;Pose=candidate;WindowSamples=samples;WindowSeconds=now-since;if(samples>=4&&now-since>=MinimumSeconds){Ready=true;Pose=baseline;}AcquisitionStatus=Ready?"Ready":"Duration";return Ready;
        }
        bool ObserveWindow(Pose candidate,float now)
        {
            if(now<last||now-last>MaximumGap){if(last>=0)GapResets++;window.Clear();nextValidation=float.NegativeInfinity;}
            if(window.Count>0&&now==last)return Waiting("DuplicateTime");
            last=now;
            while(window.Count>0&&now-window[0].time>MinimumSeconds+MaximumGap)window.RemoveAt(0);
            if(window.Count==64)window.RemoveAt(0);
            window.Add(new TimedPose{pose=candidate,time=now});Pose=candidate;
            int count=window.Count;
            WindowSamples=count;WindowSeconds=now-window[0].time;
            if(count<6)return Waiting("Samples");
            if(WindowSeconds<MinimumSeconds)return Waiting("Duration");
            if(now<nextValidation)return false;
            nextValidation=now+Mathf.Max(0,ValidationInterval);ValidationPasses++;
            for(int i=0;i<count;i++){var p=window[i].pose.position;x[i]=p.x;y[i]=p.y;z[i]=p.z;}
            Array.Sort(x,0,count);Array.Sort(y,0,count);Array.Sort(z,0,count);
            var center=new Vector3(Median(x,count),Median(y,count),Median(z,count));
            Vector3 nearbyPosition=Vector3.zero;int nearbyCount=0;
            foreach(var sample in window)if(Vector3.Distance(sample.pose.position,center)<=PositionTolerance*2){nearbyPosition+=sample.pose.position;nearbyCount++;}
            if(nearbyCount==0)return Waiting("PositionOutliers");center=nearbyPosition/nearbyCount;
            // Quaternion medoid avoids averaging opposite/ambiguous planar poses.
            var axes=candidate.rotation;float best=float.MaxValue;
            for(int i=0;i<count;i++)
            {
                float cost=0;for(int j=0;j<count;j++)cost+=Quaternion.Angle(window[i].pose.rotation,window[j].pose.rotation);
                if(cost<best){best=cost;axes=window[i].pose.rotation;}
            }
            // Centre the medoid's nearby cluster before testing tolerance. A
            // medoid is one real sample and otherwise biases symmetric jitter
            // toward one edge (e.g. -2.5/+2.5 degrees around a stationary card).
            Vector4 nearby=Vector4.zero;
            foreach(var sample in window)
            {
                var q=sample.pose.rotation;if(Quaternion.Angle(q,axes)>AngleTolerance*2)continue;
                float sign=Quaternion.Dot(q,axes)<0?-1:1;nearby+=new Vector4(q.x,q.y,q.z,q.w)*sign;
            }
            axes=Axes(nearby);
            bool Inlier(Pose p)=>Vector3.Distance(p.position,center)<=PositionTolerance&&Quaternion.Angle(p.rotation,axes)<=AngleTolerance;
            if(!Inlier(candidate))return Waiting("CurrentPoseOutlier");
            int inliers=0,earlyCount=0,lateCount=0;float first=now,previous=-100;bool gap=false;
            Vector3 sum=Vector3.zero,early=Vector3.zero,late=Vector3.zero;Vector4 rotation=Vector4.zero,earlyRotation=Vector4.zero,lateRotation=Vector4.zero;
            float middle=(window[0].time+now)*.5f;
            foreach(var sample in window)
            {
                if(!Inlier(sample.pose))continue;
                if(inliers==0)first=sample.time;else if(sample.time-previous>MaximumGap)gap=true;
                previous=sample.time;inliers++;sum+=sample.pose.position;
                var q=sample.pose.rotation;float sign=Quaternion.Dot(q,axes)<0?-1:1;var v=new Vector4(q.x,q.y,q.z,q.w)*sign;rotation+=v;
                if(sample.time<=middle){early+=sample.pose.position;earlyRotation+=v;earlyCount++;}
                else{late+=sample.pose.position;lateRotation+=v;lateCount++;}
            }
            // At most 20% isolated outliers; no lock from a brief glimpse, a
            // long tracking gap, continuous motion, or a currently invalid pose.
            if(gap)return Waiting("InlierGap");
            if(inliers<6||inliers<Mathf.CeilToInt(count*.8f))return Waiting("Inliers");
            if(now-first<MinimumSeconds)return Waiting("InlierDuration");
            // A moving card can form a compact cluster too. Compare both halves
            // so averaging cannot hide a steady translation or rotation.
            if(earlyCount==0||lateCount==0)return Waiting("InlierHalves");
            if(Vector3.Distance(early/earlyCount,late/lateCount)>PositionTolerance*.75f||Quaternion.Angle(Axes(earlyRotation),Axes(lateRotation))>AngleTolerance*.75f)return Waiting("PoseDrift");
            Pose=new Pose(sum/inliers,Axes(rotation));Ready=true;AcquisitionStatus="Ready";return true;
        }
        static float Median(float[] values,int count)=>count%2==1?values[count/2]:(values[count/2-1]+values[count/2])*.5f;
        static Quaternion Axes(Vector4 value){value.Normalize();return new Quaternion(value.x,value.y,value.z,value.w);}
        // Explicit opt-in for a maintained provider. Observe() still implements
        // the original acquisition/lock contract for non-maintained consumers.
        public bool ApplyTrackedPose(Pose pose)
        {
            if(!Ready||!ObserverProtocol.Pose(pose.position,pose.rotation,Vector3.one))return false;
            Pose=pose;return true;
        }
        public Vector3 ToReference(Vector3 world)=>Quaternion.Inverse(Pose.rotation)*(world-Pose.position);
        public Quaternion ToReference(Quaternion world)=>Quaternion.Inverse(Pose.rotation)*world;
    }
}
