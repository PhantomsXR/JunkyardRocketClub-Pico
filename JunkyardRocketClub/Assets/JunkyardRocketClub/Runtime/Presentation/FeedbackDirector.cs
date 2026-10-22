using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace JunkyardRocketClub
{
    public sealed class FeedbackDirector : MonoBehaviour
    {
        public float hapticScale = 1f;
        public float soundVolume = .7f;
        public WorkshopFlightFeedback Flight {get;set;}
        readonly Dictionary<string,AudioClip> clips = new Dictionary<string,AudioClip>();
        readonly Dictionary<string,float> lastAudio = new Dictionary<string,float>();
        AudioSource[] voices;
        AudioSource celebration;
        int voiceIndex;
        ParticleSystem particles,waterMist;
        float previousVolume=-1;
        LineRenderer[] rings;
        float[] ringAge,ringRadius;
        int nextRing;
        void Awake()
        {
            voices=new AudioSource[4];
            for(int i=0;i<voices.Length;i++){var audio=new GameObject("Spatial feedback "+i);audio.transform.SetParent(transform,false);voices[i]=audio.AddComponent<AudioSource>();voices[i].spatialBlend=.75f;voices[i].minDistance=.35f;voices[i].maxDistance=14;voices[i].rolloffMode=AudioRolloffMode.Linear;voices[i].dopplerLevel=0;}
            var fanfare=new GameObject("Club record fanfare");fanfare.transform.SetParent(transform,false);celebration=fanfare.AddComponent<AudioSource>();celebration.spatialBlend=0;
            foreach(var key in new[]{"grab","snap","pump","vent","count","launch","record","fail","tap"})
                clips[key]=WorkshopAssets.Get<AudioClip>("Audio/"+key);
            var go=new GameObject("Celebration and water mist"); go.transform.SetParent(transform,false);
            particles=go.AddComponent<ParticleSystem>(); particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.playOnAwake=false;main.loop=false;main.duration=1.2f;main.startLifetime=new ParticleSystem.MinMaxCurve(.5f,1.1f);main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=new ParticleSystem.MinMaxCurve(1.3f,2.6f);main.startSize=new ParticleSystem.MinMaxCurve(.065f,.13f);main.maxParticles=120;main.gravityModifier=.6f;main.startRotation=new ParticleSystem.MinMaxCurve(-3,3);
            var emission=particles.emission;emission.enabled=false;
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=55;shape.radius=.06f;go.transform.rotation=Quaternion.Euler(-90,0,0);
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=WorkshopAssets.Get<Material>("Materials/Celebration");
            var sheet=particles.textureSheetAnimation;sheet.enabled=false;
            var mist=new GameObject("Water jet droplets");mist.transform.SetParent(transform,false);mist.transform.rotation=Quaternion.Euler(90,0,0);waterMist=mist.AddComponent<ParticleSystem>();waterMist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var waterMain=waterMist.main;waterMain.playOnAwake=false;waterMain.loop=false;waterMain.duration=1;
            waterMain.startLifetime=new ParticleSystem.MinMaxCurve(.14f,.28f);waterMain.startSpeed=0;
            waterMain.startSize=new ParticleSystem.MinMaxCurve(.014f,.032f);waterMain.maxParticles=192;waterMain.gravityModifier=1;
            waterMain.simulationSpace=ParticleSystemSimulationSpace.World;waterMain.startColor=new Color(.72f,.93f,1,.65f);
            var waterEmission=waterMist.emission;waterEmission.enabled=false;var waterShape=waterMist.shape;waterShape.shapeType=ParticleSystemShapeType.Cone;waterShape.angle=12;waterShape.radius=.018f;
            mist.GetComponent<ParticleSystemRenderer>().sharedMaterial=WorkshopAssets.Get<Material>("Materials/WaterMist");
            var drop=GameObject.CreatePrimitive(PrimitiveType.Capsule);var waterRenderer=mist.GetComponent<ParticleSystemRenderer>();waterRenderer.renderMode=ParticleSystemRenderMode.Mesh;waterRenderer.mesh=drop.GetComponent<MeshFilter>().sharedMesh;Destroy(drop);
            waterRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;waterRenderer.receiveShadows=false;
            var fade=waterMist.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.08f),new GradientAlphaKey(.65f,.55f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var size=waterMist.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.15f));
            rings=new LineRenderer[8];ringAge=new float[8];ringRadius=new float[8];var points=new Vector3[33];for(int i=0;i<points.Length;i++){float angle=i*Mathf.PI*2/32;points[i]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));}
            for(int i=0;i<rings.Length;i++){rings[i]=WorkshopArt.Line("Pooled feedback ripple",transform,points,Color.white,.007f);rings[i].enabled=false;}
        }
        public void Play(string key, Vector3 position, XRNode? hand=null, float pitch=1f)
        {
            if(key=="launch"&&Flight)Flight.Liftoff();
            else if(clips.TryGetValue(key,out var clip) && clip&&(!lastAudio.TryGetValue(key,out float at)||Time.unscaledTime-at>.035f))
            {lastAudio[key]=Time.unscaledTime;var source=key=="record"?celebration:voices[voiceIndex++%voices.Length];source.Stop();source.transform.position=position;source.pitch=pitch;source.volume=soundVolume*.75f;source.PlayOneShot(clip);}
            if(hand.HasValue)
            {
                var device=InputDevices.GetDeviceAtXRNode(hand.Value);
                if(device.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                    device.SendHapticImpulse(0, Mathf.Clamp01((key=="snap"?.43f:key=="launch"?.7f:key=="grab"?.12f:key=="tap"?.16f:.22f)*hapticScale*Mathf.Clamp(pitch,.8f,1.5f)), key=="launch"?.14f:key=="snap"?.06f:.03f);
            }
            if(key=="record"&&!hand.HasValue)foreach(var node in new[]{XRNode.LeftHand,XRNode.RightHand}){var device=InputDevices.GetDeviceAtXRNode(node);if(device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,.35f*hapticScale,.09f);}
            if(key=="record")Burst(position,new Color(1,.76f,.26f),34);
            if(key=="fail")Halo(position,WorkshopArt.Orange,.10f);
            if(key=="snap")Halo(position,WorkshopArt.Teal,.075f);
        }
        public void Burst(Vector3 position,Color color,int count)
        {
            particles.transform.position=position;
            var emit=new ParticleSystem.EmitParams{startColor=color};particles.Emit(emit,count);
        }
        public void WaterJet(Vector3 position,Vector3 direction,Vector3 rocketVelocity,Color liquidColor,float exitSpeed)
        {
            // Aerated spray stays translucent even for dark cola. No persistent flight ribbon.
            Color tint=Color.Lerp(liquidColor,Color.white,.58f);tint.a=.65f;
            var main=waterMist.main;main.startColor=tint;direction.Normalize();
            waterMist.transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction));
            for(int i=0;i<14;i++)
            {
                var spray=(direction+Random.insideUnitSphere*.10f).normalized;
                var emit=new ParticleSystem.EmitParams{position=position+Random.insideUnitSphere*.006f,
                    velocity=rocketVelocity+spray*exitSpeed*Random.Range(.8f,1.1f),startColor=tint};
                waterMist.Emit(emit,1);
            }
        }
        public void ClearWaterJet(){if(waterMist)waterMist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
        public void Halo(Vector3 position,Color color,float radius)
        {
            int slot=nextRing++%rings.Length;var ring=rings[slot];ring.enabled=true;ring.transform.position=position;ring.startColor=ring.endColor=color;ringAge[slot]=0;ringRadius[slot]=radius;
        }
        void Update()
        {
            if(Mathf.Abs(previousVolume-soundVolume)>.01f){previousVolume=soundVolume;foreach(var voice in voices)voice.volume=soundVolume*.75f;celebration.volume=soundVolume*.75f;}
            for(int i=0;i<rings.Length;i++)if(rings[i].enabled){ringAge[i]+=Time.deltaTime;rings[i].transform.localScale=Vector3.one*ringRadius[i]*(1+ringAge[i]*3);rings[i].widthMultiplier=1;rings[i].startWidth=rings[i].endWidth=.007f*Mathf.Max(0,1-ringAge[i]/.28f);if(ringAge[i]>.28f)rings[i].enabled=false;}
        }
        void OnApplicationPause(bool paused){if(paused){foreach(var voice in voices)voice.Stop();celebration.Stop();}}
    }
}
