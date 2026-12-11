using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    // Uses the complete, potentially asymmetric per-eye projection. Never writes
    // a tracked camera's projection, pose, FOV or render resolution.
    public static class XRUIFieldOfView
    {
        public const float SafeViewport=.85f;
        public struct View
        {
            public Matrix4x4 projection,view;
            public View(Matrix4x4 projection,Matrix4x4 view){this.projection=projection;this.view=view;}
        }
        public struct Fit
        {
            public Vector2 size;public float scale;public bool inside,centerVisible;
        }
        public struct WindowPoseFit
        {
            public Vector3 center;public float scale;public bool inside;
        }
        static readonly List<XRDisplaySubsystem> displays=new();
        public static System.Func<Camera,List<View>,bool> ExternalViews {get;set;}
        static bool Finite(Matrix4x4 matrix){for(int i=0;i<16;i++)if(!float.IsFinite(matrix[i]))return false;return true;}
        static bool ValidView(Matrix4x4 view)=>Finite(view)&&Mathf.Abs(view.determinant)>.000001f;
        public static bool Valid(Matrix4x4 p)=>Finite(p)&&p.m00>0&&p.m11>0&&Mathf.Abs(p.m32+1)<.01f;
        public static Vector2 Angles(Matrix4x4 p)=>Valid(p)?new Vector2((Mathf.Atan((p.m02+1)/p.m00)-Mathf.Atan((p.m02-1)/p.m00))*Mathf.Rad2Deg,(Mathf.Atan((p.m12+1)/p.m11)-Mathf.Atan((p.m12-1)/p.m11))*Mathf.Rad2Deg):Vector2.zero;
        public static bool TryRead(Camera camera,List<View> views,out string source)
        {
            views.Clear();source="Unavailable";if(!camera)return false;
            if(ExternalViews?.Invoke(camera,views)==true){source="XR Remote per-eye projections";return true;}
            displays.Clear();SubsystemManager.GetSubsystems(displays);bool running=false;
            foreach(var display in displays)
            {
                if(!display.running)continue;running=true;
                for(int passIndex=0;passIndex<display.GetRenderPassCount()&&views.Count<2;passIndex++)
                {
                    display.GetRenderPass(passIndex,out var pass);
                    for(int eye=0;eye<pass.GetRenderParameterCount()&&views.Count<2;eye++)
                    {pass.GetRenderParameter(camera,eye,out var parameter);if(Valid(parameter.projection)&&ValidView(parameter.view))views.Add(new View(parameter.projection,parameter.view));}
                }
                if(views.Count>=2){source="XR render parameters";return true;}views.Clear();
            }
            if(camera.stereoEnabled)
            {
                foreach(var eye in new[]{Camera.StereoscopicEye.Left,Camera.StereoscopicEye.Right})
                {var projection=camera.GetStereoProjectionMatrix(eye);var view=camera.GetStereoViewMatrix(eye);if(Valid(projection)&&ValidView(view))views.Add(new View(projection,view));}
                if(views.Count==2){source="XR stereo camera";return true;}views.Clear();
            }
            // A running headset without valid eye projections is still starting.
            // Do not silently substitute the desktop camera's nominal FOV.
            if(running||!Application.isEditor&&XRSettings.enabled)return false;
#if UNITY_EDITOR
            float h=Mathf.Clamp(UnityEditor.EditorPrefs.GetFloat("JRC.XR.FOVPreview.H",90),10,160),v=Mathf.Clamp(UnityEditor.EditorPrefs.GetFloat("JRC.XR.FOVPreview.V",70),10,160);
            float aspect=Mathf.Tan(h*Mathf.Deg2Rad*.5f)/Mathf.Tan(v*Mathf.Deg2Rad*.5f);
            views.Add(new View(Matrix4x4.Perspective(v,aspect,camera.nearClipPlane,camera.farClipPlane),camera.worldToCameraMatrix));source="Editor FOV simulation";return true;
#else
            if(!Valid(camera.projectionMatrix))return false;views.Add(new View(camera.projectionMatrix,camera.worldToCameraMatrix));source="Non-XR camera";return true;
#endif
        }
        static IEnumerable<Vector4> Planes(View view)
        {
            var matrix=view.projection*view.view;var w=matrix.GetRow(3);
            yield return w*SafeViewport+matrix.GetRow(0);yield return w*SafeViewport-matrix.GetRow(0);
            yield return w*SafeViewport+matrix.GetRow(1);yield return w*SafeViewport-matrix.GetRow(1);yield return w;
        }
        internal static bool TryTargetVisible(IReadOnlyList<View> views,Vector3 target,float limit,out bool visible)
        {
            visible=false;if(views==null||views.Count==0||!float.IsFinite(target.sqrMagnitude))return false;
            bool inside=true;
            foreach(var eye in views)
            {
                if(!Valid(eye.projection)||!ValidView(eye.view))return false;
                var clip=eye.projection*eye.view*new Vector4(target.x,target.y,target.z,1);
                inside&=clip.w>0&&Mathf.Abs(clip.x/clip.w)<limit&&Mathf.Abs(clip.y/clip.w)<limit;
            }
            visible=inside;
            return true;
        }
        // The cue uses the common area of both eyes, including lens offsets.
        public static bool TryWindowGuide(IReadOnlyList<View> views,Pose head,Vector3 target,out Vector3 position,out Vector2 direction)
        {
            position=Vector3.zero;direction=Vector2.zero;
            if(!TryTargetVisible(views,target,SafeViewport,out bool visible)||visible)return false;
            var right=head.rotation*Vector3.right;var up=head.rotation*Vector3.up;var forward=head.rotation*Vector3.forward;
            var center=head.position+forward*.65f;
            var bounds=new List<Vector3>();
            var polygon=new List<Vector2>{new(-4,-4),new(4,-4),new(4,4),new(-4,4)};
            foreach(var eye in views)foreach(var plane in Planes(eye))
            {
                var n=new Vector3(plane.x,plane.y,plane.z);float a=Vector3.Dot(n,right),b=Vector3.Dot(n,up);
                // Reserve the complete arrow + readable caption, not only the
                // glyph. Its vertical center comes from both eyes' common view.
                var half=new Vector2(144,112)*(.024f/44)*.5f;
                var bound=new Vector3(a,b,Vector3.Dot(n,center)+plane.w-Mathf.Abs(a)*half.x-Mathf.Abs(b)*half.y-.00001f);bounds.Add(bound);
                if(polygon.Count==0)return false;
                var nextPolygon=new List<Vector2>();var previous=polygon[polygon.Count-1];float before=bound.x*previous.x+bound.y*previous.y+bound.z;
                foreach(var next in polygon)
                {
                    float after=bound.x*next.x+bound.y*next.y+bound.z;
                    if((before>=0)!=(after>=0))nextPolygon.Add(Vector2.LerpUnclamped(previous,next,before/(before-after)));
                    if(after>=0)nextPolygon.Add(next);previous=next;before=after;
                }
                polygon=nextPolygon;
            }
            if(polygon.Count==0)return false;
            var middle=Vector2.zero;foreach(var p in polygon)middle+=p;middle/=polygon.Count;
            var delta=target-head.position;float depth=Vector3.Dot(delta,forward);
            float side=Vector3.Dot(delta,right);
            var aim=depth>.001f?new Vector2(side,Vector3.Dot(delta,up))*(.65f/depth):middle+new Vector2(side>=0?1:-1,0);
            var ray=aim-middle;if(ray.sqrMagnitude<.000001f)ray=Vector2.up;ray.Normalize();
            var cue=middle;
            // Up/down guidance remains vertically central; left/right cues may
            // sit to the side, at the same readable height. Never send the user
            // to the extreme top/bottom of a narrow optical display.
            if(Mathf.Abs(ray.x)>.4f)
            {
                float sign=Mathf.Sign(ray.x),travel=float.PositiveInfinity;
                foreach(var b in bounds){float slope=b.x*sign;if(slope<-.000001f)travel=Mathf.Min(travel,(b.x*middle.x+b.y*middle.y+b.z)/-slope);}
                if(!float.IsFinite(travel)||travel<0)return false;cue.x+=sign*travel*.92f;
            }
            position=center+right*cue.x+up*cue.y;direction=new Vector2(ray.x,-ray.y);return true;
        }
        // Fit a rigid document, not a smaller logical viewport. The feasible
        // center polygon is the intersection of every corner's per-eye bounds.
        // Moving the window comes before uniform scaling; content never reflows.
        public static WindowPoseFit FitWindowPose(IReadOnlyList<View> views,Vector3 center,Vector3 pixelRight,Vector3 pixelUp,Vector2 size,float minimumScale,bool reposition,float minimumCenterY=float.NegativeInfinity)
        {
            var result=new WindowPoseFit{center=center,scale=1};
            if(views==null||views.Count==0||size.x<=0||size.y<=0||pixelRight.sqrMagnitude<1e-12f||pixelUp.sqrMagnitude<1e-12f)return result;
            var right=pixelRight.normalized;var up=pixelUp.normalized;
            var bounds=new List<Vector4>();
            if(float.IsFinite(minimumCenterY))bounds.Add(new Vector4(right.y,up.y,center.y-minimumCenterY,0));
            foreach(var eye in views)
            {
                if(!Valid(eye.projection)||!ValidView(eye.view))return result;
                foreach(var plane in Planes(eye))
                {
                    var n=new Vector3(plane.x,plane.y,plane.z);
                    float extent=(Mathf.Abs(Vector3.Dot(n,pixelRight))*size.x+Mathf.Abs(Vector3.Dot(n,pixelUp))*size.y)*.5f;
                    bounds.Add(new Vector4(Vector3.Dot(n,right),Vector3.Dot(n,up),Vector3.Dot(n,center)+plane.w-.00001f,extent));
                }
            }
            bool Feasible(float scale,out Vector2 offset)
            {
                offset=Vector2.zero;
                if(!reposition){foreach(var b in bounds)if(b.z<b.w*scale)return false;return true;}
                const float lateral=.12f,vertical=.18f;
                var polygon=new List<Vector2>{new(-lateral,-vertical),new(lateral,-vertical),new(lateral,vertical),new(-lateral,vertical)};
                foreach(var b in bounds)
                {
                    if(polygon.Count==0)return false;
                    var clipped=new List<Vector2>();var previous=polygon[polygon.Count-1];float before=b.x*previous.x+b.y*previous.y+b.z-b.w*scale;
                    foreach(var next in polygon)
                    {
                        float after=b.x*next.x+b.y*next.y+b.z-b.w*scale;
                        if((before>=0)!=(after>=0))clipped.Add(Vector2.LerpUnclamped(previous,next,before/(before-after)));
                        if(after>=0)clipped.Add(next);previous=next;before=after;
                    }
                    polygon=clipped;
                }
                if(polygon.Count==0)return false;
                bool originInside=true;foreach(var b in bounds)if(b.z<b.w*scale){originInside=false;break;}
                if(originInside)return true;
                float closest=float.PositiveInfinity;
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var edge=polygon[(i+1)%polygon.Count]-a;
                    var point=a+edge*Mathf.Clamp01(-Vector2.Dot(a,edge)/Mathf.Max(edge.sqrMagnitude,1e-12f));
                    if(point.sqrMagnitude<closest){closest=point.sqrMagnitude;offset=point;}
                }
                return true;
            }
            minimumScale=Mathf.Clamp01(minimumScale);
            if(!Feasible(minimumScale,out var shift))return result;
            float lo=minimumScale,hi=1;
            if(Feasible(1,out shift))lo=1;
            else for(int i=0;i<20;i++){float mid=(lo+hi)*.5f;if(Feasible(mid,out _))lo=mid;else hi=mid;}
            Feasible(lo,out shift);result.center=center+right*shift.x+up*shift.y;result.scale=lo;result.inside=true;return result;
        }
        public static Fit FitWindow(IReadOnlyList<View> views,Vector3 center,Vector3 pixelRight,Vector3 pixelUp,Vector2 authored,Vector2 minimum,float minimumScale)
        {
            var result=new Fit{size=authored,scale=1};if(views==null||views.Count==0||authored.x<=0||authored.y<=0)return result;
            minimum=Vector2.Min(authored,minimum);minimumScale=Mathf.Clamp01(minimumScale);
            var constraints=new List<Vector3>();float maximumScale=1;
            foreach(var eye in views)
            {
                if(!Valid(eye.projection)||!ValidView(eye.view))return result;
                foreach(var plane in Planes(eye))
                {
                    var normal=new Vector3(plane.x,plane.y,plane.z);float clearance=Vector3.Dot(normal,center)+plane.w;
                    if(clearance<=.000001f)return result;
                    float a=Mathf.Abs(Vector3.Dot(normal,pixelRight))*.5f,b=Mathf.Abs(Vector3.Dot(normal,pixelUp))*.5f;
                    constraints.Add(new Vector3(a,b,clearance));float required=a*minimum.x+b*minimum.y;
                    if(required>0)maximumScale=Mathf.Min(maximumScale,clearance/required);
                }
            }
            result.centerVisible=true;result.scale=Mathf.Clamp(maximumScale,minimumScale,1);
            // Keep text/control sizes first. Reduce the existing scroll viewport;
            // only reduce world scale when the minimum frame itself cannot fit.
            float width=authored.x;
            foreach(var c in constraints)if(c.x>1e-8f)width=Mathf.Min(width,(c.z/result.scale-c.y*minimum.y)/c.x);
            width=Mathf.Clamp(width,minimum.x,authored.x);float height=authored.y;
            foreach(var c in constraints)if(c.y>1e-8f)height=Mathf.Min(height,(c.z/result.scale-c.x*width)/c.y);
            result.size=new Vector2(width,Mathf.Clamp(height,minimum.y,authored.y));result.inside=true;
            foreach(var c in constraints)if((c.x*result.size.x+c.y*result.size.y)*result.scale>c.z+.00001f)result.inside=false;
            return result;
        }
    }
}
