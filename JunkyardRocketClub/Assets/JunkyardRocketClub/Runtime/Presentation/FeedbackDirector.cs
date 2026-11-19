using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace JunkyardRocketClub
{
    public sealed partial class FeedbackDirector : MonoBehaviour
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
        public Renderer HighlightWaterMist=>waterMist?waterMist.GetComponent<ParticleSystemRenderer>():null;
        float previousVolume=-1;
        LineRenderer[] rings;
        float[] ringAge,ringRadius;
        int nextRing;
        void Awake()
        {
            SetupAudio();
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
            =>Play(key,position,hand,pitch,null);
        void Play(string key,Vector3 position,XRNode? hand,float pitch,float? gain)
        {
            if(assemblyFeedback!=null&&AssemblyKey(key)){assemblyFeedback.Record(pitch);return;}
            if(key=="launch"&&Flight){AudioEventCount++;Flight.Liftoff();}
            else if(gain!=0f)PlayFeedbackAudio(key,position,pitch,gain);
            if(hand.HasValue)
            {
                var device=InputDevices.GetDeviceAtXRNode(hand.Value);
                if(device.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                    device.SendHapticImpulse(0, Mathf.Clamp01((key.StartsWith("snap")?.43f:key=="launch"?.7f:key=="grab"?.12f:key=="tap"?.16f:.22f)*hapticScale*Mathf.Clamp(pitch,.8f,1.5f)), key=="launch"?.14f:key.StartsWith("snap")?.06f:.03f);
            }
            if(key=="record")RecordCelebration(position,!hand.HasValue);
            if(key=="fail")Halo(position,WorkshopArt.Orange,.10f);
            if(key.StartsWith("snap")){if(spatialAssemblyFlush&&SpatialAssemblyPulse!=null)SpatialAssemblyPulse(position,assemblyFlushTint,reducedAssemblyFlush);else Halo(position,spatialAssemblyFlush?assemblyFlushTint:WorkshopArt.Teal,spatialAssemblyFlush?.022f:.075f);}
        }
        internal void RecordCelebration(Vector3 position,bool bothHands=true)
        {
            if(bothHands)foreach(var node in new[]{XRNode.LeftHand,XRNode.RightHand})
            {var device=InputDevices.GetDeviceAtXRNode(node);if(device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,.35f*hapticScale,.09f);}
            Burst(position,new Color(1,.76f,.26f),34);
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
            if(Mathf.Abs(previousVolume-soundVolume)>.01f){previousVolume=soundVolume;RefreshAudioGain();}
            for(int i=0;i<rings.Length;i++)if(rings[i].enabled){ringAge[i]+=Time.deltaTime;rings[i].transform.localScale=Vector3.one*ringRadius[i]*(1+ringAge[i]*3);rings[i].widthMultiplier=1;rings[i].startWidth=rings[i].endWidth=.007f*Mathf.Max(0,1-ringAge[i]/.28f);if(ringAge[i]>.28f)rings[i].enabled=false;}
        }
        void OnApplicationPause(bool paused){if(paused)StopAudio();}
    }
}
