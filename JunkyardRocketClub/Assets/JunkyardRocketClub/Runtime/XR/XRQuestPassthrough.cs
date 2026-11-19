using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.OpenXR;
namespace JunkyardRocketClub
{
    // The runtime owns camera images; this app only enables its compositor layer.
    [DisallowMultipleComponent] public sealed class XRQuestPassthrough:MonoBehaviour
    {
        public bool Requested {get;private set;}
        public bool Available=>!XRDisplayPolicy.OpticalSeeThrough&&XRSettings.isDeviceActive&&OpenXRRuntime.IsExtensionEnabled("XR_FB_passthrough");
        public bool Running=>manager&&manager.enabled&&manager.subsystem!=null&&manager.subsystem.running;
        ARCameraManager manager;GameObject ownedSession;
        public static void Apply(Camera camera,bool requested)
        {
            if(!camera)return;var bridge=camera.GetComponent<XRQuestPassthrough>();
            if(!bridge&&requested)bridge=camera.gameObject.AddComponent<XRQuestPassthrough>();
            if(bridge)bridge.SetRequested(requested);
        }
        public void SetRequested(bool value)
        {
            Requested=value;bool run=value&&Available;
            if(run&&!manager)
            {
                if(!FindAnyObjectByType<ARSession>())
                {
                    ownedSession=new GameObject("Quest · AR session for passthrough");ownedSession.SetActive(false);ownedSession.transform.SetParent(transform,false);
                    var session=ownedSession.AddComponent<ARSession>();session.attemptUpdate=false;session.matchFrameRateRequested=false;ownedSession.SetActive(true);
                }
                manager=GetComponent<ARCameraManager>();if(!manager)manager=gameObject.AddComponent<ARCameraManager>();
            }
            if(manager&&manager.enabled!=run)manager.enabled=run;
        }
        void OnApplicationPause(bool paused){if(paused){if(manager)manager.enabled=false;}else SetRequested(Requested);}
        void OnDisable(){if(manager)manager.enabled=false;}
        void OnDestroy(){if(manager)manager.enabled=false;if(ownedSession)Destroy(ownedSession);}
    }
}
