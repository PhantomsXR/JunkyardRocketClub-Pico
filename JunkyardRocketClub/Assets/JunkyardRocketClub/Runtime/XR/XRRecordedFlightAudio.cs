using System;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Three persistent sources per recorded rocket; no allocations per flight beat.
    public sealed class XRRecordedFlightAudio:IDisposable
    {
        readonly FeedbackDirector feedback;readonly AudioSource water,gas,voice;readonly XRRoomAudioMix mix;float shotGain,waterDemand,gasDemand;bool landed,launched;
        public float LoopDemand=>waterDemand+gasDemand;
        public float EventDemand=>voice&&voice.isPlaying?shotGain:0;
        public float EventGain=>voice?voice.volume:0;
        public float WaterGain=>water?water.volume:0;public float GasGain=>gas?gas.volume:0;
        public int EventCount {get;private set;}public int LandingCount {get;private set;}public string LastEvent {get;private set;}
        public XRRecordedFlightAudio(Transform parent,FeedbackDirector feedback)
        {
            this.feedback=feedback;mix=feedback.RoomMix;mix?.Register(this);
            AudioSource Source(string name,bool loop)
            {
                var source=new GameObject(name).AddComponent<AudioSource>();source.transform.SetParent(parent,false);source.playOnAwake=false;source.loop=loop;source.spatialBlend=1;source.minDistance=.2f;source.maxDistance=5;source.rolloffMode=AudioRolloffMode.Logarithmic;source.dopplerLevel=0;source.priority=loop?96:48;source.volume=0;return source;
            }
            water=Source("Recorded tabletop water propulsion",true);gas=Source("Recorded tabletop gas propulsion",true);voice=Source("Recorded tabletop flight beats",false);
            water.clip=feedback.AudioVariation("thrust-loop");gas.clip=feedback.AudioVariation("pressure-air-loop");
        }
        void Loop(AudioSource source,float target)
        {
            if(target<=0){source.volume=0;if(source.isPlaying)source.Stop();return;}
            source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime*2.5f);if(source.clip&&!source.isPlaying)source.Play();
        }
        public void Tick(float waterThrust,float gasThrust,bool propulsion,Vector3 nozzle,bool silence=false)
        {
            water.transform.position=gas.transform.position=nozzle;float level=feedback.soundVolume;
            if(silence||level<=0){Stop();return;}
            float total=Mathf.Max(0,waterThrust)+Mathf.Max(0,gasThrust),energy=Mathf.Sqrt(Mathf.Clamp01(total/12)),fraction=total>0?Mathf.Max(0,waterThrust)/total:0;
            waterDemand=propulsion?.28f*energy*fraction:0;gasDemand=propulsion?.20f*energy*(1-fraction):0;mix?.Rebalance();
            float budget=mix?mix.LoopGain:1;
            Loop(water,level*waterDemand*budget);Loop(gas,level*gasDemand*budget);
            water.pitch=Mathf.Lerp(.88f,1.08f,energy);gas.pitch=Mathf.Lerp(.82f,1.03f,energy);voice.volume=shotGain*level*(mix?mix.EventGain:1);
        }
        internal void ApplyRoomBudget()
        {
            float level=feedback.soundVolume,loop=mix?mix.LoopGain:1;
            if(water)water.volume=Mathf.Min(water.volume,level*waterDemand*loop);
            if(gas)gas.volume=Mathf.Min(gas.volume,level*gasDemand*loop);
            if(voice)voice.volume=level*shotGain*(mix?mix.EventGain:1);
        }
        public void Beat(string kind,Vector3 point,bool record=false)
        {
            if(feedback.soundVolume<=0)return;
            bool contact=kind=="GROUND_CONTACT"||kind=="WATER_CONTACT"||kind=="LANDED";if(contact&&landed)return;
            string key=kind=="LIFTOFF"?"launch":kind=="PROPULSION_ENDED"?"coast":kind=="APOGEE"?(record?"record":"apogee"):kind=="WATER_CONTACT"?"water":contact?"land":kind=="BOTTLE_BURST"||kind=="TANK_BURST"?"burst":kind=="PART_DETACHED"||kind=="CONNECTION_FAILED"?"break":kind=="STAGE_STARTED"?"stage":kind=="AUTO_SEPARATED"?"separate":null;
            if(key==null)return;var clip=feedback.AudioVariation(key);if(!clip)return;
            if(contact){landed=true;LandingCount++;}shotGain=kind=="APOGEE"?(record?.3f:.18f):kind=="LIFTOFF"?.5f:.4f;
            voice.Stop();voice.transform.position=point;voice.clip=clip;voice.volume=mix?0:feedback.soundVolume*shotGain;voice.Play();mix?.Rebalance();EventCount++;LastEvent=kind;
        }
        public void Launch(float time,Vector3 point){if(launched)return;launched=true;if(time<=.25f)Beat("LIFTOFF",point);}
        public void Stop(){waterDemand=gasDemand=shotGain=0;if(water){water.Stop();water.volume=0;}if(gas){gas.Stop();gas.volume=0;}if(voice){voice.Stop();voice.volume=0;}mix?.Rebalance();}
        public void Rewind(){Stop();landed=launched=false;}
        public void Dispose(){Stop();mix?.Unregister(this);}
    }
}
