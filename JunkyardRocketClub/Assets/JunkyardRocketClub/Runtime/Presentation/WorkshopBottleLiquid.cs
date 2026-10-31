using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // A bounded volume approximation. A plane cuts the bottle interior at any orientation;
    // equal-volume samples preserve fill when inspecting or tumbling the bottle.
    public sealed class WorkshopBottleLiquid:MonoBehaviour
    {
        WorkshopPart part;Mesh surface,volume;MeshRenderer volumeRenderer,surfaceRenderer,volumeAbsorption,surfaceAbsorption;
        bool playback;float playbackFraction;
        MaterialPropertyBlock properties,transition;readonly List<Material> ownedMaterials=new List<Material>();
        readonly List<Vector3> cut=new List<Vector3>(256),cap=new List<Vector3>(257),normals=new List<Vector3>(257);
        readonly List<Vector2> capUV=new List<Vector2>(257);readonly List<int> triangles=new List<int>(768);
        readonly HashSet<long> cutKeys=new HashSet<long>();
        Vector3[] shell,samples;float[] projections;readonly float[] volumeTable=new float[65];
        Vector3 lastPosition,lastProbePosition,lastVelocity,filteredAcceleration,worldNormal=Vector3.up,planeNormal=Vector3.up,lastNormal;
        Vector2 slosh,sloshVelocity;float height,radius,min,max,displayed,level,agitation,lastFraction=-1;bool sampled;
        const int Sides=48,Rows=32,SampleCount=512;
        public float VisibleFraction=>displayed;
        public float SurfaceHeight=>level;
        public float Agitation=>agitation;
        public Vector3 WorldSurfaceNormal=>transform.TransformDirection(planeNormal).normalized;
        public float SampledVolumeFraction {get;private set;}
        public int SurfaceVertexCount=>cap.Count;
        public void Setup(WorkshopPart owner,float bottleHeight,float bottleRadius)
        {properties=new MaterialPropertyBlock();transition=new MaterialPropertyBlock();part=owner;height=bottleHeight;radius=bottleRadius;min=-height*.465f;max=height*.47f;Build();}
        // Recorded actors contain no WorkshopPart/session. They use the same liquid geometry
        // and shader with a sampled fraction, without touching live simulation or saved designs.
        public void SetupPlayback(float bottleHeight,float bottleRadius)
        {playback=true;Setup(null,bottleHeight,bottleRadius);}
        public void SetPlaybackFraction(float value){playbackFraction=Mathf.Clamp01(value);}
        float RadiusAt(float y)=>radius*WorkshopPolishedArt.RadiusAt(y/height+.5f);
        void Build()
        {
            volume=WorkshopPolishedArt.Lathe("Closed bottle liquid wall",Sides,Rows,t=>{float y=Mathf.Lerp(min,max,t);return new Vector2(RadiusAt(y),y);});
            // Seal both ends of the contained volume, including the inverted bottle base.
            var wallVertices=new List<Vector3>(volume.vertices);var wallUV=new List<Vector2>(volume.uv);var wallTriangles=new List<int>(volume.triangles);
            for(int end=0;end<2;end++)
            {int ring=end==0?0:Rows*(Sides+1),center=wallVertices.Count;wallVertices.Add(new Vector3(0,end==0?min:max,0));wallUV.Add(Vector2.one*.5f);for(int x=0;x<Sides;x++){wallTriangles.Add(center);wallTriangles.Add(ring+(end==0?x:x+1));wallTriangles.Add(ring+(end==0?x+1:x));}}
            volume.SetVertices(wallVertices);volume.SetUVs(0,wallUV);volume.SetTriangles(wallTriangles,0);volume.RecalculateNormals();volume.RecalculateBounds();shell=volume.vertices;
            volumeRenderer=Create("Liquid absorption volume",volume,false);surface=new Mesh{name="Conserved moving meniscus"};surface.MarkDynamic();surfaceRenderer=Create("Liquid meniscus and foam",surface,true);
            volumeAbsorption=Create("Liquid colour transmission",volume,false,true);surfaceAbsorption=Create("Surface colour transmission",surface,true,true);
            for(int i=1;i<volumeTable.Length;i++){float a=Mathf.Lerp(min,max,(i-1)/64f),b=Mathf.Lerp(min,max,i/64f);volumeTable[i]=volumeTable[i-1]+(RadiusAt(a)*RadiusAt(a)+RadiusAt(b)*RadiusAt(b))*.5f*(b-a);}
            float total=volumeTable[64];for(int i=1;i<volumeTable.Length;i++)volumeTable[i]/=total;
            samples=new Vector3[SampleCount];projections=new float[SampleCount];
            for(int i=0;i<SampleCount;i++){float y=HeightForVolume((i+.5f)/SampleCount),r=Mathf.Sqrt(Mathf.Repeat(i*.754877666f,.999999f))*RadiusAt(y),a=i*2.39996323f;samples[i]=new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);}
        }
        float HeightForVolume(float fraction)
        {for(int i=1;i<65;i++)if(volumeTable[i]>=fraction)return Mathf.Lerp(min,max,(i-1+Mathf.InverseLerp(volumeTable[i-1],volumeTable[i],fraction))/64f);return max;}
        MeshRenderer Create(string name,Mesh mesh,bool top,bool absorption=false)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();var source=Resources.Load<Material>("Polish/LiquidPBR")??WorkshopAssets.Get<Material>("Materials/BottleWater");
            var material=new Material(source){name=absorption?"Liquid Beer-Lambert transmission":top?"Liquid surface finish":"Liquid volume finish",renderQueue=absorption?2990:top?3010:3000};
            material.SetFloat("_AbsorptionPass",absorption?1:0);
            material.SetFloat("_SrcBlend",(float)(absorption?BlendMode.DstColor:BlendMode.One));
            material.SetFloat("_DstBlend",(float)(absorption?BlendMode.Zero:BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_Cull",!absorption&&top?(float)CullMode.Off:(float)CullMode.Back);ownedMaterials.Add(material);
            renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;return renderer;
        }
        void LateUpdate()
        {
            if(!surface||samples==null||!playback&&(!part||!part.session))return;var session=part?part.session:null;if(session&&session.IsPaused)return;
            float dt=Mathf.Clamp(Time.deltaTime,.0001f,.05f),wanted=playback?playbackFraction:part.attached?session.LiquidFractionFor(part):0;displayed=playback?wanted:Mathf.MoveTowards(displayed,wanted,dt*3);
            volumeRenderer.enabled=surfaceRenderer.enabled=volumeAbsorption.enabled=surfaceAbsorption.enabled=displayed>.002f;if(!volumeRenderer.enabled){sampled=false;return;}
            var body=playback?null:part.flightDetached?part.GetComponentInParent<Rigidbody>():session.bottle?session.bottle.body:part.body;
            // An offset point also detects rotation about the bottle centre (Alec Tremblay's breakdown).
            var probePosition=transform.TransformPoint(Vector3.up*height*.35f);
            Vector3 velocity=body&&!body.isKinematic?body.GetPointVelocity(probePosition):sampled?(probePosition-lastProbePosition)/dt:Vector3.zero;
            bool transfer=session&&session.IsTransferring||!sampled||(transform.position-lastPosition).sqrMagnitude>1;
            var acceleration=transfer?Vector3.zero:Vector3.ClampMagnitude((velocity-lastVelocity)/dt,100);
            filteredAcceleration=Vector3.Lerp(filteredAcceleration,acceleration,1-Mathf.Exp(-dt*9));
            var effectiveGravity=Physics.gravity-filteredAcceleration;
            if(effectiveGravity.sqrMagnitude>.75f)worldNormal=Vector3.Slerp(worldNormal,-effectiveGravity.normalized,1-Mathf.Exp(-dt*7));
            var localAcceleration=transform.InverseTransformDirection(filteredAcceleration);
            sloshVelocity+=(-slosh*42-sloshVelocity*7-new Vector2(localAcceleration.x,localAcceleration.z)*.16f)*dt;
            slosh+=sloshVelocity*dt;slosh=Vector2.ClampMagnitude(slosh,.20f);
            planeNormal=(transform.InverseTransformDirection(worldNormal)+new Vector3(slosh.x,0,slosh.y)).normalized;
            float disturbance=Mathf.Clamp01(filteredAcceleration.magnitude*.025f+sloshVelocity.magnitude*.8f);
            agitation=Mathf.MoveTowards(agitation,disturbance,dt*(disturbance>agitation?3:.6f));
            lastPosition=transform.position;lastProbePosition=probePosition;lastVelocity=velocity;sampled=true;
            if((planeNormal-lastNormal).sqrMagnitude>.000002f||Mathf.Abs(lastFraction-displayed)>.0005f)
            {
                for(int i=0;i<SampleCount;i++)projections[i]=Vector3.Dot(samples[i],planeNormal);Array.Sort(projections);
                float index=Mathf.Clamp(displayed*SampleCount-.5f,0,SampleCount-1);int lower=Mathf.FloorToInt(index);level=Mathf.Lerp(projections[lower],projections[Mathf.Min(SampleCount-1,lower+1)],index-lower);
                RebuildSurface();lastNormal=planeNormal;lastFraction=displayed;int filled=0;foreach(var point in samples)if(Vector3.Dot(point,planeNormal)<=level)filled++;SampledVolumeFraction=filled/(float)SampleCount;
            }
            var liquid=session?session.liquid:null;properties.Clear();properties.SetColor("_WaterTint",liquid?liquid.color:new Color(.1f,.63f,.78f));properties.SetVector("_LiquidPlane",new Vector4(planeNormal.x,planeNormal.y,planeNormal.z,level));
            // Art-directed absorption coefficients in inverse metres; independent of physical density.
            properties.SetVector("_Absorption",liquid&&liquid.id=="cola"?new Vector4(20,42,58,0):liquid&&liquid.id=="soda"?new Vector4(.8f,7,26,0):new Vector4(1.2f,.4f,.15f,0));properties.SetFloat("_Carbonation",liquid?Mathf.Clamp01(liquid.carbonation/12):0);properties.SetFloat("_Radius",radius);properties.SetFloat("_MinY",min);properties.SetFloat("_MaxY",max);properties.SetFloat("_Agitation",agitation);properties.SetFloat("_WaveStrength",.00015f+slosh.magnitude*.004f+agitation*.0005f);
            volumeRenderer.GetPropertyBlock(transition);properties.SetFloat("_Dissolve",transition.GetFloat("_Dissolve"));properties.SetFloat("_IsSurface",0);volumeRenderer.SetPropertyBlock(properties);volumeAbsorption.SetPropertyBlock(properties);properties.SetFloat("_IsSurface",1);surfaceRenderer.SetPropertyBlock(properties);surfaceAbsorption.SetPropertyBlock(properties);
        }
        void Edge(Vector3 a,Vector3 b,float da,float db)
        {
            if(da*db>0||Mathf.Abs(da-db)<.0000001f)return;var p=Vector3.Lerp(a,b,Mathf.Clamp01(da/(da-db)));
            int x=Mathf.RoundToInt(p.x*100000),y=Mathf.RoundToInt(p.y*100000),z=Mathf.RoundToInt(p.z*100000);long key=((long)(x+65536)<<34)^((long)(y+65536)<<17)^(uint)(z+65536);if(cutKeys.Add(key))cut.Add(p);
        }
        void RebuildSurface()
        {
            cut.Clear();cutKeys.Clear();cap.Clear();normals.Clear();capUV.Clear();triangles.Clear();
            for(int row=0;row<Rows;row++)for(int x=0;x<Sides;x++)
            {
                int i=row*(Sides+1)+x;var a=shell[i];var b=shell[i+1];var c=shell[i+Sides+1];var d=shell[i+Sides+2];
                float da=Vector3.Dot(a,planeNormal)-level,db=Vector3.Dot(b,planeNormal)-level,dc=Vector3.Dot(c,planeNormal)-level,dd=Vector3.Dot(d,planeNormal)-level;
                if(Mathf.Min(Mathf.Min(da,db),Mathf.Min(dc,dd))>0||Mathf.Max(Mathf.Max(da,db),Mathf.Max(dc,dd))<0)continue;Edge(a,b,da,db);Edge(b,d,db,dd);Edge(d,c,dd,dc);Edge(c,a,dc,da);
            }
            if(cut.Count<3){surface.Clear();return;}
            Vector3 center=Vector3.zero;foreach(var point in cut)center+=point;center/=cut.Count;
            var u=Vector3.Cross(planeNormal,Mathf.Abs(planeNormal.y)>.9f?Vector3.right:Vector3.up).normalized;var v=Vector3.Cross(planeNormal,u);
            cut.Sort((a,b)=>Mathf.Atan2(Vector3.Dot(a-center,v),Vector3.Dot(a-center,u)).CompareTo(Mathf.Atan2(Vector3.Dot(b-center,v),Vector3.Dot(b-center,u))));cap.Add(center);cap.AddRange(cut);
            foreach(var point in cap){normals.Add(planeNormal);capUV.Add(new Vector2(Vector3.Dot(point-center,u),Vector3.Dot(point-center,v))/Mathf.Max(.01f,radius*2)+Vector2.one*.5f);}
            for(int i=1;i<=cut.Count;i++){triangles.Add(0);triangles.Add(i);triangles.Add(i==cut.Count?1:i+1);}
            surface.Clear();surface.SetVertices(cap);surface.SetNormals(normals);surface.SetUVs(0,capUV);surface.SetTriangles(triangles,0);surface.RecalculateBounds();
        }
        void OnDestroy(){if(surface)Destroy(surface);if(volume)Destroy(volume);foreach(var material in ownedMaterials)if(material)Destroy(material);}
    }
}
