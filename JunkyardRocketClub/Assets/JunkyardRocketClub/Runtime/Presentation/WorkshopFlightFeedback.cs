using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Flight beats come from PhysX events. The presentation never invents milestones.
    [DefaultExecutionOrder(140)]
    public sealed partial class WorkshopFlightFeedback:MonoBehaviour
    {
        [Serializable] public sealed class Cue
        {public string kind,clip;public int frame;public float time,gain;public double dspTime;public Vector3 position;}
        public readonly List<Cue> cues=new List<Cue>();
        public string LastStage {get;private set;}="";
        public float ThrustGain=>thrust?thrust.volume:0;
        public float AirGain=>air?air.volume:0;
        public int BurstParticles=>mist?mist.particleCount:0;
        public bool CueVisible=>caption&&caption.gameObject.activeSelf;
        public bool JetVisible=>jetCore&&jetCore.enabled;
        public float JetLength=>JetVisible?Vector3.Distance(jetCore.GetPosition(0),jetCore.GetPosition(1)):0;
        public float AmbienceGain {get;private set;}=1;
        WorkshopSession session;AudioSource thrust,air;
        readonly Dictionary<string,AudioSource> sources=new Dictionary<string,AudioSource>();
        readonly HashSet<string> seen=new HashSet<string>();
        ParticleSystem mist;Transform marker;TextMeshPro caption;Material textMaterial;
        LineRenderer jetCore;LineRenderer[] rings;float[] ages,radii,lifetimes;int nextRing,variation;
        float cueAge,cueLife,landingAt=-10;Vector3 cueOrigin;bool followCaption;FlightReport report;
        readonly Dictionary<string,float> gains=new Dictionary<string,float>();
        public void Setup(WorkshopSession owner)
        {
            session=owner;owner.feedback.Flight=this;
            foreach(var key in new[]{"launch","coast","apogee","land"})sources[key]=Source(key,key=="apogee"?.18f:.6f);
            thrust=Source("Pressure jet",.72f);thrust.clip=WorkshopAssets.Get<AudioClip>("Audio/thrust-loop");thrust.loop=true;
            air=Source("Flight air",.75f);air.clip=WorkshopAssets.Get<AudioClip>("Audio/flight-air");air.loop=true;
            var go=new GameObject("Flight pressure and contact spray");go.transform.SetParent(transform,false);mist=go.AddComponent<ParticleSystem>();mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=mist.main;main.playOnAwake=false;main.loop=false;main.maxParticles=256;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;main.startLifetime=.4f;main.startSize=.12f;main.gravityModifier=.6f;
            var emission=mist.emission;emission.enabled=false;var shape=mist.shape;shape.enabled=false;
            var fade=mist.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.07f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var size=mist.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.45f,1,1.5f));
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=WorkshopAssets.Get<Material>("Materials/FlightMist");renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            rings=new LineRenderer[3];ages=new float[3];radii=new float[3];lifetimes=new float[3];
            var points=new Vector3[49];for(int i=0;i<points.Length;i++){float a=i*Mathf.PI/24;points[i]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
            for(int i=0;i<rings.Length;i++){rings[i]=WorkshopArt.Line("Flight pressure ripple "+i,transform,points,Color.white,.009f);Destroy(rings[i].sharedMaterial);rings[i].sharedMaterial=WorkshopAssets.Get<Material>("Materials/WaterMist");rings[i].enabled=false;rings[i].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
            jetCore=new GameObject("Bounded nozzle spray core").AddComponent<LineRenderer>();jetCore.transform.SetParent(transform,false);jetCore.useWorldSpace=true;jetCore.positionCount=2;jetCore.sharedMaterial=WorkshopAssets.Get<Material>("Materials/FlightMist");jetCore.startWidth=.035f;jetCore.endWidth=.13f;jetCore.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;jetCore.receiveShadows=false;jetCore.enabled=false;
            marker=new GameObject("Flight milestone marker").transform;marker.SetParent(transform,false);
            caption=new GameObject("World flight caption").AddComponent<TextMeshPro>();caption.transform.SetParent(marker,false);caption.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");caption.fontSize=1.22f;caption.alignment=TextAlignmentOptions.Center;caption.rectTransform.sizeDelta=new Vector2(1.2f,.35f);caption.textWrappingMode=TextWrappingModes.NoWrap;caption.outlineColor=new Color(.02f,.08f,.08f,1);caption.outlineWidth=.22f;textMaterial=caption.fontMaterial;caption.gameObject.SetActive(false);
        }
        AudioSource Source(string name,float spatial)
        {
            var source=new GameObject(name+" flight audio").AddComponent<AudioSource>();source.transform.SetParent(transform,false);source.playOnAwake=false;source.spatialBlend=spatial;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.5f;source.maxDistance=75;source.dopplerLevel=0;source.volume=0;source.priority=48;return source;
        }
        void EnsureFlight()
        {
            if(report==session.CurrentReport)return;report=session.CurrentReport;seen.Clear();cues.Clear();LastStage="";
        }
        public void Liftoff()
        {
            EnsureFlight();ResetEffects();EnsureFlight();
            Beat("LIFTOFF",session.launchPosition,1);
            if(session.VisibleWaterFraction>0){thrust.Play();thrust.volume=session.feedback.soundVolume*.27f;}
            air.Play();
        }
        public void Beat(string kind,Vector3 position,float impactSpeed=0)
        {
            EnsureFlight();if(!seen.Add(kind))return;LastStage=kind;
            string key;float gain;Color color;
            if(kind=="LIFTOFF")
            {key="launch";gain=.9f;color=new Color(.68f,.94f,1);Splash(position-Vector3.up*.21f,color,32,2.8f);Ripple(position-Vector3.up*.19f,color,.42f,.38f);Show("起飞！",position+Vector3.up*.15f,color,.65f);}
            else if(kind=="PROPULSION_ENDED")
            {key="coast";gain=.66f;color=new Color(.85f,.95f,1);Splash(position-session.bottle.transform.up*.21f,color,7,.65f);Show("推进结束\n<size=70%>惯性上升</size>",position,color,.85f);}
            else if(kind=="APOGEE")
            {
                key="apogee";gain=.70f;color=new Color(1,.85f,.35f);if(!session.heightWorkshop)Ripple(position,color,.42f,1);
                float targetAbove=session.Mission.minimumHeight-session.LiveHeight;
                var labelPosition=position+(targetAbove>=0&&targetAbove<2?Vector3.down*.45f:Vector3.up*.15f);
                Show("最高点\n<size=85%>"+session.LiveHeight.ToString("F1")+" m</size>",labelPosition,color,1.3f,false);
            }
            else if(kind=="LANDED")
            {key="land";float force=Mathf.InverseLerp(1,14,impactSpeed);gain=Mathf.Lerp(.42f,.92f,force);color=new Color(.79f,.90f,.83f);Splash(position+Vector3.up*.03f,color,Mathf.RoundToInt(Mathf.Lerp(5,20,force)),Mathf.Lerp(.6f,2.8f,force));Ripple(position+Vector3.up*.025f,color,Mathf.Lerp(.22f,.55f,force),.65f);Show("已落地\n<size=70%>准备查看试射记录</size>",position+Vector3.up*.20f,color,1.1f,false);landingAt=Time.unscaledTime;}
            else return;
            int variant=(key=="launch"||key=="land")?(variation++%3):0;string clipKey=key+(variant==0?"":"-"+variant);
            var source=sources[key];source.transform.position=position;source.clip=WorkshopAssets.Get<AudioClip>("Audio/"+clipKey);gains[key]=gain;source.volume=gain*session.feedback.soundVolume;source.pitch=1;source.Play();
            cues.Add(new Cue{kind=kind,clip=clipKey,frame=Time.frameCount,time=Time.time,dspTime=AudioSettings.dspTime,position=position,gain=gain});
        }
        void Show(string message,Vector3 position,Color color,float duration,bool follow=true)
        {if(session.heightWorkshop)return;cueOrigin=position;followCaption=follow;cueAge=0;cueLife=duration;caption.text=message;caption.color=color;caption.gameObject.SetActive(true);}
        void Splash(Vector3 position,Color color,int count,float strength)
        {
            color.a=.38f;
            for(int i=0;i<count;i++)
            {
                var radial=UnityEngine.Random.insideUnitCircle;var emit=new ParticleSystem.EmitParams{position=position+new Vector3(radial.x*.05f,0,radial.y*.05f),velocity=new Vector3(radial.x,.25f+UnityEngine.Random.value*.45f,radial.y)*strength,
                    startLifetime=UnityEngine.Random.Range(.20f,.48f),startSize=session.heightWorkshop?UnityEngine.Random.Range(.008f,.035f):UnityEngine.Random.Range(.06f,.14f),startColor=color};mist.Emit(emit,1);
            }
        }
        void Ripple(Vector3 position,Color color,float radius,float life)
        {
            if(session.heightWorkshop)return;int i=nextRing++%rings.Length;rings[i].transform.position=position;rings[i].enabled=true;rings[i].startColor=rings[i].endColor=color;ages[i]=0;radii[i]=radius;lifetimes[i]=life;}
        void Update()
        {
            if(!session)return;
            if(session.IsPaused){thrust.Pause();air.Pause();foreach(var source in sources.Values)source.Pause();return;}
            thrust.UnPause();air.UnPause();foreach(var source in sources.Values)source.UnPause();
            bool flying=session.phase==SessionPhase.Flying;
            float power=flying&&!session.IsSettling&&session.VisibleWaterFraction>.0001f&&!seen.Contains("PROPULSION_ENDED")?Mathf.Clamp01(session.TelemetryPressure/100):0;
            float speed=flying?session.LiveVelocity.magnitude:0;
            thrust.transform.position=air.transform.position=session.bottle?session.bottle.transform.position:session.launchPosition;
            thrust.volume=Mathf.MoveTowards(thrust.volume,session.feedback.soundVolume*.36f*Mathf.Sqrt(power),Time.unscaledDeltaTime*4);thrust.pitch=Mathf.Lerp(.84f,1.12f,power);
            air.volume=Mathf.MoveTowards(air.volume,session.feedback.soundVolume*.22f*Mathf.Clamp01((speed-3)/18),Time.unscaledDeltaTime*2);
            if(power==0&&thrust.volume<.001f)thrust.Stop();if(!flying&&air.volume<.001f)air.Stop();
            foreach(var pair in sources)if(gains.TryGetValue(pair.Key,out var gain))pair.Value.volume=gain*session.feedback.soundVolume;
            AmbienceGain=Mathf.MoveTowards(AmbienceGain,flying||session.phase==SessionPhase.Countdown||Time.unscaledTime-landingAt<.6f?.48f:1,Time.unscaledDeltaTime*3);
            if(session.phase==SessionPhase.Build&&(LastStage!=""||mist.particleCount>0))ResetEffects();
            for(int i=0;i<rings.Length;i++)if(rings[i].enabled)
            {ages[i]+=Time.deltaTime;float t=ages[i]/lifetimes[i];rings[i].transform.localScale=Vector3.one*Mathf.Lerp(.3f,radii[i],Mathf.Clamp01(t));var color=rings[i].startColor;color.a=Mathf.Clamp01(1-t)*(session.heightWorkshop?.28f:1);rings[i].startColor=rings[i].endColor=color;rings[i].widthMultiplier=1;rings[i].startWidth=rings[i].endWidth= (session.heightWorkshop?.005f:.009f)*Mathf.Clamp01(1-t);if(t>=1)rings[i].enabled=false;}
        }
        void LateUpdate()
        {
            if(session&&jetCore&&!session.IsPaused)
            {
                bool spraying=session.phase==SessionPhase.Flying&&!session.IsSettling&&session.LiquidFractionFor(session.bottle)>.0001f&&!seen.Contains("PROPULSION_ENDED");jetCore.enabled=spraying;
                if(spraying)
                {
                    var rocket=session.bottle.transform;var nozzle=rocket.position-rocket.up*(session.bottle.definition.height*.5f+.085f);
                    float pressure=Mathf.Clamp01(session.TelemetryPressure/120);Color tint=Color.Lerp(session.liquid?session.liquid.color:Color.cyan,Color.white,.72f);tint.a=.72f;
                    float outlet=Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.000001f,session.Evaluate().nozzleArea)/Mathf.PI)*2,.004f,.025f);jetCore.startWidth=outlet;jetCore.endWidth=outlet*3.5f;
                    jetCore.startColor=tint;tint.a=0;jetCore.endColor=tint;jetCore.SetPosition(0,nozzle);jetCore.SetPosition(1,nozzle-rocket.up*Mathf.Lerp(.32f,.85f,pressure));
                }
            }
            if(!caption||!caption.gameObject.activeSelf||session.IsPaused)return;
            cueAge+=Time.deltaTime;float t=cueAge/cueLife;if(t>=1){caption.gameObject.SetActive(false);return;}
            var camera=session.rig.view;var anchor=followCaption&&session.bottle?session.bottle.transform.position:cueOrigin;float distance=Vector3.Distance(camera.transform.position,anchor);
            marker.position=anchor+camera.transform.right*Mathf.Clamp(distance*.16f,.32f,1.05f)+Vector3.up*.12f;
            marker.rotation=camera.transform.rotation;marker.localScale=Vector3.one*Mathf.Clamp(distance/3.2f,.7f,1.5f);
            caption.alpha=Mathf.Clamp01((1-t)/.22f);
        }
        public void ResetEffects()
        {ClearImpacts();thrust.Stop();air.Stop();thrust.volume=air.volume=0;foreach(var source in sources.Values)source.Stop();mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);foreach(var ring in rings)ring.enabled=false;jetCore.enabled=false;caption.gameObject.SetActive(false);LastStage="";}
        void OnDisable(){if(thrust)ResetEffects();}
        void OnDestroy(){ClearImpacts();if(shardMesh)Destroy(shardMesh);if(shardMaterial)Destroy(shardMaterial);if(textMaterial)Destroy(textMaterial);}
    }
}
