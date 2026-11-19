using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Translate a rigid, horizontal group inside both eyes' safe view. This never
    // scales controls, changes the camera, or rotates the table toward the head.
    public static class XRTabletopGroupFit
    {
        public struct Result {public Vector2 shift;public bool inside;}
        public static Result Fit(IReadOnlyList<XRUIFieldOfView.View> views,IReadOnlyList<Vector3> corners,Vector3 right,Vector3 forward,Rect movement,IReadOnlyList<Vector3> guards=null,Vector2 preferred=default)
        {
            if(views==null||views.Count==0||corners==null||corners.Count==0||movement.width<0||movement.height<0)return default;
            var polygon=new List<Vector2>{new(movement.xMin,movement.yMin),new(movement.xMax,movement.yMin),new(movement.xMax,movement.yMax),new(movement.xMin,movement.yMax)};
            var output=new List<Vector2>();
            bool contains=movement.Contains(preferred);
            bool Clip(float a,float b,float clearance)
            {
                contains&=a*preferred.x+b*preferred.y+clearance>=0;output.Clear();if(polygon.Count==0)return false;
                var previous=polygon[polygon.Count-1];float d0=a*previous.x+b*previous.y+clearance;
                foreach(var point in polygon)
                {
                    float d1=a*point.x+b*point.y+clearance;
                    if((d0>=0)!=(d1>=0))output.Add(Vector2.LerpUnclamped(previous,point,d0/(d0-d1)));
                    if(d1>=0)output.Add(point);previous=point;d0=d1;
                }
                var swap=polygon;polygon=output;output=swap;return polygon.Count>0;
            }
            foreach(var eye in views)
            {
                if(!XRUIFieldOfView.Valid(eye.projection)||!float.IsFinite(eye.view.determinant)||Mathf.Abs(eye.view.determinant)<.000001f)return default;
                var matrix=eye.projection*eye.view;var w=matrix.GetRow(3);
                for(int side=0;side<5;side++)
                {
                    Vector4 plane=side==4?w:w*XRUIFieldOfView.SafeViewport+matrix.GetRow(side/2)*(side%2==0?1:-1);
                    var normal=new Vector3(plane.x,plane.y,plane.z);float clearance=float.PositiveInfinity;
                    foreach(var point in corners)clearance=Mathf.Min(clearance,Vector3.Dot(normal,point)+plane.w);
                    if(!float.IsFinite(clearance))return default;
                    float a=Vector3.Dot(normal,right),b=Vector3.Dot(normal,forward);clearance-=.00001f;
                    if(!Clip(a,b,clearance))return default;
                }
            }
            if(guards!=null)foreach(var guard in guards)if(!Clip(guard.x,guard.y,guard.z))return default;
            if(polygon.Count==0)return default;
            // The feasible polygon is convex. Find the point requiring the least
            // movement toward the preferred opening pose (the original rest pose by default).
            float best=float.PositiveInfinity;Vector2 shift=default;
            for(int i=0;i<polygon.Count;i++)
            {
                var p=polygon[i];var edge=polygon[(i+1)%polygon.Count]-p;
                float t=edge.sqrMagnitude>1e-12f?Mathf.Clamp01(-Vector2.Dot(p-preferred,edge)/edge.sqrMagnitude):0;
                var nearest=p+edge*t;if((nearest-preferred).sqrMagnitude>=best)continue;best=(nearest-preferred).sqrMagnitude;shift=nearest;
            }
            return new Result{inside=true,shift=contains?preferred:shift};
        }
    }
}
