using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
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
    public sealed class NativeRemoteClient : RemoteClientSession
    {
        public override RemoteState State {get;protected set;}public override string Error {get;protected set;}
        RemoteSignaling signal;NativeTransport media;UdpClient reserved;Camera camera;IntPtr decoder;Texture2D texture,poseTexture;GameObject surface;Material material;Mesh mesh;
        NativeConfiguration config;readonly Dictionary<string,string> codecs=new Dictionary<string,string>();readonly Dictionary<string,bool> lowLatency=new Dictionary<string,bool>();
        readonly StringBuilder errorText=new StringBuilder(1024);double heartbeat,lastHost,deadline;long displayedPts;int decodedFrames,generation;bool connected;double lastPresented;
        public DecoderStatistics DecoderStats {get;private set;}
        public long DisplayedPtsUs=>displayedPts;public int DecodedFrames=>decodedFrames;
        public Func<Camera,Transform,IRemoteTrackingSource> TrackingFactory;
        IRemoteTrackingSource tracking;RemoteCapabilities streamViews;double nextTracking,nextTrackingLog,nextTelemetry,telemetryTime;int previousDecoded;ulong previousLatched;
        int trackingLogState=-1;NativeVideoFeed feed;int previousReceived,previousFed;
        readonly float[] frameRotation=new float[4];readonly ConcurrentDictionary<long,VideoFrameView> receivedViews=new ConcurrentDictionary<long,VideoFrameView>();readonly Queue<long> receivedOrder=new Queue<long>();
        readonly Dictionary<ulong,double> sentTracking=new Dictionary<ulong,double>();readonly Queue<ulong> sentOrder=new Queue<ulong>();
        public double RttMilliseconds {get;private set;}=-1;public double TrackingToTextureMilliseconds {get;private set;}=-1;public double PresentedFps {get;private set;}
        public override async Task Connect(Camera camera,Transform origin,string invite,string code)
        {
            if(State!=RemoteState.Stopped)throw new InvalidOperationException("Disconnect before native pairing.");
            this.camera=camera;Error=null;int attempt=++generation;
            try
            {
                if(Application.platform!=RuntimePlatform.Android||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.OpenGLES3)throw new NotSupportedException("Native XR client requires Android OpenGLES3. Use the dedicated client profile; Vulkan is not supported by this first backend.");
                var sizes=SelectCodecs();if(sizes.Count==0)throw new NotSupportedException("No hardware H.264 decoder supports the native 60fps modes.");
#if UNITY_ANDROID && !UNITY_EDITOR
                using(var bridge=new AndroidJavaClass("com.phantomlab.remote.NativeVideo"))bridge.CallStatic("initialize");
#endif
                if(NativeApi.plr_abi()!=NativeApi.Abi||(NativeApi.plr_features()&19)!=19)throw new NotSupportedException("Incompatible native media plugin.");
                tracking=TrackingFactory!=null?TrackingFactory(camera,origin):new RemoteTrackingSource(camera,origin);
                if(!tracking.TryCapabilities(true,out streamViews))throw new InvalidOperationException("Headset XR views are not ready for tracked interaction.");
                reserved=new UdpClient(new IPEndPoint(IPAddress.Any,0));var offer=new NativeOffer{port=((IPEndPoint)reserved.Client.LocalEndPoint).Port,sizes=sizes.ToArray(),trackingVersion=1,displayVersion=2,stereo=true,views=streamViews};
                State=RemoteState.Pairing;signal=new RemoteSignaling();signal.Message+=OnSignal;await signal.Connect(RemoteInvite.Parse(invite),code);if(attempt!=generation)return;
                signal.Send(new RemoteSignal{type="native-offer",payload=JsonUtility.ToJson(offer)});State=RemoteState.Negotiating;deadline=Time.realtimeSinceStartupAsDouble+20;lastHost=Time.realtimeSinceStartupAsDouble;
                RenderPipelineManager.beginCameraRendering+=BeforeCamera;Camera.onPreRender+=BeforeBuiltin;Application.onBeforeRender+=BeforeRender;
            }
            catch(Exception e){if(attempt!=generation)return;Disconnect();Error=e.Message;State=RemoteState.Failed;Debug.LogWarning("[PhantomLab.Remote.Native] Connection failed: "+e,this);throw;}
        }
        List<NativeVideoSize> SelectCodecs()
        {
            var sizes=new List<NativeVideoSize>();
#if UNITY_ANDROID && !UNITY_EDITOR
            using var list=new AndroidJavaObject("android.media.MediaCodecList",1);
            foreach(var codec in list.Call<AndroidJavaObject[]>("getCodecInfos"))using(codec)
            {
                if(codec.Call<bool>("isEncoder")||!codec.Call<bool>("isHardwareAccelerated")||Array.IndexOf(codec.Call<string[]>("getSupportedTypes"),"video/avc")<0)continue;
                using var caps=codec.Call<AndroidJavaObject>("getCapabilitiesForType","video/avc");using var video=caps.Call<AndroidJavaObject>("getVideoCapabilities");string name=codec.Call<string>("getName");
                foreach(var size in new[]{new NativeVideoSize{width=2560,height=800},new NativeVideoSize{width=2560,height=720},new NativeVideoSize{width=1920,height=608},new NativeVideoSize{width=1280,height=400}})
                {string key=size.width+"x"+size.height;if(codecs.ContainsKey(key))continue;bool supported;
                    try{supported=video.Call<bool>("areSizeAndRateSupported",size.width,size.height,60d);}catch(AndroidJavaException){continue;}
                    if(!supported)continue;codecs[key]=name;lowLatency[key]=caps.Call<bool>("isFeatureSupported","low-latency");sizes.Add(size);}
            }
#endif
            return sizes;
        }
        void OnSignal(RemoteSignal message)
        {
            try
            {
                if(message.type=="paired")return;
                if(message.type=="native-heartbeat"){lastHost=Time.realtimeSinceStartupAsDouble;if(!string.IsNullOrEmpty(message.payload)){var ping=JsonUtility.FromJson<NativeHeartbeat>(message.payload);if(ping!=null&&ping.clientTime>0&&ping.clientTime<=lastHost)RttMilliseconds=(lastHost-ping.clientTime)*1000;}return;}
                if(message.type=="native-error"){Fail(message.payload??"Native host failed.");return;}
                if(message.type!="native-stream"||config!=null)throw new InvalidOperationException("Unexpected native media handshake.");
                config=JsonUtility.FromJson<NativeConfiguration>(message.payload);config.Validate();if(config.displayVersion!=2||!config.stereo)throw new NotSupportedException("Update both host and client for per-eye XR streaming.");if(config.trackingVersion!=1)throw new NotSupportedException("Host does not support tracked interaction; update the Remote host.");if(!codecs.ContainsKey(config.width+"x"+config.height))throw new NotSupportedException("Host chose a hardware decode mode that was not offered.");
                var video=Convert.FromBase64String(config.videoKey);var feedback=Convert.FromBase64String(config.feedbackKey);
                media=new NativeTransport(false,video,feedback,config.videoSsrc,config.feedbackSsrc,config.bitrate,0,reserved);reserved=null;if(!signal.Connected)throw new InvalidOperationException("Host disconnected during media negotiation.");media.SetPeer(signal.RemoteAddress,config.port);Array.Clear(video,0,video.Length);Array.Clear(feedback,0,feedback.Length);config.videoKey=config.feedbackKey=null;
            }
            catch(Exception e){Fail(e.Message);}
        }
        void Update(){try{Tick();}catch(Exception e){Fail(e.Message);}}
        void Tick()
        {
            if(signal==null||State==RemoteState.Failed||State==RemoteState.Pairing)return;signal.Tick();if(signal==null)return;if(signal.Error!=null){Fail(signal.Error);return;}
            double now=Time.realtimeSinceStartupAsDouble;if(now-heartbeat>1){heartbeat=now;signal.Send(new RemoteSignal{type="native-heartbeat",payload=JsonUtility.ToJson(new NativeHeartbeat{clientTime=now})});}
            if(now-lastHost>10){Fail("Native host heartbeat timed out.");return;}
            if(connected&&now-lastPresented>3){Fail("Native video presentation stalled.");return;}
            if(!connected&&now>deadline){Fail("Native decoder did not present its first frame.");return;}
            if(media==null)return;if(media.Error!=null){Fail(media.Error);return;}
            SendTracking();UpdateViews();
            if(feed?.Error!=null){Fail(feed.Error);return;}
            if(decoder==IntPtr.Zero)
            {
                for(int i=0;i<4&&media.TryRead(out var frame);i++)
                {
                    if(!frame.keyframe){media.RequestKeyframe();continue;}byte[] sps=null,pps=null;
                    foreach(var nal in RtpH264.Nals(frame.bytes)){int type=nal[0]&31;if(type==7)sps=Annex(nal);if(type==8)pps=Annex(nal);}
                    if(sps==null||pps==null){media.RequestKeyframe();continue;}
                    string mode=config.width+"x"+config.height;decoder=NativeApi.plr_decoder_create(config.width,config.height,codecs[mode],sps,sps.Length,pps,pps.Length,lowLatency[mode]?1:0);
                    if(decoder==IntPtr.Zero){Fail("Native MediaCodec decoder creation failed.");return;}
                    feed=new NativeVideoFeed(media,frame,SubmitFrame,AcceptedFrame);break;
                }
            }
            if(decoder==IntPtr.Zero)return;errorText.Clear();int status=NativeApi.plr_decoder_status(decoder,out ulong id,out long pts,out decodedFrames,errorText,errorText.Capacity);
            if(status<0){Fail(errorText.ToString());return;}if(status==2)media.RequestKeyframe();
            ulong poseId=NativeApi.plr_decoder_pose_texture(decoder);
            if(id!=0&&poseId!=0&&texture==null){texture=Texture2D.CreateExternalTexture(config.width,config.height,TextureFormat.RGBA32,false,true,new IntPtr((long)id));poseTexture=Texture2D.CreateExternalTexture(2,1,TextureFormat.RGBAFloat,false,true,new IntPtr((long)poseId));poseTexture.filterMode=FilterMode.Point;poseTexture.wrapMode=TextureWrapMode.Clamp;CreateSurface();}
            if(pts>0&&pts!=displayedPts)
            {
                lastPresented=now;displayedPts=pts;connected=true;State=RemoteState.Connected;if(surface)surface.SetActive(true);
                if(receivedViews.TryGetValue(pts,out var view)&&sentTracking.TryGetValue(((ulong)view.origin<<32)|view.trackingSequence,out var sent))TrackingToTextureMilliseconds=(now-sent)*1000;
            }
            if(connected&&now>=nextTelemetry){double elapsed=now-telemetryTime;if(elapsed>0){NativeApi.plr_decoder_stats(decoder,out var decoderStats);DecoderStats=decoderStats;PresentedFps=(decoderStats.latched-previousLatched)/elapsed;Debug.Log("[PhantomLab.Remote.Native] XR media "+config.width+"x"+config.height+", receivedFps="+((media.ReceivedVideoFrames-previousReceived)/elapsed).ToString("F1")+", fedFps="+(((feed?.FedFrames??0)-previousFed)/elapsed).ToString("F1")+", textureFps="+PresentedFps.ToString("F1")+", decodedFps="+((decodedFrames-previousDecoded)/elapsed).ToString("F1")+", rtpLost="+media.LostFrames+", receiveDrops="+media.QueuedVideoDrops+", feedRejected="+(feed?.RejectedFrames??0)+", decoder="+JsonUtility.ToJson(decoderStats)+", rttMs="+RttMilliseconds.ToString("F1")+", trackingToTextureMs="+TrackingToTextureMilliseconds.ToString("F1")+" (excludes compositor)",this);}telemetryTime=now;previousLatched=DecoderStats.latched;previousDecoded=decodedFrames;previousReceived=media.ReceivedVideoFrames;previousFed=feed?.FedFrames??0;nextTelemetry=now+5;}
        }
        int SubmitFrame(EncodedVideoFrame frame)
        {
            if(frame.view==null)return NativeApi.plr_decoder_push(decoder,frame.bytes,frame.bytes.Length,frame.ptsUs,frame.keyframe?1:0);
            frameRotation[0]=frame.view.x;frameRotation[1]=frame.view.y;frameRotation[2]=frame.view.z;frameRotation[3]=frame.view.w;
            return NativeApi.plr_decoder_push_view(decoder,frame.bytes,frame.bytes.Length,frame.ptsUs,frame.keyframe?1:0,frameRotation,frame.view.origin);
        }
        void AcceptedFrame(EncodedVideoFrame frame)
        {
            if(frame.view==null)return;receivedViews[frame.ptsUs]=frame.view;receivedOrder.Enqueue(frame.ptsUs);while(receivedOrder.Count>128)receivedViews.TryRemove(receivedOrder.Dequeue(),out _);
        }
        void SendTracking()
        {
            if(tracking==null||media==null||config?.trackingVersion!=1)return;
            double now=Time.realtimeSinceStartupAsDouble;if(now<nextTracking)return;nextTracking=now+1d/90;
            var state=tracking.Capture();media.SendTracking(RemoteWire.Encode(state));
            ulong stamp=((ulong)state.origin<<32)|state.sequence;sentTracking[stamp]=state.clientTime;sentOrder.Enqueue(stamp);while(sentOrder.Count>256)sentTracking.Remove(sentOrder.Dequeue());
            if(material)material.SetVector("_Origin",new Vector4(state.origin&65535,state.origin>>16,0,0));
            int logState=TrackingLog.State(state);
            if(now>=nextTrackingLog||trackingLogState!=logState){trackingLogState=logState;nextTrackingLog=now+10;Debug.Log("[PhantomLab.Remote.Native] XR uplink "+TrackingLog.Describe(state),this);}
        }
        [BeforeRenderOrder(20000)]void BeforeRender(){if(State!=RemoteState.Failed&&signal!=null)try{SendTracking();UpdateViews();}catch(Exception e){Fail(e.Message);}}
        void UpdateViews()
        {
            if(!material||tracking==null)return;
            if(tracking.TryViews(out var left,out var lp,out var right,out var rp,out _,out _))
            {
                material.SetMatrix("_LeftInvProjection",lp.inverse);material.SetMatrix("_RightInvProjection",rp.inverse);
                material.SetMatrix("_LeftToTracking",Matrix4x4.Rotate(left.rotation));material.SetMatrix("_RightToTracking",Matrix4x4.Rotate(right.rotation));
            }
        }
        static byte[] Annex(byte[] nal){var b=new byte[nal.Length+4];b[3]=1;Buffer.BlockCopy(nal,0,b,4,nal.Length);return b;}
        void CreateSurface()
        {
            var shader=Shader.Find("Hidden/PhantomLabRemote/NativeXR");if(!shader)throw new NotSupportedException("Native XR display shader is missing.");material=new Material(shader);material.SetTexture("_MainTex",texture);material.SetTexture("_FramePose",poseTexture);material.SetFloat("_Stereo",config.stereo?1:0);
            material.SetMatrix("_LeftSourceProjection",streamViews.leftProjection);material.SetMatrix("_RightSourceProjection",streamViews.rightProjection);
            material.SetMatrix("_LeftEyeToHead",Matrix4x4.Rotate(Quaternion.Inverse(streamViews.leftEye.rotation)));material.SetMatrix("_RightEyeToHead",Matrix4x4.Rotate(Quaternion.Inverse(streamViews.rightEye.rotation)));
            surface=new GameObject("Native Remote XR background");surface.layer=camera.gameObject.layer;surface.transform.SetParent(camera.transform,false);surface.transform.localPosition=Vector3.forward;
            mesh=new Mesh{name="Native Remote XR fullscreen"};mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
            surface.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=surface.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;surface.SetActive(false);UpdateViews();
        }
        void BeforeBuiltin(Camera c){if(GraphicsSettings.currentRenderPipeline==null&&c==camera&&decoder!=IntPtr.Zero){UpdateViews();if(material)material.SetFloat("_MonoEye",c.stereoActiveEye==Camera.MonoOrStereoscopicEye.Right?1:0);NativeApi.Issue(4,NativeApi.plr_decoder_submission(decoder,Time.frameCount));}}
        void BeforeCamera(ScriptableRenderContext context,Camera c){if(c!=camera||decoder==IntPtr.Zero)return;UpdateViews();if(material)material.SetFloat("_MonoEye",c.stereoActiveEye==Camera.MonoOrStereoscopicEye.Right?1:0);var command=new CommandBuffer{name="Native Remote decoder texture"};command.IssuePluginEventAndData(NativeApi.plr_render_event(),4,NativeApi.plr_decoder_submission(decoder,Time.frameCount));context.ExecuteCommandBuffer(command);command.Release();}
        void Fail(string error){Error=error;Disconnect();State=RemoteState.Failed;Debug.LogWarning("[PhantomLab.Remote.Native] "+error,this);}
        public override void Disconnect()
        {
            generation++;tracking?.Dispose();tracking=null;nextTracking=nextTrackingLog=0;trackingLogState=-1;Application.onBeforeRender-=BeforeRender;
            feed?.Dispose();feed=null;
            RenderPipelineManager.beginCameraRendering-=BeforeCamera;Camera.onPreRender-=BeforeBuiltin;signal?.Dispose();signal=null;reserved?.Dispose();reserved=null;media?.Dispose();media=null;
            if(surface)Destroy(surface);surface=null;if(material)Destroy(material);material=null;if(mesh)Destroy(mesh);mesh=null;if(texture)Destroy(texture);texture=null;if(poseTexture)Destroy(poseTexture);poseTexture=null;
            if(decoder!=IntPtr.Zero){NativeApi.plr_decoder_close(decoder);NativeApi.Issue(3,decoder);decoder=IntPtr.Zero;}
            receivedViews.Clear();receivedOrder.Clear();sentTracking.Clear();sentOrder.Clear();streamViews=null;previousDecoded=previousReceived=previousFed=0;previousLatched=0;DecoderStats=default;PresentedFps=0;telemetryTime=nextTelemetry=0;RttMilliseconds=TrackingToTextureMilliseconds=-1;connected=false;config=null;codecs.Clear();lowLatency.Clear();State=RemoteState.Stopped;displayedPts=0;
        }
        void OnDestroy()=>Disconnect();
    }
}
