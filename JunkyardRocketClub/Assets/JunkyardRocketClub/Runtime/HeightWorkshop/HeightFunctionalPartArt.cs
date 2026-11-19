using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightModuleMeshOwner:MonoBehaviour
    {
        public readonly List<Mesh> meshes=new List<Mesh>();
        void OnDestroy(){foreach(var mesh in meshes)if(mesh)Destroy(mesh);}
    }
    public static partial class HeightModuleArt
    {
        internal static Bounds ParallelRackGrabBounds=>new Bounds(Vector3.zero,new Vector3(.59f,.045f,.17f));

        static void ParallelRack(Transform frame,RocketPartDefinition bottle,Vector3 mountOffset)
        {
            const float armHeight=.045f,armWidth=.026f;
            var center=new Vector3(-mountOffset.x,0,-mountOffset.z);
            float barrel=bottle?WorkshopPolishedArt.BottleRadius(bottle):.057f;
            float Radius(float y)=>bottle?barrel*1.006f*WorkshopPolishedArt.RadiusAt(.5f+(mountOffset.y+y)/bottle.height):barrel;
            MakeSaddle();

            float armRadius=Mathf.Max(Radius(-armHeight*.5f),Radius(armHeight*.5f))+.001f;
            foreach(float side in new[]{-1f,1f})
            {
                var outer=Vector3.right*(side*.16f);
                var inner=center+Vector3.right*(side*armRadius);
                // Allow for the inner corner of the turned support when a saved connector is offset.
                float run=Mathf.Max(.001f,Mathf.Abs(outer.x-inner.x)-armWidth*.5f);
                float skew=Mathf.Abs(center.z)/Mathf.Sqrt(run*run+center.z*center.z);
                inner.x+=side*armWidth*.5f*skew;
                var span=outer-inner;
                var arm=WorkshopArt.Shape("Parallel side arm",PrimitiveType.Cube,frame,(outer+inner)*.5f,new Vector3(span.magnitude,armHeight,armWidth),WorkshopArt.TealMat);
                arm.transform.localRotation=Quaternion.Euler(0,Mathf.Atan2(-span.z,span.x)*Mathf.Rad2Deg,0);
                WorkshopPolishedArt.ConnectorCollar("Bottle collar",frame,Vector3.right*(side*.21f),new Vector3(.17f,.016f,.17f));
            }

            void MakeSaddle()
            {
                // Open toward the front. The metal follows the outside of the bottle around the back.
                const int segments=48,rows=16;
                var vertices=new Vector3[(segments+1)*(rows+1)*2];
                var triangles=new List<int>();
                int Index(int segment,int row)=>2*(segment*(rows+1)+row);
                void Face(int a,int b,int c,int d)=>triangles.AddRange(new[]{a,b,c,a,c,d});
                for(int i=0;i<=segments;i++)
                {
                    float angle=Mathf.Lerp(-36,216,i/(float)segments)*Mathf.Deg2Rad;
                    var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    for(int j=0;j<=rows;j++)
                    {
                        float y=Mathf.Lerp(-.020f,.020f,j/(float)rows);
                        float bevel=Mathf.Max(0,Mathf.Abs(y)-.0175f);
                        float radius=Radius(y);
                        int a=Index(i,j);
                        var at=center+Vector3.up*y;
                        vertices[a]=at+direction*(radius+.001f+bevel);
                        vertices[a+1]=at+direction*(radius+.012f-bevel);
                        if(i==segments)continue;
                        int b=Index(i+1,j);
                        if(j==0)Face(a,a+1,b+1,b);
                        if(j==rows){Face(a,b,b+1,a+1);continue;}
                        int c=Index(i,j+1),d=Index(i+1,j+1);
                        Face(a,b,d,c);Face(a+1,c+1,d+1,b+1);
                        if(i==0)Face(a,c,c+1,a+1);
                        if(i==segments-1)Face(b,b+1,d+1,d);
                    }
                }
                var mesh=new Mesh{name="Wraparound bottle clamp",vertices=vertices,triangles=triangles.ToArray()};
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                MeshPart("Wraparound bottle clamp",frame,mesh,WorkshopArt.TealMat);
            }
        }

        static void MeshPart(string name,Transform parent,Mesh mesh,Material material)
        {
            var owner=parent.GetComponent<HeightModuleMeshOwner>()??parent.gameObject.AddComponent<HeightModuleMeshOwner>();owner.meshes.Add(mesh);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static void Ring(string name,Transform parent,float radius,float y,float thickness,Material material)
        {
            const int around=48,section=8;var v=new Vector3[(around+1)*(section+1)];var tris=new List<int>();
            for(int i=0;i<=around;i++)for(int j=0;j<=section;j++)
            {
                float a=i*Mathf.PI*2/around,b=j*Mathf.PI*2/section;v[i*(section+1)+j]=new Vector3(Mathf.Cos(a)*(radius+Mathf.Cos(b)*thickness),y+Mathf.Sin(b)*thickness,Mathf.Sin(a)*(radius+Mathf.Cos(b)*thickness));
                if(i<around&&j<section){int n=i*(section+1)+j;tris.AddRange(new[]{n,n+1,n+section+1,n+1,n+section+2,n+section+1});}
            }
            var mesh=new Mesh{name=name};mesh.vertices=v;mesh.triangles=tris.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();MeshPart(name,parent,mesh,material);
        }
        static void FunctionalVisual(RocketPartDefinition d,GameObject root,RocketPartDefinition bottle)
        {
            float radius=bottle?WorkshopPolishedArt.BottleRadius(bottle):.067f,height=bottle?bottle.height:.36f;var t=root.transform;
            if(d.ability==ModuleAbility.FinExtension)
            {
                Ring("Upper mounting ring",t,radius+.004f,0,.004f,WorkshopArt.TealMat);
                Ring("Extended fin rail",t,radius+.004f,-d.finExtension,.004f,WorkshopArt.OrangeMat);
                for(int i=0;i<3;i++){float a=i*Mathf.PI*2/3;WorkshopArt.Shape("Rounded extension strut",PrimitiveType.Capsule,t,new Vector3(Mathf.Cos(a)*(radius+.004f),-d.finExtension*.5f,Mathf.Sin(a)*(radius+.004f)),new Vector3(.006f,d.finExtension*.5f,.006f),WorkshopArt.CreamMat);}
                return;
            }
            Ring("Sleeve lower rim",t,radius+.002f,-height*.40f,.0025f,WorkshopArt.TealMat);
            Ring("Sleeve upper rim",t,radius+.002f,height*.40f,.0025f,WorkshopArt.TealMat);
            // Rounded open panels keep a window onto the bottle and liquid level.
            for(int panel=0;panel<6;panel++)
            {
                const int rows=12,cols=8;var vertices=new Vector3[(rows+1)*(cols+1)];var triangles=new List<int>();
                for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++)
                {
                    float f=y/(float)rows,a=(panel+x/(float)cols*.73f)*Mathf.PI/3;
                    float r=radius+.002f+.004f*Mathf.Sin(f*Mathf.PI);int n=y*(cols+1)+x;
                    vertices[n]=new Vector3(Mathf.Cos(a)*r,Mathf.Lerp(-height*.4f,height*.4f,f),Mathf.Sin(a)*r);
                    if(y<rows&&x<cols){triangles.AddRange(new[]{n,n+cols+1,n+1,n+1,n+cols+1,n+cols+2});}
                }
                var mesh=new Mesh{name="Curved fairing panel"};mesh.vertices=vertices;mesh.triangles=triangles.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                MeshPart("Streamlined sleeve panel "+panel,t,mesh,panel%2==0?WorkshopArt.CreamMat:WorkshopArt.TealMat);
            }
        }
        static void ValveDial(Transform t)
        {
            var dial=WorkshopArt.Shape("Preset delay dial",PrimitiveType.Cylinder,t,new Vector3(0,.012f,-.061f),new Vector3(.049f,.004f,.049f),WorkshopArt.CreamMat);dial.transform.localRotation=Quaternion.Euler(90,0,0);
            var hand=WorkshopArt.Shape("Delay indicator",PrimitiveType.Capsule,t,new Vector3(.007f,.019f,-.066f),new Vector3(.004f,.012f,.004f),WorkshopArt.OrangeMat);hand.transform.localRotation=Quaternion.Euler(0,0,-45);
            WorkshopArt.Shape("Valve latch",PrimitiveType.Capsule,t,new Vector3(.057f,0,0),new Vector3(.012f,.026f,.012f),WorkshopArt.OrangeMat);
        }
    }
}
