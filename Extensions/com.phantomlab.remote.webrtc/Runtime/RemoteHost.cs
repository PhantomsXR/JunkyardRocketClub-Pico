using System;
using System.Collections;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;
using Unity.WebRTC;

namespace PhantomLab.Remote
{
    [DefaultExecutionOrder(-200)]
    public sealed class RemoteHost : MonoBehaviour
    {
        public RemoteSettings settings=new RemoteSettings();
        public RemotePeer Peer {get;private set;}
        public RemoteCapabilities Capabilities {get;private set;}
        public RemoteSettings NegotiatedSettings {get;private set;}
        public RemoteTracking Tracking {get;private set;}
        public bool TrackingFresh=>Tracking!=null&&Time.realtimeSinceStartup-lastTracking<settings.trackingTimeout&&Tracking.headTracked;
        public string PairingCode {get;private set;}
        public int Port {get;private set;}
        public string Fingerprint {get;private set;}
        public RemoteStereoCapture Capture {get;private set;}
        public event Action<RemoteCapabilities> DeviceConnected;
        public event Action<RemoteTracking> TrackingReceived;
        public Action<Camera,Camera> ConfigureCaptureCamera;
        public Func<AudioStreamTrack> OutgoingAudioFactory;
        public bool recoverDisconnectedClient=true;
        public string LastDisconnect {get;private set;}
        X509Certificate2 certificate;
        float restartAt;
        Camera source;Transform origin;RemoteInput input;RemoteGameAudio audio;
        AudioSource voice;AudioStreamTrack outgoingAudio;
        float lastTracking,lastHeartbeat;bool released,ready,stopping;
        int oldFrameRate,oldVsync;bool oldBackground;
        public string Invite(string address)=>new RemoteInvite(address,Port,Fingerprint).ToString();
        public void StartHosting(Camera source,Transform trackingOrigin,X509Certificate2 certificate,string pairingCode=null)
        {
            if(Peer)throw new InvalidOperationException("Stop the current remote session first.");
            if(!source||!trackingOrigin)throw new ArgumentNullException("Source camera and tracking origin are required.");
            settings.Validate();this.source=source;origin=trackingOrigin;this.certificate=certificate;PairingCode=pairingCode??RemoteInvite.CreateCode();Fingerprint=RemoteInvite.Fingerprint(certificate);
            var signal=new RemoteSignaling();
            try{signal.Listen(certificate,PairingCode,settings.signalingPort);}catch{signal.Dispose();throw;}
            Port=signal.Port;Peer=gameObject.AddComponent<RemotePeer>();Peer.Prepare(signal,true,settings);Peer.Signal+=OnSignal;Peer.Data+=OnData;
            oldFrameRate=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;oldBackground=Application.runInBackground;Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=settings.framesPerSecond;
            Application.onBeforeRender+=BeforeRender;RemoteWebRtcPump.BeforeUpdate+=PackFrame;lastHeartbeat=Time.realtimeSinceStartup;
        }
        void OnSignal(RemoteSignal message)
        {
            try
            {
                if(message.type=="paired")return;
                if(message.type!="capabilities"||Capabilities!=null)throw new InvalidOperationException("Unexpected remote handshake.");
                Capabilities=JsonUtility.FromJson<RemoteCapabilities>(message.payload);Capabilities.Validate();
                NegotiatedSettings=RemoteStreamDescription.Select(settings,Capabilities);Peer.SetVideoLevel(NegotiatedSettings.h264Level);
                Capture=new RemoteStereoCapture(source,origin,Capabilities,NegotiatedSettings,ConfigureCaptureCamera);
                RemoteWebRtcPump.LastHostCamera=Capture.Right;Capture.Right.depth=Capture.Left.depth+1;
                input=new RemoteInput();
                if(settings.gameAudio)
                {
                    if(OutgoingAudioFactory!=null)outgoingAudio=OutgoingAudioFactory();
                    else
                    {
                        var listener=source.GetComponent<AudioListener>();if(!listener)throw new InvalidOperationException("Remote game audio requires the source camera's AudioListener.");
                        audio=listener.gameObject.AddComponent<RemoteGameAudio>();outgoingAudio=audio.Prepare();
                    }
                }
                Peer.Audio+=OnVoice;Peer.CreateConnection(Capture.Texture,outgoingAudio);
                Peer.SendSignal(new RemoteSignal{type="stream",payload=JsonUtility.ToJson(RemoteStreamDescription.From(NegotiatedSettings))});Peer.Offer();
                DeviceConnected?.Invoke(Capabilities);ready=true;lastHeartbeat=Time.realtimeSinceStartup;
            }
            catch(Exception e){Peer.Fail(e.Message);}
        }
        void OnVoice(AudioStreamTrack track)
        {
            voice=RemoteAudioPlayback.Create(transform,track);
            var reference=voice.gameObject.AddComponent<RemoteAudioReference>();if(audio)audio.VoiceReference=reference;
        }
        void OnData(byte[] bytes,bool reliable)
        {
            if(bytes[0]==RemoteWire.Ping){lastHeartbeat=Time.realtimeSinceStartup;bytes[0]=RemoteWire.Pong;Peer.Send(bytes,true);return;}
            if(bytes[0]!=RemoteWire.Tracking)throw new InvalidOperationException("Unexpected client data.");
            var incoming=RemoteWire.DecodeTracking(bytes);
            if(Tracking!=null&&!RemoteWire.Newer(incoming.sequence,Tracking.sequence))return;
            Tracking=incoming;lastTracking=Time.realtimeSinceStartup;lastHeartbeat=lastTracking;
            if(!incoming.headTracked){ReleaseInput();return;}
            released=false;
            input.Apply(incoming);TrackingReceived?.Invoke(incoming);
        }
        void Update()
        {
            if(!Peer)return;
            if(Peer.State==RemoteState.Failed)
            {
                ReleaseInput();LastDisconnect=Peer.Error;
                if(recoverDisconnectedClient)
                {
                    if(restartAt==0)restartAt=Time.realtimeSinceStartup+2;
                    else if(Time.realtimeSinceStartup>=restartAt)
                    {var camera=source;var space=origin;var cert=certificate;var code=PairingCode;StopHosting();try{StartHosting(camera,space,cert,code);}catch(Exception e){Debug.LogError("XR Remote recovery failed: "+e.Message);}}
                }
                return;
            }
            if(ready&&Time.realtimeSinceStartup-lastHeartbeat>10){Peer.Fail("Remote heartbeat timed out.");ReleaseInput();}
            if(!TrackingFresh)ReleaseInput();
        }
        void LateUpdate(){if(ready&&TrackingFresh)Capture.Apply(Tracking);}
        void PackFrame()
        {
            if(ready&&TrackingFresh&&Peer.State==RemoteState.Connected)Peer.Send(RemoteWire.Encode(Capture.Pack(Tracking)));
        }
        void BeforeRender(){if(ready&&TrackingFresh)input?.BeforeRender();}
        void ReleaseInput(){if(released)return;released=true;input?.Release();Capture?.Clear();TrackingReceived?.Invoke(null);}
        public bool SendHaptic(bool left,float amplitude,float duration)
        {
            var bytes=new byte[10];bytes[0]=RemoteWire.Haptic;bytes[1]=left?(byte)0:(byte)1;
            Buffer.BlockCopy(BitConverter.GetBytes(Mathf.Clamp01(amplitude)),0,bytes,2,4);Buffer.BlockCopy(BitConverter.GetBytes(Mathf.Clamp(duration,0,2)),0,bytes,6,4);
            return Peer&&Peer.Send(bytes,true);
        }
        public void StopHosting()
        {
            if(stopping||!Peer)return;stopping=true;StopAllCoroutines();Application.onBeforeRender-=BeforeRender;
            RemoteWebRtcPump.BeforeUpdate-=PackFrame;if(Capture!=null&&RemoteWebRtcPump.LastHostCamera==Capture.Right)RemoteWebRtcPump.LastHostCamera=null;
            ReleaseInput();audio?.Detach();if(voice)Destroy(voice.gameObject);
            Peer.Stop();Destroy(Peer);Peer=null;input?.Dispose();input=null;
            Capture?.Dispose();Capture=null;if(audio)Destroy(audio);audio=null;outgoingAudio=null;
            Capabilities=null;NegotiatedSettings=null;Tracking=null;ready=false;released=false;restartAt=0;Application.targetFrameRate=oldFrameRate;QualitySettings.vSyncCount=oldVsync;Application.runInBackground=oldBackground;stopping=false;
        }
        void OnDestroy()=>StopHosting();
    }
}
