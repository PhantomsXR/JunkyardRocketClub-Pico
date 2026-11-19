using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.WebRTC;

namespace PhantomLab.Remote
{

    // One owner pumps WebRTC textures, even in an in-process two-peer test.
    internal sealed class RemoteWebRtcPump : MonoBehaviour
    {
        static RemoteWebRtcPump instance;
        int users;
        IEnumerator updater;int lastFrame=-1;
        internal static Camera LastHostCamera;
        internal static event Action BeforeUpdate;
        internal static void Acquire()
        {
            if(!instance){var go=new GameObject("XR Remote WebRTC pump");DontDestroyOnLoad(go);instance=go.AddComponent<RemoteWebRtcPump>();instance.updater=WebRTC.Update();instance.updater.MoveNext();RenderPipelineManager.endContextRendering+=instance.EndFrame;Camera.onPostRender+=instance.EndBuiltin;}
            instance.users++;
        }
        internal static void Release(){if(instance&&--instance.users==0){Destroy(instance.gameObject);instance=null;}}
        void EndFrame(ScriptableRenderContext context,List<Camera> cameras)=>Step();
        void EndBuiltin(Camera camera){if(GraphicsSettings.currentRenderPipeline==null&&(!LastHostCamera||camera==LastHostCamera))Step();}
        void Step(){if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;BeforeUpdate?.Invoke();updater.MoveNext();}
        void OnDestroy(){RenderPipelineManager.endContextRendering-=EndFrame;Camera.onPostRender-=EndBuiltin;(updater as IDisposable)?.Dispose();}
    }

    public sealed class RemotePeer : MonoBehaviour
    {
        public RemoteState State {get;private set;}
        public string Error {get;private set;}
        public RTCPeerConnection Connection {get;private set;}
        public RTCDataChannel Fast {get;private set;}
        public RTCDataChannel Reliable {get;private set;}
        public bool IsHost {get;private set;}
        public event Action<byte[],bool> Data;
        public event Action<Texture> Video;
        public event Action<AudioStreamTrack> Audio;
        public event Action<RemoteSignal> Signal;
        readonly List<MediaStreamTrack> ownedTracks=new List<MediaStreamTrack>();
        readonly List<RTCIceCandidateInit> pendingIce=new List<RTCIceCandidateInit>();
        readonly Queue<RemoteSignal> descriptions=new Queue<RemoteSignal>();
        RemoteSignaling signaling;
        bool pumping,processing,remoteSet,closing;
        float lastConnectedTime;
        float negotiationStarted;
        RemoteSettings settings;
        int videoLevel;
        public void Prepare(RemoteSignaling signaling,bool host,RemoteSettings settings)
        {
            if(State!=RemoteState.Stopped)throw new InvalidOperationException("Remote peer already started.");
            this.signaling=signaling;IsHost=host;this.settings=settings;videoLevel=settings.h264Level;closing=false;Error=null;
            RemoteWebRtcPump.Acquire();pumping=true;State=RemoteState.Pairing;
            signaling.Message+=OnSignal;
        }
        public void SendSignal(RemoteSignal signal)=>signaling?.Send(signal);
        public void SetVideoLevel(int level)=>videoLevel=level;
        public void CreateConnection(Texture outgoingVideo=null,AudioStreamTrack outgoingAudio=null)
        {
            if(Connection!=null)throw new InvalidOperationException("Connection already created.");
            var config=new RTCConfiguration{iceServers=Array.Empty<RTCIceServer>()};
            Connection=new RTCPeerConnection(ref config);State=RemoteState.Negotiating;
            Connection.OnIceCandidate=c=>signaling.Send(new RemoteSignal{type="ice",payload=c.Candidate,mid=c.SdpMid,line=c.SdpMLineIndex??0});
            Connection.OnConnectionStateChange=s=>
            {
                if(closing)return;
                if(s==RTCPeerConnectionState.Connected){State=RemoteState.Connected;lastConnectedTime=Time.realtimeSinceStartup;}
                else if(s==RTCPeerConnectionState.Failed||s==RTCPeerConnectionState.Closed)Fail("WebRTC connection "+s);
            };
            Connection.OnDataChannel=Bind;
            Connection.OnTrack=e=>
            {
                if(e.Track is VideoStreamTrack video){ownedTracks.Add(video);video.OnVideoReceived+=texture=>Video?.Invoke(texture);}
                else if(e.Track is AudioStreamTrack audio){ownedTracks.Add(audio);Audio?.Invoke(audio);}
            };
            if(IsHost)
            {
                if(!outgoingVideo)throw new ArgumentException("Host requires a stereo render texture.");
                var track=new VideoStreamTrack(outgoingVideo);ownedTracks.Add(track);
                var video=Connection.AddTransceiver(track,new RTCRtpTransceiverInit{direction=RTCRtpTransceiverDirection.SendOnly});
                var codecs=VideoCodecs(true);
                if(codecs.Length==0)throw new NotSupportedException("H.264 encoder is unavailable on this device.");
                Check(video.SetCodecPreferences(codecs));
                var parameters=video.Sender.GetParameters();
                foreach(var e in parameters.encodings){e.maxFramerate=(uint)settings.framesPerSecond;e.maxBitrate=(ulong)settings.bitrateMbps*1000000;e.minBitrate=2000000;}
                Check(video.Sender.SetParameters(parameters));
                Bind(Connection.CreateDataChannel("tracking",new RTCDataChannelInit{ordered=false,maxRetransmits=0}));
                Bind(Connection.CreateDataChannel("control",new RTCDataChannelInit{ordered=true}));
            }
            else
            {
                var codecs=VideoCodecs(false);
                if(codecs.Length==0)throw new NotSupportedException("H.264 decoder is unavailable on this device.");
            }
            RTCRtpTransceiver audioTransceiver=null;
            if(outgoingAudio!=null)
            {
                ownedTracks.Add(outgoingAudio);
                if(IsHost)audioTransceiver=Connection.AddTransceiver(outgoingAudio,new RTCRtpTransceiverInit{direction=RTCRtpTransceiverDirection.SendRecv});
                else
                {
                    // An answerer's AddTrack transceiver can be associated with
                    // the remote offer. A pre-created AddTransceiver would leave
                    // an extra unassociated sender and negotiate recvonly audio.
                    Connection.AddTrack(outgoingAudio);
                    audioTransceiver=Connection.GetTransceivers().First(t=>t.Sender.Track?.Id==outgoingAudio.Id);
                }
            }
            else if(IsHost)audioTransceiver=Connection.AddTransceiver(TrackKind.Audio,new RTCRtpTransceiverInit{direction=RTCRtpTransceiverDirection.RecvOnly});
            var audioCodecs=RTCRtpSender.GetCapabilities(TrackKind.Audio).codecs.Where(c=>c.mimeType.Equals("audio/opus",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(audioCodecs.Length==0)throw new NotSupportedException("Opus audio is unavailable.");if(audioTransceiver!=null)Check(audioTransceiver.SetCodecPreferences(audioCodecs));
        }
        void Bind(RTCDataChannel channel)
        {
            if(channel.Label=="tracking"&&Fast==null)Fast=channel;
            else if(channel.Label=="control"&&Reliable==null)Reliable=channel;
            else{channel.Close();channel.Dispose();return;}
            bool reliable=channel.Label=="control";
            channel.OnMessage=bytes=>
            {
                if(closing||State==RemoteState.Failed)return;
                if(bytes.Length==0||bytes.Length>RemoteWire.MaxPacket){Fail("Data packet limit exceeded.");return;}
                try{Data?.Invoke(bytes,reliable);}catch(Exception e){Fail(e.Message);}
            };
        }
        public bool Send(byte[] bytes,bool reliable=false)
        {
            var channel=reliable?Reliable:Fast;
            if(bytes==null||bytes.Length>RemoteWire.MaxPacket)throw new ArgumentException("Invalid remote packet.");
            if(channel==null||channel.ReadyState!=RTCDataChannelState.Open)return false;
            if(channel.BufferedAmount>(reliable?64*1024ul:8192ul)){if(reliable)Fail("Reliable control channel stalled.");return false;}
            channel.Send(bytes);return true;
        }
        public void Offer()=>StartCoroutine(LocalDescription(true));
        IEnumerator LocalDescription(bool offer)
        {
            var op=offer?Connection.CreateOffer():Connection.CreateAnswer();yield return op;
            if(op.IsError){Fail(op.Error.message);yield break;}
            var description=op.Desc;
            // Unity 3.0.0's Apple capability factory hard-codes level 3.1 even
            // when VideoToolbox supports larger frames. Keep native codec
            // preferences intact; negotiate the explicitly selected level in SDP.
            description.sdp=Regex.Replace(description.sdp,"profile-level-id=([0-9a-fA-F]{4})[0-9a-fA-F]{2}",m=>"profile-level-id="+m.Groups[1].Value+videoLevel.ToString("x2"));
            var local=Connection.SetLocalDescription(ref description);yield return local;
            if(local.IsError){Fail(local.Error.message);yield break;}
            signaling.Send(new RemoteSignal{type=offer?"offer":"answer",payload=description.sdp});
        }
        void OnSignal(RemoteSignal message)
        {
            if(State==RemoteState.Failed)return;
            if(message.type=="ice")
            {
                if(message.payload==null||message.payload.Length>2048||message.mid?.Length>128||message.line<0||message.line>16){Fail("Invalid ICE candidate.");return;}
                var candidate=new RTCIceCandidateInit{candidate=message.payload,sdpMid=message.mid,sdpMLineIndex=message.line};
                if(!remoteSet){if(pendingIce.Count>=64){Fail("ICE queue exceeded.");return;}pendingIce.Add(candidate);}
                else AddIce(candidate);
            }
            else if(message.type=="offer"||message.type=="answer")
            {
                if(descriptions.Count>=2||message.type=="offer"&&IsHost||message.type=="answer"&&!IsHost){Fail("Unexpected SDP.");return;}
                descriptions.Enqueue(message);
            }
            else{if(message.type=="paired"){State=RemoteState.Negotiating;negotiationStarted=Time.realtimeSinceStartup;}Signal?.Invoke(message);}
        }
        void AddIce(RTCIceCandidateInit init){using var candidate=new RTCIceCandidate(init);Connection.AddIceCandidate(candidate);}
        IEnumerator RemoteDescription(RemoteSignal message)
        {
            processing=true;
            if(Connection==null){Fail("SDP arrived before capability negotiation.");processing=false;yield break;}
            var desc=new RTCSessionDescription{type=message.type=="offer"?RTCSdpType.Offer:RTCSdpType.Answer,sdp=message.payload};
            var op=Connection.SetRemoteDescription(ref desc);yield return op;
            if(op.IsError){Fail(op.Error.message);processing=false;yield break;}
            remoteSet=true;foreach(var candidate in pendingIce)AddIce(candidate);pendingIce.Clear();
            if(!IsHost)
            {
                foreach(var t in Connection.GetTransceivers())
                {
                    var kind=t.Receiver.Track.Kind;
                    var codecs=kind==TrackKind.Video?VideoCodecs(false):RTCRtpReceiver.GetCapabilities(kind).codecs.Where(c=>c.mimeType.Equals("audio/opus",StringComparison.OrdinalIgnoreCase)).ToArray();
                    Check(t.SetCodecPreferences(codecs));
                }
            }
            if(message.type=="offer")yield return LocalDescription(false);
            processing=false;
        }
        void Update()
        {
            if(closing||signaling==null)return;
            signaling.Tick();
            if(signaling.Error!=null){Fail(signaling.Error);return;}
            if(State==RemoteState.Negotiating&&Time.realtimeSinceStartup-negotiationStarted>30){Fail("XR Remote negotiation timed out.");return;}
            if(State==RemoteState.Connected&&Connection.ConnectionState==RTCPeerConnectionState.Disconnected&&Time.realtimeSinceStartup-lastConnectedTime>5)Fail("Remote peer disconnected.");
            else if(State==RemoteState.Connected&&Connection.ConnectionState==RTCPeerConnectionState.Connected)lastConnectedTime=Time.realtimeSinceStartup;
            if(!processing&&descriptions.Count>0)StartCoroutine(RemoteDescription(descriptions.Dequeue()));
        }
        static void Check(RTCError e){if(e.errorType!=RTCErrorType.None)throw new InvalidOperationException(e.message);}
        RTCRtpCodecCapability[] VideoCodecs(bool sending)
        {
            var codecs=(sending?RTCRtpSender.GetCapabilities(TrackKind.Video):RTCRtpReceiver.GetCapabilities(TrackKind.Video)).codecs
                .Where(c=>c.mimeType.Equals("video/H264",StringComparison.OrdinalIgnoreCase)).ToArray();
            return codecs;
        }
        static void Check(RTCErrorType e){if(e!=RTCErrorType.None)throw new InvalidOperationException("WebRTC: "+e);}
        public void Fail(string reason){if(State==RemoteState.Failed||closing)return;Error=reason;State=RemoteState.Failed;}
        public void Stop()
        {
            if(closing)return;closing=true;StopAllCoroutines();
            if(signaling!=null){signaling.Message-=OnSignal;signaling.Dispose();signaling=null;}
            Fast?.Close();Reliable?.Close();Connection?.Close();Fast?.Dispose();Reliable?.Dispose();
            foreach(var track in ownedTracks)track.Dispose();ownedTracks.Clear();Connection?.Dispose();
            Connection=null;Fast=null;Reliable=null;pendingIce.Clear();descriptions.Clear();remoteSet=false;processing=false;
            if(pumping){pumping=false;RemoteWebRtcPump.Release();}State=RemoteState.Stopped;closing=false;
        }
        void OnDestroy()=>Stop();
    }
}
