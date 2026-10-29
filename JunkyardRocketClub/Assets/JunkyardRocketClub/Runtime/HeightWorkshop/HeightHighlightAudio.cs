using System;
using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Reconstructs the recorded event variants and pressure-dependent loops offline.
    // No microphone, listener capture or sound from other applications is used.
    public sealed class HeightHighlightAudio
    {
        sealed class PCM{public float[] data;public int rate,channels;}
        readonly HeightHighlightCapture.Clip clip;readonly Dictionary<AudioClip,PCM> cache=new Dictionary<AudioClip,PCM>();
        readonly AudioClip wet=WorkshopAssets.Get<AudioClip>("Audio/thrust-loop"),gas=WorkshopAssets.Get<AudioClip>("Audio/pressure-air-loop"),wind=WorkshopAssets.Get<AudioClip>("Audio/flight-air");
        public const int SampleRate=48000;
        public HeightHighlightAudio(HeightHighlightCapture.Clip recording){clip=recording;Cache(wet);Cache(gas);Cache(wind);foreach(var s in clip.sounds)Cache(s.clip);}
        void Cache(AudioClip source){if(!source||cache.ContainsKey(source))return;var data=new float[source.samples*source.channels];if(source.GetData(data,0))cache[source]=new PCM{data=data,rate=source.frequency,channels=source.channels};}
        float Sample(AudioClip source,float time,bool loop)
        {
            if(!source||time<0||!cache.TryGetValue(source,out var pcm))return 0;int index=(int)(time*pcm.rate);int frames=pcm.data.Length/pcm.channels;if(loop)index%=frames;if(index>=frames)return 0;
            float value=0;for(int c=0;c<pcm.channels;c++)value+=pcm.data[index*pcm.channels+c];return value/pcm.channels;
        }
        public float[] Samples(float start,float seconds,float speed=1)
        {
            var result=new float[Mathf.RoundToInt(seconds*SampleRate)];int frame=clip.FrameIndex(start);
            for(int i=0;i<result.Length;i++)
            {
                float at=start+i/(float)SampleRate*speed;if(at<0||at>clip.Duration)continue;
                while(frame+1<clip.frames.Count&&clip.frames[frame+1].time<=at)frame++;
                var state=clip.frames[frame];float total=state.water+state.gas,ratio=total>.001f?state.water/total:0,energy=total>.001f?Mathf.Sqrt(Mathf.Clamp01(state.pressure/Mathf.Max(12,clip.report.launchSpec.pressure))):0;
                float value=Sample(wet,at,true)*.48f*energy*ratio+Sample(gas,at,true)*.36f*energy*(1-ratio)+Sample(wind,at,true)*.16f*Mathf.Clamp01((state.speed-4)/22);
                foreach(var cue in clip.sounds)value+=Sample(cue.clip,at-cue.time,false)*cue.gain;
                result[i]=Mathf.Clamp(value*clip.volume,-.94f,.94f);
            }
            return result;
        }
    }
}
