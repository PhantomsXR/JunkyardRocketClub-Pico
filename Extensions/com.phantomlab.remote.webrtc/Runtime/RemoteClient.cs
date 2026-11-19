using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR;

namespace PhantomLab.Remote
{
    public sealed class RemoteClient : RemoteClientSession
    {
        public bool opticalSeeThrough=true;
        public bool microphoneEnabled;
        public RemoteSettings settings=new RemoteSettings();
        public RemotePeer Peer {get;private set;}
        public override string Error {get;protected set;}
        public override RemoteState State {get=>Peer?Peer.State:RemoteState.Stopped;protected set{}}
        public event Action<RemoteTracking> TrackingSent;
        public event Action<Texture> VideoReceived;
        public Func<Camera,Transform,IRemoteTrackingSource> TrackingFactory;
        public Func<Unity.WebRTC.AudioStreamTrack> OutgoingAudioFactory;
        IRemoteTrackingSource tracking;
        RemoteStereoDisplay display;
        RemoteMicrophone microphone;
        AudioSource audio;
        Camera camera;
        float heartbeat,lastPong,lastSnapshot,lastTracking;uint lastButtons;
        bool preparing,negotiated;
        RemoteCapabilities capabilities;
        public override async Task Connect(Camera camera,Transform trackingOrigin,string trustedInvite,string code)
        {
            if(Peer)throw new InvalidOperationException("Disconnect before pairing again.");
            settings.Validate();this.camera=camera;tracking=TrackingFactory!=null?TrackingFactory(camera,trackingOrigin):new RemoteTrackingSource(camera,trackingOrigin);
            var signal=new RemoteSignaling();Peer=gameObject.AddComponent<RemotePeer>();Peer.Prepare(signal,false,settings);Peer.Signal+=OnSignal;Peer.Data+=OnData;
            Peer.Video+=texture=>{display.SetVideo(texture);VideoReceived?.Invoke(texture);};
            Peer.Audio+=track=>audio=RemoteAudioPlayback.Create(transform,track);
            display=gameObject.AddComponent<RemoteStereoDisplay>();display.Prepare(camera);Error=null;
            Application.onBeforeRender+=BeforeRender;lastPong=Time.realtimeSinceStartup;
            try{await signal.Connect(RemoteInvite.Parse(trustedInvite),code);}
            catch(Exception e){Error=e.Message;Disconnect();throw;}
        }
        void OnSignal(RemoteSignal message)
        {
            if(message.type=="stream")
            {
                try{var description=JsonUtility.FromJson<RemoteStreamDescription>(message.payload);description.Validate(capabilities);Peer.SetVideoLevel(description.h264Level);display.SetHeaderFraction(description.HeaderFraction);}
                catch(Exception e){Peer.Fail(e.Message);}return;
            }
            if(message.type!="paired"){Peer.Fail("Unexpected host handshake.");return;}
            if(preparing){Peer.Fail("Duplicate pairing handshake.");return;}preparing=true;StartCoroutine(Negotiate());
        }
        IEnumerator Negotiate()
        {
            float deadline=Time.realtimeSinceStartup+20;
            while(true)
            {
                bool available;
                try{available=tracking.TryCapabilities(opticalSeeThrough,out capabilities);}
                catch(Exception e){Peer.Fail("XR capability negotiation failed: "+e.Message);yield break;}
                if(available)break;
                if(Time.realtimeSinceStartup>deadline){Peer.Fail("No running XR display with valid per-eye projection.");yield break;}
                yield return null;
            }
            if(microphoneEnabled){microphone=gameObject.AddComponent<RemoteMicrophone>();yield return microphone.Prepare();if(microphone.Error!=null)Error=microphone.Error;}
            try
            {
                Peer.CreateConnection(null,OutgoingAudioFactory!=null?OutgoingAudioFactory():microphone?.Track);
                Peer.SendSignal(new RemoteSignal{type="capabilities",payload=JsonUtility.ToJson(capabilities)});negotiated=true;
            }
            catch(Exception e){Peer.Fail(e.Message);}
        }
        void OnData(byte[] bytes,bool reliable)
        {
            if(bytes[0]==RemoteWire.Frame){display.Put(RemoteWire.DecodeFrame(bytes));return;}
            if(bytes[0]==RemoteWire.Pong){lastPong=Time.realtimeSinceStartup;return;}
            if(bytes[0]==RemoteWire.Haptic&&reliable&&bytes.Length==10)
            {
                float amplitude=BitConverter.ToSingle(bytes,2),duration=BitConverter.ToSingle(bytes,6);
                if(bytes[1]>1||!float.IsFinite(amplitude)||amplitude<0||amplitude>1||!float.IsFinite(duration)||duration<0||duration>2)throw new InvalidOperationException("Invalid haptic command.");
                InputDevices.GetDeviceAtXRNode(bytes[1]==0?XRNode.LeftHand:XRNode.RightHand).SendHapticImpulse(0,amplitude,duration);return;
            }
            throw new InvalidOperationException("Unexpected host data.");
        }
        void Update()
        {
            if(!Peer)return;
            if(Peer.State==RemoteState.Failed){Error=Peer.Error;display.Clear();return;}
            if(!negotiated||Peer.State!=RemoteState.Connected)return;
            float now=Time.realtimeSinceStartup;
            if(now-heartbeat>1){heartbeat=now;Peer.Send(new[]{RemoteWire.Ping},true);}
            if(now-lastPong>10)Peer.Fail("Remote host heartbeat timed out.");
            UpdateViews();
            SendTracking();
        }
        void SendTracking()
        {
            if(!Peer||Peer.State!=RemoteState.Connected||Time.realtimeSinceStartup-lastTracking<1f/120)return;
            lastTracking=Time.realtimeSinceStartup;var state=tracking.Capture();var bytes=RemoteWire.Encode(state);Peer.Send(bytes);TrackingSent?.Invoke(state);
            if(!state.headTracked)display.Clear();
            uint buttons=(state.left.trigger>.5f?1u:0)|(state.right.trigger>.5f?2u:0)|(state.left.buttons<<2)|(state.right.buttons<<10);
            if(buttons!=lastButtons||Time.realtimeSinceStartup-lastSnapshot>.1f)
            {lastButtons=buttons;lastSnapshot=Time.realtimeSinceStartup;Peer.Send(bytes,true);}
        }
        [BeforeRenderOrder(20000)]void BeforeRender()
        {
            if(!negotiated||!Peer||Peer.State!=RemoteState.Connected)return;
            UpdateViews();
            SendTracking();
        }
        void UpdateViews()
        {
            // XR providers raise onBeforeRender for late latching. Also initialize
            // each Update, since non-XR Editor/phone runtimes may not raise it.
            if(tracking.TryViews(out var left,out var lp,out var right,out var rp,out _,out _))display.UpdateViews(left,lp,right,rp);
        }
        public override void Disconnect()
        {
            StopAllCoroutines();Application.onBeforeRender-=BeforeRender;tracking?.Dispose();tracking=null;
            microphone?.Detach();if(Peer){Peer.Stop();Destroy(Peer);Peer=null;}
            if(microphone)Destroy(microphone);if(audio)Destroy(audio.gameObject);if(display)Destroy(display);
            microphone=null;audio=null;display=null;capabilities=null;preparing=false;negotiated=false;lastButtons=0;
        }
        void OnDestroy()=>Disconnect();
    }
}
