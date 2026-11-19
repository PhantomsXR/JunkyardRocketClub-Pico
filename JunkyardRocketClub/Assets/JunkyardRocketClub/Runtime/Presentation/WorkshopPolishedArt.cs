using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Display geometry is independent of catalogue mass, strength and attachment transforms.
    public static class WorkshopPolishedArt
    {
        static Mesh bottle,band,nozzle,tapeBand,collar;
        static Material glass,paper,enamel,metal,connectorEnamel;
        static Texture2D paperStock,labelStock;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){bottle=band=nozzle=tapeBand=collar=null;glass=paper=enamel=metal=connectorEnamel=null;paperStock=labelStock=null;}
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
        internal static GameObject Surface(string name,Transform parent,Mesh mesh,Material material,Vector3 scale)
        {var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localScale=scale;go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;return go;}
        static Material Finish(ref Material material,Color tint,float smoothness,float metallic=0)
        {if(!material){material=WorkshopArt.Material(tint);material.SetFloat("_Smoothness",smoothness);material.SetFloat("_Metallic",metallic);}return material;}
        static Mesh TurnedProfile(string name,params Vector2[] profile)
            =>Lathe(name,64,profile.Length-1,t=>profile[Mathf.RoundToInt(t*(profile.Length-1))]);

        static readonly Vector2 CollarBoreShoulder=new Vector2(.314f,.53f);
        static readonly Vector2 CollarBoreBevel=new Vector2(.337f,.87f);
        const float NozzleGripDiameter=.065f,NozzleGripCenter=.005f,NozzleGripHalfHeight=.010f;

        static Mesh SeatingCollar=>collar?collar:collar=TurnedProfile("Bevelled seating collar",
            new Vector2(.30f,-1),new Vector2(.44f,-1),new Vector2(.486f,-.88f),new Vector2(.50f,-.68f),
            new Vector2(.50f,.62f),new Vector2(.487f,.83f),new Vector2(.457f,1),new Vector2(.365f,1),
            CollarBoreBevel,CollarBoreShoulder,new Vector2(.30f,.38f),new Vector2(.30f,-1));

        internal static void ConnectorCollar(string name,Transform parent,Vector3 position,Vector3 scale,Material finish=null)
        {
            var body=Surface(name,parent,SeatingCollar,finish?finish:Finish(ref connectorEnamel,new Color(.86f,.345f,.145f),.39f),scale);
            body.transform.localPosition=position;
        }

        internal static Texture2D PaperStock(bool printed=false)
        {
            if(printed?labelStock:paperStock)return printed?labelStock:paperStock;
            const int size=64;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name=printed?"Printed recycled label":"Uncoated paper fibres",wrapMode=TextureWrapMode.Repeat};
            var pixels=new Color32[size*size];
            var random=new System.Random(743);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float fibre=Mathf.Lerp(.89f,1,(float)random.NextDouble());
                bool rule=printed&&(y is 4 or 5 or 6 or 57 or 58 or 59);
                pixels[y*size+x]=rule?new Color(.23f,.48f,.43f)*fibre:new Color(fibre,fibre,fibre);
                pixels[y*size+x].a=255;
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);
            if(printed)labelStock=texture;else paperStock=texture;
            return texture;
        }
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
            if(!paper)Finish(ref paper,new Color(.96f,.91f,.72f),.24f).SetTexture("_BaseMap",PaperStock(true));
            Surface("Recycled paper label",root.transform,band,paper,new Vector3(radius,d.height,radius));
            var lip=Surface("Threaded neck collar",root.transform,SeatingCollar,Finish(ref enamel,new Color(.89f,.385f,.18f),.43f),new Vector3(radius*.71f,d.height*.014f,radius*.71f));
            lip.transform.localPosition=Vector3.down*d.height*.455f;
            for(int i=0;i<3;i++)WorkshopArt.Shape("Moulded thread "+i,PrimitiveType.Cylinder,root.transform,Vector3.down*(d.height*(.47f-i*.018f)),new Vector3(radius*.65f,d.height*.003f,radius*.65f),glass);
            var label=new GameObject("Printed club mark");label.transform.SetParent(root.transform,false);label.transform.localPosition=new Vector3(0,d.height*.027f,-radius*1.014f);
            var text=label.AddComponent<TextMeshPro>();text.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(text,"JRC");text.fontSize=.22f;text.color=new Color(.13f,.29f,.29f);text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(radius*1.4f,d.height*.12f);text.textWrappingMode=TextWrappingModes.NoWrap;
            var owner=parent.GetComponent<WorkshopPart>();if(owner){var water=new GameObject("Sealed liquid interior");water.transform.SetParent(root.transform,false);water.AddComponent<WorkshopBottleLiquid>().Setup(owner,d.height,radius*.965f);}
            return root;
        }
        public static GameObject Nozzle(RocketPartDefinition d,Transform parent)
        {
            const float outlet=-.034f/.065f;
            if(!nozzle)nozzle=TurnedProfile("Turned nozzle and recessed bore",new Vector2(.105f,-.245f),new Vector2(.118f,-.47f),
                new Vector2(.156f,outlet),new Vector2(.268f,outlet),new Vector2(.298f,-.494f),new Vector2(.308f,-.43f),
                new Vector2(.308f,-.31f),new Vector2(.325f,-.26f),new Vector2(.349f,-.24f),new Vector2(.355f,-.18f),
                new Vector2(.421f,.016f),new Vector2(.454f,.045f),new Vector2(.48f,.061f),new Vector2(.487f,.12f),
                new Vector2(.548f,.36f),new Vector2(.575f,.40f),new Vector2(.58f,.44f),new Vector2(.58f,.50f));
            var root=new GameObject("Visual "+d.title+" · turned nozzle");root.transform.SetParent(parent,false);
            float size=NozzleScale(d);var scale=new Vector3(.055f*size,.065f,.055f*size);
            var body=Surface("Brushed aluminium nozzle",root.transform,nozzle,Finish(ref metal,new Color(.76f,.80f,.81f),.55f,.63f),scale);body.transform.localPosition=Vector3.down*.024f;
            float gripDiameter=NozzleGripDiameter*size;
            var gripRing=Surface("Grip collar",root.transform,SeatingCollar,Finish(ref enamel,new Color(.89f,.385f,.18f),.43f),new Vector3(gripDiameter,NozzleGripHalfHeight,gripDiameter));
            gripRing.transform.localPosition=Vector3.up*NozzleGripCenter;
            WorkshopArt.Shape("Outlet shadow",PrimitiveType.Cylinder,root.transform,Vector3.down*.040f,new Vector3(.013f*size,.001f,.013f*size),WorkshopArt.InkMat);return root;
        }
        static float NozzleScale(RocketPartDefinition d)=>Mathf.Clamp(Mathf.Sqrt(d.nozzleArea/.000045f),.7f,1.45f);

        internal static void FitNozzleInlet(Transform nozzle,RocketPartDefinition definition,RocketPartDefinition bottle)
        {
            const float radialClearance=.0002f;
            float gripDiameter=NozzleGripDiameter*NozzleScale(definition);
            float neck=BottleRadius(bottle)*RadiusAt(0);
            float baseRadius=gripDiameter*CollarBoreShoulder.x-radialClearance;
            float rimRadius=gripDiameter*CollarBoreBevel.x-radialClearance;
            if(rimRadius<neck+.0012f)return;

            // Follow the inner wall of the grip collar. The seal seats just below the bottle mouth.
            float bottom=NozzleGripCenter+NozzleGripHalfHeight*CollarBoreShoulder.y;
            float rim=NozzleGripCenter+NozzleGripHalfHeight*CollarBoreBevel.y;
            float throat=Mathf.Min(neck-.001f,baseRadius-.001f);
            const string name="Nozzle inlet seal";
            var shape=TurnedProfile(name,
                new Vector2(throat,bottom),new Vector2(baseRadius,bottom),new Vector2(rimRadius,rim),
                new Vector2(neck-.0007f,rim),
                new Vector2(throat,rim-.0012f),new Vector2(throat,bottom));
            AssemblySeat(name,nozzle,shape,WorkshopArt.InkMat);
        }

        internal static void FitSerialBottleFoot(Transform visual,RocketPartDefinition bottle,RocketPartDefinition connector)
        {
            float bottom=-bottle.height*.5f;
            float face=bottom+.003f+Mathf.Max(0,.009f-connector.height*.1f);
            AddNeckSeat("Serial bottle socket insert",visual,BottleRadius(bottle)*RadiusAt(0),.0285f,.0365f,bottom-.003f,face);
        }

        static void AddNeckSeat(string name,Transform visual,float neck,float baseRadius,float rimRadius,float bottom,float top)
        {
            float bevel=.0012f;
            float aperture=neck-.00045f;
            var shape=TurnedProfile(name,
                new Vector2(aperture*.70f,bottom),new Vector2(baseRadius,bottom),new Vector2(baseRadius,bottom+bevel),
                new Vector2(rimRadius,top-bevel),new Vector2(rimRadius-bevel,top),new Vector2(aperture,top),
                new Vector2(aperture,top-bevel),new Vector2(aperture*.70f,bottom));
            AssemblySeat(name,visual,shape,WorkshopArt.InkMat);
        }

        internal static void AssemblySeat(string name,Transform visual,Mesh shape,Material finish)
        {
            Surface(name,visual,shape,finish,Vector3.one).AddComponent<WorkshopOwnedMesh>().Own(shape,true);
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
