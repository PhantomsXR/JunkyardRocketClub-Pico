using PhantomLab.Remote;
using PhantomLab.Remote.Native;
using UnityEngine;
using Unity.XR.CoreUtils;

namespace JunkyardRocketClub
{
    public sealed class JrcRokidRemoteClient : MonoBehaviour
    {
        public XROrigin origin;
        public bool microphoneEnabled=true;
        void Start()
        {
            if(!origin||!origin.Camera){Debug.LogError("Assign the existing native Rokid/XRI origin.",this);enabled=false;return;}
            var panel=gameObject.AddComponent<RemotePairingPanel>();panel.xrCamera=origin.Camera;
            panel.trackingOrigin=origin.Camera.transform.parent;panel.microphoneEnabled=microphoneEnabled;
            panel.showCameraPreview=true;
            panel.ClientFactory=go=>go.AddComponent<NativeRemoteClient>();
            panel.CameraFactory=()=>new RokidRemoteQrCamera();
            origin.Camera.clearFlags=CameraClearFlags.SolidColor;origin.Camera.backgroundColor=Color.black;
        }
    }
}
