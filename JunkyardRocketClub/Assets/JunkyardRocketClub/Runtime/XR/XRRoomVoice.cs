using System;
using System.Collections.Generic;
using System.Linq;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
namespace JunkyardRocketClub
{
    // One microphone per local XR player, never per remote avatar. No own-voice monitor.
    public sealed class XRRoomVoice:MonoBehaviour
    {
        public bool CaptureAllowed=true;
        public int CaptureFrames {get;private set;}public int CaptureStaleFramesDropped {get;private set;}
        public bool Muted {get;private set;}
        public bool Deafened {get;private set;}
        public bool MicrophoneRunning=>microphone!=null||androidMicrophone!=null;
        public string CaptureError=>captureError;
        public HeightLanSession Network=>network;
        public string Status {get;private set;}="加入房间后可使用语音";
        public bool LocalSpeaking=>Time.unscaledTime<localSpeakingUntil;
        public bool AnySpeaking
        {get{if(!focused)return false;if(!Muted&&MicrophoneRunning&&LocalSpeaking)return true;foreach(var speaker in speakers.Values)if(speaker&&speaker.Speaking)return true;return false;}}
        XRTabletopWorkshop table;HeightLanSession network;AudioClip microphone;string device;int readSample;float[] capture;readonly float[] frame=new float[HeightVoiceCodec.Samples];
        AndroidJavaObject androidMicrophone;bool permissionAsked,permissionPending,focused=true;float retryCaptureAt,localSpeakingUntil;string captureError;
        readonly Dictionary<string,XRVoiceSpeaker> speakers=new();readonly HashSet<string> mutedUsers=new();
        public IReadOnlyDictionary<string,XRVoiceSpeaker> Speakers=>speakers;
        public void Setup(XRTabletopWorkshop owner){table=owner;Muted=true;}
        public void SetMuted(bool value)
        {Muted=value;PlayerPrefs.SetInt("JRC.XR.VoiceMuted",value?1:0);PlayerPrefs.Save();if(value){network?.DiscardPendingVoice();StopMicrophone();}else RequestMicrophone();}
        public void SetDeafened(bool value){Deafened=value;foreach(var speaker in speakers.Values)if(speaker)speaker.SetMuted(value||mutedUsers.Contains(speaker.PlayerId));}
        public bool IsUserMuted(string id)=>mutedUsers.Contains(id);
        public void MuteUser(string id,bool value){if(value)mutedUsers.Add(id);else mutedUsers.Remove(id);if(speakers.TryGetValue(id,out var speaker)&&speaker)speaker.SetMuted(Deafened||value);}
        public bool IsSpeaking(string id)=>speakers.TryGetValue(id,out var speaker)&&speaker&&speaker.Speaking;
        public XRMemberVoiceStatus MemberStatus(string id,bool connected)
        {
            if(!connected||!network||!network.Connected||network.State?.phase==HeightMatchPhase.Closed)return new(XRMemberVoiceState.Offline,"成员离线");
            if(!focused)return new(XRMemberVoiceState.Paused,"语音已暂停");
            if(!network.VoiceConnected)return string.IsNullOrEmpty(network.VoiceError)?new(XRMemberVoiceState.Connecting,"语音连接中"):new(XRMemberVoiceState.Unavailable,"语音连接中断");
            if(id!=network.ClientId)
            {
                if(Deafened)return new(XRMemberVoiceState.Paused,"已暂停收听");
                if(IsUserMuted(id))return new(XRMemberVoiceState.Silenced,"已静音对方");
                return IsSpeaking(id)?new(XRMemberVoiceState.Speaking,"正在说话"):new(XRMemberVoiceState.Listening,"收听中");
            }
            if(captureError!=null)return new(captureError.Contains("授权")?XRMemberVoiceState.PermissionRequired:XRMemberVoiceState.Unavailable,captureError);
            if(Muted)return new(XRMemberVoiceState.Muted,"麦克风已静音");
            if(!CaptureAllowed)return new(XRMemberVoiceState.Paused,"麦克风已暂停");
            if(permissionPending||!MicrophoneRunning)return new(XRMemberVoiceState.Connecting,permissionPending?"等待麦克风授权":"麦克风准备中");
            return LocalSpeaking?new(XRMemberVoiceState.Speaking,"正在说话"):new(XRMemberVoiceState.Ready,"麦克风已开启");
        }
        public void ToggleLocalMicrophone()
        {
            if(!network||!network.Connected||permissionPending)return;
            if(!network.VoiceConnected){network.EnableVoice(false);network.EnableVoice(true);return;}
            SetMuted(captureError!=null?false:!Muted);
        }
        public void RequestMicrophone()
        {permissionAsked=false;captureError=null;retryCaptureAt=0;}
        void MicrophoneFailed(string error){SetMuted(true);captureError=error;}
        void StopMicrophone()
        {
            if(MicrophoneRunning)network?.DiscardPendingVoice();
            if(androidMicrophone!=null){try{androidMicrophone.Call("close");}catch(AndroidJavaException){}androidMicrophone.Dispose();androidMicrophone=null;}
            if(microphone){Microphone.End(device);Destroy(microphone);microphone=null;}capture=null;readSample=0;localSpeakingUntil=0;
        }
        bool PermissionReady()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))return true;
            if(!permissionAsked&&!permissionPending)
            {
                permissionAsked=permissionPending=true;var callbacks=new UnityEngine.Android.PermissionCallbacks();
                callbacks.PermissionGranted+=_=>{permissionPending=false;captureError=null;};callbacks.PermissionDenied+=_=>{permissionPending=false;SetMuted(true);captureError="麦克风未授权";};
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone,callbacks);
            }
#else
            if(Application.HasUserAuthorization(UserAuthorization.Microphone))return true;
            if(!permissionAsked&&!permissionPending){permissionAsked=permissionPending=true;var request=Application.RequestUserAuthorization(UserAuthorization.Microphone);request.completed+=_=>{permissionPending=false;if(!Application.HasUserAuthorization(UserAuthorization.Microphone)){SetMuted(true);captureError="麦克风未授权";}};}
#endif
            return false;
        }
        void StartMicrophone()
        {
            if(!PermissionReady()||Time.unscaledTime<retryCaptureAt)return;retryCaptureAt=Time.unscaledTime+4;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))androidMicrophone=new AndroidJavaObject("com.jrc.friends.RoomMicrophone",activity);
#else
                if(Microphone.devices.Length==0){MicrophoneFailed("未检测到麦克风");return;}device=Microphone.devices[0];microphone=Microphone.Start(device,true,2,HeightVoiceCodec.Rate);
                if(!microphone)throw new InvalidOperationException("Microphone failed to start");capture=new float[HeightVoiceCodec.Samples*microphone.channels];readSample=0;
#endif
                captureError=null;
            }
            catch(Exception e) when(e is AndroidJavaException||e is InvalidOperationException||e is ArgumentException){MicrophoneFailed("麦克风暂不可用");}
        }
        void ReadMicrophone()
        {
            for(int batch=0;batch<4;batch++)
            {
                if(androidMicrophone!=null)
                {
                    try{var samples=androidMicrophone.Call<short[]>("read");if(samples==null||samples.Length!=HeightVoiceCodec.Samples)return;for(int i=0;i<frame.Length;i++)frame[i]=samples[i]/32768f;}
                    catch(AndroidJavaException){MicrophoneFailed("麦克风中断");return;}
                }
                else if(microphone)
                {
                    int position=Microphone.GetPosition(device);if(position<0){MicrophoneFailed("麦克风中断");return;}
                    int available=(position-readSample+microphone.samples)%microphone.samples;
                    // Discard stale audio after an editor stall rather than send a burst.
                    if(available>HeightVoiceCodec.Samples*8){CaptureStaleFramesDropped+=Math.Max(0,available/HeightVoiceCodec.Samples-1);readSample=(position-HeightVoiceCodec.Samples+microphone.samples)%microphone.samples;available=HeightVoiceCodec.Samples;}
                    if(available<HeightVoiceCodec.Samples)return;
                    if(!microphone.GetData(capture,readSample))return;readSample=(readSample+HeightVoiceCodec.Samples)%microphone.samples;
                    for(int i=0;i<frame.Length;i++){float sum=0;for(int c=0;c<microphone.channels;c++)sum+=capture[i*microphone.channels+c];frame[i]=sum/microphone.channels;}
                }
                else return;
                CaptureFrames++;float energy=0;for(int i=0;i<frame.Length;i++)energy+=frame[i]*frame[i];
                // A short speech hangover preserves quiet consonants; silence uses only a keepalive.
                if(energy/frame.Length>.000025f)localSpeakingUntil=Time.unscaledTime+.25f;
                if(LocalSpeaking&&network?.VoiceConnected==true)_ = network.SendVoiceFrame(frame);
            }
        }
        void OnFrame(string id,float[] samples,int sequence,int epoch)
        {
            if(!focused||!network||id==network.ClientId||Deafened||mutedUsers.Contains(id))return;
            if(!speakers.TryGetValue(id,out var speaker)||!speaker)
            {var go=new GameObject("Room voice · "+id);go.transform.SetParent(transform,false);speaker=go.AddComponent<XRVoiceSpeaker>();speaker.Setup(id);speakers[id]=speaker;}
            speaker.Push(samples,sequence,epoch);
        }
        void ResetNetwork(HeightLanSession value)
        {
            if(network){network.VoicePacketReceived-=OnFrame;network.EnableVoice(false);}StopMicrophone();Muted=true;foreach(var speaker in speakers.Values)if(speaker)Destroy(speaker.gameObject);speakers.Clear();mutedUsers.Clear();network=value;permissionAsked=false;captureError=null;
            if(network){network.VoicePacketReceived+=OnFrame;network.EnableVoice(true);}
        }
        void Update()
        {
            if(!table||!table.Session)return;var current=table.Session.heightWorkshop.Friends.Network;
            if(current&&current.IsPublic)current=null;
            if(current!=network)ResetNetwork(current);
            bool active=network&&network.Connected&&network.State!=null&&network.State.phase!=HeightMatchPhase.Closed;
            if(!active||!focused){StopMicrophone();foreach(var speaker in speakers.Values)if(speaker)speaker.Clear();Status=active?"语音已暂停":"加入房间后可使用语音";return;}
            foreach(var id in speakers.Keys.Where(id=>!network.State.members.Exists(m=>m.id==id&&m.connected)).ToArray()){if(speakers[id])Destroy(speakers[id].gameObject);speakers.Remove(id);mutedUsers.Remove(id);}
            var presence=table.GetComponent<XRTabletopPresence>();
            foreach(var pair in speakers)
            {
                var speaker=pair.Value;if(!speaker)continue;
                bool located=presence.Avatars.TryGetValue(pair.Key,out var avatar)&&avatar.Fresh&&avatar.Target.headTracked;
                if(located)speaker.transform.position=avatar.head.position;speaker.Source.spatialBlend=located?.85f:0;
                speaker.SetMuted(Deafened||mutedUsers.Contains(pair.Key));
            }
            if(!CaptureAllowed||Muted||!network.VoiceConnected){StopMicrophone();}else{if(!MicrophoneRunning)StartMicrophone();if(MicrophoneRunning)ReadMicrophone();}
            Status=!network.VoiceConnected?network.VoiceError??"正在连接房间语音…":Muted?"麦克风已静音":captureError??(MicrophoneRunning?"房间语音已连接":"等待麦克风授权 · 仍可收听");
        }
        void OnApplicationFocus(bool value){focused=value;if(!value)StopMicrophone();}
        void OnApplicationPause(bool value){focused=!value;if(value)StopMicrophone();}
        void OnDisable(){StopMicrophone();foreach(var speaker in speakers.Values)if(speaker)speaker.Clear();}
        void OnDestroy(){ResetNetwork(null);}
    }
    public sealed class XRVoiceSpeaker:MonoBehaviour
    {
        public string PlayerId {get;private set;}public AudioSource Source {get;private set;}public bool Speaking=>!muted&&Time.unscaledTime<speakingUntil;public int BufferedSamples=>buffer.Count;
        readonly HeightVoiceBuffer buffer=new();AudioClip clip;bool muted;float speakingUntil;int outputRate;float peakOutput;long renderedSamples;
        public int ConcealedFrames=>buffer.ConcealedFrames;public int PlayoutUnderruns=>buffer.Underruns;public int TrimmedSamples=>buffer.TrimmedSamples;public double ReceiveJitterMilliseconds=>buffer.JitterMilliseconds;
        public float PeakOutput=>System.Threading.Volatile.Read(ref peakOutput);
        public long RenderedSamples=>System.Threading.Interlocked.Read(ref renderedSamples);
        public void Setup(string id)
        {
            PlayerId=id;Source=gameObject.AddComponent<AudioSource>();Source.playOnAwake=false;Source.loop=true;Source.dopplerLevel=0;Source.spatialBlend=.85f;Source.minDistance=1.2f;Source.maxDistance=12;Source.rolloffMode=AudioRolloffMode.Logarithmic;Source.priority=16;Source.ignoreListenerPause=true;
            // A tiny silent carrier runs the AudioSource. Generate samples directly
            // in the DSP callback so streamed-clip prefetch cannot add voice delay.
            outputRate=AudioSettings.outputSampleRate;AudioSettings.OnAudioConfigurationChanged+=AudioChanged;
            clip=AudioClip.Create("Room voice · DSP carrier",1024,1,HeightVoiceCodec.Rate,false);Source.clip=clip;Source.Play();
        }
        void AudioChanged(bool changed){outputRate=AudioSettings.outputSampleRate;buffer.Clear();}
        void OnAudioFilterRead(float[] data,int channels)
        {
            buffer.ReadResampled(data,channels,System.Threading.Volatile.Read(ref outputRate));float peak=0;foreach(float value in data)peak=Math.Max(peak,Math.Abs(value));if(peak>peakOutput)System.Threading.Volatile.Write(ref peakOutput,peak);System.Threading.Interlocked.Add(ref renderedSamples,data.Length);
        }
        public void Push(float[] frame,int sequence=0,int epoch=0){if(muted)return;buffer.Push(frame,sequence,epoch);float power=0;foreach(float value in frame)power+=value*value;if(power/frame.Length>.000025f)speakingUntil=Time.unscaledTime+.25f;}
        public void SetMuted(bool value){if(muted==value)return;muted=value;Source.mute=value;if(value)Clear();}
        public void Clear(){buffer.Clear();speakingUntil=0;}
        void OnDestroy(){AudioSettings.OnAudioConfigurationChanged-=AudioChanged;if(Source)Source.Stop();buffer.Clear();if(clip)Destroy(clip);}
    }
}
