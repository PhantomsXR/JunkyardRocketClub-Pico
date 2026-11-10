using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Display geometry is independent of catalogue mass, strength and attachment transforms.
    public static class WorkshopPolishedArt
    {
        static Mesh bottle,band,nozzle,tapeBand;
        static Material glass,paper,enamel,metal;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){bottle=band=nozzle=tapeBand=null;glass=paper=enamel=metal=null;}
        public static float RadiusAt(float t)
        {
            t=Mathf.Clamp01(t);
            if(t<.09f)return Mathf.Lerp(.30f,.34f,Mathf.SmoothStep(0,1,t/.09f));
            if(t<.30f)return Mathf.Lerp(.34f,1,Mathf.SmoothStep(0,1,(t-.09f)/.21f));
            if(t>.91f)return Mathf.Lerp(1,.78f,Mathf.SmoothStep(0,1,(t-.91f)/.09f));
            return 1;
        }
        public static float BottleRadius(RocketPartDefinition d)=>(d.model=="BottleLarge"?.067f:.057f)*d.visualScale.x;
        public static Mesh Lathe(string name,int sides,int rows,System.Func<float,Vector2> profile)
        {
            var vertices=new Vector3[(sides+1)*(rows+1)];var uv=new Vector2[vertices.Length];var indices=new int[sides*rows*6];int k=0;
            for(int y=0;y<=rows;y++)for(int x=0;x<=sides;x++)
            {float u=x/(float)sides,v=y/(float)rows,a=u*Mathf.PI*2;var p=profile(v);int i=y*(sides+1)+x;vertices[i]=new Vector3(Mathf.Cos(a)*p.x,p.y,Mathf.Sin(a)*p.x);uv[i]=new Vector2(u,v);}
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++)
            {int a=y*(sides+1)+x,b=a+1,c=a+sides+1,d=c+1;indices[k++]=a;indices[k++]=c;indices[k++]=b;indices[k++]=b;indices[k++]=c;indices[k++]=d;}
            var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=indices;mesh.RecalculateNormals();
            var normals=mesh.normals;for(int y=0;y<=rows;y++){int a=y*(sides+1),b=a+sides;normals[a]=normals[b]=(normals[a]+normals[b]).normalized;}mesh.normals=normals;mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
        }
        static GameObject Surface(string name,Transform parent,Mesh mesh,Material material,Vector3 scale)
        {var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localScale=scale;go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;return go;}
        static Material Finish(ref Material material,Color tint,float smoothness,float metallic=0)
        {if(!material){material=WorkshopArt.Material(tint);material.SetFloat("_Smoothness",smoothness);material.SetFloat("_Metallic",metallic);}return material;}
        public static GameObject Bottle(RocketPartDefinition d,Transform parent)
        {
            if(!bottle)
            {
                var source=Resources.Load<GameObject>("Polish/PETBottle");bottle=source?source.GetComponentInChildren<MeshFilter>().sharedMesh:null;
                if(!bottle)bottle=Lathe("Smooth PET shell",64,44,t=>new Vector2(RadiusAt(t),t-.5f));
            }
            if(!band)band=Lathe("Curved paper sleeve",64,1,t=>new Vector2(1.006f,Mathf.Lerp(-.10f,.15f,t)));
            if(!glass)glass=Resources.Load<Material>("Polish/GlassPET")??WorkshopAssets.Get<Material>("Materials/GlassBottle");
            var root=new GameObject("Visual "+d.title+" · rounded PET");root.transform.SetParent(parent,false);float radius=BottleRadius(d);
            var shell=Surface("PET shell",root.transform,bottle,glass,new Vector3(radius,d.height,radius));shell.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            Surface("Recycled paper label",root.transform,band,Finish(ref paper,new Color(.96f,.91f,.72f),.28f),new Vector3(radius,d.height,radius));
            var lip=WorkshopArt.Shape("Threaded neck collar",PrimitiveType.Cylinder,root.transform,Vector3.down*d.height*.455f,new Vector3(radius*.71f,d.height*.014f,radius*.71f),Finish(ref enamel,new Color(.96f,.39f,.15f),.52f));
            for(int i=0;i<3;i++)WorkshopArt.Shape("Moulded thread "+i,PrimitiveType.Cylinder,root.transform,Vector3.down*(d.height*(.47f-i*.018f)),new Vector3(radius*.65f,d.height*.003f,radius*.65f),glass);
            var label=new GameObject("Printed club mark");label.transform.SetParent(root.transform,false);label.transform.localPosition=new Vector3(0,d.height*.027f,-radius*1.014f);
            var text=label.AddComponent<TextMeshPro>();text.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(text,"JRC");text.fontSize=.22f;text.color=new Color(.13f,.29f,.29f);text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(radius*1.4f,d.height*.12f);text.textWrappingMode=TextWrappingModes.NoWrap;
            var owner=parent.GetComponent<WorkshopPart>();if(owner){var water=new GameObject("Sealed liquid interior");water.transform.SetParent(root.transform,false);water.AddComponent<WorkshopBottleLiquid>().Setup(owner,d.height,radius*.965f);}
            return root;
        }
        public static GameObject Nozzle(RocketPartDefinition d,Transform parent)
        {
            if(!nozzle)nozzle=Lathe("Machined nozzle",48,24,t=>new Vector2(Mathf.Lerp(.30f,.58f,Mathf.SmoothStep(0,1,t)),t-.5f));
            var root=new GameObject("Visual "+d.title+" · turned nozzle");root.transform.SetParent(parent,false);
            float size=Mathf.Clamp(Mathf.Sqrt(d.nozzleArea/.000045f),.7f,1.45f);var scale=new Vector3(.055f*size,.065f,.055f*size);
            var body=Surface("Brushed aluminium nozzle",root.transform,nozzle,Finish(ref metal,new Color(.68f,.75f,.75f),.67f,.78f),scale);body.transform.localPosition=Vector3.down*.024f;
            WorkshopArt.Shape("Grip collar",PrimitiveType.Cylinder,root.transform,Vector3.up*.005f,new Vector3(.065f*size,.010f,.065f*size),Finish(ref enamel,new Color(.96f,.39f,.15f),.52f));
            WorkshopArt.Shape("Outlet shadow",PrimitiveType.Cylinder,root.transform,Vector3.down*.057f,new Vector3(.018f*size,.001f,.018f*size),WorkshopArt.InkMat);return root;
        }
        public static GameObject AppliedReinforcement(RocketPartDefinition bottle,Transform parent)
        {var band=Reinforcement(bottle,parent,-.08f);band.name="Reinforced seam";band.transform.localPosition=Vector3.down*.08f;return band;}
        public static GameObject Reinforcement(RocketPartDefinition bottle,Transform parent,float mountHeight=0)
        {
            const float width=.032f;
            var mesh=Lathe("Conforming reinforcement band",48,8,t=>new Vector2(RadiusAt((mountHeight+(t-.5f)*width)/bottle.height+.5f)*1.018f,t-.5f));
            var root=new GameObject("Visual · applied reinforcement");root.transform.SetParent(parent,false);root.AddComponent<WorkshopOwnedMesh>().Own(mesh);
            Surface("Tape wrapped around bottle",root.transform,mesh,WorkshopArt.OrangeMat,new Vector3(BottleRadius(bottle),width,BottleRadius(bottle)));return root;
        }
    }
}
