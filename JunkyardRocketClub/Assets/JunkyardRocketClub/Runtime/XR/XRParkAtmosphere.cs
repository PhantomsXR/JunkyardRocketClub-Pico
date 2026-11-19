using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    public sealed class XRParkAtmosphere:MonoBehaviour
    {
        public AudioClip musicClip,waterClip,birdClip;public Transform[] windSocks;
        [Range(0,1)]public float musicLevel=.12f,waterLevel=.20f,birdLevel=.09f;
        public AudioSource Music {get;private set;}public AudioSource Water {get;private set;}public AudioSource Birds {get;private set;}public AudioSource Wind {get;private set;}
        public ParticleSystem Pollen {get;private set;}public ParticleSystem LaunchSpray {get;private set;}
        public float Duck {get;private set;}=1;public bool Suspended {get;private set;}
        public float SpeechGain {get;private set;}=1;
        public bool AudioCountdown {get;private set;}public bool AudioFlying {get;private set;}
        public int BirdPhraseCount {get;private set;}
        XRTabletopWorkshop table;XRSharedArenaLayout arena;Quaternion[] windRotations;LineRenderer[] padHalos;
        XRPresentationAudioBank soundscape;AudioSource[] beds;int lastBird=-1;
        readonly List<Material> owned=new List<Material>();bool initialized;int dimensionRevision=-1;float birdAt;bool paused,focused=true;SessionPhase phase;
        public void Bind(XRTabletopWorkshop owner)
        {
            if(table)return;table=owner;arena=GetComponent<XRSharedArenaLayout>();phase=table.Session.phase;
            soundscape=Resources.Load<XRPresentationAudioBank>(XRPresentationAudioBank.Resource);
            if(soundscape){musicClip=soundscape.music? soundscape.music:musicClip;waterClip=soundscape.water?soundscape.water:waterClip;}
            foreach(var legacy in table.Session.GetComponentsInChildren<WorkshopAmbience>(true)){legacy.enabled=false;var old=legacy.GetComponent<AudioSource>();if(old)old.Stop();}
            AudioSource Source(string name,AudioClip clip,bool loop,float spatial)
            {
                // App suspend is handled below. A gameplay/replay listener pause
                // must not freeze the shared world's continuous soundscape.
                var go=new GameObject(name);go.transform.SetParent(table.Layout.playSpaceAnchor,false);var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=loop;source.clip=clip;source.volume=0;source.spatialBlend=spatial;source.dopplerLevel=0;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=.25f;source.maxDistance=2.5f;source.priority=loop?220:200;source.ignoreListenerPause=true;return source;
            }
            Music=Source("Local club music · never networked",musicClip,true,0);Water=Source("Spatial pond and soft wind",waterClip,true,.85f);Birds=Source("Sparse forest bird",birdClip,false,1);
            Wind=Source("Wide Meadow breeze",soundscape?soundscape.wind:null,true,.20f);beds=new[]{Music,Water,Wind,Birds};
            var center=arena?arena.Center:table.Diorama.Root.position;Water.transform.position=center;Birds.transform.position=center+table.Layout.playSpaceAnchor.rotation*new Vector3(-.32f,.18f,.15f);
            // Loading can bind this component under the hidden placement root.
            // The visible Update starts any loop that could not play during Bind.
            if(musicClip&&Music.gameObject.activeInHierarchy)Music.Play();if(waterClip&&Water.gameObject.activeInHierarchy)Water.Play();if(Wind.clip&&Wind.gameObject.activeInHierarchy)Wind.Play();birdAt=Time.unscaledTime+8;
            if(windSocks==null||windSocks.Any(t=>!t))windSocks=table.Diorama.Root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("WindSock_")).ToArray();
            windRotations=new Quaternion[windSocks?.Length??0];for(int i=0;i<windRotations.Length;i++)windRotations[i]=windSocks[i].localRotation;
            Pollen=MakeParticles("Sparse sunlit pollen",center+Vector3.up*.10f,24,true);var emission=Pollen.emission;emission.rateOverTime=2;Pollen.Play();
            LaunchSpray=MakeParticles("Miniature launch mist",table.Board.position,96,false);
            padHalos=new LineRenderer[arena?4:1];for(int i=0;i<padHalos.Length;i++)
            {
                var go=new GameObject("Seat "+(i+1)+" · launch status halo");var line=go.AddComponent<LineRenderer>();go.transform.SetParent(arena?arena.BoardFor(i):table.Board,false);line.useWorldSpace=false;line.loop=true;line.positionCount=64;line.startWidth=line.endWidth=.00085f;var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));owned.Add(material);line.sharedMaterial=material;line.shadowCastingMode=ShadowCastingMode.Off;
                for(int j=0;j<64;j++){float a=j*Mathf.PI*2/64;line.SetPosition(j,new Vector3(Mathf.Cos(a)*.048f,.0014f,Mathf.Sin(a)*.048f));}padHalos[i]=line;
            }
            RefreshDimensions();initialized=true;
        }
        void RefreshDimensions()
        {
            if(!arena)return;dimensionRevision=arena.DimensionRevision;var frame=table.Layout.playSpaceAnchor;float scale=arena.LandscapeScale/.64f;
            Water.transform.position=arena.Center;Birds.transform.position=arena.Center+frame.rotation*(new Vector3(-.32f,.18f,.15f)*scale);
            Pollen.transform.position=arena.Center+Vector3.up*(.10f*scale);var shape=Pollen.shape;shape.scale=new Vector3(.56f,.14f,.40f)*scale;
            var spray=LaunchSpray.shape;spray.radius=.025f*scale;
            foreach(var line in padHalos)for(int j=0;j<line.positionCount;j++){float a=j*Mathf.PI*2/line.positionCount;line.SetPosition(j,new Vector3(Mathf.Cos(a)*arena.LaunchHaloRadius,.0014f,Mathf.Sin(a)*arena.LaunchHaloRadius));}
        }
        ParticleSystem MakeParticles(string name,Vector3 point,int count,bool ambient)
        {
            var go=new GameObject(name);go.transform.SetParent(table.Layout.playSpaceAnchor,false);go.transform.position=point;if(!ambient)go.transform.rotation=Quaternion.Euler(-90,0,0);var particles=go.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.playOnAwake=false;main.loop=ambient;main.useUnscaledTime=ambient;main.duration=ambient?8:1;main.maxParticles=count;main.simulationSpace=ParticleSystemSimulationSpace.Local;main.startLifetime=ambient?new ParticleSystem.MinMaxCurve(4,7):new ParticleSystem.MinMaxCurve(.4f,.8f);main.startSpeed=ambient?.004f:.075f;main.startSize=ambient?.0013f:.0028f;main.startColor=ambient?new Color(1,.88f,.64f,.35f):new Color(.73f,.91f,1,.55f);main.gravityModifier=ambient?0:.025f;
            var shape=particles.shape;shape.shapeType=ambient?ParticleSystemShapeType.Box:ParticleSystemShapeType.Cone;shape.scale=ambient?new Vector3(.56f,.14f,.40f):Vector3.one;shape.radius=.025f;shape.angle=18;
            var emission=particles.emission;emission.rateOverTime=0;
            var fade=particles.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();var material=new Material(Shader.Find("JRC/XR/Soft Atmosphere Particle"));owned.Add(material);renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;return particles;
        }
        void Update()
        {
            if(!initialized||!table||!table.Session||Music==null)return;if(arena&&dimensionRevision!=arena.DimensionRevision)RefreshDimensions();var session=table.Session;bool room=table.FreeRoom&&table.FreeRoom.Active;bool suspend=paused||(!focused&&!(Application.isEditor&&Application.runInBackground))||session.IsPaused||room;
            if(suspend!=Suspended){Suspended=suspend;foreach(var source in beds)if(suspend)source.Pause();else source.UnPause();}
            if(!suspend)foreach(var source in beds)if(source.loop&&source.clip&&source.enabled&&source.gameObject.activeInHierarchy&&!source.isPlaying)
            {
                if(source.clip.loadState==AudioDataLoadState.Unloaded)source.clip.LoadAudioData();
                if(source.clip.loadState==AudioDataLoadState.Loaded)source.Play();
            }
            var match=session.heightWorkshop.Friends.Network?.State;
            AudioCountdown=session.phase==SessionPhase.Countdown||match?.phase==Multiplayer.HeightMatchPhase.Countdown;
            AudioFlying=session.phase==SessionPhase.Flying||match?.phase==Multiplayer.HeightMatchPhase.Flying;
            float target=AudioCountdown?.25f:AudioFlying?.40f:1;Duck=Mathf.Lerp(Duck,target,1-Mathf.Exp(-Time.unscaledDeltaTime*5));
            var mix=session.feedback.RoomMix;SpeechGain=mix?mix.SpeechGain:1;float ambience=mix?mix.AmbienceGain:1;
            float master=session.feedback.soundVolume;var save=session.progress?.data;
            void Gain(AudioSource source,float gain,bool muted){float level=suspend||muted?0:master*gain;source.volume=level==0?0:Mathf.MoveTowards(source.volume,level,Time.unscaledDeltaTime*.30f);}
            Gain(Music,musicLevel*Duck*SpeechGain,save?.xrMusicMuted==true);Gain(Water,waterLevel*Mathf.Lerp(.6f,1,Duck)*ambience,save?.xrAmbienceMuted==true);Gain(Birds,birdLevel*ambience,save?.xrAmbienceMuted==true);
            Gain(Wind,Mathf.Min(.25f,.12f*(table.Weather?table.Weather.WindMotion:1))*Mathf.Lerp(.7f,1,Duck)*ambience,save?.xrAmbienceMuted==true);
            if(!suspend&&Time.unscaledTime>=birdAt)
            {
                birdAt=Time.unscaledTime+Random.Range(15,24);
                if(Birds.clip&&master>0&&save?.xrAmbienceMuted!=true&&SpeechGain>.8f&&(!table.Weather||table.Weather.Wet<.1f&&table.Weather.Snow<.1f)&&!AudioCountdown&&!AudioFlying)
                {
                    int count=soundscape&&soundscape.birds!=null?soundscape.birds.Length:0;
                    if(count>0){lastBird=lastBird<0?Random.Range(0,count):count==1?0:(lastBird+1+Random.Range(0,count-1))%count;Birds.clip=soundscape.birds[lastBird];}
                    Birds.pitch=Random.Range(.97f,1.03f);Birds.Play();BirdPhraseCount++;
                }
            }
            if(room&&LaunchSpray.isPlaying)LaunchSpray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            bool reduced=save?.uiReduceMotion==true;float t=Time.unscaledTime;float weatherMotion=table.Weather?table.Weather.WindMotion:1;float windClock=table.Weather&&table.Weather.LocalWind.sqrMagnitude>.01f?table.Weather.PresentationTime:t;
            for(int i=0;i<windRotations.Length;i++)if(windSocks[i])windSocks[i].localRotation=windRotations[i]*(reduced?Quaternion.identity:Quaternion.Euler(0,Mathf.Sin(windClock*.75f+i*.6f)*5*weatherMotion,Mathf.Sin(windClock*1.7f+i)*3*weatherMotion));
            if(Pollen){if(reduced||suspend){if(Pollen.isPlaying)Pollen.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}else if(!Pollen.isPlaying)Pollen.Play();}
            for(int i=0;i<padHalos.Length;i++){padHalos[i].enabled=!room&&(!arena||arena.SlotActive(i));var color=XRSharedArenaLayout.SeatColors[arena?arena.SeatId(i)-1:i];float pulse=!reduced&&session.phase==SessionPhase.Countdown&&i==0?.65f+.35f*Mathf.Sin(t*5):.40f;padHalos[i].sharedMaterial.color=Color.Lerp(new Color(.15f,.23f,.21f),color,pulse);}
            if(phase!=session.phase){if(session.phase==SessionPhase.Flying&&!reduced&&!room){LaunchSpray.transform.position=table.Board.position;LaunchSpray.Emit(24);}phase=session.phase;}
        }
        void OnApplicationPause(bool value){paused=value;}
        void OnApplicationFocus(bool value){focused=value;}
        void OnDestroy(){foreach(var material in owned)if(material)Destroy(material);}
    }
}
