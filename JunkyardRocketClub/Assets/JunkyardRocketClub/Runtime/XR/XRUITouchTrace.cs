using System.IO;
using UnityEngine;
namespace JunkyardRocketClub
{
    // A local, opt-in device flag enables gesture transitions only; no pose stream.
    static class XRUITouchTrace
    {
        static float next;static bool enabled;
        public static void Write(string message)
        {
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("JRC.XR.TraceGestureFixture",false))Debug.Log("[XRUITouch] "+message);
#elif UNITY_ANDROID
            if(Time.unscaledTime>=next){next=Time.unscaledTime+1;enabled=File.Exists(Path.Combine(Application.persistentDataPath,"xr-ui-trace.enabled"));}
            if(enabled)Debug.Log("[XRUITouch] "+message);
#endif
        }
    }
}
