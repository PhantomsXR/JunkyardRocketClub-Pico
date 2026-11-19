using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    public sealed class XRTabletopEffects:MonoBehaviour
    {
        sealed class Slot
        {
            public ParticleSystem particles;public ParticleSystemRenderer renderer;public float until;
            public Mesh mesh;public MeshRenderer sprites;public Transform frame;
            public readonly ParticleSystem.Particle[] samples=new ParticleSystem.Particle[96];
            public readonly Vector3[] vertices=new Vector3[384];public readonly Color32[] colors=new Color32[384];
            public readonly Vector2[] uv=new Vector2[384];public readonly int[] indices=new int[576];
        }
        readonly Slot[] pool=new Slot[16];readonly List<ParticleSystem> systems=new List<ParticleSystem>();
        readonly AnimationCurve burstGrowth=AnimationCurve.Linear(0,.12f,1,1);
        readonly AnimationCurve dropletShrink=new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.15f,1),new Keyframe(1,.15f));
        XRTabletopWorkshop table;Material glowMaterial,ribbonMaterial,fragmentMaterial,dropletMaterial,ringMaterial,waterStreamMaterial,nozzleDropletMaterial;
        public event System.Action<string,Vector3,bool,string> Observed;
        float observerScale=.154f;
        bool Reduced=>table&&table.Session.progress.data.uiReduceMotion;
        float EffectScale=>Mathf.Clamp((table?table.Layout.FlightModelScale:observerScale)/.154f,.6f,2);
        public int ApogeeCount {get;private set;}public int RecordCount {get;private set;}public int BurstCount {get;private set;}public int TeleportCount {get;private set;}
        public Vector3 LastPosition {get;private set;}public float BurstHoldUntil {get;private set;}
        public int AssemblyCount {get;private set;}public Vector3 LastAssemblyPosition {get;private set;}
        public int PoolCapacity=>pool.Length;public double LastBurstCpuMilliseconds {get;private set;}
        public void Setup(XRTabletopWorkshop owner)
        {
            owner.Session.feedback.SpatialAssemblyPulse=EmitAssemblyPulse;
            table=owner;Initialize(owner.Layout.playSpaceAnchor,owner.Layout.assemblyAnchor.position);
        }
        public void SetupObservation(Transform frame,float scale=.154f){observerScale=scale;Initialize(frame,frame.position);}
        void Initialize(Transform frame,Vector3 warmup)
        {
            var shader=Shader.Find("JRC/XR/Tabletop Particle");glowMaterial=new Material(shader);glowMaterial.SetFloat("_Soft",1);
            ribbonMaterial=new Material(shader);ribbonMaterial.SetFloat("_Soft",0);ribbonMaterial.SetFloat("_Height",.32f);ringMaterial=new Material(glowMaterial);ringMaterial.SetFloat("_Ring",1);
            fragmentMaterial=new Material(ribbonMaterial){name="Thin PET fragment"};fragmentMaterial.SetFloat("_Shard",1);fragmentMaterial.SetFloat("_Height",.42f);
            dropletMaterial=new Material(glowMaterial){name="Short water droplet"};dropletMaterial.SetFloat("_Width",.367f);
            for(int i=0;i<pool.Length;i++)
            {
                var ps=CreateSystem("Reusable tabletop effect "+i,frame);var slot=new Slot{particles=ps,renderer=ps.GetComponent<ParticleSystemRenderer>()};pool[i]=slot;
                var sprites=new GameObject("Bounded effect sprites");sprites.layer=2;sprites.transform.SetParent(ps.transform,false);slot.frame=sprites.transform;
                slot.mesh=new Mesh{name="Reusable 96-particle sprite batch"};slot.mesh.MarkDynamic();sprites.AddComponent<MeshFilter>().sharedMesh=slot.mesh;slot.sprites=sprites.AddComponent<MeshRenderer>();slot.sprites.sharedMaterial=glowMaterial;slot.sprites.shadowCastingMode=ShadowCastingMode.Off;slot.sprites.receiveShadows=false;slot.sprites.enabled=false;slot.renderer.enabled=false;
                for(int p=0;p<96;p++){int v=p*4,t=p*6;slot.uv[v]=Vector2.zero;slot.uv[v+1]=Vector2.right;slot.uv[v+2]=Vector2.one;slot.uv[v+3]=Vector2.up;slot.indices[t]=v;slot.indices[t+1]=v+1;slot.indices[t+2]=v+2;slot.indices[t+3]=v;slot.indices[t+4]=v+2;slot.indices[t+5]=v+3;}
                ps.transform.position=warmup+Vector3.up*.1f;ps.Play();ps.Emit(new ParticleSystem.EmitParams{startColor=Color.clear,startSize=.001f,startLifetime=.025f},1);
            }
            RenderPipelineManager.beginCameraRendering+=RenderSprites;
        }
        ParticleSystem CreateSystem(string name,Transform parent)
        {
            var go=new GameObject(name);go.layer=2;go.transform.SetParent(parent,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.playOnAwake=false;main.loop=false;main.useUnscaledTime=true;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.simulationSpace=ParticleSystemSimulationSpace.World;main.scalingMode=ParticleSystemScalingMode.Shape;main.maxParticles=96;main.startSpeed=0;main.startSize=.001f;
            var shape=ps.shape;shape.enabled=false;var emission=ps.emission;emission.enabled=false;
            var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.4f),new GradientAlphaKey(0,1)});fade.color=gradient;
            // Bounded scalar billboards keep low-count effects on the same path as
            // the original tabletop sparks; thin silhouettes are clipped in shader.
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.enableGPUInstancing=false;renderer.minParticleSize=0;renderer.maxParticleSize=.02f;renderer.sharedMaterial=glowMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;systems.Add(ps);return ps;
        }
        Slot Rent(Vector3 point,float duration,Material material,bool spin=false)
        {
            Slot slot=pool[0];foreach(var candidate in pool)if(candidate.until<=Time.unscaledTime){slot=candidate;break;}else if(candidate.until<slot.until)slot=candidate;
            slot.particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);slot.until=Time.unscaledTime+duration;slot.particles.transform.position=point;
            slot.renderer.sharedMaterial=material;slot.sprites.sharedMaterial=material;slot.renderer.maxParticleSize=material==ringMaterial?.18f:.02f;slot.renderer.renderMode=ParticleSystemRenderMode.Billboard;slot.renderer.lengthScale=1;slot.renderer.velocityScale=0;
            var main=slot.particles.main;main.loop=false;main.gravityModifier=0;main.startRotation3D=false;main.startSize3D=false;
            var size=slot.particles.sizeOverLifetime;size.enabled=false;var rotation=slot.particles.rotationOverLifetime;rotation.enabled=spin;if(spin){rotation.separateAxes=false;rotation.z=4;}
            slot.particles.Play();return slot;
        }
        public ParticleSystem CreateJet(Transform parent)
        {
            var ps=CreateSystem("Tabletop propulsion · water and gas",parent);var main=ps.main;main.loop=true;main.startLifetime=.12f;main.startSpeed=.6f;main.startSize=.002f;main.startColor=new Color(.8f,.96f,1);
            var emission=ps.emission;emission.enabled=true;emission.rateOverTime=0;var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=10;shape.radius=.0015f;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.05f));return ps;
        }
        Material NozzleDropletMaterial()
        {
            if(!nozzleDropletMaterial)
            {
                nozzleDropletMaterial=new Material(glowMaterial){name="Nozzle spray droplets"};
                nozzleDropletMaterial.SetFloat("_Width",.74f);
            }
            return nozzleDropletMaterial;
        }
        internal ParticleSystem CreateNozzleParticles(Transform parent,bool water)
        {
            var ps=CreateJet(parent);ps.name=water?"Nozzle water droplets":"Nozzle gas mist";
            var main=ps.main;main.maxParticles=water?36:20;
            // Liquid breaks away. Keep the short gas cloud next to the outlet
            // so it reads as gas flow even when the miniature climbs quickly.
            if(!water)main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startLifetime=water?new ParticleSystem.MinMaxCurve(.077f,.112f):new ParticleSystem.MinMaxCurve(.065f,.101f);
            main.startColor=water?new ParticleSystem.MinMaxGradient(new Color(.40f,.85f,1,.95f),new Color(.82f,.98f,1,.98f)):
                new ParticleSystem.MinMaxGradient(new Color(.89f,.94f,1,.44f),new Color(.98f,1,1,.62f));
            var shape=ps.shape;shape.angle=water?32:20;
            var size=ps.sizeOverLifetime;
            size.size=new ParticleSystem.MinMaxCurve(1,water?dropletShrink:new AnimationCurve(new Keyframe(0,.56f),new Keyframe(.48f,1),new Keyframe(1,.92f)));
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.maxParticleSize=water?.045f:.085f;
            if(water)renderer.sharedMaterial=NozzleDropletMaterial();
            return ps;
        }
        internal ParticleSystem CreateLaunchSplash(Transform parent)
        {
            var ps=CreateSystem("Liftoff pad splash",parent);
            var main=ps.main;main.maxParticles=16;main.gravityModifier=.11f;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=NozzleDropletMaterial();renderer.maxParticleSize=.045f;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,dropletShrink);
            return ps;
        }
        internal void PlayLaunchSplash(ParticleSystem splash,Vector3 point,Vector3 up,Vector3 right,float energy,float scale)
        {
            bool reduced=Reduced;
            splash.transform.position=point;
            splash.Play();
            for(int i=0,count=reduced?5:13;i<count;i++)
            {
                var outward=Quaternion.AngleAxis(i*137.5f,up)*right;
                float speed=Random.Range(.105f,.25f)*scale*Mathf.Lerp(.65f,1,energy)*(reduced?.65f:1);
                var velocity=outward*speed+up*Random.Range(.09f,.17f)*scale;
                splash.Emit(new ParticleSystem.EmitParams{position=point+outward*Random.Range(.0005f,.0045f)*scale,
                    velocity=velocity,startLifetime=reduced?.13f:Random.Range(.15f,.23f),
                    startSize=Random.Range(.0052f,.0085f)*scale,startColor=new Color(.55f,.87f,1,.96f),rotation=Random.Range(-48,48)},1);
            }
        }
        internal LineRenderer CreateWaterStream(Transform parent)
        {
            if(!waterStreamMaterial)waterStreamMaterial=new Material(Shader.Find("JRC/XR/Flight Accent"));
            var go=new GameObject("Nozzle water stream"){layer=2};
            go.transform.SetParent(parent,false);
            var stream=go.AddComponent<LineRenderer>();
            stream.sharedMaterial=waterStreamMaterial;
            stream.useWorldSpace=true;
            stream.positionCount=4;
            stream.numCapVertices=3;
            stream.shadowCastingMode=ShadowCastingMode.Off;
            stream.receiveShadows=false;
            stream.widthCurve=new AnimationCurve(new Keyframe(0,.82f),new Keyframe(.20f,1),new Keyframe(.58f,.62f),new Keyframe(1,.07f));
            var fade=new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(new Color(.85f,.97f,1),0),new GradientColorKey(new Color(.40f,.80f,.96f),1)},
                new[]{new GradientAlphaKey(.96f,0),new GradientAlphaKey(.83f,.24f),new GradientAlphaKey(.28f,.62f),new GradientAlphaKey(0,1)});
            stream.colorGradient=fade;
            stream.enabled=false;
            return stream;
        }
        public void Emit(string kind,Vector3 point,bool record=false,string source=null)
        {
            Observed?.Invoke(kind,point,record,source);LastPosition=point;bool reduced=Reduced;
            if(kind=="BURST"){long start=System.Diagnostics.Stopwatch.GetTimestamp();EmitBurst(point,reduced);LastBurstCpuMilliseconds=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000d/System.Diagnostics.Stopwatch.Frequency;return;}
            if(kind=="APOGEE"){ApogeeCount++;if(record)RecordCount++;}else if(kind=="TELEPORT")TeleportCount++;
            bool confetti=kind=="APOGEE"&&record;var slot=Rent(point,confetti?1.9f:.9f,confetti?ribbonMaterial:glowMaterial,confetti);var main=slot.particles.main;main.gravityModifier=confetti?.035f:0;main.startSize3D=false;
            int count=reduced?10:confetti?64:kind=="APOGEE"?14:24;float scale=EffectScale;
            for(int i=0;i<count;i++)
            {
                var direction=Random.onUnitSphere;direction.y=Mathf.Abs(direction.y)*.7f+.2f;
                float edge=confetti?Random.Range(.0045f,.008f)*scale:kind=="APOGEE"?Random.Range(.0018f,.0048f)*scale:Random.Range(.0025f,.007f);
                slot.particles.Emit(new ParticleSystem.EmitParams{position=point+Random.insideUnitSphere*.006f,velocity=direction*(reduced?.035f:confetti?.14f:.07f),startLifetime=confetti?Random.Range(1.1f,1.8f):Random.Range(.35f,.8f),startSize=edge,startColor=confetti?Color.HSVToRGB(i/(float)count,.50f,1):new Color(.75f,.95f,1),rotation=Random.Range(0,360)},1);
            }
        }
        void EmitBurst(Vector3 point,bool reduced)
        {
            BurstCount++;BurstHoldUntil=Time.unscaledTime+.95f;float scale=EffectScale;
            var fragments=Rent(point,1.05f,fragmentMaterial);var main=fragments.particles.main;main.gravityModifier=.06f;
            var spin=fragments.particles.rotationOverLifetime;spin.enabled=true;spin.separateAxes=false;spin.z=3;
            int count=reduced?6:12;
            for(int i=0;i<count;i++)
            {
                float edge=Random.Range(.007f,.012f)*scale;
                fragments.particles.Emit(new ParticleSystem.EmitParams{position=point+Random.insideUnitSphere*.008f*scale,velocity=Random.onUnitSphere*(reduced?.07f:.25f)*scale,startLifetime=Random.Range(.65f,1),startSize=edge,startColor=new Color(.86f,.94f,.96f,.6f),rotation=Random.Range(0,360)},1);
            }
            var water=Rent(point,.75f,dropletMaterial);main=water.particles.main;main.gravityModifier=.04f;
            // A shader-clipped silhouette gives short drops without camera-velocity
            // stretching or runtime changes to the particle vertex layout.
            var waterSize=water.particles.sizeOverLifetime;waterSize.enabled=true;waterSize.size=new ParticleSystem.MinMaxCurve(1,dropletShrink);
            for(int i=0;i<(reduced?10:40);i++)
            {
                float drop=Random.Range(.002f,.005f)*scale;
                water.particles.Emit(new ParticleSystem.EmitParams{position=point+Random.insideUnitSphere*.006f*scale,velocity=Random.onUnitSphere*(reduced?.09f:Random.Range(.15f,.4f))*scale,startLifetime=Random.Range(.35f,.7f),startSize=drop*1.5f,startColor=new Color(.72f,.94f,1)},1);
            }
            var ring=Rent(point,.3f,ringMaterial);var size=ring.particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,burstGrowth);
            ring.particles.Emit(new ParticleSystem.EmitParams{position=point,startLifetime=.28f,startSize=.12f*scale,startColor=new Color(.75f,.95f,1,.8f)},1);
        }
        public void EmitContact(Vector3 point,bool water,string source=null)
        {
            Observed?.Invoke(water?"WATER_CONTACT":"GROUND_CONTACT",point,false,source);
            bool reduced=Reduced;float scale=EffectScale;
            var slot=Rent(point,.4f,ringMaterial);var size=slot.particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,burstGrowth);
            slot.renderer.renderMode=ParticleSystemRenderMode.HorizontalBillboard;
            var tint=water?new Color(.72f,.94f,1,.7f):new Color(.88f,.88f,.77f,.65f);
            slot.particles.Emit(new ParticleSystem.EmitParams{position=point,startLifetime=reduced?.16f:.35f,startSize=(reduced?.045f:.075f)*scale,startColor=tint},1);
        }
        void EmitAssemblyPulse(Vector3 point,Color tint,bool reduced)
        {
            AssemblyCount++;LastAssemblyPosition=point;var slot=Rent(point,.3f,ringMaterial);var size=slot.particles.sizeOverLifetime;
            size.enabled=!reduced;size.size=new ParticleSystem.MinMaxCurve(1,burstGrowth);
            slot.particles.Emit(new ParticleSystem.EmitParams{position=point,startLifetime=.28f,startSize=reduced?.04f:.06f,startColor=tint},1);
        }
        void Update()
        {
            systems.RemoveAll(p=>!p);foreach(var ps in systems)if(table&&table.Session.IsPaused){if(!ps.isPaused)ps.Pause();}else if(ps.isPaused)ps.Play();
        }
        void RenderSprites(ScriptableRenderContext context,Camera view)
        {
            if(!view||(view.cullingMask&(1<<2))==0)return;
            // Native particles retain simulation/lifetimes. Reusable vertex batches
            // make their physical size explicit, including low-count XR effects.
            foreach(var slot in pool)
            {
                if(slot==null||!slot.particles||!slot.frame.gameObject.activeInHierarchy)continue;
                int count=slot.particles.GetParticles(slot.samples),drawn=0;var inverse=slot.frame.worldToLocalMatrix;
                bool horizontal=slot.renderer.renderMode==ParticleSystemRenderMode.HorizontalBillboard;
                var right=horizontal?Vector3.right:view.transform.right;var up=horizontal?Vector3.forward:view.transform.up;
                float tangent=Mathf.Tan(Mathf.Clamp(view.fieldOfView,20,160)*Mathf.Deg2Rad*.5f);
                for(int i=0;i<count;i++)
                {
                    var particle=slot.samples[i];var tint=particle.GetCurrentColor(slot.particles);if(tint.a==0||particle.remainingLifetime<=0)continue;
                    var size=particle.GetCurrentSize3D(slot.particles);float depth=Mathf.Max(.01f,Vector3.Dot(particle.position-view.transform.position,view.transform.forward));float cap=2*depth*tangent*slot.renderer.maxParticleSize;
                    float half=.5f*Mathf.Min(Mathf.Max(0,size.x),cap);float angle=particle.rotation*Mathf.Deg2Rad,c=Mathf.Cos(angle),s=Mathf.Sin(angle);var x=(right*c+up*s)*half;var y=(-right*s+up*c)*half;int v=drawn*4;
                    slot.vertices[v]=inverse.MultiplyPoint3x4(particle.position-x-y);slot.vertices[v+1]=inverse.MultiplyPoint3x4(particle.position+x-y);slot.vertices[v+2]=inverse.MultiplyPoint3x4(particle.position+x+y);slot.vertices[v+3]=inverse.MultiplyPoint3x4(particle.position-x+y);
                    slot.colors[v]=slot.colors[v+1]=slot.colors[v+2]=slot.colors[v+3]=tint;drawn++;
                }
                slot.sprites.enabled=drawn>0;if(drawn==0)continue;
                // Clear indices before shrinking the vertex buffer; all storage is
                // reused and no per-event render objects or materials are created.
                slot.mesh.SetIndices(slot.indices,0,0,MeshTopology.Triangles,0,false);
                slot.mesh.SetVertices(slot.vertices,0,drawn*4);slot.mesh.SetColors(slot.colors,0,drawn*4);slot.mesh.SetUVs(0,slot.uv,0,drawn*4);slot.mesh.SetIndices(slot.indices,0,drawn*6,MeshTopology.Triangles,0,true);
            }
        }
        void OnDestroy(){RenderPipelineManager.beginCameraRendering-=RenderSprites;if(table&&table.Session&&table.Session.feedback&&ReferenceEquals(table.Session.feedback.SpatialAssemblyPulse?.Target,this))table.Session.feedback.SpatialAssemblyPulse=null;foreach(var slot in pool)if(slot?.mesh)Destroy(slot.mesh);foreach(var ps in systems)if(ps)Destroy(ps.gameObject);if(glowMaterial)Destroy(glowMaterial);if(ribbonMaterial)Destroy(ribbonMaterial);if(fragmentMaterial)Destroy(fragmentMaterial);if(dropletMaterial)Destroy(dropletMaterial);if(ringMaterial)Destroy(ringMaterial);if(waterStreamMaterial)Destroy(waterStreamMaterial);if(nozzleDropletMaterial)Destroy(nozzleDropletMaterial);}
    }
}
