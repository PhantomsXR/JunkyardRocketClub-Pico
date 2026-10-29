using UnityEngine;
namespace JunkyardRocketClub
{
    // Rendering and contact share the same metre-scale surface, not the cylinder's solid collider.
    public sealed class WorkshopLakeSurface:MonoBehaviour
    {
        public static readonly Vector2 Centre=new Vector2(0,23),Radii=new Vector2(26,12.5f);
        public const float Level=.032f;
        Texture2D shoreField;
        readonly Vector4[] impacts=new Vector4[4];int nextImpact;Mesh mesh;Renderer surface;MaterialPropertyBlock properties;
        internal Vector4[] WaveImpacts=>impacts;
        public int ImpactCount {get;private set;}
        public float SimulationTime {get;set;}=float.NaN;
        float Clock=>float.IsNaN(SimulationTime)?Time.time:SimulationTime;
        public int SurfaceVertices=>mesh?mesh.vertexCount:0;
        public void Setup(bool mobile)
        {
            transform.position=new Vector3(Centre.x,Level,Centre.y);transform.rotation=Quaternion.identity;transform.localScale=Vector3.one;
            foreach(var c in GetComponents<Collider>())c.enabled=false;
            mesh=CreateSurfaceMesh(mobile);GetComponent<MeshFilter>().sharedMesh=mesh;
            surface=GetComponent<Renderer>();surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;surface.receiveShadows=false;properties=new MaterialPropertyBlock();PushImpacts();
            var stones=new System.Collections.Generic.List<MeshFilter>();foreach(var filter in transform.root.GetComponentsInChildren<MeshFilter>())if(filter.name=="Rounded shore stone")stones.Add(filter);
            shoreField=WorkshopLakeShoreField.Create(stones);properties.SetTexture("_ShoreField",shoreField);properties.SetVector("_ShoreFieldRect",WorkshopLakeShoreField.Rect);surface.SetPropertyBlock(properties);
            gameObject.AddComponent<WorkshopLakeContactFoam>().Setup(this,FindAnyObjectByType<WorkshopSession>());
            gameObject.layer=4;var capture=new GameObject("Lake · cached shore reflection");capture.transform.SetParent(transform,false);capture.transform.localPosition=Vector3.up*1.3f;
            var reflection=capture.AddComponent<WorkshopEnvironmentReflection>();reflection.size=new Vector3(56,8,30);reflection.resolution=mobile?64:128;reflection.intensity=1;reflection.boxProjection=false;reflection.cullingMask=~((1<<31)|(1<<4));
        }
        public static Mesh CreateSurfaceMesh(bool mobile)
        {
            int segments=mobile?96:144,rings=mobile?24:36,row=segments+1;var vertices=new Vector3[(rings+1)*row];var triangles=new int[rings*segments*6];int t=0;
            for(int r=0;r<=rings;r++)for(int a=0;a<=segments;a++){float angle=a*2*Mathf.PI/segments,radius=r/(float)rings;vertices[r*row+a]=new Vector3(Mathf.Cos(angle)*Radii.x*radius,0,Mathf.Sin(angle)*Radii.y*radius);}
            for(int r=0;r<rings;r++)for(int a=0;a<segments;a++){int i=r*row+a;triangles[t++]=i;triangles[t++]=i+row+1;triangles[t++]=i+1;triangles[t++]=i;triangles[t++]=i+row;triangles[t++]=i+row+1;}
            var mesh=new Mesh{name="Lake · wind-deformed surface grid"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(Vector3.up*.4f);mesh.bounds=bounds;return mesh;
        }
        static float Radius(Vector3 p)=>new Vector2((p.x-Centre.x)/Radii.x,(p.z-Centre.y)/Radii.y).magnitude;
        public static bool SeatShoreRock(Transform rock,Bounds bounds)
        {
            if(Radius(bounds.center)>=.94f)return false;
            rock.position+=Vector3.up*(Level-bounds.size.y*.28f-bounds.min.y);return true;
        }
        public bool Contains(Vector3 point)=>isActiveAndEnabled&&Radius(point)<.999f;
        public float HeightAt(Vector3 p,float time)
        {
            var q=new Vector2(p.x+.35f*Mathf.Sin(p.z*.47f+time*.2f),p.z+.35f*Mathf.Sin(p.x*.35f-time*.17f));
            float wind=.018f*Mathf.Sin(q.x*1.12f+q.y*.44f-time*1.35f)+.012f*Mathf.Sin(-q.x*.65f+q.y*1.67f-time*1.05f)+.005f*Mathf.Sin(q.x*2.8f+q.y*1.9f+time*1.7f);
            for(int i=0;i<impacts.Length;i++){var impact=impacts[i];float age=time-impact.z;if(impact.w<=0||age<0||age>3)continue;float d=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(impact.x,impact.y));wind+=Mathf.Sin(d*12-age*15)*Mathf.Exp(-Mathf.Pow(d-age*1.5f,2)*5)*Mathf.Exp(-age*1.6f)*impact.w*.022f;}
            return Level+wind*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.74f,1,Radius(p))));
        }
        public void Impact(Vector3 point,float speed)
        {if(!Contains(point))return;ImpactCount++;impacts[nextImpact++%impacts.Length]=new Vector4(point.x,point.z,Clock,Mathf.Clamp(speed/8,.2f,1.5f));PushImpacts();}
        internal void SetMovingContact(Texture texture,Vector4 rect,bool active)
        {if(properties==null||!surface)return;properties.SetTexture("_DynamicContactMask",texture?texture:Texture2D.blackTexture);properties.SetVector("_DynamicContactRect",rect);properties.SetFloat("_DynamicContactActive",active?1:0);surface.SetPropertyBlock(properties);}
        void PushImpacts(){if(properties==null||!surface)return;properties.SetVectorArray("_LakeImpacts",impacts);surface.SetPropertyBlock(properties);}
        public void FloatBody(Rigidbody body,float capacityLitres,float span)
        {
            for(int i=0;i<3;i++)
            {
                Vector3 point=body.position+body.transform.up*((i-1)*span*.35f);if(!Contains(point))continue;
                float sub=Mathf.Clamp01((HeightAt(point,Clock)-point.y+.07f)/.14f);
                body.AddForceAtPosition((Vector3.up*(Mathf.Max(.01f,capacityLitres)*9.81f)-body.GetPointVelocity(point)*body.mass*3.5f)*sub/3,point,ForceMode.Force);
            }
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(shoreField)Destroy(shoreField);}
    }
    public sealed class WorkshopLakeDebris:MonoBehaviour
    {
        WorkshopLakeSurface lake;Rigidbody body;float capacity,span;bool wet;
        public void Setup(WorkshopLakeSurface water,Rigidbody rigidbody,float litres,float length){lake=water;body=rigidbody;capacity=litres;span=length;wet=false;}
        void FixedUpdate()
        {
            if(!lake||!body||body.isKinematic||!lake.Contains(body.position))return;
            if(!wet&&body.position.y<lake.HeightAt(body.position,Time.time)+.04f)
            {wet=true;lake.Impact(body.position,body.linearVelocity.magnitude);body.linearDamping=.6f;body.angularDamping=.7f;}
            if(wet)lake.FloatBody(body,capacity,span);
        }
    }
}
