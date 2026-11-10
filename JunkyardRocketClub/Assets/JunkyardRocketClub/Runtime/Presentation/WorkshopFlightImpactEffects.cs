using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopFlightFeedback
    {
        readonly List<GameObject> impactDebris=new List<GameObject>();
        Mesh shardMesh;Material shardMaterial;
        public float EffectHoldUntil {get;private set;}
        public int BurstCount {get;private set;}
        public int WaterImpactCount {get;private set;}
        public int ActiveFragments=>impactDebris.FindAll(g=>g).Count;
        public void BottleBurst(Vector3 position,Color tint,Vector3 velocity,WorkshopPart[] pieces)
        {
            EnsureFlight();BurstCount++;LastStage="BOTTLE_BURST";EffectHoldUntil=Time.unscaledTime+1.45f;
            if(session.Tabletop){session.Tabletop.PresentBurst(position,pieces);foreach(var part in pieces)if(part)part.Visual.gameObject.SetActive(false);EffectHoldUntil=Time.unscaledTime+.95f;PlayFlightAudio("BOTTLE_BURST","burst",position,.7f);return;}
            foreach(var part in pieces)if(part)part.PlayBurst();
            ImpactSpray(position,new Color(.85f,.97f,1,.65f),60,2.5f,.045f,.12f);
            PlayFlightAudio("BOTTLE_BURST","burst",position,.88f);
            if(!shardMesh)
            {
                shardMesh=new Mesh{name="Curved PET burst strip"};var vertices=new Vector3[10];var triangles=new int[24];
                for(int i=0;i<5;i++){float a=(i/4f-.5f)*1.5f;vertices[i*2]=new Vector3(Mathf.Sin(a)*.065f,-.045f,(Mathf.Cos(a)-1)*.065f);vertices[i*2+1]=vertices[i*2]+Vector3.up*.09f;if(i<4){int v=i*2,t=i*6;triangles[t]=v;triangles[t+1]=v+1;triangles[t+2]=v+2;triangles[t+3]=v+2;triangles[t+4]=v+1;triangles[t+5]=v+3;}}
                shardMesh.vertices=vertices;shardMesh.triangles=triangles;shardMesh.RecalculateNormals();shardMesh.RecalculateBounds();
                shardMaterial=WorkshopArt.Material(Color.Lerp(tint,new Color(.80f,.94f,.92f),.7f));shardMaterial.SetFloat("_Smoothness",.7f);
            }
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*2/10;var radial=new Vector3(Mathf.Cos(a),.15f+Random.value*.6f,Mathf.Sin(a));
                var go=new GameObject("Pressure burst · curved PET fragment");go.transform.SetParent(transform,false);go.transform.SetPositionAndRotation(position+radial*.065f,Quaternion.Euler(Random.insideUnitSphere*180));go.transform.localScale=Vector3.one*Random.Range(.65f,1.1f);
                go.AddComponent<MeshFilter>().sharedMesh=shardMesh;go.AddComponent<MeshRenderer>().sharedMaterial=shardMaterial;go.AddComponent<SphereCollider>().radius=.025f;
                var body=go.AddComponent<Rigidbody>();body.mass=.002f;body.linearVelocity=velocity+radial*Random.Range(1.0f,2.2f);body.angularVelocity=Random.insideUnitSphere*12;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                impactDebris.Add(go);Destroy(go,2.6f);
            }

        }
        public void WaterImpact(Vector3 position,float speed)
        {
            WaterImpactCount++;LastStage="WATER_CONTACT";landingAt=Time.unscaledTime;EffectHoldUntil=Time.unscaledTime+.9f;
            if(session.Tabletop){PlayFlightAudio("WATER_CONTACT","water",position,.6f);return;}
            float force=Mathf.Clamp01(speed/15);ImpactSpray(position,new Color(.78f,.94f,.97f,.8f),Mathf.RoundToInt(Mathf.Lerp(22,55,force)),Mathf.Lerp(1,3.2f,force),.025f,.065f);
            for(int j=0;j<3;j++)
            {
                int i=nextRing++%rings.Length;var line=rings[i];line.transform.position=position+Vector3.up*(.006f+j*.001f);line.enabled=true;line.startColor=line.endColor=new Color(.76f,.94f,.91f,.72f);
                ages[i]=-j*.08f;radii[i]=Mathf.Lerp(.35f,1.1f,force)+j*.12f;lifetimes[i]=1.1f+j*.15f;
            }
            PlayFlightAudio("WATER_CONTACT","water",position,Mathf.Lerp(.48f,.82f,force));

        }
        void ImpactSpray(Vector3 point,Color color,int count,float speed,float minSize,float maxSize)
        {
            for(int i=0;i<count;i++)
            {
                var radial=Random.insideUnitCircle;var e=new ParticleSystem.EmitParams{position=point+new Vector3(radial.x*.025f,0,radial.y*.025f),velocity=new Vector3(radial.x*.6f,Random.Range(.35f,1.2f),radial.y*.6f)*speed,startLifetime=Random.Range(.45f,1.15f),startSize=Random.Range(minSize,maxSize),startColor=color};mist.Emit(e,1);
            }
        }
        void ClearImpacts(){EffectHoldUntil=0;foreach(var go in impactDebris)if(go){go.SetActive(false);Destroy(go);}impactDebris.Clear();}
    }
}
