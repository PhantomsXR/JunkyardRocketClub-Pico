using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // One dynamic mesh for all finger links. No physics or local XR input components.
    public sealed class XRAvatarHand:MonoBehaviour
    {
        public bool left;
        public Transform palm,controller;
        public Renderer fingers;
        public bool skeletonOnly;
        static readonly int[] Ends={5,10,15,20,25},Starts={2,6,11,16,21};
        const int Sides=8,Segments=19,Stride=Sides*2+2;
        readonly Vector3[] current=new Vector3[26],target=new Vector3[26],from=new Vector3[26];
        readonly Vector3[] vertices=new Vector3[Segments*Stride],normals=new Vector3[Segments*Stride];
        Mesh mesh;int mask;bool controllerMode,initialized;
        public int JointMask=>mask;
        public Vector3 JointPosition(int index)=>current[index];
        public static void Neutral(bool left,Vector3[] points)
        {
            points[0]=Vector3.zero;points[1]=new Vector3(0,0,.045f);float mirror=left?-1:1;
            for(int f=0;f<5;f++)for(int j=Starts[f];j<=Ends[f];j++)
            {float t=(j-Starts[f])/(float)(Ends[f]-Starts[f]);points[j]=f==0?new Vector3(mirror*(.022f+t*.035f),0,.025f+t*.045f):new Vector3(mirror*(.027f-(f-1)*.018f),0,.025f+t*(f==4?.075f:.10f));}
        }
        void Awake()=>Initialize();
        void Initialize()
        {
            if(initialized)return;initialized=true;
            Neutral(left,target);target.CopyTo(current,0);target.CopyTo(from,0);mask=XRAvatarHandCodec.AllJoints;
            if(skeletonOnly)return;
            mesh=new Mesh{name="Remote avatar · articulated fingers"};mesh.MarkDynamic();
            var indices=new int[Segments*Sides*12];int at=0;
            for(int s=0;s<Segments;s++)for(int k=0;k<Sides;k++)
            {
                int v=s*Stride,a=v+k,b=v+(k+1)%Sides,c=v+Sides+k,d=v+Sides+(k+1)%Sides;
                foreach(int n in new[]{a,b,c,b,d,c,v+Sides*2,b,a,v+Sides*2+1,c,d})indices[at++]=n;
            }
            mesh.vertices=vertices;mesh.triangles=indices;fingers.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
        public void Apply(string packed,int validMask,bool isController,bool snap)
        {
            Initialize();snap|=controllerMode!=isController;current.CopyTo(from,0);controllerMode=isController;
            if(string.IsNullOrEmpty(packed)){Neutral(left,target);mask=XRAvatarHandCodec.AllJoints;}
            else if(XRAvatarHandCodec.Decode(packed,validMask,target))mask=validMask;
            else mask=0;
            if(snap)target.CopyTo(from,0);
        }
        public void Render(float blend)
        {
            Initialize();
            if(skeletonOnly){for(int i=0;i<26;i++)current[i]=Vector3.Lerp(from[i],target[i],blend);if(controller)controller.gameObject.SetActive(controllerMode);return;}
            if(controller)controller.gameObject.SetActive(controllerMode);palm.gameObject.SetActive(!controllerMode);fingers.gameObject.SetActive(!controllerMode);if(controllerMode)return;
            for(int i=0;i<26;i++)current[i]=Vector3.Lerp(from[i],target[i],blend);
            bool shaped=(mask&(1<<7|1<<12|1<<22))==(1<<7|1<<12|1<<22);
            var forward=shaped?current[12]-current[0]:Vector3.forward*.08f;
            var across=shaped?current[7]-current[22]:Vector3.right*.06f;
            if(forward.sqrMagnitude<.00001f)forward=Vector3.forward*.08f;
            var up=Vector3.Cross(forward,across);if(up.sqrMagnitude<.00001f)up=Vector3.up;
            palm.localPosition=shaped?Vector3.Lerp(current[0],current[12],.55f):Vector3.forward*.042f;
            palm.localRotation=Quaternion.LookRotation(forward,up);palm.localScale=new Vector3(Mathf.Clamp(across.magnitude+.025f,.055f,.10f),.027f,Mathf.Clamp(forward.magnitude,.055f,.10f));
            int segment=0;
            for(int f=0;f<5;f++)for(int j=Starts[f];j<Ends[f];j++,segment++)
            {
                bool valid=(mask&(1<<j|1<<(j+1)))==(1<<j|1<<(j+1));var a=current[j];var b=current[j+1];var axis=b-a;
                if(!valid||axis.sqrMagnitude<.0000001f){for(int k=0;k<Stride;k++){vertices[segment*Stride+k]=Vector3.zero;normals[segment*Stride+k]=Vector3.up;}continue;}
                axis.Normalize();var cross=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;var other=Vector3.Cross(axis,cross);
                float radius=Mathf.Lerp(.009f,.0058f,(j-Starts[f])/(float)(Ends[f]-Starts[f]));int start=segment*Stride;
                for(int k=0;k<Sides;k++)
                {
                    float angle=k*Mathf.PI*2/Sides;var normal=cross*Mathf.Cos(angle)+other*Mathf.Sin(angle);
                    vertices[start+k]=a+normal*radius;vertices[start+Sides+k]=b+normal*radius*.9f;normals[start+k]=normals[start+Sides+k]=normal;
                }
                vertices[start+Sides*2]=a;vertices[start+Sides*2+1]=b;normals[start+Sides*2]=-axis;normals[start+Sides*2+1]=axis;
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.bounds=new Bounds(Vector3.zero,Vector3.one*.7f);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
