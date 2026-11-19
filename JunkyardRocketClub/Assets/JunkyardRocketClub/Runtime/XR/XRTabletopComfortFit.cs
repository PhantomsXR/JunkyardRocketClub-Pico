using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Conservative opening-time policy, not a claim about a device's optical
    // focal plane. Keep the authored geometry and near-touch interaction intact.
    public static class XRTabletopComfortFit
    {
        public const float MinimumEyeDistance=.45f,MaximumEyeReach=.80f,PreferredCenterDistance=.70f;
        public struct Result {public Vector2 shift;public bool inside,comfortable;public float nearest,farthest;}
        public static Result Fit(IReadOnlyList<XRUIFieldOfView.View> views,IReadOnlyList<Vector3> corners,Vector3 right,Vector3 forward,Rect movement,IReadOnlyList<Vector3> diskGuards)
        {
            var baseline=XRTabletopGroupFit.Fit(views,corners,right,forward,movement,diskGuards);
            var result=new Result{shift=baseline.shift,inside=baseline.inside};
            if(views==null||views.Count==0||corners==null||corners.Count==0)return result;
            var guards=new List<Vector3>();if(diskGuards!=null)guards.AddRange(diskGuards);
            var reachGuards=new List<Vector3>(guards);
            Vector3 center=Vector3.zero,eyeCenter=Vector3.zero;foreach(var p in corners)center+=p;center/=corners.Count;
            foreach(var eye in views)
            {
                if(!float.IsFinite(eye.view.determinant)||Mathf.Abs(eye.view.determinant)<.000001f)return result;
                var position=eye.view.inverse.MultiplyPoint3x4(Vector3.zero);eyeCenter+=position;
                // A supporting plane per complete button rectangle protects its
                // interior, not just its corners, from getting too close.
                for(int start=0;start<corners.Count;start+=4)
                {
                    Vector3 middle=Vector3.zero;int count=Mathf.Min(4,corners.Count-start);for(int j=0;j<count;j++)middle+=corners[start+j];middle/=count;
                    var normal=(middle-position).normalized;float clearance=float.PositiveInfinity;
                    for(int j=0;j<count;j++)clearance=Mathf.Min(clearance,Vector3.Dot(normal,corners[start+j]-position)-MinimumEyeDistance);
                    guards.Add(new Vector3(Vector3.Dot(normal,right),Vector3.Dot(normal,forward),clearance));
                }
                // An inscribed polygon at each corner's table height keeps the
                // whole translated rectangle inside the near-touch reach bound.
                foreach(var p in corners)
                {
                    var delta=p-position;var plane=right*Vector3.Dot(delta,right)+forward*Vector3.Dot(delta,forward);
                    float height=(delta-plane).magnitude;
                    if(height>=MaximumEyeReach){result.shift=Vector2.zero;result.inside=false;return Metrics(result,views,corners,right,forward);}
                    float radius=Mathf.Sqrt(MaximumEyeReach*MaximumEyeReach-height*height)*Mathf.Cos(Mathf.PI/16);
                    for(int side=0;side<16;side++)
                    {
                        float a=side*Mathf.PI/8;var n=right*Mathf.Cos(a)+forward*Mathf.Sin(a);
                        var guard=new Vector3(-Vector3.Dot(n,right),-Vector3.Dot(n,forward),radius-Vector3.Dot(n,delta));guards.Add(guard);reachGuards.Add(guard);
                    }
                }
            }
            eyeCenter/=views.Count;var toCenter=center-eyeCenter;var planar=right*Vector3.Dot(toCenter,right)+forward*Vector3.Dot(toCenter,forward);
            float h=(toCenter-planar).magnitude,target=Mathf.Sqrt(Mathf.Max(0,PreferredCenterDistance*PreferredCenterDistance-h*h));
            var desired=planar.sqrMagnitude>.000001f?planar.normalized*(target-planar.magnitude):Vector3.zero;
            var preferred=new Vector2(Vector3.Dot(desired,right),Vector3.Dot(desired,forward));
            var fit=XRTabletopGroupFit.Fit(views,corners,right,forward,movement,guards,preferred);
            // Fall back to a reachable FOV placement if comfort and reach cannot both
            // fit; never silently break disk clearance to satisfy an eye distance.
            if(fit.inside){result.shift=fit.shift;result.inside=true;result.comfortable=true;}
            else
            {
                var reachable=XRTabletopGroupFit.Fit(views,corners,right,forward,movement,reachGuards);
                result.shift=reachable.shift;result.inside=reachable.inside;
            }
            return Metrics(result,views,corners,right,forward);
        }
        static Result Metrics(Result result,IReadOnlyList<XRUIFieldOfView.View> views,IReadOnlyList<Vector3> corners,Vector3 right,Vector3 forward)
        {
            result.nearest=float.PositiveInfinity;result.farthest=0;var shift=right*result.shift.x+forward*result.shift.y;
            foreach(var view in views)
            {
                var eye=view.view.inverse.MultiplyPoint3x4(Vector3.zero);
                for(int start=0;start<corners.Count;start+=4)
                {
                    var p=corners[start]+shift;var x=corners[Mathf.Min(start+1,corners.Count-1)]-corners[start];var y=corners[Mathf.Min(start+2,corners.Count-1)]-corners[start];
                    var nearest=p;if(x.sqrMagnitude>1e-10f)nearest+=x*Mathf.Clamp01(Vector3.Dot(eye-p,x)/x.sqrMagnitude);if(y.sqrMagnitude>1e-10f)nearest+=y*Mathf.Clamp01(Vector3.Dot(eye-p,y)/y.sqrMagnitude);
                    result.nearest=Mathf.Min(result.nearest,Vector3.Distance(eye,nearest));
                }
                foreach(var p in corners)result.farthest=Mathf.Max(result.farthest,Vector3.Distance(eye,p+shift));
            }
            return result;
        }
    }
}
