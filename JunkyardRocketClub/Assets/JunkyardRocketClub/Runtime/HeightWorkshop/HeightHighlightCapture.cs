using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Presentation snapshots only. Replaying never re-runs PhysX or touches a wallet.
    [DefaultExecutionOrder(310)]
    public sealed class HeightHighlightCapture:MonoBehaviour
    {
        public sealed class Pose
        {
            public bool visible;public Vector3 position,scale;public Quaternion rotation;
            public MaterialPropertyBlock block;public Vector3[] vertices,normals;public Vector2[] uv;public Color[] colors;public int[] triangles;
            public ParticleSystem.Particle[] particles;
        }
        public sealed class Track
        {
            public string name;public Renderer source;public Mesh mesh;public Material[] materials;public bool dynamic,particle,ownsMesh;public ParticleSystemRenderMode particleMode;
            public readonly List<Pose> poses=new List<Pose>();public LineRenderer line;public ParticleSystem system;
        }
        public sealed class Frame
        {public float time,water,gas,pressure,speed;public Vector3 focus;}
        public sealed class Sound
        {public float time,gain;public AudioClip clip;}
        public sealed class Clip:IDisposable
        {
            public FlightReport report;public Vector3 origin;public float flightAt,volume;public bool sealedClip,truncated;
            public readonly List<Track> tracks=new List<Track>();public readonly List<Frame> frames=new List<Frame>();public readonly List<Sound> sounds=new List<Sound>();
            public float Duration=>frames.Count>0?frames[frames.Count-1].time:0;
            public void Dispose(){foreach(var t in tracks){if(t.mesh&&t.ownsMesh)Destroy(t.mesh);foreach(var m in t.materials)if(m)Destroy(m);}tracks.Clear();frames.Clear();sounds.Clear();}
            public int FrameIndex(float time)
            {int low=0,high=frames.Count-1;while(low<high){int middle=(low+high+1)/2;if(frames[middle].time<=time)low=middle;else high=middle-1;}return low;}
            public float EventTime(FlightEvent e)=>flightAt+e.time;
            public string Kind=>report.failure=="BOTTLE BURST"||report.DetachedCount>0||report.WaterLanding?"翻车也值得记录":report.wasRecord?"这次，飞得更高":"这东西居然能飞";
            public Vector2 Highlight()
            {
                var e=report.events.FirstOrDefault(x=>x.kind=="TANK_BURST"||x.kind=="CONNECTION_FAILED"||x.kind=="PART_DETACHED"||x.kind=="WATER_CONTACT");
                if(e==null&&report.failure=="BOTTLE BURST")return new Vector2(Mathf.Max(0,flightAt-2),Duration);
                if(e==null)e=report.events.FirstOrDefault(x=>x.kind=="APOGEE");
                float center=e!=null?EventTime(e):Duration*.6f;
                return new Vector2(Mathf.Clamp(center-5,0,Mathf.Max(0,Duration-1)),Mathf.Min(Duration,center+3));
            }
        }
        WorkshopSession session;Clip clip;float started,next,lastResult=-1;bool recording;int soundIndex;long bytes;
        readonly HashSet<Renderer> seen=new HashSet<Renderer>();
        public Clip Latest=>clip;public bool Ready=>clip!=null&&clip.report!=null&&clip.report.completed&&clip.sealedClip&&clip.frames.Count>1;
        public void Setup(WorkshopSession owner){session=owner;}
        public void Begin(FlightReport report)
        {
            clip?.Dispose();clip=new Clip{report=report,origin=session.launchPosition,volume=session.feedback.soundVolume};
            seen.Clear();started=Time.time;next=0;lastResult=-1;soundIndex=0;bytes=0;recording=true;Collect();Capture(0);
        }
        public void Liftoff(){if(recording){clip.flightAt=Time.time-started;soundIndex=0;}}
        void Collect()
        {
            foreach(var p in session.parts)if(p&&(p.attached||p.flightDetached))foreach(var r in p.GetComponentsInChildren<Renderer>(true))Register(r);
            if(session.feedback.Flight)foreach(var r in session.feedback.Flight.HighlightRenderers)Register(r);
            // The water-jet particles belong to the feedback director rather than the rocket.
            Register(session.feedback.HighlightWaterMist);
        }
        void Register(Renderer r)
        {
            if(!r||seen.Contains(r)||clip.tracks.Count>=224)return;
            var filter=r.GetComponent<MeshFilter>();var line=r as LineRenderer;var ps=r.GetComponent<ParticleSystem>();
            if(!line&&!ps&&(!filter||!filter.sharedMesh))return;seen.Add(r);
            var t=new Track{name=r.name,source=r,line=line,system=ps,particle=ps,materials=r.sharedMaterials.Select(m=>m?new Material(m):null).ToArray()};
            if(ps){var pr=(ParticleSystemRenderer)r;t.particleMode=pr.renderMode;if(pr.renderMode==ParticleSystemRenderMode.Mesh&&pr.mesh){t.ownsMesh=pr.mesh.isReadable;t.mesh=t.ownsMesh?Instantiate(pr.mesh):pr.mesh;}}
            if(!ps)
            {
                // GPU-only imported meshes must not be copied as runtime snapshot meshes.
                // Keep their immutable render asset; only readable/generated meshes are owned.
                t.ownsMesh=line||filter.sharedMesh.isReadable;t.mesh=line?new Mesh():t.ownsMesh?Instantiate(filter.sharedMesh):filter.sharedMesh;t.dynamic=line||t.mesh.name.Contains("meniscus");
            }
            for(int i=0;i<clip.frames.Count;i++)t.poses.Add(null);clip.tracks.Add(t);
        }
        void Capture(float time)
        {
            Collect();clip.frames.Add(new Frame{time=time,focus=session.bottle?session.bottle.transform.position:clip.origin,water=session.WaterThrust,gas=session.GasThrust,pressure=session.TelemetryPressure,speed=session.LiveVelocity.magnitude});
            foreach(var t in clip.tracks)
            {
                var r=t.source;if(!r){t.poses.Add(null);continue;}
                var p=new Pose{visible=r.enabled&&r.gameObject.activeInHierarchy,position=r.transform.position,rotation=r.transform.rotation,scale=r.transform.lossyScale};
                if(t.particle)
                {
                    int n=Mathf.Min(512,t.system.particleCount);p.particles=new ParticleSystem.Particle[n];t.system.GetParticles(p.particles);
                    for(int i=0;i<n;i++){var particle=p.particles[i];particle.startColor=particle.GetCurrentColor(t.system);particle.startSize3D=particle.GetCurrentSize3D(t.system);p.particles[i]=particle;}
                    if(t.system.main.simulationSpace!=ParticleSystemSimulationSpace.World)
                    {var basis=t.system.main.simulationSpace==ParticleSystemSimulationSpace.Custom?t.system.main.customSimulationSpace:t.system.transform;if(basis)for(int i=0;i<n;i++){var particle=p.particles[i];particle.position=basis.TransformPoint(particle.position);p.particles[i]=particle;}}
                    p.visible&=n>0;
                }
                else if(p.visible)
                {
                    p.block=new MaterialPropertyBlock();r.GetPropertyBlock(p.block);
                    if(t.dynamic)
                    {
                        Mesh mesh=t.mesh;
                        if(t.line){t.line.BakeMesh(mesh,session.rig.view,false);if(t.line.useWorldSpace){p.position=Vector3.zero;p.rotation=Quaternion.identity;p.scale=Vector3.one;}}
                        else mesh=r.GetComponent<MeshFilter>().sharedMesh;
                        p.vertices=mesh.vertices;p.normals=mesh.normals;p.uv=mesh.uv;p.colors=mesh.colors;p.triangles=mesh.triangles;
                    }
                }
                bytes+=512+(p.vertices?.Length??0)*32+(p.triangles?.Length??0)*4+(p.particles?.Length??0)*128;t.poses.Add(p);
            }
            var cues=session.feedback.Flight?.cues;
            if(cues!=null)while(soundIndex<cues.Count)
            {
                var cue=cues[soundIndex++];var audio=WorkshopAssets.Active.references.Select(x=>x.asset).OfType<AudioClip>().FirstOrDefault(a=>a.name==cue.clip);
                if(audio&&cue.time>=started)clip.sounds.Add(new Sound{time=cue.time-started,gain=cue.gain,clip=audio});
            }
        }
        void LateUpdate()
        {
            if(!recording||!session||session.IsPaused)return;
            float time=Time.time-started;
            if(time>=next){Capture(time);next=time+.05f;}
            if(session.phase==SessionPhase.Result){if(lastResult<0)lastResult=time;if(time-lastResult>=1.6f)Seal();}
            else if(session.phase==SessionPhase.Build)Seal();
            if(time>=96||bytes>=48*1024*1024){clip.truncated=true;Seal();}
        }
        void Seal(){if(!recording)return;recording=false;clip.sealedClip=true;}
        void OnDestroy(){clip?.Dispose();}
    }
}
