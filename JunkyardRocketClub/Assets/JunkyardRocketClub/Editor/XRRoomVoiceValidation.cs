using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void ReviewAvatarArrival()
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomPresence"));Directory.CreateDirectory(folder);
            var prefab=XRAvatarCatalog.Active.Resolve("crew").prefab;
            foreach(float progress in new[]{.15f,.5f,1f})CaptureAvatarPortrait(prefab,Path.Combine(folder,"arrival-"+Mathf.RoundToInt(progress*100)+".png"),false,false,progress);
            CaptureAvatarPortrait(prefab,Path.Combine(folder,"head-label.png"),false,false,1,true);
        }
        static async Task VerifyRoomVoice(WorkshopSession s,XRToolkitWorkshopUI ui,XRTabletopPresence presence,HeightLanSession host,List<HeightLanSession> peers,Func<string,Task> tap,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomPresence"));Directory.CreateDirectory(folder);
            var frame=Enumerable.Range(0,HeightVoiceCodec.Samples).Select(i=>.3f*Mathf.Sin(i*2*Mathf.PI*440/HeightVoiceCodec.Rate)+.08f*Mathf.Sin(i*2*Mathf.PI*1300/HeightVoiceCodec.Rate)).ToArray();var encoded=HeightVoiceCodec.Encode(frame);var decoded=new float[HeightVoiceCodec.Samples];
            HeightVoiceCodec.Decode(encoded,decoded);double signal=frame.Sum(v=>(double)v*v),error=frame.Zip(decoded,(a,b)=>(double)(a-b)*(a-b)).Sum(),snr=10*Math.Log10(signal/Math.Max(error,1e-12));
            check(encoded.Length==164&&snr>18&&decoded.All(float.IsFinite),"Independent 20 ms wideband voice frames round-trip with finite audio and SNR above 18 dB");
            var bad=(byte[])encoded.Clone();bad[2]=99;check(!HeightVoiceCodec.Decode(bad,decoded)&&!HeightVoiceCodec.TryPayload("bad",out _)&&!HeightVoiceCodec.TryPayload(new string('a',10000),out _),"Malformed or oversized voice frames are bounded and rejected");
            var buffer=new HeightVoiceBuffer();var output=new float[320];buffer.Push(frame);buffer.Read(output);check(output.All(v=>Mathf.Abs(v)<.00001f),"Voice playback waits for its initial jitter buffer instead of starting from a partial packet");buffer.Push(frame);buffer.Push(frame);buffer.Read(output);check(output.Zip(frame,(a,b)=>Mathf.Abs(a-b)).Max()<.00001f,"Jitter buffer preserves decoded samples after priming");for(int i=0;i<60;i++)buffer.Push(frame);check(buffer.Count<=HeightVoiceCodec.Samples*8,"A stalled listener drops old speech instead of building unbounded latency");buffer.Clear();buffer.Read(output);check(output.All(v=>v==0),"Muting or leaving clears all buffered speech");
            var sessions=new[]{host}.Concat(peers).ToArray();var seen=sessions.Select(_=>new Dictionary<string,int>()).ToArray();var handlers=new Action<string,float[]>[4];
            bool hadMute=PlayerPrefs.HasKey("JRC.XR.VoiceMuted");int savedMute=PlayerPrefs.GetInt("JRC.XR.VoiceMuted");bool originalMute=presence.Voice.Muted,originalDeaf=presence.Voice.Deafened;
            try
            {
                presence.Voice.SetMuted(true);presence.Voice.SetDeafened(false);
                for(int i=0;i<sessions.Length;i++){int index=i;handlers[i]=(id,audio)=>{seen[index][id]=seen[index].GetValueOrDefault(id)+1;};sessions[i].VoiceFrameReceived+=handlers[i];sessions[i].EnableVoice(true);}
                await Until(()=>sessions.All(n=>n.VoiceConnected),"Four authenticated voice channels did not connect",12);
                for(int n=0;n<40;n++){await Task.WhenAll(sessions.Select(net=>net.SendVoiceFrame(frame)));await Task.Delay(20);}await Frames(10);
                check(sessions.Select((net,index)=>seen[index].Count==3&&!seen[index].ContainsKey(net.ClientId)).All(v=>v),"One host and three TLS clients exchange voice with all other members and never echo their own microphone");
                check(presence.Voice.Speakers.Count==3&&presence.Voice.Speakers.Values.All(v=>v.Source&&v.Source.clip&&v.Source.loop)&&!presence.Voice.Speakers.ContainsKey(host.ClientId),"XR creates three streaming positional remote speakers and no local voice monitor");
                await Until(()=>presence.Voice.Speakers.Values.All(v=>v.RenderedSamples>0&&v.PeakOutput>.05f),"Voice DSP did not produce decoded audio",5);check(true,"All remote voice sources produce non-silent decoded samples through the actual Unity audio DSP callback");
                check(sessions.All(n=>n.Connected)&&presence.Avatars.Values.All(a=>a.Fresh),"Simultaneous voice traffic keeps the gameplay and head/hand pose channels live");
                var peer=peers[0];string sender=peer.ClientId,claimed=peers[1].ClientId;var channel=(ObserverTlsConnection)typeof(HeightLanSession).GetField("voiceConnection",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(peer);
                var seqField=typeof(HeightLanSession).GetField("voiceSequence",BindingFlags.NonPublic|BindingFlags.Instance);int sequence=(int)seqField.GetValue(peer)+1;seqField.SetValue(peer,sequence);int before=seen[0].GetValueOrDefault(sender),otherBefore=seen[0].GetValueOrDefault(claimed);
                await channel.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-frame-v1",id=claimed,sequence=sequence,epoch=int.MaxValue,audio=Convert.ToBase64String(encoded)}));await Until(()=>seen[0].GetValueOrDefault(sender)>before,"Voice spoof fixture did not arrive");
                check(seen[0].GetValueOrDefault(claimed)==otherBefore,"The relay binds voice identity and epoch to the authenticated connection rather than a claimed player ID");
                before=seen[0].GetValueOrDefault(sender);await channel.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-frame-v1",sequence=sequence,audio=Convert.ToBase64String(encoded)}));await channel.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-frame-v1",sequence=sequence+1,audio="bad"}));await Task.Delay(200);
                check(seen[0].GetValueOrDefault(sender)==before&&sessions.All(n=>n.VoiceConnected),"Duplicate and malformed microphone frames are ignored without disconnecting valid room members");
                var endpoint=new Uri((string)typeof(HeightLanSession).GetField("voiceInvite",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(peer));using(var unauthorized=await ObserverTlsConnection.Connect("127.0.0.1",endpoint.Port,endpoint.AbsolutePath.Trim('/'),CancellationToken.None))
                {await unauthorized.Send(JsonUtility.ToJson(new HeightVoiceMessage{type="voice-hello-v1",id=sender,token="wrong-token"}));await Until(()=>unauthorized.Closed,"Invalid voice credential was not rejected");}
                check(sessions.All(n=>n.VoiceConnected&&n.Connected),"A voice connection with invalid room credentials is rejected without affecting authenticated players");
                if(ui.WindowFocused)await tap("room-panel-voice");else {if(!ui.MenuExpanded)await tap("dock-menu");await tap("voice-open");}await Frames(8);
                check(ui.Popup.Root.name=="room-voice"&&ui.Buttons.Keys.Count(k=>k.StartsWith("room-voice-user-mute-"))==3,"The MR tabletop voice menu opens controls for all three remote participants");
                await tap("room-voice-user-mute-"+sender);check(presence.Voice.IsUserMuted(sender)&&presence.Voice.Speakers[sender].BufferedSamples==0,"Native fingertip can mute one player and immediately discard their queued audio");await tap("room-voice-user-mute-"+sender);
                await tap("room-voice-deafen");check(presence.Voice.Deafened&&presence.Voice.Speakers.Values.All(v=>v.Source.mute),"Pause listening mutes all remote speakers");await tap("room-voice-deafen");
                // Capture is explicitly disabled for this fixture, so no permission prompt or real recording occurs.
                await tap("room-voice-mute");check(!presence.Voice.Muted&&!presence.Voice.MicrophoneRunning,"The microphone toggle operates without opening a real device in synthetic tests");await tap("room-voice-mute");check(presence.Voice.Muted,"The native microphone button returns to the muted state");
                for(int n=0;n<5;n++){await peers[0].SendVoiceFrame(frame);await Task.Delay(20);}await Frames(2);
                CaptureUsabilityDetail(s,"room-voice",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.48f,folder,65);
                var avatar=presence.Avatars[sender];check(avatar.nameTag.text.Contains("●")&&avatar.UserId==sender,"A speaking remote player's authenticated head ID displays a speech indicator");ui.ClosePopover();
                before=seen[0].GetValueOrDefault(sender);channel.Dispose();await Until(()=>!peer.VoiceConnected,"Voice channel did not disconnect");await Until(()=>peer.VoiceConnected,"Voice-only reconnect did not complete",12);
                for(int n=0;n<4;n++){await peer.SendVoiceFrame(frame);await Task.Delay(20);}await Until(()=>seen[0].GetValueOrDefault(sender)>before,"Fresh voice epoch did not restore audio");
                check(peer.Connected&&presence.Avatars[sender].Fresh,"Voice-only reconnection restores audio without removing the gameplay session or avatar");
                presence.Voice.SetMuted(true);check(!presence.Voice.MicrophoneRunning,"Muting immediately releases the local microphone");
                var shaders=UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/JunkyardRocketClub/Shaders/SidekickAvatar.shader");check(!UnityEditor.ShaderUtil.ShaderHasError(shaders),"Arrival shader compiles without errors");
                File.WriteAllText(Path.Combine(folder,"voice-metrics.json"),JsonUtility.ToJson(new VoiceMetrics{snr=snr,frameBytes=encoded.Length,sent=sessions.Sum(n=>n.VoiceFramesSent),received=sessions.Sum(n=>n.VoiceFramesReceived),realMicrophoneUsed=false,headsetValidated=false,buildRun=false},true));
            }
            finally
            {
                for(int i=0;i<sessions.Length;i++)if(sessions[i])sessions[i].VoiceFrameReceived-=handlers[i];
                presence.Voice.SetMuted(originalMute);presence.Voice.SetDeafened(originalDeaf);if(hadMute)PlayerPrefs.SetInt("JRC.XR.VoiceMuted",savedMute);else PlayerPrefs.DeleteKey("JRC.XR.VoiceMuted");PlayerPrefs.Save();
            }
        }
        [Serializable]sealed class VoiceMetrics{public double snr;public int frameBytes,sent,received;public bool realMicrophoneUsed,headsetValidated,buildRun;}
    }
}
#endif
