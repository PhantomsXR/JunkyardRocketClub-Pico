using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
namespace PhantomLab.Remote.Native
{
    [DefaultExecutionOrder(-200)]
    public sealed class NativeRemoteHost : MonoBehaviour
    {
        public int width=640,height=400,framesPerSecond=60,bitrateMbps=6,signalingPort=47771;
        public RemoteState State {get;private set;}public string Error {get;private set;}
        public string PairingCode {get;private set;}public string Fingerprint {get;private set;}public int Port=>signal?.Port??0;
        public int StreamWidth {get;private set;}public int StreamHeight {get;private set;}
        public double EncodedFps {get;private set;}public double EncodeMilliseconds {get;private set;}public uint EncodedFrames {get;private set;}
        public bool Stereo {get;private set;}
        public EncoderTiming Timing {get;private set;}
        public event Action<uint,EncoderTiming> TimingReceived;
        public EncoderTimingSummary TimingSummary {get;private set;}
        readonly EncoderTimingWindow timingWindow=new EncoderTimingWindow();
        readonly object outputGate=new object();readonly Queue<KeyValuePair<uint,EncoderTiming>> outputTimings=new Queue<KeyValuePair<uint,EncoderTiming>>();
        Thread outputThread;volatile bool stopOutput;volatile string outputError;int outputFrames;double nextTimingLog;
        bool workerDrain=true,earlyCommit=true;
        public string Encoder=>"VideoToolbox H.264 hardware / native "+(Stereo?"stereo":"mono");
        public Action<Camera,Camera> ConfigureCaptureCamera;
        public Action<Camera,bool> CaptureVisibility;
        public RemoteCapabilities Capabilities {get;private set;}
        public RemoteTracking Tracking {get;private set;}
        public bool TrackingFresh=>Tracking!=null&&Tracking.headTracked&&Time.realtimeSinceStartupAsDouble-lastTracking<.25;
        public event Action<RemoteTracking> TrackingReceived;
        RemoteInput input;Transform trackingOrigin;double lastTracking;bool released=true;
        int trackingLogState=-1;double nextTrackingLog;
        RemoteSignaling signal;NativeTransport media;IntPtr encoder;Camera source;NativeXrCapture capture;int displayVersion;readonly ConcurrentDictionary<uint,VideoFrameView> frameViews=new ConcurrentDictionary<uint,VideoFrameView>();readonly Queue<uint> viewOrder=new Queue<uint>();readonly byte[] encoded=new byte[RtpH264.MaxFrame];
        readonly StringBuilder nativeError=new StringBuilder(1024);uint frame,windowFrames;double began,nextCapture,nextStats,lastClient;int oldFps,oldVsync;bool oldBackground,started;
        public string Invite(string address)=>new RemoteInvite(address,Port,Fingerprint).ToString();
        public void StartHosting(Camera source,Transform origin,X509Certificate2 certificate)
        {
            if(started)throw new InvalidOperationException("Stop the native host before restarting.");
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Metal)throw new NotSupportedException("Native host requires the Mac Metal graphics backend.");
            if(!source||certificate==null||!certificate.HasPrivateKey)throw new ArgumentException("Native host requires a camera and private certificate.");
            if(width<256||width>4096||height<256||height>2304||width%16!=0||height%16!=0||framesPerSecond!=60||bitrateMbps<1||bitrateMbps>80)throw new ArgumentException("Invalid native per-eye capture settings.");
            if(NativeApi.plr_abi()!=NativeApi.Abi||(NativeApi.plr_features()&12)!=12)throw new NotSupportedException("Restart Unity Editor to load the native encoder timing plugin.");
            this.source=source;trackingOrigin=origin;PairingCode=RemoteInvite.CreateCode();Fingerprint=RemoteInvite.Fingerprint(certificate);Error=null;
            signal=new RemoteSignaling();signal.Message+=OnSignal;
            try{signal.Listen(certificate,PairingCode,signalingPort);}catch{signal.Dispose();signal=null;throw;}
            oldFps=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;oldBackground=Application.runInBackground;Application.targetFrameRate=60;QualitySettings.vSyncCount=0;Application.runInBackground=true;
            started=true;State=RemoteState.Pairing;RenderPipelineManager.endCameraRendering+=AfterCamera;Camera.onPostRender+=AfterBuiltin;Application.onBeforeRender+=BeforeRender;RenderPipelineManager.beginCameraRendering+=BeforeSrpCamera;Camera.onPreCull+=BeforeBuiltinCamera;
        }
        static byte[] Key(){var b=new byte[30];using var rng=RandomNumberGenerator.Create();rng.GetBytes(b);return b;}
        static uint Ssrc(){var b=new byte[4];using var rng=RandomNumberGenerator.Create();uint value;do{rng.GetBytes(b);value=BitConverter.ToUInt32(b,0);}while(value==0);return value;}
        void OnSignal(RemoteSignal message)
        {
            try
            {
                if(message.type=="paired"){ReleaseMedia();Error=null;State=RemoteState.Pairing;return;}
                if(message.type=="native-heartbeat"){lastClient=Time.realtimeSinceStartupAsDouble;signal.Send(new RemoteSignal{type="native-heartbeat",payload=message.payload});return;}
                if(message.type!="native-offer"||encoder!=IntPtr.Zero)throw new InvalidOperationException("This host requires the native media client.");
                var offer=JsonUtility.FromJson<NativeOffer>(message.payload);if(offer.version!=1||offer.trackingVersion<0||offer.trackingVersion>1||offer.displayVersion<0||offer.displayVersion>2||offer.stereo&&offer.displayVersion!=2||offer.fps!=60||offer.port<1||offer.port>65535||offer.sizes==null||offer.sizes.Length>16)throw new ArgumentException("Invalid native client offer.");
                Stereo=offer.stereo;displayVersion=offer.displayVersion;
                if(Stereo&&(offer.views==null||offer.trackingVersion!=1))throw new ArgumentException("Stereo requires headset projections and tracked input.");
                NativeVideoSize selected=null;
                foreach(var size in offer.sizes)
                {
                    if(size==null||size.width<256||size.width>4096||size.height<256||size.height>2304||size.width%16!=0||size.height%16!=0||Stereo&&size.width%32!=0)continue;
                    if(Stereo){if(size.width>width*2||size.height>height)continue;if(selected==null||size.width*size.height>selected.width*selected.height)selected=size;}
                    else if(size.width==width&&size.height==height){selected=size;break;}
                }
                if(selected==null)throw new NotSupportedException("Headset hardware decoder does not advertise this resolution at 60fps.");
                string peerAddress=signal.RemoteAddress;
                if(!signal.Connected||!IPAddress.TryParse(peerAddress,out _))throw new InvalidOperationException("Client disconnected before native media negotiation.");
                if(offer.trackingVersion==1){if(!trackingOrigin)throw new InvalidOperationException("Tracked input requires a tracking origin.");if(offer.views==null)throw new ArgumentException("Missing XR views for tracked input.");offer.views.Validate();Capabilities=offer.views;input=new RemoteInput();Debug.Log("[PhantomLab.Remote.Native] XR tracked input negotiated.",this);}
                StreamWidth=selected.width;StreamHeight=selected.height;encoder=NativeApi.plr_encoder_create(StreamWidth,StreamHeight,60,bitrateMbps*1000000);if(encoder==IntPtr.Zero)throw new NotSupportedException("Native low-delay hardware encoder creation failed.");NativeApi.plr_encoder_early_commit(encoder,earlyCommit?1:0);
                byte[] videoKey=Key(),feedbackKey=Key();uint video=Ssrc(),feedback;do{feedback=Ssrc();}while(video==feedback);
                media=new NativeTransport(true,videoKey,feedbackKey,video,feedback,bitrateMbps*1000000);if(!signal.Connected)throw new InvalidOperationException("Client disconnected while preparing the hardware encoder.");media.SetPeer(peerAddress,offer.port);
                capture=new NativeXrCapture(source,trackingOrigin,Capabilities,StreamWidth,StreamHeight,Stereo,ConfigureCaptureCamera);
                var config=new NativeConfiguration{displayVersion=displayVersion,stereo=Stereo,trackingVersion=offer.trackingVersion,port=media.LocalPort,width=StreamWidth,height=StreamHeight,fps=60,bitrate=bitrateMbps*1000000,videoSsrc=video,feedbackSsrc=feedback,videoKey=Convert.ToBase64String(videoKey),feedbackKey=Convert.ToBase64String(feedbackKey)};
                signal.Send(new RemoteSignal{type="native-stream",payload=JsonUtility.ToJson(config)});Array.Clear(videoKey,0,videoKey.Length);Array.Clear(feedbackKey,0,feedbackKey.Length);
                frame=EncodedFrames=windowFrames=0;Error=null;State=RemoteState.Connected;began=nextStats=lastClient=Time.realtimeSinceStartupAsDouble;nextStats+=1;outputFrames=0;outputError=null;timingWindow.Clear();nextTimingLog=began+5;if(workerDrain)StartOutput();
            }
            catch(Exception e){Fail(e.Message);}
        }
        void LateUpdate()=>capture?.Apply(TrackingFresh?Tracking:null);
        void BeforeSrpCamera(ScriptableRenderContext context,Camera camera)=>BeforeCapture(camera);
        void BeforeBuiltinCamera(Camera camera){if(GraphicsSettings.currentRenderPipeline==null)BeforeCapture(camera);}
        void BeforeCapture(Camera camera)
        {
            if(capture==null||!capture.Owns(camera))return;
            if(camera==capture.First){try{ReadTracking();capture.Apply(TrackingFresh?Tracking:null);}catch(Exception e){Fail(e.Message);return;}}
            CaptureVisibility?.Invoke(camera,true);
        }
        void BeforeRender(){if(TrackingFresh)input?.BeforeRender();}
        void ReleaseInput(){if(released)return;released=true;input?.Release();TrackingReceived?.Invoke(null);}
        void ReadTracking()
        {
            if(input==null)return;
            if(media.TryReadTracking(out var bytes))
            {
                var incoming=RemoteWire.DecodeTracking(bytes);
                if(Tracking==null||RemoteWire.Newer(incoming.sequence,Tracking.sequence))
                {
                    Tracking=incoming;lastTracking=Time.realtimeSinceStartupAsDouble;
                    int logState=TrackingLog.State(incoming);
                    if(trackingLogState!=logState||lastTracking>=nextTrackingLog){trackingLogState=logState;nextTrackingLog=lastTracking+10;Debug.Log("[PhantomLab.Remote.Native] XR received "+TrackingLog.Describe(incoming),this);}
                    if(incoming.headTracked){released=false;input.Apply(incoming);TrackingReceived?.Invoke(incoming);}else ReleaseInput();
                }
            }
            if(!TrackingFresh)ReleaseInput();
        }
        void AfterBuiltin(Camera camera){if(GraphicsSettings.currentRenderPipeline==null)AfterCapture(camera,null);}
        void AfterCamera(ScriptableRenderContext context,Camera camera)=>AfterCapture(camera,context);
        void AfterCapture(Camera camera,ScriptableRenderContext? context){if(capture==null||!capture.Owns(camera))return;CaptureVisibility?.Invoke(camera,false);Submit(camera,context);}
        void Submit(Camera camera,ScriptableRenderContext? context)
        {
            if(capture==null||camera!=capture.Last||encoder==IntPtr.Zero||State!=RemoteState.Connected)return;double now=Time.realtimeSinceStartupAsDouble;if(now<nextCapture)return;nextCapture+=1d/60;if(nextCapture<now-1d/60)nextCapture=now;
            var submission=NativeApi.plr_encoder_submission(encoder,capture.Texture.GetNativeTexturePtr(),(long)((now-began)*1000000),frame+1);if(submission==IntPtr.Zero)return;frame++;
            if(displayVersion==2){frameViews[frame]=capture.FrameView();viewOrder.Enqueue(frame);while(viewOrder.Count>64)frameViews.TryRemove(viewOrder.Dequeue(),out _);}
            using(var command=new CommandBuffer{name="Native Remote XR capture and encode"})
            {
                capture.Pack(command);command.IssuePluginEventAndData(NativeApi.plr_render_event(),1,submission);
                if(context.HasValue)context.Value.ExecuteCommandBuffer(command);else Graphics.ExecuteCommandBuffer(command);
            }
        }
        void Update()
        {
            if(!started)return;signal.Tick();if(signal.Error!=null){Fail(signal.Error);return;}if(State!=RemoteState.Connected)return;
            if(Time.realtimeSinceStartupAsDouble-lastClient>10){Fail("Native client heartbeat timed out.");return;}
            if(media.Error!=null){Fail(media.Error);return;}
            try{ReadTracking();}catch(Exception e){Fail("Invalid remote tracking: "+e.Message);return;}
            if(media.KeyframeRequested){media.KeyframeRequested=false;NativeApi.plr_encoder_keyframe(encoder);}
            nativeError.Clear();if(NativeApi.plr_encoder_error(encoder,nativeError,nativeError.Capacity)!=0){Fail(nativeError.ToString());return;}
            if(!workerDrain)DrainEncoded();
            if(outputError!=null){Fail(outputError);return;}
            EncodedFrames=(uint)Volatile.Read(ref outputFrames);
            while(true){KeyValuePair<uint,EncoderTiming> sample;lock(outputGate){if(outputTimings.Count==0)break;sample=outputTimings.Dequeue();}Timing=sample.Value;EncodeMilliseconds=Timing.TotalMs;timingWindow.Add(Timing);TimingReceived?.Invoke(sample.Key,Timing);}
            if(Time.realtimeSinceStartupAsDouble>=nextTimingLog){nextTimingLog=Time.realtimeSinceStartupAsDouble+5;TimingSummary=timingWindow.Snapshot();Debug.Log("[PhantomLab.Remote.Native] Host timing "+JsonUtility.ToJson(TimingSummary),this);}
            double now=Time.realtimeSinceStartupAsDouble;if(now>=nextStats){EncodedFps=(EncodedFrames-windowFrames)/(now-(nextStats-1));windowFrames=EncodedFrames;nextStats=now+1;}
        }
        void StartOutput()
        {
            stopOutput=false;outputThread=new Thread(()=>{while(!stopOutput){try{if(!DrainEncoded())Thread.Sleep(1);}catch(Exception e){outputError=e.Message;break;}}}){IsBackground=true,Name="PhantomLab encoder output"};outputThread.Start();
        }
        void StopOutput(){stopOutput=true;if(outputThread!=null){outputThread.Join();outputThread=null;}}
        bool DrainEncoded()
        {
            bool read=false;
            for(int i=0;i<4;i++)
            {
                int result=NativeApi.plr_encoder_read_timed(encoder,encoded,encoded.Length,out int count,out long pts,out uint id,out int key,out var timing);
                if(result==0)break;if(result<0){outputError="Native encoder output failed.";break;}read=true;
                VideoFrameView view=null;if(displayVersion==2&&(!frameViews.TryRemove(id,out view)||view==null)){NativeApi.plr_encoder_keyframe(encoder);continue;}
                var bytes=new byte[count];Buffer.BlockCopy(encoded,0,bytes,0,count);media.Enqueue(new EncodedVideoFrame{bytes=bytes,ptsUs=pts,id=id,keyframe=key!=0,view=view});Interlocked.Increment(ref outputFrames);
                lock(outputGate){if(outputTimings.Count>=512)outputTimings.Dequeue();outputTimings.Enqueue(new KeyValuePair<uint,EncoderTiming>(id,timing));}
            }
            return read;
        }
        // Allows controlled A/B profiling on the same live session, with no UI or protocol changes.
        internal void ConfigureLatencyForValidation(bool worker,bool commit)
        {
            StopOutput();workerDrain=worker;earlyCommit=commit;if(encoder!=IntPtr.Zero)NativeApi.plr_encoder_early_commit(encoder,commit?1:0);if(worker&&State==RemoteState.Connected)StartOutput();
        }
        void Fail(string error){if(State==RemoteState.Failed)return;Error=error;State=RemoteState.Failed;if(signal?.Connected==true)signal.Send(new RemoteSignal{type="native-error",payload=error});ReleaseMedia();Debug.LogWarning("[PhantomLab.Remote.Native] "+error,this);}
        void ReleaseMedia()
        {
            StopOutput();lock(outputGate)outputTimings.Clear();
            ReleaseInput();input?.Dispose();input=null;Tracking=null;Capabilities=null;media?.Dispose();media=null;
            trackingLogState=-1;nextTrackingLog=0;
            if(encoder!=IntPtr.Zero)NativeApi.plr_encoder_close(encoder);encoder=IntPtr.Zero;
            if(capture!=null){CaptureVisibility?.Invoke(capture.First,false);CaptureVisibility?.Invoke(capture.Last,false);capture.Dispose();capture=null;}
            frameViews.Clear();viewOrder.Clear();
        }
        public void StopHosting(){if(!started)return;started=false;RenderPipelineManager.endCameraRendering-=AfterCamera;Camera.onPostRender-=AfterBuiltin;Application.onBeforeRender-=BeforeRender;RenderPipelineManager.beginCameraRendering-=BeforeSrpCamera;Camera.onPreCull-=BeforeBuiltinCamera;signal?.Dispose();signal=null;ReleaseMedia();Application.targetFrameRate=oldFps;QualitySettings.vSyncCount=oldVsync;Application.runInBackground=oldBackground;State=RemoteState.Stopped;}
        void OnDestroy()=>StopHosting();
    }
}
