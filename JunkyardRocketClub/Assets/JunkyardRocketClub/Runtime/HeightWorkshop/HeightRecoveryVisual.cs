using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Presentation only. Live physics and replays supply the same inflation amount.
    public sealed class HeightRecoveryVisual:MonoBehaviour
    {
        public Transform Expanded {get;private set;}
        float inflationSeconds;
        public void Setup(Transform expanded,float seconds){Expanded=expanded;inflationSeconds=seconds;SetInflation(0);}
        public void SetInflation(float amount)
        {
            if(!Expanded)return;
            amount=Mathf.Clamp01(amount);Expanded.gameObject.SetActive(amount>0);
            Expanded.localScale=Vector3.one*Mathf.Max(.001f,amount);
            Expanded.rotation=Quaternion.identity;
        }
        public void RenderRecorded(List<FlightEvent> events,string partId,float time)
        {
            var deployed=events.Find(e=>e.kind=="RECOVERY_DEPLOYED"&&e.partId==partId);
            var contact=events.Find(e=>e.kind=="GROUND_CONTACT"||e.kind=="WATER_CONTACT"||e.kind=="LANDED");
            float at=contact==null?time:Mathf.Min(time,contact.time);
            SetInflation(deployed==null?0:(at-deployed.time)/Mathf.Max(.1f,inflationSeconds));
        }
    }
    public static partial class HeightModuleArt
    {
        static void RecoveryVisual(RocketPartDefinition d,GameObject root)
        {
            var t=root.transform;
            WorkshopArt.Shape("Recovery spool",PrimitiveType.Cylinder,t,Vector3.zero,new Vector3(.055f,.018f,.055f),WorkshopArt.TealMat);
            WorkshopArt.Shape("Recovery fabric pack",PrimitiveType.Sphere,t,Vector3.up*.018f,new Vector3(.053f,.036f,.053f),WorkshopArt.OrangeMat);
            var deployed=new GameObject("Recovery deployed fabric").transform;deployed.SetParent(t,false);
            if(d.id=="U06")
            {
                for(int ribbon=0;ribbon<2;ribbon++)
                {
                    var vertices=new List<Vector3>();var triangles=new List<int>();
                    for(int i=0;i<=16;i++)
                    {
                        float f=i/16f,x=(ribbon==0?-1:1)*(.02f+f*.08f)+Mathf.Sin(f*9)*.025f,z=Mathf.Cos(f*10+ribbon)*.025f;
                        vertices.Add(new Vector3(x-.018f,.04f+f*.65f,z));vertices.Add(new Vector3(x+.018f,.04f+f*.65f,z));
                        if(i<16){int n=i*2;triangles.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3,n+1,n+2,n,n+3,n+2,n+1});}
                    }
                    var mesh=new Mesh{name="Recovery streamer"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
                    MeshPart("Recovery ribbon "+ribbon,deployed,mesh,ribbon==0?WorkshopArt.OrangeMat:WorkshopArt.CreamMat);
                }
            }
            else
            {
                const int segments=24,rows=8;float radius=Mathf.Sqrt(d.recoveryCdArea/Mathf.PI);
                var v=new Vector3[(segments+1)*(rows+1)];var tris=new List<int>();
                for(int i=0;i<=segments;i++)for(int j=0;j<=rows;j++)
                {
                    float a=i*2*Mathf.PI/segments,b=j*Mathf.PI*.5f/rows;
                    v[i*(rows+1)+j]=new Vector3(Mathf.Sin(b)*radius*Mathf.Cos(a),.43f+Mathf.Cos(b)*radius*.5f,Mathf.Sin(b)*radius*Mathf.Sin(a));
                    if(i<segments&&j<rows){int n=i*(rows+1)+j;tris.AddRange(new[]{n,n+1,n+rows+1,n+1,n+rows+2,n+rows+1,n+rows+1,n+1,n,n+rows+1,n+rows+2,n+1});}
                }
                var mesh=new Mesh{name="Recovery parachute canopy"};mesh.vertices=v;mesh.triangles=tris.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                MeshPart("Recovery parachute canopy",deployed,mesh,WorkshopArt.OrangeMat);
                for(int i=0;i<6;i++){float a=i*Mathf.PI/3;WorkshopArt.Line("Recovery suspension cord",deployed,new[]{Vector3.up*.03f,new Vector3(Mathf.Cos(a)*radius,.43f,Mathf.Sin(a)*radius)},WorkshopArt.Ink,.002f);}
            }
            root.AddComponent<HeightRecoveryVisual>().Setup(deployed,d.recoveryInflation);
        }
    }
}
