using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // Fixed launch valley with a dense centre and continuous, progressively coarser rings.
    // All terrain exists below the camera: fog provides depth, never a substitute for ground.
    public sealed class WorkshopWorldEnvironment:MonoBehaviour
    {
        readonly List<Mesh> meshes=new List<Mesh>();
        Material ground,sky,previousSky;Camera view;float previousFarClip;
        public const float HalfExtent=24000;
        public int TerrainTriangles {get;private set;}
        public bool AtmosphereReady {get;private set;}
        public void Setup(WorkshopSession session)
        {
            view=session.rig.view;previousFarClip=view.farClipPlane;view.farClipPlane=12000;
            var low=Resources.Load<Texture2D>("Atmosphere/DaylightLow");
            var high=Resources.Load<Texture2D>("Atmosphere/DaylightHigh");
            if(low&&high)
            {
                Shader.SetGlobalTexture("_ClubSkyLow",low);Shader.SetGlobalTexture("_ClubSkyHigh",high);
                Shader.SetGlobalVector("_ClubSunDirection",RenderSettings.sun?-RenderSettings.sun.transform.forward:new Vector3(.3f,.743f,.6f).normalized);
                Shader.SetGlobalVector("_ClubAtmosphere",new Vector4(.00013f,.00036f,1f/1200,1));
                Shader.SetGlobalVector("_ClubFogRange",new Vector4(6500,10500,0,0));
                var horizon=low.GetPixelBilinear(.5f,.02f);
                Shader.SetGlobalColor("_ClubGroundHaze",Color.Lerp(horizon,new Color(.35f,.44f,.36f),.23f));
                RenderSettings.fogColor=horizon;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.00032f;
                previousSky=RenderSettings.skybox;sky=new Material(Resources.Load<Material>("WorldV4/DaylightSky")){name="Height club · atmospheric daylight"};RenderSettings.skybox=sky;
                AtmosphereReady=true;
            }
            // Resources templates retain these runtime-only shaders in player dependencies.
            ground=new Material(Resources.Load<Material>("WorldV4/LakesideGround")){name="Continuous lakeside ground"};
            var old=GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Garden lawn");
            if(old){foreach(var r in old.GetComponents<Renderer>())r.enabled=false;foreach(var collider in old.GetComponents<Collider>())collider.enabled=false;}
            foreach(var ridge in GetComponentsInChildren<Transform>(true).Where(t=>t.name=="AlpineRidge").ToArray())ridge.gameObject.SetActive(false);
            BuildTerrain(session.rig.touch?64:96,session.rig.touch?48:64);
            RefineLake();OpenWorkshop(transform);
            var cameraData=session.rig.view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();if(cameraData)cameraData.requiresDepthTexture=true;
        }

        static float Smooth(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
        static float Noise(float x,float z,float frequency,float seed)=>Mathf.PerlinNoise(x*frequency+seed,z*frequency+seed*.71f);
        static float Ridge(float x,float z,float cx,float cz,float width,float length,float peak,float angle)
        {
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle),dx=x-cx,dz=z-cz;
            float across=dx*c+dz*s,along=-dx*s+dz*c;
            return peak*Mathf.Exp(-across*across/(width*width)-along*along/(length*length));
        }
        public static float GroundHeight(float x,float z)
        {
            float radius=new Vector2(x,z).magnitude;
            float rolling=15+95*Noise(x,z,.0016f,17)+35*Noise(x,z,.0041f,43);
            float ranges=Ridge(x,z,-900,2400,450,1900,480,-.35f)+Ridge(x,z,1100,2600,500,2000,540,.3f)
                +Ridge(x,z,-1200,-500,400,1400,265,.8f)+Ridge(x,z,1150,-1100,340,1300,300,-.6f);
            float y=-.02f+(rolling+ranges*(.78f+.22f*Noise(x,z,.006f,71)))*Smooth(65,430,radius);
            float lake=x*x/(26*26)+(z-23)*(z-23)/(12.5f*12.5f);
            if(lake<1)y=Mathf.Lerp(-.82f,.032f,Smooth(.48f,1,lake));
            else if(lake<1.6f)y+=.052f*(1-Smooth(1,1.6f,lake))+.14f*Smooth(1,1.12f,lake)*(1-Smooth(1.12f,1.6f,lake));
            return y;
        }
        static Vector3 GroundNormal(float x,float z)=>new Vector3(GroundHeight(x-1,z)-GroundHeight(x+1,z),2,GroundHeight(x,z-1)-GroundHeight(x,z+1)).normalized;
        static Color GroundColor(float x,float z,float y,Vector3 normal)
        {
            float patch=Smooth(.28f,.72f,Noise(x,z,.012f,121)*.55f+Noise(x,z,.004f,31)*.45f);
            var color=Color.Lerp(new Color(.24f,.39f,.19f),new Color(.46f,.62f,.30f),patch);
            float slope=1-normal.y;color=Color.Lerp(color,new Color(.45f,.46f,.40f),Smooth(.13f,.42f,slope));
            float lake=x*x/(26*26)+(z-23)*(z-23)/(12.5f*12.5f);
            float shore=(1-Smooth(1.18f,1.6f,lake))*Smooth(.88f,1.04f,lake);
            color=Color.Lerp(color,new Color(.73f,.64f,.44f),shore*.85f);
            float pathX=Mathf.Sin(z*.012f)*8-z*.075f;
            float path=(1-Smooth(1.1f,2.8f,Mathf.Abs(x-pathX)))*(1-Smooth(-10,0,z))*Smooth(-650,-550,z);
            color=Color.Lerp(color,new Color(.66f,.52f,.32f),path*.8f);
            float snow=Smooth(310,390,y+Noise(x,z,.012f,83)*32)*Smooth(.35f,.85f,normal.y);
            return Color.Lerp(color,new Color(.92f,.95f,.96f),snow).linear;
        }
        void Vertex(Vector3[] vertices,Vector3[] normals,Color[] colors,int i,float x,float z)
        {float y=GroundHeight(x,z);vertices[i]=new Vector3(x,y,z);normals[i]=GroundNormal(x,z);colors[i]=GroundColor(x,z,y,normals[i]);}
        void AddTerrain(string name,Vector3[] vertices,Vector3[] normals,Color[] colors,int[] triangles,int collisionIndexCount=-1,int collisionVertexCount=-1)
        {
            var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.normals=normals;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds();meshes.Add(mesh);TerrainTriangles+=triangles.Length/3;
            var go=new GameObject(name);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=ground;renderer.shadowCastingMode=ShadowCastingMode.Off;
            // Visual LOD must never select a different ground for solo/touch/authority physics.
            // Reuse the authored collision snapshot already consumed by match and ranked workers.
            var world=WorkshopAssets.Active?WorkshopAssets.Active.matchWorld:null;
            var shape=world?world.shapes.FirstOrDefault(s=>s.name==name&&s.kind==3):null;
            if(shape!=null)
            {
                var sharedCollision=new Mesh{name=name+" · common gameplay collision"};
                if(shape.vertices.Length>65535)sharedCollision.indexFormat=IndexFormat.UInt32;
                sharedCollision.vertices=shape.vertices;sharedCollision.triangles=shape.triangles;sharedCollision.RecalculateBounds();meshes.Add(sharedCollision);
                var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=sharedCollision;collider.contactOffset=shape.contactOffset;return;
            }
            // Remote visual rings have kilometre-sized faces. Keep physics on the playable valley.
            var collision=mesh;
            if(collisionIndexCount>=0)
            {collision=new Mesh{name=name+" · valley collision"};collision.vertices=vertices.Take(collisionVertexCount).ToArray();collision.triangles=triangles.Take(collisionIndexCount).ToArray();collision.RecalculateBounds();meshes.Add(collision);}
            go.AddComponent<MeshCollider>().sharedMesh=collision;
        }
        void BuildTerrain(int resolution,int rings)
        {
            const float centre=96;
            int row=resolution+1;var vertices=new Vector3[row*row];var normals=new Vector3[vertices.Length];var colors=new Color[vertices.Length];var triangles=new int[resolution*resolution*6];int k=0;
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)Vertex(vertices,normals,colors,z*row+x,Mathf.Lerp(-centre,centre,x/(float)resolution),Mathf.Lerp(-centre,centre,z/(float)resolution));
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++){int a=z*row+x,b=a+1,c=a+row,d=c+1;triangles[k++]=a;triangles[k++]=c;triangles[k++]=b;triangles[k++]=b;triangles[k++]=c;triangles[k++]=d;}
            AddTerrain("Lake valley · detailed centre",vertices,normals,colors,triangles);
            int perimeter=resolution*4,stride=perimeter+1;vertices=new Vector3[(rings+1)*stride];normals=new Vector3[vertices.Length];colors=new Color[vertices.Length];triangles=new int[rings*perimeter*6];k=0;
            for(int ring=0;ring<=rings;ring++)
            {
                float radius=centre*Mathf.Pow(HalfExtent/centre,ring/(float)rings);
                for(int i=0;i<=perimeter;i++)
                {
                    int side=(i/resolution)%4;float t=(i%resolution)/(float)resolution;
                    var p=side==0?new Vector2(Mathf.Lerp(-radius,radius,t),-radius):side==1?new Vector2(radius,Mathf.Lerp(-radius,radius,t)):side==2?new Vector2(Mathf.Lerp(radius,-radius,t),radius):new Vector2(-radius,Mathf.Lerp(radius,-radius,t));
                    Vertex(vertices,normals,colors,ring*stride+i,p.x,p.y);
                }
            }
            for(int ring=0;ring<rings;ring++)for(int i=0;i<perimeter;i++){int a=ring*stride+i,b=a+1,c=a+stride,d=c+1;triangles[k++]=a;triangles[k++]=b;triangles[k++]=c;triangles[k++]=b;triangles[k++]=d;triangles[k++]=c;}
            int collisionRings=0;while(collisionRings<rings&&centre*Mathf.Pow(HalfExtent/centre,(collisionRings+1)/(float)rings)<=2000)collisionRings++;
            AddTerrain("Lake valley · continuous distant hills",vertices,normals,colors,triangles,collisionRings*perimeter*6,(collisionRings+1)*stride);
        }
        void RefineLake()
        {
            var lake=GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Lake with wind ripples");if(!lake)return;
            lake.gameObject.AddComponent<WorkshopLakeSurface>().Setup(FindAnyObjectByType<WorkshopSession>().rig.touch);
        }
        public static int OpenWorkshop(Transform root)
        {
            int count=0;
            foreach(var model in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="OpenClubhouse"))
                foreach(var part in model.GetComponentsInChildren<MeshRenderer>(true))
                    if(!part.name.StartsWith("Oak deck board")&&part.gameObject.activeSelf){part.gameObject.SetActive(false);count++;}
            return count;
        }
        void OnDestroy()
        {
            Shader.SetGlobalVector("_ClubAtmosphere",Vector4.zero);
            if(RenderSettings.skybox==sky)RenderSettings.skybox=previousSky;if(sky)Destroy(sky);
            if(view)view.farClipPlane=previousFarClip;
            foreach(var mesh in meshes)if(mesh)Destroy(mesh);if(ground)Destroy(ground);
        }
    }
}
