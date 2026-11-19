using XRObserver.Transport;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    [Serializable]public sealed class HeightVoiceMessage
    {public string type,id,token,audio;public int sequence,epoch;public double sentAt;}
    public sealed partial class HeightLanSession
    {
        sealed class VoicePeer
        {public ObserverTlsConnection socket;public string id;public int sequence=-1,epoch;public double opened,last,rateWindow;public int windowFrames;public HeightVoiceSendQueue outgoing;}
        ObserverTlsServer voiceServer;ObserverTlsConnection voiceConnection;readonly List<VoicePeer> voicePeers=new();
        readonly Dictionary<string,int> voiceEpochs=new(),heardVoiceEpochs=new(),heardVoiceSequences=new();
        string voiceInvite;bool voiceEnabled,voiceConnecting,voiceWelcomed;int voiceSequence,voiceGeneration;double voiceRetryAt,voiceHeartbeatAt;
        public bool VoiceConnected=>voiceEnabled&&Connected&&voiceWelcomed&&voiceConnection!=null&&!voiceConnection.Closed;
        public string VoiceError {get;private set;}
        public event Action<string,float[]> VoiceFrameReceived;
        int voiceFramesSent,voiceSendDrops;HeightVoiceSendQueue voiceOutgoing;
        public int VoiceFramesSent=>Volatile.Read(ref voiceFramesSent);public int VoiceFramesReceived {get;private set;}
        public int VoiceSendDrops=>voiceSendDrops+(voiceOutgoing?.Dropped??0);int retiredRelayDrops;public int VoiceRelayDrops=>retiredRelayDrops+voicePeers.Sum(p=>p.outgoing?.Dropped??0);public int VoiceSequenceGaps {get;private set;}
        public double VoiceRoundTripMilliseconds {get;private set;}=-1;public int VoiceRoundTripSamples {get;private set;}
        public void DiscardPendingVoice()=>voiceOutgoing?.ClearPending();
        public int VoiceReceiveQueueDrops=>voiceConnection?.RealtimeFramesDropped??0;
        public event Action<string,float[],int,int> VoicePacketReceived;
        string VoiceEndpoint()
        {if(IsPublic)return null;if(voiceServer==null)throw new InvalidOperationException("Room voice endpoint is not ready");return MakeInvite(advertisedAddress,voiceServer.Port,voiceServer.Fingerprint);}
        public void EnableVoice(bool enabled)
        {
            if(IsPublic||voiceEnabled==enabled)return;voiceEnabled=enabled;CloseVoiceClient();voiceRetryAt=0;
        }
        void CloseVoiceClient(){voiceGeneration++;voiceSendDrops+=voiceOutgoing?.Dropped??0;voiceOutgoing?.Dispose();voiceOutgoing=null;voiceConnection?.Dispose();voiceConnection=null;voiceWelcomed=false;heardVoiceEpochs.Clear();heardVoiceSequences.Clear();}
        void VoiceWelcome(string invite)
        {if(invite==voiceInvite)return;voiceInvite=invite;CloseVoiceClient();voiceRetryAt=0;}
        async Task ConnectVoice()
        {
            voiceConnecting=true;int generation=voiceGeneration;ObserverTlsConnection channel=null;
            try
            {
                // Reuse the authority address the player joined, not its advertised NIC.
                ParseInvite(connectingAddress,out var host,out _,out _);ParseInvite(voiceInvite,out _,out int port,out string pin);
                channel=await ObserverTlsConnection.Connect(host,port,pin,lifetime.Token);
                if(generation!=voiceGeneration||!voiceEnabled||!Connected||stopped){channel.Dispose();return;}
                channel.ConfigureRealtime();voiceWelcomed=false;heardVoiceEpochs.Clear();heardVoiceSequences.Clear();voiceConnection=channel;voiceOutgoing=new HeightVoiceSendQueue(channel.Send,()=>Interlocked.Increment(ref voiceFramesSent));await channel.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-hello-v1",id=ClientId,token=ResumeToken}));VoiceError=null;
            }
            catch(Exception e) when(e is IOException||e is System.Net.Sockets.SocketException||e is System.Security.Authentication.AuthenticationException||e is ArgumentException||e is TimeoutException||e is OperationCanceledException||e is ObjectDisposedException){channel?.Dispose();if(generation==voiceGeneration)VoiceError="语音连接暂不可用，正在重试";}
            finally{voiceConnecting=false;voiceRetryAt=clock.Elapsed.TotalSeconds+2;}
        }
        public Task SendVoiceFrame(float[] samples)
        {
            if(!VoiceConnected||voiceOutgoing==null||samples==null||samples.Length!=HeightVoiceCodec.Samples)return Task.CompletedTask;
            // Serialize/copy here, before the shared microphone frame is reused.
            var message=new HeightVoiceMessage{type="voice-frame-v1",sequence=++voiceSequence,audio=Convert.ToBase64String(HeightVoiceCodec.Encode(samples))};
            return voiceOutgoing.Enqueue("microphone",JsonUtility.ToJson(message));
        }
        void QueueVoice(VoicePeer target,HeightVoiceMessage message)
        {target.outgoing??=new HeightVoiceSendQueue(target.socket.Send);_ = target.outgoing.Enqueue(message.id,JsonUtility.ToJson(message));}
        void HandleVoiceServer(VoicePeer peer,string text,double now)
        {
            try
            {
                var m=JsonUtility.FromJson<HeightVoiceMessage>(text);if(m==null)throw new InvalidDataException();
                if(peer.id==null)
                {
                    if(m.type!="voice-hello-v1"||m.id==null||m.token==null||!credentials.TryGetValue(m.id,out var token)||token!=m.token||!room.State.members.Exists(p=>p.id==m.id&&p.connected)||!peers.Any(p=>p.id==m.id&&!p.socket.Closed))throw new InvalidDataException();
                    foreach(var old in voicePeers.Where(p=>p!=peer&&p.id==m.id))old.socket.Dispose();
                    peer.id=m.id;peer.epoch=voiceEpochs.TryGetValue(m.id,out int epoch)?epoch+1:1;voiceEpochs[m.id]=peer.epoch;peer.last=now;QueueVoice(peer,new HeightVoiceMessage{type="voice-welcome-v1"});return;
                }
                peer.last=now;
                if(m.type=="voice-ping-v1"){if(double.IsFinite(m.sentAt)&&m.sentAt>0)QueueVoice(peer,new HeightVoiceMessage{type="voice-pong-v1",sentAt=m.sentAt});return;}
                if(m.type!="voice-frame-v1"||m.sequence<=peer.sequence||!HeightVoiceCodec.TryPayload(m.audio,out _))return;
                if(now-peer.rateWindow>=1){peer.rateWindow=now;peer.windowFrames=0;}if(++peer.windowFrames>60)return;
                peer.sequence=m.sequence;
                // Never trust a claimed source ID or epoch in a microphone packet.
                var authenticated=new HeightVoiceMessage{type="voice-frame-v1",id=peer.id,sequence=m.sequence,epoch=peer.epoch,audio=m.audio};
                foreach(var target in voicePeers)if(target.id!=null&&target.id!=peer.id&&!target.socket.Closed)QueueVoice(target,authenticated);
            }
            catch(Exception e) when(e is ArgumentException||e is InvalidDataException||e is FormatException||e is NullReferenceException){peer.socket.Dispose();}
        }
        void HandleVoiceClient(string text)
        {
            try
            {
                var m=JsonUtility.FromJson<HeightVoiceMessage>(text);if(m==null)return;if(m.type=="voice-welcome-v1"){voiceWelcomed=true;voiceSequence=0;VoiceError=null;return;}
                if(voiceWelcomed&&m.type=="voice-pong-v1"){double now=clock.Elapsed.TotalSeconds;if(double.IsFinite(m.sentAt)&&m.sentAt>0&&m.sentAt<=now){VoiceRoundTripMilliseconds=(now-m.sentAt)*1000;VoiceRoundTripSamples++;}return;}
                if(!voiceWelcomed||m.type!="voice-frame-v1"||m.id==null||m.id==ClientId||m.epoch<1||m.sequence<1||State==null||!State.members.Exists(p=>p.id==m.id&&p.connected)||!HeightVoiceCodec.TryPayload(m.audio,out var bytes))return;
                heardVoiceEpochs.TryGetValue(m.id,out int epoch);heardVoiceSequences.TryGetValue(m.id,out int sequence);if(m.epoch<epoch||m.epoch==epoch&&m.sequence<=sequence)return;
                var frame=new float[HeightVoiceCodec.Samples];if(!HeightVoiceCodec.Decode(bytes,frame))return;if(m.epoch==epoch&&sequence>0&&m.sequence>sequence+1)VoiceSequenceGaps+=m.sequence-sequence-1;
                heardVoiceEpochs[m.id]=m.epoch;heardVoiceSequences[m.id]=m.sequence;VoiceFramesReceived++;VoicePacketReceived?.Invoke(m.id,frame,m.sequence,m.epoch);VoiceFrameReceived?.Invoke(m.id,frame);
            }
            catch(Exception e) when(e is ArgumentException||e is FormatException){VoiceError="收到无效语音帧";}
        }
        void TickVoice(double now)
        {
            if(voiceServer!=null)
            {
                while(voiceServer.TryAccept(out var channel)){if(voicePeers.Count>=8)channel.Dispose();else{channel.ConfigureRealtime();voicePeers.Add(new VoicePeer{socket=channel,opened=now});}}
                foreach(var peer in voicePeers.ToArray())
                {
                    if(room.State.phase==HeightMatchPhase.Closed||peer.id==null&&now-peer.opened>5||peer.id!=null&&(!room.State.members.Exists(p=>p.id==peer.id&&p.connected)||!peers.Any(p=>p.id==peer.id&&!p.socket.Closed)||now-peer.last>8))peer.socket.Dispose();
                    int n=0;while(!peer.socket.Closed&&n++<8&&peer.socket.TryReceive(out var text))HandleVoiceServer(peer,text,now);
                    if(peer.socket.Closed){retiredRelayDrops+=peer.outgoing?.Dropped??0;peer.outgoing?.Dispose();voicePeers.Remove(peer);}
                }
            }
            bool active=voiceEnabled&&Connected&&!suspended&&State!=null&&State.phase!=HeightMatchPhase.Closed;
            if(!active){if(voiceConnection!=null)CloseVoiceClient();return;}
            if((voiceConnection==null||voiceConnection.Closed)&&!voiceConnecting&&!string.IsNullOrEmpty(voiceInvite)&&now>=voiceRetryAt)_ = ConnectVoice();
            if(voiceConnection==null)return;
            if(voiceOutgoing?.Failure!=null){VoiceError="语音连接中断，正在重试";voiceConnection.Dispose();}
            int received=0;while(received++<24&&voiceConnection.TryReceive(out var text))HandleVoiceClient(text);
            if(!voiceConnection.Closed&&now>=voiceHeartbeatAt){voiceHeartbeatAt=now+2;_ = VoicePing();}
        }
        async Task VoicePing(){try{if(voiceConnection!=null)await voiceConnection.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-ping-v1",sentAt=clock.Elapsed.TotalSeconds}));}catch(IOException){}catch(ObjectDisposedException){}}
        void DisposeVoice(){voiceEnabled=false;CloseVoiceClient();voiceServer?.Dispose();voiceServer=null;foreach(var peer in voicePeers){peer.outgoing?.Dispose();peer.socket.Dispose();}voicePeers.Clear();VoiceFrameReceived=null;VoicePacketReceived=null;}
    }
}
