using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace PhantomLab.Remote
{
    // Dedicated Remote scene only. Pairing needs no hand tracking or UI clicking.
    public sealed class RemotePairingPanel : MonoBehaviour
    {
        public Camera xrCamera;
        public Transform trackingOrigin;
        public bool microphoneEnabled=true;
        public bool showCameraPreview;
        public Func<IRemoteQrCamera> CameraFactory;
        public RemoteClientSession Client {get;private set;}
        public Func<GameObject,RemoteClientSession> ClientFactory;
        IRemoteQrCamera scanner;
        Task<string> decoding;
        RemoteTrackingSource pairingViews;
        Canvas canvas;
        Text status;
        RemoteCameraPreview preview;
        bool connecting,placed,paused,started,appPaused,appFocused=true;
        float resumeAt,nextFrame;
        int scanVersion,decodeVersion;
        int frames,decodedFrames;
        float nextFrameLog;
        string lastRejected;
        void Start()
        {
            if(!xrCamera||!trackingOrigin){enabled=false;Debug.LogError("XR Remote client requires its native tracked camera and tracking origin.");return;}
            if(ClientFactory==null){enabled=false;Debug.LogError("Configure a Remote client backend.",this);return;}
            Client=ClientFactory(gameObject);
            var go=new GameObject("XR Remote pairing",typeof(RectTransform),typeof(Canvas));go.layer=xrCamera.gameObject.layer;
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=xrCamera;
            var root=(RectTransform)canvas.transform;root.sizeDelta=new Vector2(800,showCameraPreview?620:200);root.localScale=Vector3.one*.0006f;
            canvas.transform.SetPositionAndRotation(xrCamera.transform.position+xrCamera.transform.forward*.65f,xrCamera.transform.rotation);
            if(showCameraPreview)canvas.transform.SetParent(xrCamera.transform,true);
            pairingViews=new RemoteTrackingSource(xrCamera,trackingOrigin);
            // Optical display: no opaque panel covering the real Mac QR.
            Label(root,"XR Remote",new Vector2(0,showCameraPreview?260:60),new Vector2(760,60),42);
            status=Label(root,"对准 Mac 上的配对二维码",new Vector2(0,showCameraPreview?180:-30),new Vector2(760,100),34);
            if(showCameraPreview)
            {
                var image=new GameObject("Remote camera frame",typeof(RectTransform),typeof(RawImage),typeof(RemoteCameraPreview));image.layer=go.layer;
                var rect=(RectTransform)image.transform;rect.SetParent(root,false);rect.anchoredPosition=new Vector2(0,-80);
                preview=image.GetComponent<RemoteCameraPreview>();
            }
            started=true;ResumeScan();
        }
        void ResumeScan()
        {
            if(paused||scanner!=null||connecting||!started)return;
            try
            {
                if(CameraFactory==null)throw new NotSupportedException("No camera adapter configured for QR pairing.");
                scanner=CameraFactory();scanner.Start();
                Debug.Log("[PhantomLab.Remote.QR] Camera requested: "+scanner.GetType().Name,this);
            }
            catch(Exception e){StopScan();status.text="无法启动扫码："+e.Message;Debug.LogWarning("[PhantomLab.Remote.QR] Camera startup failed: "+e.Message,this);resumeAt=float.PositiveInfinity;}
        }
        void StopScan(){if(scanner==null)return;scanVersion++;scanner.Dispose();scanner=null;if(preview)preview.Clear();}
        async void Pair(RemoteQrInvite invite)
        {
            if(connecting||paused)return;
            connecting=true;StopScan();lastRejected=null;status.text="正在连接 Mac…";
            Debug.Log("[PhantomLab.Remote.QR] Pairing QR accepted; starting connection.",this);
            try{await Client.Connect(xrCamera,trackingOrigin,invite.host.ToString(),invite.code);}
            catch(Exception e){if(status){status.text="连接失败："+e.Message;resumeAt=Time.realtimeSinceStartup+3;}}
            finally{connecting=false;}
        }
        void Update()
        {
            if(!canvas)return;
            if(Client.State==RemoteState.Connected){StopScan();canvas.gameObject.SetActive(false);return;}
            canvas.gameObject.SetActive(true);
            if(Client.State==RemoteState.Failed)
            {
                status.text="连接失败："+Client.Error;Client.Disconnect();placed=false;resumeAt=Time.realtimeSinceStartup+3;
            }
            FitStatus();
            if(decoding!=null&&decoding.IsCompleted)
            {
                var task=decoding;decoding=null;
                decodedFrames++;
                if(task.IsFaulted){if(decodeVersion==scanVersion)status.text="二维码识别失败";Debug.LogWarning("[PhantomLab.Remote.QR] Decode failed: "+task.Exception.GetBaseException().Message,this);}
                else if(decodeVersion==scanVersion&&!paused&&!connecting&&Client.State==RemoteState.Stopped&&task.Result!=null)
                {
                    try{Pair(RemoteQrInvite.Parse(task.Result));}
                    catch(FormatException e){if(task.Result!=lastRejected){lastRejected=task.Result;status.text=e.Message;Debug.LogWarning("[PhantomLab.Remote.QR] QR rejected: "+e.Message,this);}}
                }
            }
            if(paused||connecting||Client.State!=RemoteState.Stopped||Time.realtimeSinceStartup<resumeAt)return;
            if(scanner==null){status.text="对准 Mac 上的配对二维码";ResumeScan();}
            if(scanner==null||decoding!=null&&!showCameraPreview||Time.realtimeSinceStartup<nextFrame)return;
            nextFrame=Time.realtimeSinceStartup+.2f;
            // Single-flight worker: slow decoding cannot stall XR rendering or camera callbacks.
            try
            {
                if(scanner.TryTakeFrame(out var frame))
                {
                    frames++;if(preview)preview.Show(frame);
                    if(Time.realtimeSinceStartup>=nextFrameLog)
                    {nextFrameLog=Time.realtimeSinceStartup+10;Debug.Log("[PhantomLab.Remote.QR] Camera frame "+frame.width+"x"+frame.height+" "+frame.format+"; frames="+frames+", decoded="+decodedFrames,this);}
                    if(decoding==null){decodeVersion=scanVersion;decoding=Task.Run(()=>RemoteQrCode.Decode(frame));}
                }
            }
            catch(Exception e){StopScan();status.text="扫码相机错误："+e.Message;Debug.LogWarning("[PhantomLab.Remote.QR] Camera failed: "+e.Message,this);resumeAt=Time.realtimeSinceStartup+3;}
        }
        void FitStatus()
        {
            if(placed||!pairingViews.TryViews(out var left,out var lp,out var right,out var rp,out _,out _))return;
            canvas.transform.SetPositionAndRotation(xrCamera.transform.position+xrCamera.transform.forward*.65f,xrCamera.transform.rotation);
            if(!showCameraPreview)canvas.transform.position+=canvas.transform.up*.09f;
            var half=((RectTransform)canvas.transform).sizeDelta*.5f;
            Matrix4x4 View(Pose eye,Matrix4x4 projection)=>projection*Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(eye.position,eye.rotation,Vector3.one).inverse;
            var matrices=new[]{View(left,lp),View(right,rp)};
            bool Fits(float scale)
            {
                foreach(var matrix in matrices)for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
                {
                    var world=canvas.transform.position+canvas.transform.right*(half.x*scale*x)+canvas.transform.up*(half.y*scale*y);
                    var p=trackingOrigin.InverseTransformPoint(world);var clip=matrix*new Vector4(p.x,p.y,p.z,1);
                    if(clip.w<=0||Mathf.Abs(clip.x)>.9f*clip.w||Mathf.Abs(clip.y)>.9f*clip.w)return false;
                }
                return true;
            }
            if(!showCameraPreview&&!Fits(0))canvas.transform.position-=canvas.transform.up*.09f;
            float low=0,high=.0006f;for(int i=0;i<12;i++){float middle=(low+high)*.5f;if(Fits(middle))low=middle;else high=middle;}
            if(low>0){canvas.transform.localScale=Vector3.one*low;placed=true;}
        }
        void OnApplicationPause(bool value){appPaused=value;UpdateSuspension();}
        void OnApplicationFocus(bool value){appFocused=value;UpdateSuspension();}
        void UpdateSuspension()
        {
            bool value=appPaused||!appFocused;if(paused==value)return;paused=value;
            if(value){StopScan();if(Client)Client.Disconnect();}
            else{placed=false;resumeAt=0;ResumeScan();}
        }
        static Text Label(Transform parent,string value,Vector2 position,Vector2 size,int fontSize)
        {
            var go=new GameObject("Status",typeof(RectTransform),typeof(Text));go.layer=parent.gameObject.layer;var rect=(RectTransform)go.transform;rect.SetParent(parent,false);
            rect.anchoredPosition=position;rect.sizeDelta=size;
            var label=go.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=fontSize;
            label.text=value;label.color=Color.white;label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;return label;
        }
        void OnDestroy()
        {
            StopScan();pairingViews?.Dispose();if(Client)Client.Disconnect();if(canvas)Destroy(canvas.gameObject);
            if(decoding!=null)_=decoding.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
        }
    }
}
