using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // A cheap stylised liquid volume, with a separate sealed surface and inertial slosh.
    public sealed class WorkshopBottleLiquid:MonoBehaviour
    {
        WorkshopPart part;
        Mesh surface;
        MeshRenderer volumeRenderer,surfaceRenderer;
        MaterialPropertyBlock properties;
        MaterialPropertyBlock transition;
        Vector3[] surfaceVertices;
        Vector3 previousPosition,previousVelocity;
        Vector2 slosh,sloshVelocity;
        float height,radius,top,min,max,displayed;
        float[] volumeTable=new float[65];
        bool sampled;
        const int Segments=32;
        public float VisibleFraction=>displayed;
        public float SurfaceHeight=>top;
        public void Setup(WorkshopPart owner,float bottleHeight,float bottleRadius)
        {
            part=owner;height=bottleHeight;radius=bottleRadius;min=-height*.445f;max=height*.465f;
            properties=new MaterialPropertyBlock();transition=new MaterialPropertyBlock();BuildVolume();BuildSurface();BuildVolumeTable();
        }
        float RadiusAt(float y)
        {
            float t=(y-min)/(max-min);
            return radius*(t<.12f?Mathf.Lerp(.40f,.52f,t/.12f):t<.30f?Mathf.Lerp(.52f,1,(t-.12f)/.18f):t>.94f?Mathf.Lerp(1,.80f,(t-.94f)/.06f):1);
        }
        void BuildVolumeTable()
        {
            for(int i=1;i<volumeTable.Length;i++)
            {
                float y0=Mathf.Lerp(min,max,(i-1)/64f),y1=Mathf.Lerp(min,max,i/64f);
                float r0=RadiusAt(y0),r1=RadiusAt(y1);volumeTable[i]=volumeTable[i-1]+(r0*r0+r1*r1)*.5f*(y1-y0);
            }
            float total=volumeTable[64];for(int i=1;i<volumeTable.Length;i++)volumeTable[i]/=total;
        }
        float HeightForVolume(float fraction)
        {
            for(int i=1;i<volumeTable.Length;i++)if(volumeTable[i]>=fraction)
                return Mathf.Lerp(min,max,(i-1+Mathf.InverseLerp(volumeTable[i-1],volumeTable[i],fraction))/64f);
            return max;
        }
        MeshRenderer Create(string name,Mesh mesh,bool cap)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=WorkshopAssets.Get<Material>("Materials/BottleWater");
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
            var props=new MaterialPropertyBlock();props.SetFloat("_IsSurface",cap?1:0);renderer.SetPropertyBlock(props);return renderer;
        }
        void BuildVolume()
        {
            float[] bands={min,Mathf.Lerp(min,max,.12f),Mathf.Lerp(min,max,.30f),Mathf.Lerp(min,max,.94f),max};
            var vertices=new Vector3[bands.Length*Segments];var indices=new int[(bands.Length-1)*Segments*6];
            for(int row=0;row<bands.Length;row++)for(int i=0;i<Segments;i++)
            {float a=i*Mathf.PI*2/Segments;vertices[row*Segments+i]=new Vector3(Mathf.Cos(a)*RadiusAt(bands[row]),bands[row],Mathf.Sin(a)*RadiusAt(bands[row]));}
            int k=0;for(int row=0;row<bands.Length-1;row++)for(int i=0;i<Segments;i++)
            {int a=row*Segments+i,b=row*Segments+(i+1)%Segments,c=a+Segments,d=b+Segments;indices[k++]=a;indices[k++]=c;indices[k++]=b;indices[k++]=b;indices[k++]=c;indices[k++]=d;}
            var mesh=new Mesh{name="Bottle interior liquid volume"};mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateBounds();volumeRenderer=Create("Contained water",mesh,false);
        }
        void BuildSurface()
        {
            surfaceVertices=new Vector3[Segments+1];var indices=new int[Segments*3];
            for(int i=0;i<Segments;i++){indices[i*3]=0;indices[i*3+1]=(i+1)%Segments+1;indices[i*3+2]=i+1;}
            surface=new Mesh{name="Moving water meniscus"};surface.MarkDynamic();surface.vertices=surfaceVertices;surface.triangles=indices;surfaceRenderer=Create("Water surface",surface,true);
        }
        void LateUpdate()
        {
            if(!part||part.session==null||!surface||!volumeRenderer||!surfaceRenderer)return;
            if(properties==null)properties=new MaterialPropertyBlock();if(transition==null)transition=new MaterialPropertyBlock();
            float dt=Mathf.Clamp(Time.deltaTime,.001f,.05f);
            float wanted=part.attached?part.session.VisibleWaterFraction:0;
            displayed=Mathf.MoveTowards(displayed,wanted,dt*2f);
            volumeRenderer.enabled=surfaceRenderer.enabled=displayed>.003f;
            if(!volumeRenderer.enabled){sampled=false;return;}
            var position=transform.position;var velocity=sampled?(position-previousPosition)/dt:Vector3.zero;
            var acceleration=sampled?(velocity-previousVelocity)/dt:Vector3.zero;
            // Mount/retry are intentional transfers, not physical accelerations.
            if(velocity.sqrMagnitude>16){acceleration=Vector3.zero;velocity=Vector3.zero;}
            var local=transform.InverseTransformDirection(acceleration);
            sloshVelocity+=Vector2.ClampMagnitude(new Vector2(local.x,local.z)*-.003f,.12f);
            sloshVelocity+=(-slosh*38f-sloshVelocity*7f)*dt;slosh+=sloshVelocity*dt;slosh=Vector2.ClampMagnitude(slosh,.18f);
            previousPosition=position;previousVelocity=velocity;sampled=true;
            var up=transform.InverseTransformDirection(Vector3.up);var slope=Vector2.ClampMagnitude(new Vector2(up.x,up.z)/Mathf.Max(.35f,up.y),1.2f)+slosh;
            top=HeightForVolume(displayed);surfaceVertices[0]=new Vector3(0,top,0);
            for(int i=0;i<Segments;i++)
            {
                float a=i*Mathf.PI*2/Segments;var direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));float r=RadiusAt(top);
                for(int j=0;j<5;j++){float y=top-Vector2.Dot(direction*r,slope);r=Mathf.Min(r,RadiusAt(Mathf.Clamp(y,min,max)));}
                float x=direction.x*r,z=direction.y*r;float wave=Mathf.Sin(x*70+z*45+Time.time*2.3f)*.0007f;
                surfaceVertices[i+1]=new Vector3(x,Mathf.Clamp(top-Vector2.Dot(new Vector2(x,z),slope)+wave,min,max),z);
            }
            surface.vertices=surfaceVertices;surface.RecalculateNormals();surface.RecalculateBounds();
            properties.Clear();properties.SetColor("_WaterTint",part.session.liquid?part.session.liquid.color:new Color(.04f,.55f,.72f,1));properties.SetFloat("_LiquidTop",top);properties.SetVector("_Slosh",new Vector4(slope.x,slope.y,0,0));properties.SetFloat("_Radius",RadiusAt(top));properties.SetFloat("_WaveStrength",.0007f+slosh.magnitude*.003f);
            volumeRenderer.GetPropertyBlock(transition);properties.SetFloat("_Dissolve",transition.GetFloat("_Dissolve"));
            properties.SetFloat("_IsSurface",0);volumeRenderer.SetPropertyBlock(properties);properties.SetFloat("_IsSurface",1);surfaceRenderer.SetPropertyBlock(properties);
        }
        void OnDestroy()
        {
            if(surface)Destroy(surface);
            if(volumeRenderer){var mesh=volumeRenderer.GetComponent<MeshFilter>().sharedMesh;if(mesh)Destroy(mesh);}
        }
    }
}
