using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Decorative miniature world; copied props never enter gameplay physics.
    public sealed class XRTabletopDiorama:MonoBehaviour
    {
        [field:SerializeField] public Transform Root {get;private set;}
        [field:SerializeField] public Transform LaunchPad {get;private set;}
        readonly List<Material> materials=new List<Material>();readonly List<Mesh> meshes=new List<Mesh>();
        Renderer waterRenderer;MaterialPropertyBlock waterProperties;bool searchedLegacyWater;
        void LateUpdate()
        {
            if(!Root||!Root.gameObject.activeInHierarchy)return;
            if(!searchedLegacyWater){searchedLegacyWater=true;foreach(var candidate in Root.GetComponentsInChildren<Renderer>())if(candidate.sharedMaterial&&candidate.sharedMaterial.shader.name.Contains("Miniature Water")){waterRenderer=candidate;break;}}
            if(!waterRenderer)return;if(waterProperties==null)waterProperties=new MaterialPropertyBlock();waterRenderer.GetPropertyBlock(waterProperties);
            waterProperties.SetVector("_LakeCenter",new Vector4(Root.position.x,Root.position.z,0,0));waterProperties.SetVector("_LakeExtent",new Vector4(.453f*Root.lossyScale.x,.242f*Root.lossyScale.z,0,0));
            var right=Root.right;var forward=Root.forward;waterProperties.SetVector("_LakeAxes",new Vector4(right.x,right.z,forward.x,forward.z));waterRenderer.SetPropertyBlock(waterProperties);
        }
        Material Mat(Color c){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=c};m.SetFloat("_Smoothness",.22f);materials.Add(m);return m;}
        GameObject Shape(string name,PrimitiveType shape,Vector3 p,Vector3 scale,Material m)=>WorkshopArt.Shape(name,shape,Root,p,scale,m);
        public void Setup(Transform parent,Transform sourceEnvironment=null)
        {
            Root=new GameObject("Crafted miniature lakeside world").transform;Root.SetParent(parent,false);Root.position=new Vector3(0,1.055f,.66f);
            var wood=new Material(Resources.Load<Material>("XRAssembly/TableWoodPBR"));materials.Add(wood);
            var grass=Mat(new Color(.30f,.40f,.20f));var sand=Mat(new Color(.60f,.51f,.34f));var rock=Mat(new Color(.43f,.44f,.37f));var metal=Mat(new Color(.25f,.31f,.29f));
            Shape("Carved landscape tray",PrimitiveType.Cylinder,new Vector3(0,-.010f,0),new Vector3(1.17f,.024f,.69f),wood);
            for(int band=0;band<3;band++)
            {
                const int n=96;var v=new Vector3[(n+1)*2];var uv=new Vector2[v.Length];var t=new int[n*6];
                for(int row=0;row<2;row++)for(int i=0;i<=n;i++)
                {
                    float a=i*Mathf.PI*2/n,q=(band+row)/3f,r=1+.035f*Mathf.Sin(a*7)+.025f*Mathf.Cos(a*11);
                    float x=Mathf.Lerp(.45f,.57f,q),z=Mathf.Lerp(.245f,.333f,q);int k=row*(n+1)+i;
                    v[k]=new Vector3(Mathf.Cos(a)*x*r,.012f+q*.038f+q*.012f*Mathf.Sin(a*5),Mathf.Sin(a)*z*r);uv[k]=new Vector2(v[k].x,v[k].z)*8;
                }
                for(int i=0;i<n;i++){int k=i*6;t[k]=i;t[k+1]=i+1;t[k+2]=n+1+i;t[k+3]=i+1;t[k+4]=n+2+i;t[k+5]=n+1+i;}
                Surface("Contoured shore "+band,v,uv,t,band==0?sand:grass);
            }
            var water=new Material(Resources.Load<Shader>("XRAssembly/MiniatureWater"));materials.Add(water);
            Shape("Miniature rippled lake",PrimitiveType.Cylinder,new Vector3(0,.016f,0),new Vector3(.925f,.003f,.513f),water);
            Shape("Launch shore",PrimitiveType.Cylinder,new Vector3(.29f,.038f,.17f),new Vector3(.30f,.027f,.23f),grass);
            Shape("Single fixed launch pad",PrimitiveType.Cylinder,new Vector3(.29f,.071f,.17f),new Vector3(.18f,.008f,.18f),metal);
            LaunchPad=new GameObject("Fixed miniature launch reference").transform;LaunchPad.SetParent(Root,false);LaunchPad.localPosition=new Vector3(.29f,.083f,.17f);
            var ring=new Vector3[65];for(int i=0;i<ring.Length;i++){float a=i*Mathf.PI*2/(ring.Length-1);ring[i]=LaunchPad.localPosition+new Vector3(Mathf.Cos(a)*.066f,0,Mathf.Sin(a)*.066f);}
            WorkshopArt.Line("Launch perimeter enamel",Root,ring,new Color(.95f,.43f,.13f),.0025f);
            var source=(sourceEnvironment?sourceEnvironment:GetComponent<WorkshopSession>().transform).GetComponentsInChildren<Transform>(true);
            var tree=source.FirstOrDefault(t=>t.name=="LayeredPine"&&!t.IsChildOf(Root));var house=source.FirstOrDefault(t=>t.name=="OpenClubhouse"&&!t.IsChildOf(Root));
            if(house)Decor(house,new Vector3(-.38f,.06f,-.11f),.18f,true);
            for(int i=0;i<24;i++)
            {
                float a=i*137.5f*Mathf.Deg2Rad,x=Mathf.Cos(a)*(.50f+i%3*.012f),z=Mathf.Sin(a)*(.286f+i%2*.012f);
                if(x<-.27f&&z<-.02f||x>.14f&&z>.04f&&z<.26f)continue;
                if(tree)Decor(tree,new Vector3(x,.04f,z),.075f+i%4*.018f,false);
                var stone=Shape("Shore stone",PrimitiveType.Sphere,new Vector3(x*.89f,.032f,z*.89f),new Vector3(.033f+i%3*.008f,.026f,.026f+i%2*.012f),rock);stone.transform.localRotation=Quaternion.Euler(i*17,i*137.5f,13);
            }
            for(int i=0;i<8;i++)Shape("Jetty oak plank",PrimitiveType.Cube,new Vector3(-.26f+i*.011f,.048f,-.13f),new Vector3(.010f,.010f,.058f),wood);
            for(int i=0;i<4;i++)Shape("Dock post",PrimitiveType.Cylinder,new Vector3(-.26f+(i/2)*.075f,.029f,-.16f+(i%2)*.06f),new Vector3(.008f,.026f,.008f),wood);
        }
        void Surface(string name,Vector3[] vertices,Vector2[] uv,int[] triangles,Material material)
        {
            var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var go=new GameObject(name);go.transform.SetParent(Root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        void Decor(Transform source,Vector3 point,float extent,bool width)
        {
            var go=Instantiate(source.gameObject,Root,false);go.name="Miniature · "+source.name;go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.SetActive(true);
            foreach(var c in go.GetComponentsInChildren<Component>(true))if(c is Collider||c is Rigidbody||c is MonoBehaviour||c is AudioSource||c is Light){if(Application.isPlaying)Destroy(c);else DestroyImmediate(c);}
            foreach(var r in go.GetComponentsInChildren<Renderer>(true)){r.enabled=true;r.forceRenderingOff=false;}
            var bounds=WorkshopArt.VisibleModelBounds(go);go.transform.localScale=Vector3.one*extent/Mathf.Max(.001f,width?bounds.size.x:bounds.size.y);
            bounds=WorkshopArt.VisibleModelBounds(go);go.transform.position+=Root.TransformPoint(point)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        }
        void OnDestroy(){if(!Application.isPlaying)return;foreach(var m in materials)if(m)Destroy(m);foreach(var m in meshes)if(m)Destroy(m);if(Root&&materials.Count>0)Destroy(Root.gameObject);}
    }
}
