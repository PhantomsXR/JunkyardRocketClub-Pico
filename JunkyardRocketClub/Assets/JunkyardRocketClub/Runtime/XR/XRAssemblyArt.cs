using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Metre-authored rounded surfaces. Text and colliders never inherit a scaled primitive.
    public sealed class XRAssemblyArt:MonoBehaviour
    {
        readonly List<Mesh> meshes=new List<Mesh>();readonly List<Material> materials=new List<Material>();
        public Material Finish(Color color,bool unlit=false)
        {
            var m=unlit?WorkshopArt.UI(color):new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
            if(!unlit){m.SetFloat("_Smoothness",.34f);m.SetFloat("_Metallic",.32f);}materials.Add(m);return m;
        }
        public static GameObject Model(string name,Transform parent,Vector3 at)
        {
            var source=Resources.Load<GameObject>("XRAssembly/"+name);if(!source)return null;
            var go=Instantiate(source,parent,false);go.name="Baked PBR · "+name;go.transform.localPosition=at;
            var mat=Resources.Load<Material>("XRAssembly/"+name+"PBR");
            if(mat)foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterial=mat;
            if(name=="Projector")
            {
                var lower=Resources.Load<GameObject>("XRAssembly/ProjectorLOD1");
                if(lower){var highRenderers=go.GetComponentsInChildren<Renderer>();var low=Instantiate(lower,go.transform,false);if(mat)foreach(var r in low.GetComponentsInChildren<Renderer>())r.sharedMaterial=mat;var lod=go.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.15f,highRenderers),new LOD(.025f,low.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();}
            }
            return go;
        }
        public GameObject Panel(string name,Transform parent,Vector3 at,Vector3 size,float radius,Material mat)
        {
            const int segments=6;int count=(segments+1)*4;var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            radius=Mathf.Min(radius,Mathf.Min(size.x,size.y)*.49f);
            for(int z=0;z<2;z++)for(int corner=0;corner<4;corner++)for(int i=0;i<=segments;i++)
            {
                float a=(corner*90+i*90f/segments)*Mathf.Deg2Rad;
                float x=(corner==0||corner==3?1:-1)*(size.x*.5f-radius)+Mathf.Cos(a)*radius;
                float y=(corner<2?1:-1)*(size.y*.5f-radius)+Mathf.Sin(a)*radius;
                v.Add(new Vector3(x,y,(z==0?-1:1)*size.z*.5f));uv.Add(new Vector2(x/size.x+.5f,y/size.y+.5f));
            }
            // Each face has independent vertices so the side wall keeps a crisp physical edge.
            for(int i=1;i<count-1;i++){tri.AddRange(new[]{0,i+1,i,count,count+i,count+i+1});}
            for(int i=0;i<count;i++)
            {
                int j=(i+1)%count,k=v.Count;v.AddRange(new[]{v[i],v[j],v[count+j],v[count+i]});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});tri.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=at;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;return go;
        }
        public GameObject PanelOutline(string name,Transform parent,Vector2 size,float radius,float width,Material material)
        {
            const int segments=10;int count=(segments+1)*4;var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int corner=0;corner<4;corner++)for(int i=0;i<=segments;i++)
            {
                float angle=(corner*90+i*90f/segments)*Mathf.Deg2Rad;
                var centre=new Vector3((corner==0||corner==3?1:-1)*(size.x*.5f-radius),(corner<2?1:-1)*(size.y*.5f-radius),0);
                var radial=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                vertices.Add(centre+radial*radius);vertices.Add(centre+radial*(radius-width));
            }
            for(int i=0;i<count;i++){int a=i*2,b=((i+1)%count)*2;triangles.AddRange(new[]{a,a+1,b,b,a+1,b+1});}
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=Vector3.back*.0012f;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;return go;
        }
        public static TMP_Text Label(Transform parent,string text,Vector3 at,Vector2 size,float metres,Color color)
        {
            var t=XRTabletopWorkshop.Text(parent,text,metres,size,color);t.transform.localPosition=at;t.textWrappingMode=TextWrappingModes.Normal;
            t.overflowMode=t.font&&t.font.HasCharacter('…')?TextOverflowModes.Ellipsis:TextOverflowModes.Truncate;return t;
        }
        void OnDestroy(){if(!Application.isPlaying)return;foreach(var mesh in meshes)if(mesh)Destroy(mesh);foreach(var m in materials)if(m)Destroy(m);}
    }
}
