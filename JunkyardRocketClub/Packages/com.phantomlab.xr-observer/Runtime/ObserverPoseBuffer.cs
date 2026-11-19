using System;
using UnityEngine;
namespace XRObserver
{
    // Bounded source-clock samples. Network arrival jitter does not restart a
    // lerp; the render clock samples the original capture timeline instead.
    public sealed class ObserverPoseBuffer
    {
        struct Sample{public double time;public Vector3 position,scale;public Quaternion rotation;}
        readonly Sample[] samples=new Sample[16];int start,count;
        public int Count=>count;
        Sample At(int index)=>samples[(start+index)%samples.Length];
        public void Clear(){start=count=0;}
        public void Add(double time,Vector3 position,Quaternion rotation,Vector3 scale)
        {
            if(count>0&&time<At(count-1).time)Clear();
            if(count>0&&time==At(count-1).time)count--;
            if(count==samples.Length){start=(start+1)%samples.Length;count--;}
            samples[(start+count++)%samples.Length]=new Sample{time=time,position=position,rotation=rotation,scale=scale};
        }
        public bool Evaluate(double time,out Vector3 position,out Quaternion rotation,out Vector3 scale)
        {
            position=default;rotation=Quaternion.identity;scale=Vector3.one;if(count==0)return false;
            // Keep the two samples around the render time; obsolete samples can
            // be released without allocations or a growing playback backlog.
            while(count>2&&At(1).time<=time){start=(start+1)%samples.Length;count--;}
            var a=At(0);var b=count>1?At(1):a;
            float t=b.time>a.time?Mathf.Clamp01((float)((time-a.time)/(b.time-a.time))):1;
            position=Vector3.Lerp(a.position,b.position,t);rotation=Quaternion.Slerp(a.rotation,b.rotation,t);scale=Vector3.Lerp(a.scale,b.scale,t);return true;
        }
    }
}
