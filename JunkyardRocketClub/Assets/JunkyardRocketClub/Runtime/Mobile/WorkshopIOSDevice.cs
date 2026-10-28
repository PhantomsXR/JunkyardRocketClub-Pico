using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace JunkyardRocketClub
{
    // Query the Unity view's current window, never UIScreen.main or a device-name/DPI table.
    public static class WorkshopIOSDevice
    {
        public static Rect AvoidRegion(Rect safe,Rect reserved)
        {
            if(!safe.Overlaps(reserved))return safe;
            float left=Mathf.Clamp(reserved.xMin,safe.xMin,safe.xMax),right=Mathf.Clamp(reserved.xMax,safe.xMin,safe.xMax);
            float bottom=Mathf.Clamp(reserved.yMin,safe.yMin,safe.yMax),top=Mathf.Clamp(reserved.yMax,safe.yMin,safe.yMax);
            var best=new Rect(safe.xMin,safe.yMin,left-safe.xMin,safe.height);
            void Candidate(Rect area){if(area.width*area.height>best.width*best.height)best=area;}
            Candidate(new Rect(right,safe.yMin,safe.xMax-right,safe.height));
            Candidate(new Rect(safe.xMin,safe.yMin,safe.width,bottom-safe.yMin));
            Candidate(new Rect(safe.xMin,top,safe.width,safe.yMax-top));return best;
        }
        public static Rect ContentSafeArea(Rect reported)
        {
#if UNITY_IOS && !UNITY_EDITOR
            var points=ViewPoints;if(points.x<=0||points.y<=0)return reported;
            float sx=Screen.width/points.x,sy=Screen.height/points.y;
            JRCGetContentInsets(out float left,out float top,out float right,out float bottom);
            var native=Rect.MinMaxRect(left*sx,bottom*sy,Screen.width-right*sx,Screen.height-top*sy);
            var safe=Rect.MinMaxRect(Mathf.Max(native.xMin,reported.xMin),Mathf.Max(native.yMin,reported.yMin),Mathf.Min(native.xMax,reported.xMax),Mathf.Min(native.yMax,reported.yMax));
            int count=JRCGetReservedRegions(regions,regions.Length/4);
            for(int i=0;i<count;i++)
            {
                int n=i*4;var region=new Rect(regions[n]*sx,Screen.height-(regions[n+1]+regions[n+3])*sy,regions[n+2]*sx,regions[n+3]*sy);
                safe=AvoidRegion(safe,region);
            }
            return safe.width>0&&safe.height>0?safe:reported;
#else
            return reported;
#endif
        }
#if UNITY_EDITOR
        public static Vector2 EditorViewPoints { get; set; }
        public static bool EditorQualityPreview { get; set; }
#endif
        public static bool Active
        {
            get
            {
#if UNITY_EDITOR
                return EditorQualityPreview||UnityEditor.EditorPrefs.GetBool("JRC.iPhonePreview",false)||UnityEditor.EditorUserBuildSettings.activeBuildTarget==UnityEditor.BuildTarget.iOS&&WorkshopPlatform.TouchControls;
#else
                return Application.platform==RuntimePlatform.IPhonePlayer;
#endif
            }
        }
        public static Vector2 ViewPoints
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                JRCGetViewPoints(out float width,out float height);return new Vector2(width,height);
#elif UNITY_EDITOR
                if(EditorViewPoints.y>0)return EditorViewPoints;
                float scale=UnityEditor.EditorPrefs.GetFloat("JRC.iPhonePreview.PointScale",0);
                return Active&&scale>0?new Vector2(Screen.width/scale,Screen.height/scale):Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }
        public static int ThermalState
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return JRCGetThermalState();
#else
                return 0;
#endif
            }
        }
        public static bool LowPowerMode
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return JRCGetLowPowerMode()!=0;
#else
                return false;
#endif
            }
        }
#if UNITY_IOS && !UNITY_EDITOR
        static readonly float[] regions=new float[64];
        [DllImport("__Internal")] static extern void JRCGetViewPoints(out float width,out float height);
        [DllImport("__Internal")] static extern void JRCGetContentInsets(out float left,out float top,out float right,out float bottom);
        [DllImport("__Internal")] static extern int JRCGetReservedRegions([Out] float[] rects,int capacity);
        [DllImport("__Internal")] static extern int JRCGetThermalState();
        [DllImport("__Internal")] static extern int JRCGetLowPowerMode();
#endif
    }
}
