using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub
{
    // One prebuilt blade mesh; all wind and contact deformation happens on the GPU.
    // The meadow has no colliders and never participates in native hand targeting.
    [ExecuteAlways]
    public sealed partial class XRMeadowField:MonoBehaviour
    {
        public MeshRenderer grassRenderer,edgeRenderer;
        public Material grassMaterial,edgeMaterial;
        [Range(0,.14f)]public float interactionRadius=.075f;
        [HideInInspector]public float previewTime=-1;
        XRTabletopWorkshop table;XRSharedArenaLayout arena;MaterialPropertyBlock properties;
        readonly Vector4[] contacts=new Vector4[4],pads=new Vector4[4];
        XRPokeInteractor left,right;int revision=-1;
        public int ActiveInteractions {get;private set;}
        public void RefreshPreview()=>Update();
        public void Bind(XRTabletopWorkshop owner)
        {
            table=owner;arena=GetComponent<XRSharedArenaLayout>();revision=-1;var rig=owner.Session.rig;
            left=rig.NativeLeftHand?rig.NativeLeftHand.GetComponentInChildren<XRPokeInteractor>(true):null;
            right=rig.NativeRightHand?rig.NativeRightHand.GetComponentInChildren<XRPokeInteractor>(true):null;
        }
        void Update()
        {
            if(!grassRenderer||!grassRenderer.gameObject.activeInHierarchy)return;if(!arena)arena=GetComponent<XRSharedArenaLayout>();properties??=new MaterialPropertyBlock();grassRenderer.GetPropertyBlock(properties);
            if(arena&&revision!=arena.DimensionRevision)
            {
                revision=arena.DimensionRevision;
                for(int i=0;i<4;i++){var point=arena.launchPads[i]?arena.launchPads[i].position:Vector3.zero;pads[i]=new Vector4(point.x,point.y,point.z,arena.SlotActive(i)?.109f*arena.LandscapeScale:0);}
            }
            float blend=Application.isPlaying?1-Mathf.Exp(-Time.unscaledDeltaTime*18):1;
            for(int i=0;i<4;i++)
            {
                Vector4 target=contacts[i];target.w=0;var finger=i==0?left:i==1?right:null;
                if(table&&finger&&finger.isActiveAndEnabled&&table.Session.rig.IsInteractorTracked(finger.transform))
                {var p=finger.GetAttachTransform(null).position;target=new Vector4(p.x,p.y,p.z,interactionRadius);}
                else if(i==2&&table&&table.Spatial&&table.Spatial.Held){var p=table.Spatial.Held.transform.position;target=new Vector4(p.x,p.y,p.z,interactionRadius);}
                // Decay radius at the last location when tracking leaves, rather than sliding a trail across the field.
                if(contacts[i].w<.0001f&&target.w>0)contacts[i]=target;else contacts[i]=Vector4.Lerp(contacts[i],target,blend);
            }
            ActiveInteractions=0;foreach(var contact in contacts)if(contact.w>.005f)ActiveInteractions++;
            properties.SetVectorArray("_GrassContacts",contacts);properties.SetVectorArray("_GrassPads",pads);
            properties.SetFloat("_GrassTime",previewTime);properties.SetFloat("_MotionScale",table&&table.Session.progress.data.uiReduceMotion?0:1);
            grassRenderer.SetPropertyBlock(properties);
            UpdateVegetation();
        }
        public static Vector2 Outline(float angle)=>new Vector2(.59f*Mathf.Cos(angle)*(1+.026f*Mathf.Sin(5*angle)),.475f*Mathf.Sin(angle)*(1+.022f*Mathf.Cos(7*angle)));
        public static Mesh BuildApron()
        {
            const int segments=160;var radii=new[]{.985f,1.035f,1.12f,1.22f,1.30f};var heights=new[]{.0282f,.024f,.012f,.004f,.0008f};var alpha=new[]{1f,1f,.60f,.18f,0};
            var vertices=new List<Vector3>();var colors=new List<Color>();var indices=new List<int>();
            for(int row=0;row<radii.Length;row++)for(int i=0;i<=segments;i++)
            {var p=Outline(i*Mathf.PI*2/segments)*radii[row];vertices.Add(new Vector3(p.x,heights[row],p.y));colors.Add(new Color(1,1,1,alpha[row]));}
            for(int row=0;row<radii.Length-1;row++)for(int i=0;i<segments;i++)
            {int a=row*(segments+1)+i,b=a+segments+1;indices.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
            var mesh=new Mesh{name="Tabletop meadow · descending feathered apron"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        public static Mesh BuildBlades(int count=4200)
        {
            var random=new System.Random(72419);float Rand()=> (float)random.NextDouble();
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var roots=new List<Vector4>();var colors=new List<Color>();var triangles=new List<int>();
            int blades=0,attempts=0;
            while(blades<count&&attempts++<count*16)
            {
                float x=(Rand()*2-1)*.72f,z=(Rand()*2-1)*.58f;
                float radius=new Vector2(x/.59f,z/.475f).magnitude,lake=new Vector2(x/.315f,z/.238f).magnitude,path=new Vector2(x/.405f,z/.315f).magnitude;
                if(radius>1.24f||lake<1.15f||Mathf.Abs(path-1)<.055f||x>.14f&&z>.17f||Rand()>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.93f,1.24f,radius)))continue;
                float y=radius<.985f?.029f:radius<1.035f?Mathf.Lerp(.0282f,.024f,Mathf.InverseLerp(.985f,1.035f,radius)):radius<1.12f?Mathf.Lerp(.024f,.012f,Mathf.InverseLerp(1.035f,1.12f,radius)):Mathf.Lerp(.012f,.002f,Mathf.InverseLerp(1.12f,1.24f,radius));
                var root=new Vector3(x,y,z);float direction=Rand()*Mathf.PI*2,height=Mathf.Lerp(.013f,.034f,Rand()),width=Mathf.Lerp(.0018f,.0038f,Rand());
                var side=new Vector3(Mathf.Cos(direction),0,Mathf.Sin(direction));var bend=new Vector3(-side.z,0,side.x)*height*.18f;
                int start=vertices.Count;float seed=Rand();
                for(int level=0;level<3;level++)for(int edge=0;edge<2;edge++)
                {float t=level/3f;vertices.Add(root+Vector3.up*(height*t)+bend*t*t+side*((edge==0?-1:1)*width*(1-t)*.5f));normals.Add(new Vector3(-side.z,.6f,side.x).normalized);uv.Add(new Vector2(edge,t));roots.Add(new Vector4(root.x,root.y,root.z,seed));colors.Add(Color.Lerp(Color.white,new Color(.75f,1,.67f),seed));}
                vertices.Add(root+Vector3.up*height+bend);normals.Add(new Vector3(-side.z,.6f,side.x).normalized);uv.Add(new Vector2(.5f,1));roots.Add(new Vector4(root.x,root.y,root.z,seed));colors.Add(Color.white);
                triangles.AddRange(new[]{start,start+2,start+1,start+1,start+2,start+3,start+2,start+4,start+3,start+3,start+4,start+5,start+4,start+6,start+5});blades++;
            }
            var mesh=new Mesh{name="Interactive meadow · rooted blades"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(1,roots);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.18f);mesh.bounds=bounds;return mesh;
        }
    }
}
