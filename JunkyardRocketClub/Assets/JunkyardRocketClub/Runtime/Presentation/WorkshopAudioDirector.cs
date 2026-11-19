using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public sealed partial class FeedbackDirector
    {
        readonly Dictionary<string,int> lastVariant=new Dictionary<string,int>();
        readonly System.Random audioRandom=new System.Random(281018);
        float[] voiceGains;
        float celebrationGain;
        AudioSource uiVoice,coinVoice;float uiAt=-10,uiGain=.35f;
        public int AudioEventCount {get;private set;}
        public int ActiveFeedbackVoices
        {get{int n=celebration&&celebration.isPlaying?1:0;if(voices!=null)foreach(var s in voices)if(s.isPlaying)n++;return n;}}
        public float LastFeedbackAt {get;private set;}=-10;
        public string LastAudioClip {get;private set;}
        static int Variants(string key)=>key=="tap"||key=="grab"||key=="snap"||key=="snap-paper"||key=="snap-metal"||key=="snap-tape"||key=="unsnap"||key=="pour"||
            key=="launch"||key=="land"||key=="water"||key=="burst"||key=="break"||key=="separate"||key=="stage"?3:1;
        void SetupAudio()
        {
            voices=new AudioSource[6];voiceGains=new float[voices.Length];
            for(int i=0;i<voices.Length;i++)
            {
                var source=voices[i]=new GameObject("Pooled workshop Foley "+i).AddComponent<AudioSource>();source.transform.SetParent(transform,false);
                source.playOnAwake=false;source.spatialBlend=.45f;source.minDistance=2;source.maxDistance=35;source.rolloffMode=AudioRolloffMode.Logarithmic;source.dopplerLevel=0;source.priority=96;
            }
            uiVoice=CreateUIVoice("UI interaction audio");coinVoice=CreateUIVoice("Coin transaction audio");
            celebration=new GameObject("Club achievement motif").AddComponent<AudioSource>();celebration.transform.SetParent(transform,false);celebration.playOnAwake=false;celebration.spatialBlend=0;celebration.priority=24;
            foreach(var key in new[]{"tap","grab","snap","snap-paper","snap-metal","unsnap","pour","pump","vent","count","launch","land","water","burst","break","separate","stage","coast","apogee","record","fail","thrust-loop","pressure-air-loop","flight-air"})
                for(int i=0;i<Variants(key);i++){string name=key+(i==0?"":"-"+i);clips[name]=WorkshopAssets.Get<AudioClip>("Audio/"+name);}
        }
        public AudioClip AudioVariation(string key)
        {
            int count=Variants(key),variant=0;
            if(count>1){variant=lastVariant.TryGetValue(key,out var last)?(last+1+audioRandom.Next(count-1))%count:audioRandom.Next(count);lastVariant[key]=variant;}
            string name=key+(variant==0?"":"-"+variant);if(tabletopAudio&&tabletopAudio.TryCue(name,out var polished))return polished;return clips.TryGetValue(name,out var clip)?clip:null;
        }
        public void UIAudio(string cue="tap",float gain=.35f)
        {
            if(cue=="tap")cue="ui-tap";
            bool coin=cue=="ui-spend";
            if(!coin&&Time.unscaledTime-uiAt<.025f)return;
            EnsureUICue(cue);if(!clips.TryGetValue(cue,out var clip)||!clip)return;
            if(!coin)uiAt=Time.unscaledTime;
            var source=coin?coinVoice:uiVoice;if(!source)return;
            if(!coin)uiGain=Mathf.Clamp01(gain);source.Stop();source.clip=clip;source.volume=soundVolume*(coin?.4f:uiGain);source.pitch=1;source.Play();
            LastFeedbackAt=Time.unscaledTime;LastAudioClip=clip.name;AudioEventCount++;
        }
        AudioSource CreateUIVoice(string name)
        {var source=new GameObject(name).AddComponent<AudioSource>();source.transform.SetParent(transform,false);source.playOnAwake=false;source.spatialBlend=0;source.priority=32;source.dopplerLevel=0;return source;}
        public void AssemblyAudio(RocketPartDefinition part,Vector3 position,XRNode? hand=null)
        {
            string key=AssemblyCue(part);
            Play(key,position,hand);
        }
        void PlayFeedbackAudio(string key,Vector3 position,float pitch,float? gainOverride=null)
        {
            if(lastAudio.TryGetValue(key,out float at)&&Time.unscaledTime-at<.055f)return;
            var clip=AudioVariation(key);if(!clip)return;
            lastAudio[key]=Time.unscaledTime;LastFeedbackAt=Time.unscaledTime;LastAudioClip=clip.name;AudioEventCount++;
            bool ui=key=="tap"||key=="count"||key=="fail"||key.StartsWith("ui-",StringComparison.Ordinal);
            float gain=gainOverride??(key.StartsWith("ui-",StringComparison.Ordinal)?.16f:key=="tap"?.24f:key=="count"?.55f:key=="record"?.62f:key=="fail"?.38f:.70f);
            var source=celebration;
            if(key=="record")celebrationGain=gain;
            else
            {
                int index=Array.FindIndex(voices,s=>!s.isPlaying);if(index<0)index=voiceIndex++%voices.Length;
                source=voices[index];voiceGains[index]=gain;
            }
            source.Stop();source.clip=clip;source.transform.position=position;source.spatialBlend=key=="record"||ui?0:.45f;
            source.minDistance=spatialAssemblyFlush?.28f:2;source.maxDistance=spatialAssemblyFlush?4:35;if(spatialAssemblyFlush)source.spatialBlend=1;
            source.priority=key=="record"?24:ui?40:96;source.pitch=key=="count"?pitch:pitch*(.98f+(float)audioRandom.NextDouble()*.04f);
            source.volume=soundVolume*gain;source.Play();
        }
        void RefreshAudioGain()
        {for(int i=0;i<voices.Length;i++)voices[i].volume=soundVolume*voiceGains[i];celebration.volume=soundVolume*celebrationGain;if(uiVoice)uiVoice.volume=soundVolume*uiGain;if(coinVoice)coinVoice.volume=soundVolume*.4f;}
        public void StopAudio(){foreach(var source in voices)source.Stop();celebration.Stop();if(uiVoice)uiVoice.Stop();if(coinVoice)coinVoice.Stop();}
    }
}
