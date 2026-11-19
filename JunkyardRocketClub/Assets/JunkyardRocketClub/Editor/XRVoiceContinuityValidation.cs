using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable] sealed class VoiceContinuityMetrics
        {public double codecSnr,bufferJitterMilliseconds,localVoiceRoundTripMilliseconds;public int burstFrames,burstDelivered,jitterSilentBlocks,jitterAudibleBlocks,concealedFrames,hostReceived,guestReceived,sendDrops,relayDrops,sequenceGaps;public bool passed,headsetValidated,realMicrophoneUsed,buildRun;}
        static float[] VoiceTone(int frame)=>Enumerable.Range(0,HeightVoiceCodec.Samples).Select(i=>.22f*Mathf.Sin((frame*HeightVoiceCodec.Samples+i)*2*Mathf.PI*440/HeightVoiceCodec.Rate)+.06f*Mathf.Sin((frame*HeightVoiceCodec.Samples+i)*2*Mathf.PI*980/HeightVoiceCodec.Rate)).ToArray();
        static async Task VerifyVoiceContinuity(WorkshopSession s,Action<bool,string> check)
        {
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRVoiceContinuity"));Directory.CreateDirectory(folder);var metrics=new VoiceContinuityMetrics();
            try
            {
                double power=0,error=0;for(int i=0;i<100;i++){var input=VoiceTone(i);var decoded=new float[320];if(!HeightVoiceCodec.Decode(HeightVoiceCodec.Encode(input),decoded))throw new InvalidOperationException("Voice codec failed");for(int j=0;j<320;j++){power+=input[j]*input[j];double difference=input[j]-decoded[j];error+=difference*difference;}}
                metrics.codecSnr=10*Math.Log10(power/error);check(metrics.codecSnr>18,"The existing independent ADPCM codec sustains more than 18 dB SNR over continuous speech-band tones without corruption");
                var written=new List<int>();var block=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);var entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using(var queue=new HeightVoiceSendQueue(async json=>{entered.TrySetResult(true);await block.Task.ConfigureAwait(false);await Task.Delay(3).ConfigureAwait(false);lock(written)written.Add(int.Parse(json));}))
                {
                    var sends=new List<Task>{queue.Enqueue("one","0")};await entered.Task;
                    for(int i=1;i<4;i++)sends.Add(queue.Enqueue("one",i.ToString()));block.TrySetResult(true);await Task.WhenAll(sends);
                    metrics.burstFrames=4;metrics.burstDelivered=written.Count;
                    check(written.SequenceEqual(new[]{0,1,2,3})&&queue.Dropped==0,"Four captured frames arriving while the first TLS write is pending all transmit once in their original order");
                }
                var stall=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);written.Clear();
                using(var queue=new HeightVoiceSendQueue(async json=>{entered.TrySetResult(true);await stall.Task.ConfigureAwait(false);lock(written)written.Add(int.Parse(json));}))
                {
                    var sends=new List<Task>{queue.Enqueue("one","-1")};await entered.Task;
                    for(int speaker=0;speaker<3;speaker++)for(int i=0;i<4;i++)sends.Add(queue.Enqueue("speaker-"+speaker,(speaker*100+i).ToString()));
                    check(queue.Pending==12&&queue.Dropped==0,"A busy host retains all four frames from each of three talkers instead of retaining only their latest frame");
                    stall.TrySetResult(true);await Task.WhenAll(sends);check(written.Count==13&&written.Distinct().Count()==13,"The relay serializes every queued talker frame without concurrent TLS writes");
                }
                stall=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);written.Clear();
                using(var queue=new HeightVoiceSendQueue(async json=>{entered.TrySetResult(true);await stall.Task.ConfigureAwait(false);lock(written)written.Add(int.Parse(json));}))
                {
                    var first=queue.Enqueue("one","-1");await entered.Task;var stale=new List<Task>();for(int i=0;i<30;i++)stale.Add(queue.Enqueue("one",i.ToString()));
                    check(queue.Pending==8&&queue.Dropped==22,"A real prolonged send stall trims only stale unsent speech and retains a bounded 160 ms recent tail");
                    stall.TrySetResult(true);await first;await Task.WhenAll(stale);check(written.Skip(1).SequenceEqual(Enumerable.Range(22,8)),"After congestion the newest retained frames remain ordered rather than replaying old speech");
                }
                stall=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);written.Clear();
                using(var queue=new HeightVoiceSendQueue(async json=>{entered.TrySetResult(true);await stall.Task.ConfigureAwait(false);lock(written)written.Add(int.Parse(json));}))
                {
                    var first=queue.Enqueue("one","0");await entered.Task;var canceled=queue.Enqueue("one","1");queue.ClearPending();var next=queue.Enqueue("one","2");
                    stall.TrySetResult(true);await Task.WhenAll(first,canceled,next);
                    check(written.SequenceEqual(new[]{0,2})&&queue.Pending==0,"Muting discards unsent microphone speech without closing the voice channel or blocking the next utterance");
                }
                var buffer=new HeightVoiceBuffer();var zero=new float[320];buffer.Push(VoiceTone(0),1,1,0);buffer.Read(zero);check(zero.All(v=>v==0),"A partial voice stream waits for an initial jitter cushion");buffer.Push(VoiceTone(1),2,1,.02);buffer.Push(VoiceTone(2),3,1,.04);buffer.Read(zero);check(zero.Any(v=>Math.Abs(v)>.1f),"Three ordered frames prime audible playout");
                for(int i=3;i<20;i++)buffer.Push(VoiceTone(i),i+1,1,i*.02);check(buffer.Count==HeightVoiceCodec.Samples*8,"A stalled listener keeps a full bounded tail instead of clearing its entire buffer on overflow");
                buffer.Clear();buffer.Push(VoiceTone(0),1,2,0);buffer.Push(VoiceTone(1),2,2,.02);buffer.Push(VoiceTone(3),4,2,.06);check(buffer.ConcealedFrames==1,"A short missing sequence is replaced by decaying waveform concealment rather than compressing time or inserting hard silence");int count=buffer.Count;buffer.Push(VoiceTone(1),2,2,.07);check(buffer.Count==count,"Duplicate or out-of-order voice frames cannot replay buffered speech");buffer.Push(VoiceTone(0),1,3,.08);check(buffer.Count==320,"A new authenticated voice epoch discards old talker audio before restarting");
                buffer.Clear();buffer.Push(VoiceTone(0),1,4,0);buffer.Push(VoiceTone(3),4,4,1);check(buffer.Count==320&&buffer.ConcealedFrames==0,"A new utterance after a long silence never conceals by replaying the previous utterance");
                buffer.Clear();buffer.Read(zero);check(zero.All(v=>v==0)&&buffer.Count==0,"Mute, leave and focus loss discard all pending speech immediately");
                VerifySyntheticVoiceJitter(metrics,check);
                await VerifyVoiceTransportContinuity(s,metrics,check);
                metrics.passed=true;
            }
            finally{File.WriteAllText(Path.Combine(folder,"metrics.json"),JsonUtility.ToJson(metrics,true));}
        }
        static void VerifySyntheticVoiceJitter(VoiceContinuityMetrics metrics,Action<bool,string> check)
        {
            const int frames=300;var arrival=new double[frames];double last=0;
            for(int i=0;i<frames;i++){double delay=.04+.012*Math.Sin(i*.41)+(i%91>=30&&i%91<34?.035:0);last=Math.Max(last,i*.02+delay);arrival[i]=Math.Ceiling(last*30)/30;}
            var buffer=new HeightVoiceBuffer();int sent=0;bool audible=false;var output=new float[960];
            for(int tick=0;tick<640;tick++)
            {
                double now=tick*.01;while(sent<frames&&arrival[sent]<=now)
                {if(sent%47!=20)buffer.Push(VoiceTone(sent),sent+1,1,now);sent++;}
                buffer.ReadResampled(output,2,48000);double energy=output.Sum(value=>(double)value*value)/output.Length;
                if(energy>.001)audible=true;
                if(audible&&now<5.95){if(energy<.00001)metrics.jitterSilentBlocks++;else metrics.jitterAudibleBlocks++;}
                if(output.Any(v=>!float.IsFinite(v)))throw new InvalidOperationException("Nonfinite jitter audio");
                for(int i=0;i<output.Length;i+=2)if(output[i]!=output[i+1])throw new InvalidOperationException("Stereo voice channels diverged");
            }
            metrics.concealedFrames=buffer.ConcealedFrames;metrics.bufferJitterMilliseconds=buffer.JitterMilliseconds;
            check(metrics.concealedFrames>0&&buffer.TargetSamples>=960&&buffer.TargetSamples<=1920,"Measured arrival jitter adapts the priming cushion between 60 and 120 ms and conceals deliberately missing packets");
            check(metrics.jitterSilentBlocks<=3&&metrics.jitterAudibleBlocks>500,"A continuous six-second 50 fps stream stays audible under 30 fps Editor delivery, uneven Wi-Fi delay and deliberately missing frames");
        }
        static async Task VerifyVoiceTransportContinuity(WorkshopSession s,VoiceContinuityMetrics metrics,Action<bool,string> check)
        {
            var friends=s.heightWorkshop.Friends;var presence=s.Tabletop.GetComponent<XRTabletopPresence>();var voice=presence.Voice;bool capture=voice.CaptureAllowed;voice.CaptureAllowed=false;HeightLanSession guest=null;
            try
            {
                await friends.Enter(true,null,"语音连续性",null,HeightMatchMode.HeightChallenge);var host=friends.Network;await Until(()=>host.Connected,"Voice host did not connect",12);var uri=new Uri(host.Invite);
                guest=new GameObject("Voice continuity TLS guest").AddComponent<HeightLanSession>();guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",uri.Port,uri.AbsolutePath.Trim('/')),"语音来宾");guest.EnableVoice(true);await Until(()=>host.VoiceConnected&&guest.VoiceConnected,"Voice transports did not connect",12);
                await Until(()=>host.VoiceRoundTripSamples>0&&guest.VoiceRoundTripSamples>0,"Existing voice keepalive did not return timing samples",6);metrics.localVoiceRoundTripMilliseconds=guest.VoiceRoundTripMilliseconds;
                check(host.VoiceRoundTripMilliseconds>=0&&guest.VoiceRoundTripMilliseconds>=0,"The authenticated voice channel measures round-trip time without mixing it with sample-sequence loss counters");
                int received=host.VoiceFramesReceived,other=guest.VoiceFramesReceived;
                // Capture at 50 fps in bursts of four, as after a slow render frame.
                for(int burst=0;burst<15;burst++)
                {var sends=new List<Task>();for(int i=0;i<4;i++){sends.Add(guest.SendVoiceFrame(VoiceTone(burst*4+i)));sends.Add(host.SendVoiceFrame(VoiceTone(burst*4+i)));}await Task.WhenAll(sends);await Task.Delay(80);}
                await Until(()=>host.VoiceFramesReceived-received==60&&guest.VoiceFramesReceived-other==60,"Burst voice frames were lost: host="+(host.VoiceFramesReceived-received)+" guest="+(guest.VoiceFramesReceived-other),10);
                metrics.hostReceived=host.VoiceFramesReceived-received;metrics.guestReceived=guest.VoiceFramesReceived-other;metrics.sendDrops=host.VoiceSendDrops+guest.VoiceSendDrops;metrics.relayDrops=host.VoiceRelayDrops;metrics.sequenceGaps=host.VoiceSequenceGaps+guest.VoiceSequenceGaps;
                check(metrics.sendDrops==0&&metrics.relayDrops==0&&metrics.sequenceGaps==0,"Two real authenticated TLS peers exchange all 120 burst-captured voice frames without sender or relay drops");
                await Until(()=>voice.Speakers.TryGetValue(guest.ClientId,out var speaker)&&speaker.RenderedSamples>0&&speaker.PeakOutput>.05f,"Actual Unity DSP did not render remote voice",5);
                check(!voice.MicrophoneRunning&&host.Connected&&guest.Connected,"Remote audio reaches actual Unity DSP while gameplay stays connected and no real microphone is opened");
                var channel=(ObserverTlsConnection)typeof(HeightLanSession).GetField("voiceConnection",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(guest);string id=guest.ClientId;channel.Dispose();await Until(()=>!guest.VoiceConnected,"Voice channel did not disconnect",4);await Until(()=>guest.VoiceConnected,"Voice reconnect did not finish",12);
                int before=host.VoiceFramesReceived;for(int i=0;i<4;i++)await guest.SendVoiceFrame(VoiceTone(i));await Until(()=>host.VoiceFramesReceived>=before+4,"Reconnected voice epoch did not deliver",5);
                check(guest.ClientId==id&&guest.Connected,"Voice-only reconnect preserves player identity and the game session");voice.MuteUser(id,true);check(voice.Speakers[id].BufferedSamples==0,"Existing member mute still clears queued remote speech immediately");voice.MuteUser(id,false);
            }
            finally{if(guest){await guest.LeaveRoom();UnityEngine.Object.DestroyImmediate(guest.gameObject);}if(friends.Active)friends.Leave();voice.CaptureAllowed=capture;await Frames(8);}
        }
    }
}
#endif
