using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopFlightFeedback
    {
        float duckUntil;bool wasPowered;int lastCoastFrame=-1;AudioLowPassFilter waterTone,gasTone;
        public float GasGain=>gas?gas.volume:0;
        public bool PropulsionAudioPlaying=>(thrust&&thrust.isPlaying)||(gas&&gas.isPlaying);
        public void StructuralAudio(string kind,Vector3 position)
        {
            EnsureFlight();
            // A stage is an additional acoustic event, never a new flight/reset.
            string key=kind=="STAGE_STARTED"?"stage":kind=="AUTO_SEPARATED"?"separate":kind=="TANK_BURST"?"burst":"break";
            PlayFlightAudio(kind,key,position,key=="burst"?.82f:.62f);
        }
        void PlayFlightAudio(string kind,string key,Vector3 position,float gain)
        {
            if(session.Tabletop)position=session.Tabletop.PresentationPoint(position);
            if(key=="coast")lastCoastFrame=Time.frameCount;
            var source=sources[key];source.Stop();source.clip=session.feedback.AudioVariation(key);source.transform.position=position;
            source.pitch=1;gains[key]=gain;source.volume=gain*session.feedback.soundVolume;source.Play();
            duckUntil=Time.unscaledTime+(key=="apogee"?.25f:.45f);
            cues.Add(new Cue{kind=kind,clip=source.clip?source.clip.name:key,frame=Time.frameCount,time=Time.time,dspTime=AudioSettings.dspTime,position=position,gain=gain});
        }
        void FollowLoop(AudioSource source,float target,float pitch,float rate)
        {
            if(session.feedback.soundVolume<=0){source.volume=0;source.Stop();return;}
            if(target>.0005f&&!source.isPlaying)source.Play();
            source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime*rate);source.pitch=pitch;
            if(target==0&&source.volume<.0001f)source.Stop();
        }
        void UpdateFlightAudio()
        {
            thrust.UnPause();gas.UnPause();air.UnPause();foreach(var source in sources.Values)source.UnPause();
            bool flying=session.phase==SessionPhase.Flying,active=flying&&!session.IsSettling&&session.LiveThrust;
            if(wasPowered&&!active&&flying&&!session.IsSettling&&!session.PendingPropulsion&&Time.frameCount!=lastCoastFrame)PlayFlightAudio("PROPULSION_ENDED","coast",session.bottle.transform.position,.55f);
            wasPowered=active;
            float start=Mathf.Max(12,session.CurrentReport?.launchSpec.pressure??100);
            float pressure=active?Mathf.Clamp01(session.TelemetryPressure/start):0;
            float total=session.WaterThrust+session.GasThrust;float water=active&&total>.001f?Mathf.Clamp01(session.WaterThrust/total):0;
            float speed=flying&&!session.IsSettling?session.LiveVelocity.magnitude:0;
            thrust.transform.position=gas.transform.position=air.transform.position=session.bottle?session.bottle.transform.position:session.launchPosition;
            if(session.Tabletop)thrust.transform.position=gas.transform.position=air.transform.position=session.Tabletop.PresentationPoint(session.bottle?session.bottle.transform.position:session.launchPosition);
            float level=session.feedback.soundVolume,energy=Mathf.Sqrt(pressure);
            FollowLoop(thrust,level*.48f*energy*water,Mathf.Lerp(.88f,1.08f,pressure),2.4f);
            FollowLoop(gas,level*.36f*energy*(1-water),Mathf.Lerp(.82f,1.03f,pressure),2.4f);
            FollowLoop(air,level*.16f*Mathf.Clamp01((speed-4)/22),Mathf.Lerp(.86f,1.07f,Mathf.Clamp01(speed/30)),1.4f);
            waterTone.cutoffFrequency=Mathf.Lerp(1800,7200,pressure);
            gasTone.cutoffFrequency=Mathf.Lerp(1600,6500,pressure);
            foreach(var pair in sources)if(gains.TryGetValue(pair.Key,out var gain))pair.Value.volume=gain*level;
            float target=Time.unscaledTime<duckUntil?.26f:flying||session.phase==SessionPhase.Countdown?.52f:1;
            AmbienceGain=Mathf.MoveTowards(AmbienceGain,target,Time.unscaledDeltaTime*(target<AmbienceGain?5:1.4f));
        }
    }
}
