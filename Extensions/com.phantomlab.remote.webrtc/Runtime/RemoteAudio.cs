using System;
using System.Collections;
using UnityEngine;
using Unity.WebRTC;

namespace PhantomLab.Remote
{
    // Only the package-owned, dry, 2D voice source participates in this reference.
    // Match on the DSP block, not on render-frame timing. No per-block allocation.
    public sealed class RemoteAudioReference : MonoBehaviour
    {
        readonly object gate=new object();
        readonly float[] samples=new float[16384];
        double time=-1;int count,channels;
        public bool TrySubtract(float[] mix,int length,int channelCount,double dspTime)
        {
            lock(gate)
            {
                if(time!=dspTime||count!=length||channels!=channelCount)return false;
                for(int i=0;i<count;i++)mix[i]-=samples[i];return true;
            }
        }
        void OnAudioFilterRead(float[] data,int channelCount)
        {
            lock(gate)
            {
                count=data.Length;channels=channelCount;time=AudioSettings.dspTime;
                if(count>samples.Length){count=0;return;}Array.Copy(data,samples,count);
            }
        }
    }
    public sealed class RemoteGameAudio : MonoBehaviour
    {
        readonly object gate=new object();
        AudioStreamTrack track;int sampleRate;
        public RemoteAudioReference VoiceReference;
        public AudioStreamTrack Prepare()
        {sampleRate=AudioSettings.outputSampleRate;lock(gate)return track=new AudioStreamTrack();}
        void OnAudioFilterRead(float[] data,int channels)
        {
            lock(gate)
            {
                if(track==null)return;
                // Copy because the local monitor must retain the incoming voice.
                if(data.Length>scratch.Length)return;Array.Copy(data,scratch,data.Length);
                if(!ReferenceEquals(VoiceReference,null)&&!VoiceReference.TrySubtract(scratch,data.Length,channels,AudioSettings.dspTime))
                    Array.Clear(scratch,0,data.Length); // fail closed rather than feed a voice loop
                track.SetData(new ReadOnlySpan<float>(scratch,0,data.Length),channels,sampleRate);
            }
        }
        readonly float[] scratch=new float[16384];
        public void Detach(){lock(gate)track=null;}
        void OnDestroy()=>Detach();
    }
    public sealed class RemoteMicrophone : MonoBehaviour
    {
        AudioSource source;string device;
        public AudioStreamTrack Track {get;private set;}
        public string Error {get;private set;}
        public IEnumerator Prepare()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                float end=Time.realtimeSinceStartup+20;
                while(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)&&Time.realtimeSinceStartup<end)yield return null;
                if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)){Error="Microphone permission was not granted.";yield break;}
            }
#else
            if(!Application.HasUserAuthorization(UserAuthorization.Microphone))yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            if(!Application.HasUserAuthorization(UserAuthorization.Microphone)){Error="Microphone permission was not granted.";yield break;}
#endif
            if(Microphone.devices.Length==0){Error="No microphone available.";yield break;}
            device=Microphone.devices[0];var capture=new GameObject("Remote microphone capture");capture.transform.SetParent(transform,false);source=capture.AddComponent<AudioSource>();source.loop=true;source.spatialBlend=0;source.playOnAwake=false;
            source.clip=Microphone.Start(device,true,1,48000);
            float deadline=Time.realtimeSinceStartup+5;
            while(Microphone.GetPosition(device)<=0&&Time.realtimeSinceStartup<deadline)yield return null;
            if(Microphone.GetPosition(device)<=0){Error="Microphone did not start.";Microphone.End(device);yield break;}
            Track=new AudioStreamTrack(source){Loopback=false};source.Play();
        }
        public void Detach(){if(source){source.Stop();if(source.clip)Destroy(source.clip);Destroy(source.gameObject);source=null;}if(device!=null){Microphone.End(device);device=null;}Track=null;}
        void OnDestroy()=>Detach();
    }
    public static class RemoteAudioPlayback
    {
        public static AudioSource Create(Transform owner,AudioStreamTrack track)
        {
            var go=new GameObject("Remote incoming audio");go.transform.SetParent(owner,false);
            var source=go.AddComponent<AudioSource>();source.loop=true;source.spatialBlend=0;source.volume=1;source.pitch=1;
            source.bypassEffects=true;source.bypassListenerEffects=true;source.bypassReverbZones=true;source.reverbZoneMix=0;source.priority=0;
            source.SetTrack(track);source.Play();return source;
        }
    }
}
