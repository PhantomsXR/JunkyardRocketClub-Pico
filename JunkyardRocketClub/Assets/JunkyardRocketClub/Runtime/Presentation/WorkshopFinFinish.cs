using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    internal static class WorkshopFinFinish
    {
        static Mesh plate,foot;
        static readonly Dictionary<(Color,bool),Material[]> finishes=new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){plate=foot=null;finishes.Clear();}

        internal static void Apply(RocketPartDefinition definition,Transform visual)
        {
            // The catalogue fin variants share this mesh. Leave custom prefabs on their own finish.
            MeshFilter original=null;
            foreach(var candidate in visual.GetComponentsInChildren<MeshFilter>())
                if(candidate.sharedMesh&&candidate.name.StartsWith("SeparatedFin",System.StringComparison.Ordinal))
                {original=candidate;break;}
            if(!original||original.transform==visual||!original.TryGetComponent<MeshRenderer>(out var renderer))return;

            if(!plate)
            {
                // Preserve the stepped outline and mounting tab measured by XRFinOverlap.
                plate=BevelledPlate("Chamfered fin plate",new[]{new Vector2(0,-.099375f),new Vector2(.105f,-.099375f),
                    new Vector2(.105f,-.11f),new Vector2(.14f,-.11f),new Vector2(.14f,-.04625f),
                    new Vector2(.035f,.06f),new Vector2(0,.06f)},new[]{0,1,5,0,5,6,1,4,5,1,2,3,1,3,4},
                    -.003271409f,.003271409f,.00135f,false);
                foot=BevelledPlate("Chamfered fin mounting tab",new[]{new Vector2(0,-.009f),new Vector2(.035f,-.003271409f),
                    new Vector2(.035f,.003271409f),new Vector2(0,.009f)},new[]{0,1,2,0,2,3},.014375f,.025f,.0011f,true);
            }

            bool paper=definition.id is "F01" or "F02" || definition.id.StartsWith("04_")||definition.id.StartsWith("05_");
            var key=(definition.color,paper);
            if(!finishes.TryGetValue(key,out var materials))
            {
                var colour=Color.Lerp(definition.color,paper?new Color(.72f,.46f,.30f):new Color(.53f,.55f,.56f),.20f);
                var face=WorkshopArt.Material(colour);
                face.SetFloat("_Smoothness",paper?.14f:.40f);
                if(paper)face.SetTexture("_BaseMap",WorkshopPolishedArt.PaperStock());
                var edge=WorkshopArt.Material(paper?new Color(.70f,.49f,.32f):Color.Lerp(colour,Color.white,.23f));
                edge.SetFloat("_Smoothness",paper?.20f:.46f);
                var glueTab=WorkshopArt.Material(Color.Lerp(colour,WorkshopArt.Ink,.25f));
                materials=new[]{face,edge,glueTab};
                finishes.Add(key,materials);
            }
            original.transform.SetParent(visual,false);
            original.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            original.transform.localScale=Vector3.one;
            original.name="Bevelled fin plate";
            original.sharedMesh=plate;
            renderer.sharedMaterials=new[]{materials[0],materials[1]};
            WorkshopPolishedArt.Surface("Fin attachment tab",visual,foot,materials[2],Vector3.one);
        }

        internal static void FitSeat(Transform visual,RocketPartDefinition bottle,Pose mount)
        {
            var tab=visual.Find("Fin attachment tab");
            if(!tab||!bottle||bottle.kind!=PartKind.Bottle)return;
            var bounds=tab.GetComponent<MeshFilter>().sharedMesh.bounds;
            var turn=mount.rotation*visual.localRotation;
            var scale=visual.localScale;
            var origin=mount.position+mount.rotation*visual.localPosition;
            var along=turn*Vector3.right*scale.x;
            var axis=new Vector2(along.x,along.z);
            float barrel=WorkshopPolishedArt.BottleRadius(bottle);
            if(axis.sqrMagnitude<.0001f)return;

            float Wall(Vector3 p)=>new Vector2(p.x,p.z).magnitude-barrel*WorkshopPolishedArt.RadiusAt(.5f+p.y/bottle.height);
            float Inner(float y,float z)
            {
                var point=origin+turn*new Vector3(0,y*scale.y,z*scale.z);
                if(Wall(point)<=0)return 0;
                float inside=-Vector2.Dot(new Vector2(point.x,point.z),axis)/axis.sqrMagnitude;
                if(inside>=0||Wall(point+along*inside)>0)return 0;
                float outside=0;
                for(int i=0;i<13;i++)
                {
                    float middle=(inside+outside)*.5f;
                    if(Wall(point+along*middle)>0)outside=middle;else inside=middle;
                }
                return inside;
            }

            // This narrow shim fills the gap only under the old tab, leaving the fin silhouette and grab box intact.
            float width=Mathf.Min(bounds.extents.z*.5f,.004f/scale.z);
            const int rows=6;
            var vertices=new Vector3[(rows+1)*4];
            bool needed=false;
            for(int i=0;i<=rows;i++)
            {
                float y=Mathf.Lerp(bounds.min.y+.0015f,bounds.max.y-.0015f,i/(float)rows);
                float a=Inner(y,-width),b=Inner(y,width);
                needed|=Mathf.Min(a,b)*scale.x<-.0025f;
                int start=i*4;
                vertices[start]=new Vector3(a,y,-width);
                vertices[start+1]=new Vector3(.009f,y,-width);
                vertices[start+2]=new Vector3(.009f,y,width);
                vertices[start+3]=new Vector3(b,y,width);
            }
            if(!needed)return;
            var triangles=new List<int>();
            void Face(int a,int b,int c,int d)=>triangles.AddRange(new[]{a,b,c,a,c,d});
            for(int row=0;row<rows;row++)for(int side=0;side<4;side++)
            {
                int a=row*4+side,b=row*4+(side+1)%4;
                Face(a,a+4,b+4,b);
            }
            Face(0,1,2,3);
            int top=rows*4;
            Face(top,top+3,top+2,top+1);
            var mesh=new Mesh{name="Fitted fin root shim",vertices=vertices,triangles=triangles.ToArray()};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            WorkshopPolishedArt.AssemblySeat("Fitted fin root shim",visual,mesh,tab.GetComponent<MeshRenderer>().sharedMaterial);
        }

        static Mesh BevelledPlate(string name,Vector2[] outline,int[] cap,float back,float front,float bevel,bool tab)
        {
            int count=outline.Length;
            var inset=new Vector2[count];
            for(int i=0;i<count;i++)
            {
                var previous=outline[i]-outline[(i+count-1)%count];
                var next=outline[(i+1)%count]-outline[i];
                var a=new Vector2(-previous.y,previous.x).normalized;
                var b=new Vector2(-next.y,next.x).normalized;
                inset[i]=outline[i]+(a+b)*(bevel/(1+Vector2.Dot(a,b)));
            }

            var vertices=new List<Vector3>();var uv=new List<Vector2>();
            var faces=new List<int>();var sides=new List<int>();
            int Vertex(Vector2 p,float depth)
            {
                int index=vertices.Count;
                vertices.Add(tab?new Vector3(p.x,-depth,p.y):new Vector3(p.x,p.y,depth));
                uv.Add(p*46);
                return index;
            }
            foreach(var p in inset)Vertex(p,back);
            foreach(var p in inset)Vertex(p,front);
            for(int i=0;i<cap.Length;i+=3)
            {
                faces.AddRange(new[]{cap[i],cap[i+2],cap[i+1],count+cap[i],count+cap[i+1],count+cap[i+2]});
            }
            void Bridge(Vector2[] low,float lower,Vector2[] high,float upper)
            {
                for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    int a=Vertex(low[i],lower),b=Vertex(low[j],lower),c=Vertex(high[j],upper),d=Vertex(high[i],upper);
                    sides.AddRange(new[]{a,b,c,a,c,d});
                }
            }
            Bridge(inset,back,outline,back+bevel);
            Bridge(outline,back+bevel,outline,front-bevel);
            Bridge(outline,front-bevel,inset,front);

            var mesh=new Mesh{name=name,subMeshCount=tab?1:2};
            if(tab)faces.AddRange(sides);
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            if(!tab)mesh.SetTriangles(sides,1);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
    }
}
