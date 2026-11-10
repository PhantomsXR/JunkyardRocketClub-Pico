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
        static readonly List<XRDisplaySubsystem> displays=new();
        static bool Finite(Matrix4x4 matrix){for(int i=0;i<16;i++)if(!float.IsFinite(matrix[i]))return false;return true;}
        static bool ValidView(Matrix4x4 view)=>Finite(view)&&Mathf.Abs(view.determinant)>.000001f;
        public static bool Valid(Matrix4x4 p)=>Finite(p)&&p.m00>0&&p.m11>0&&Mathf.Abs(p.m32+1)<.01f;
        public static Vector2 Angles(Matrix4x4 p)=>Valid(p)?new Vector2((Mathf.Atan((p.m02+1)/p.m00)-Mathf.Atan((p.m02-1)/p.m00))*Mathf.Rad2Deg,(Mathf.Atan((p.m12+1)/p.m11)-Mathf.Atan((p.m12-1)/p.m11))*Mathf.Rad2Deg):Vector2.zero;
        public static bool TryRead(Camera camera,List<View> views,out string source)
        {
            views.Clear();source="Unavailable";if(!camera)return false;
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
