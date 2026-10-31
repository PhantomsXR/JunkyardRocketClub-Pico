using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub.Multiplayer
{
    // Bounded cosmetic effects driven by recorded propulsion and contact events, never a new simulation.
    internal sealed class HeightMatchFlightEffects:IDisposable
    {
        readonly WorkshopSession session;readonly HeightMatchReplay clip;readonly Transform root;
        readonly List<Transform> nozzles=new List<Transform>();readonly ParticleSystem spray;readonly LineRenderer[] jets;
        readonly AudioSource voice,loop;readonly WorkshopLakeSurface lake;int eventIndex,serial;float previous=-1,emitCarry;bool started;
        public HeightMatchFlightEffects(Transform parent,WorkshopSession owner,HeightMatchReplay recording,Transform[] parts)
        {
            session=owner;clip=recording;int index=Array.FindIndex(clip.tracks,p=>p.id=="root");root=parts[index];
            for(int i=0;i<parts.Length;i++)if(Array.Exists(owner.shop.catalog,d=>d.id==clip.tracks[i].definitionId&&d.kind==PartKind.Nozzle))nozzles.Add(parts[i]);
            var go=new GameObject("Recorded pressure spray");go.transform.SetParent(parent,false);spray=go.AddComponent<ParticleSystem>();spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=spray.main;main.playOnAwake=false;main.loop=false;main.maxParticles=160;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;main.startLifetime=.4f;main.startSize=.02f;main.gravityModifier=.65f;
            var emission=spray.emission;emission.enabled=false;var shape=spray.shape;shape.enabled=false;
            var color=spray.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.65f,0),new GradientAlphaKey(0,1)});color.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=Resources.Load<Material>("Polish/FriendFlightSpray");renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.sortMode=ParticleSystemSortMode.Distance;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
            jets=new LineRenderer[nozzles.Count];
            for(int i=0;i<jets.Length;i++)
            {
                var jet=new GameObject("Recorded water jet").AddComponent<LineRenderer>();jet.transform.SetParent(parent,false);jet.positionCount=2;jet.useWorldSpace=true;jet.sharedMaterial=Resources.Load<Material>("Polish/FriendFlightJet");jet.startWidth=.008f;jet.endWidth=.025f;jet.startColor=new Color(.82f,.95f,1,.72f);jet.endColor=new Color(.8f,.96f,1,0);jet.shadowCastingMode=ShadowCastingMode.Off;jet.enabled=false;jets[i]=jet;
            }
            voice=Source(parent,"Recorded launch and landing");loop=Source(parent,"Recorded pressure loop");loop.loop=true;loop.clip=WorkshopAssets.Get<AudioClip>("Audio/thrust-loop");
            lake=UnityEngine.Object.FindAnyObjectByType<WorkshopLakeSurface>();
        }
        static AudioSource Source(Transform parent,string name)
        {var s=new GameObject(name).AddComponent<AudioSource>();s.transform.SetParent(parent,false);s.playOnAwake=false;s.spatialBlend=.55f;s.minDistance=2;s.maxDistance=80;s.dopplerLevel=0;s.priority=50;return s;}
        void Sound(string key,float gain)
        {voice.transform.position=root.position;voice.volume=session.feedback.soundVolume*gain;var audio=session.feedback.AudioVariation(key);if(audio)voice.PlayOneShot(audio);}
        void Puff(Vector3 position,Color color,int count,float speed)
        {
            for(int i=0;i<count;i++)
            {
                float a=(serial++*2.399963f),r=.3f+(i%5)*.15f;
                var e=new ParticleSystem.EmitParams{position=position,velocity=new Vector3(Mathf.Cos(a)*r,.5f+(i%7)*.13f,Mathf.Sin(a)*r)*speed,startLifetime=.35f+(i%6)*.09f,startSize=.018f+(i%4)*.008f,startColor=color};spray.Emit(e,1);
            }
        }
        public void Render(float time,HeightMatchFrame f,HeightMatchFrame next,float blend,bool launched)
        {
            if(time<previous){eventIndex=0;started=false;spray.Clear();loop.Stop();emitCarry=0;}
            if(launched&&!started){started=true;if(time<.25f){Sound("launch",.65f);Puff(root.position-root.up*.2f,new Color(.75f,.94f,1,.6f),20,1.7f);}}
            float water=launched&&time<clip.duration?Mathf.Lerp(f.waterThrust,next.waterThrust,blend):0;
            float gas=launched&&time<clip.duration?Mathf.Lerp(f.gasThrust,next.gasThrust,blend):0;
            for(int i=0;i<jets.Length;i++)
            {
                var nozzle=nozzles[i];jets[i].enabled=water>.01f&&nozzle.gameObject.activeInHierarchy;
                if(jets[i].enabled){var p=nozzle.position-nozzle.up*.06f;jets[i].SetPosition(0,p);jets[i].SetPosition(1,p-nozzle.up*Mathf.Clamp(Mathf.Sqrt(water)*.12f,.18f,.75f));}
            }
            float delta=previous<0?0:Mathf.Clamp(time-previous,0,.05f);
            if(water>.01f)
            {
                emitCarry+=delta*90;int count=Mathf.Min(8,(int)emitCarry);emitCarry-=count;
                foreach(var nozzle in nozzles)for(int i=0;i<count;i++)
                {
                    float a=serial++*2.399963f;var e=new ParticleSystem.EmitParams{position=nozzle.position-nozzle.up*.06f,velocity=-nozzle.up*5+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.4f,startLifetime=.22f,startSize=.012f,startColor=new Color(.7f,.93f,1,.6f)};spray.Emit(e,1);
                }
            }
            loop.transform.position=root.position;loop.volume=session.feedback.soundVolume*(water>.01f?.28f:gas>.01f?.16f:0);loop.pitch=water>.01f?1:.85f;
            if(loop.volume>0&&!loop.isPlaying)loop.Play();else if(loop.volume==0&&loop.isPlaying)loop.Stop();
            if(launched)while(eventIndex<clip.events.Count&&clip.events[eventIndex].time<=time)
            {
                var e=clip.events[eventIndex++];if(time-e.time>.3f)continue;
                if(e.kind=="PROPULSION_ENDED")Sound("coast",.4f);
                else if(e.kind=="APOGEE")Sound("apogee",.3f);
                else if(e.kind=="GROUND_CONTACT"){Sound("land",.6f);Puff(root.position-root.up*.18f,new Color(.75f,.72f,.55f,.55f),20,1.2f);}
                else if(e.kind=="WATER_CONTACT")
                {Sound("water",.65f);var p=root.position;if(lake){p.y=lake.HeightAt(p,Time.time);lake.Impact(p,8);}Puff(p,new Color(.75f,.95f,1,.7f),36,2);}
                else if(e.kind=="TANK_BURST"){Sound("burst",.65f);Puff(root.position,new Color(.85f,.97f,1,.7f),48,2.5f);}
                else if(e.kind=="PART_DETACHED"||e.kind=="CONNECTION_FAILED")Sound("break",.45f);
            }
            previous=time;
        }
        public void Dispose(){loop.Stop();voice.Stop();spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}
