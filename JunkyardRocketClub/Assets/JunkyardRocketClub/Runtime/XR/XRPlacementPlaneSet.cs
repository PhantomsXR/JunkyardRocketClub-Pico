using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace JunkyardRocketClub
{
    public struct XRPlacementPlane
    {
        public TrackableId id;
        public Pose pose;
        public Vector2[] boundary;
        public bool tracking,subsumed;
    }
    public interface IXRPlacementPlaneSource {void Read(List<XRPlacementPlane> planes);}

    // Plane observations only resolve a height. Tracking space, yaw, X/Z and the
    // existing palm hold remain untouched, including on an unsuccessful resolve.
    public sealed class XRPlacementPlaneSet
    {
        public const float StableSeconds=.75f,MaxAge=.3f,MaxCorrection=.12f,EdgeMargin=.025f;
        sealed class Observation {public XRPlacementPlane plane;public Pose baseline;public float stableSince,lastSeen;}
        readonly Dictionary<TrackableId,Observation> observed=new();
        readonly List<TrackableId> expired=new();
        readonly List<Vector2> eligible=new();
        public void Clear()=>observed.Clear();
        public void Observe(IReadOnlyList<XRPlacementPlane> planes,float now)
        {
            foreach(var plane in planes)
            {
                if(!Valid(plane)){observed.Remove(plane.id);continue;}
                if(!observed.TryGetValue(plane.id,out var state))
                {state=new Observation{baseline=plane.pose,stableSince=now};observed.Add(plane.id,state);}
                else if(now-state.lastSeen>MaxAge||Vector3.Angle(state.baseline.rotation*Vector3.up,plane.pose.rotation*Vector3.up)>2||Mathf.Abs(Vector3.Dot(state.baseline.rotation*Vector3.up,plane.pose.position-state.baseline.position))>.008f)
                {state.baseline=plane.pose;state.stableSince=now;}
                state.plane=plane;state.lastSeen=now;
            }
            // Read supplies a complete snapshot. A removed/limited plane must
            // disappear immediately, even inside the normal sample-age allowance.
            expired.Clear();foreach(var pair in observed)if(pair.Value.lastSeen!=now)expired.Add(pair.Key);
            foreach(var id in expired)observed.Remove(id);
        }
        internal static bool Valid(XRPlacementPlane plane)
        {
            var p=plane.pose;var q=p.rotation;
            float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
            if(!plane.tracking||plane.subsumed||plane.id==TrackableId.invalidId||!float.IsFinite(p.position.sqrMagnitude)||!float.IsFinite(norm)||Mathf.Abs(norm-1)>.01f||Vector3.Dot(q*Vector3.up,Vector3.up)<Mathf.Cos(8*Mathf.Deg2Rad)||plane.boundary==null||plane.boundary.Length<3)return false;
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);float area=0;
            for(int i=0;i<plane.boundary.Length;i++)
            {
                var a=plane.boundary[i];var b=plane.boundary[(i+1)%plane.boundary.Length];if(!float.IsFinite(a.sqrMagnitude)||!float.IsFinite(b.sqrMagnitude))return false;
                min=Vector2.Min(min,a);max=Vector2.Max(max,a);area+=a.x*b.y-b.x*a.y;
            }
            return max.x-min.x>=.30f&&max.y-min.y>=.30f&&Mathf.Abs(area)*.5f>=.12f;
        }
        static bool Inside(Vector2 point,Vector2[] boundary)
        {
            bool inside=false;
            for(int i=0,j=boundary.Length-1;i<boundary.Length;j=i++)
            {
                var a=boundary[j];var b=boundary[i];var edge=b-a;
                float t=edge.sqrMagnitude>1e-10f?Mathf.Clamp01(Vector2.Dot(point-a,edge)/edge.sqrMagnitude):0;
                if((point-(a+edge*t)).sqrMagnitude<EdgeMargin*EdgeMargin)return false;
                if((a.y>point.y)!=(b.y>point.y)&&point.x<(b.x-a.x)*(point.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
        public bool TryResolve(Pose fallback,Vector3 head,float now,out Pose result,out TrackableId id,float maxCorrection=MaxCorrection)
        {
            result=fallback;id=TrackableId.invalidId;
            if(!float.IsFinite(fallback.position.sqrMagnitude)||!float.IsFinite(head.sqrMagnitude))return false;
            eligible.Clear();float best=float.PositiveInfinity,height=0;
            foreach(var state in observed.Values)
            {
                if(!TryProject(state,fallback.position,head,now,maxCorrection,out float y))continue;
                float delta=Mathf.Abs(y-fallback.position.y);
                eligible.Add(new Vector2(delta,y));if(delta<best){best=delta;height=y;id=state.plane.id;}
            }
            // Nearby shelves or overlapping inconsistent planes are not evidence
            // strong enough to replace the palm-derived reference height.
            if(!float.IsFinite(best)){id=TrackableId.invalidId;return false;}
            foreach(var candidate in eligible)if(candidate.x-best<.025f&&Mathf.Abs(height-candidate.y)>.025f){id=TrackableId.invalidId;return false;}
            result.position.y=height;return true;
        }
        internal bool TryResolveOnPlane(TrackableId id,Pose fallback,Vector3 head,float now,out Pose result,float maxCorrection=MaxCorrection)
        {
            result=fallback;
            if(!observed.TryGetValue(id,out var state)||!TryProject(state,fallback.position,head,now,maxCorrection,out float y))
                return false;
            result.position.y=y;return true;
        }
        static bool TryProject(Observation state,Vector3 position,Vector3 head,float now,float maxCorrection,out float height)
        {
            height=0;
            if(!float.IsFinite(position.sqrMagnitude)||!float.IsFinite(head.sqrMagnitude)||
                now-state.lastSeen>MaxAge||now-state.stableSince<StableSeconds||!Valid(state.plane))return false;
            var plane=state.plane;var normal=plane.pose.rotation*Vector3.up;
            height=plane.pose.position.y-(normal.x*(position.x-plane.pose.position.x)+normal.z*(position.z-plane.pose.position.z))/normal.y;
            if(Mathf.Abs(height-position.y)>maxCorrection||head.y-height<.20f||head.y-height>1.30f)return false;
            var local=Quaternion.Inverse(plane.pose.rotation)*(new Vector3(position.x,height,position.z)-plane.pose.position);
            return Inside(new Vector2(local.x,local.z),plane.boundary);
        }
    }
}
