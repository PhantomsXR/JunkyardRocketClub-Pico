using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    // Targeted authoring: only terminal and control prefabs; existing scene, parts and saves are untouched.
    public static class WorkshopTerminalAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        static Material cream,ink,metal,rubber,amber,lens;
        static int meshIndex;
        static WorkshopAssets assets;
        public static string Build()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play before authoring.");
            Directory.CreateDirectory(Root+"Art/Models/Terminal");Directory.CreateDirectory(Root+"Art/Materials/Terminal");AssetDatabase.Refresh();meshIndex=0;
            assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");WorkshopAssets.Active=assets;
            cream=Mat("Ivory ABS",new Color(.79f,.76f,.61f),.24f);ink=Mat("Enamel petrol",new Color(.055f,.115f,.12f),.38f);
            metal=Mat("Brushed brass",new Color(.52f,.48f,.34f),.6f);rubber=Mat("Rubber graphite",new Color(.035f,.045f,.042f),.08f);
            amber=Mat("Launch amber",new Color(1,.35f,.08f),.55f);lens=Mat("Status lens",new Color(.16f,.45f,.30f),.7f);
            assets.buttonPrefab=Save(Button(false),"PhysicalActionButton");assets.launchButtonPrefab=Save(Button(true),"LaunchActionButton");
            var root=PrefabUtility.LoadPrefabContents(Root+"Prefabs/UI/WorkshopDashboard.prefab");
            try
            {
                while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                root.name="RKT-01 CRT telemetry terminal";root.transform.position=new Vector3(.60f,1.82f,.70f);root.transform.localScale=Vector3.one;
                var t=root.transform;
                Box("ABS cabinet",t,new Vector3(0,0,.14f),new Vector3(.94f,.75f,.36f),.055f,cream);
                Box("Rear service shell",t,new Vector3(0,0,.315f),new Vector3(.88f,.69f,.08f),.045f,ink);
                Box("Recessed screen gasket",t,new Vector3(0,.047f,-.053f),new Vector3(.834f,.629f,.035f),.04f,rubber);
                Box("Lower controls rail",t,new Vector3(0,-.326f,-.062f),new Vector3(.84f,.11f,.026f),.013f,ink);
                var screen=new GameObject("Convex phosphor glass");screen.transform.SetParent(t,false);screen.transform.localPosition=new Vector3(0,.047f,-.077f);
                screen.AddComponent<MeshFilter>().sharedMesh=ScreenMesh();var renderer=screen.AddComponent<MeshRenderer>();
                var screenMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"Art/Materials/Terminal/CRT Phosphor.mat");
                if(!screenMaterial){screenMaterial=new Material(Shader.Find("JunkyardRocketClub/CRT Phosphor"));AssetDatabase.CreateAsset(screenMaterial,Root+"Art/Materials/Terminal/CRT Phosphor.mat");}
                renderer.sharedMaterial=screenMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                for(int side=-1;side<=1;side+=2)
                    for(int i=0;i<8;i++)Box("Cooling slot",t,new Vector3(side*.47f,-.19f+i*.047f,.18f),new Vector3(.008f,.012f,.20f),.004f,rubber);
                for(int side=-1;side<=1;side+=2)
                {
                    Box("Handle riser",t,new Vector3(side*.17f,.41f,.17f),new Vector3(.03f,.09f,.035f),.009f,metal);
                    Cylinder("Cabinet fastener",t,new Vector3(side*.429f,-.323f,-.080f),new Vector3(.016f,.003f,.016f),metal,Quaternion.Euler(90,0,0));
                    Box("Stand pivot",t,new Vector3(side*.25f,-.33f,.18f),new Vector3(.045f,.15f,.12f),.018f,metal);
                }
                Box("Carry grip",t,new Vector3(0,.449f,.17f),new Vector3(.37f,.03f,.04f),.013f,rubber);
                Box("Pedestal neck",t,new Vector3(0,-.557f,.17f),new Vector3(.12f,.45f,.11f),.022f,metal);
                Box("Pedestal foot",t,new Vector3(0,-.80f,.14f),new Vector3(.52f,.064f,.34f),.028f,ink);
                for(int side=-1;side<=1;side+=2)Box("Anti-slip foot",t,new Vector3(side*.19f,-.839f,.14f),new Vector3(.08f,.015f,.27f),.007f,rubber);
                Label("RKT-01",t,new Vector3(0,.352f,-.046f),new Vector2(.3f,.034f),.27f,ink.color,Quaternion.identity);
                Label("遥测终端",t,new Vector3(0,-.328f,-.086f),new Vector2(.15f,.033f),.25f,cream.color,Quaternion.identity);
                var cable=new GameObject("Braided power cable");cable.transform.SetParent(t,false);var line=cable.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=rubber;line.widthMultiplier=.015f;line.numCapVertices=4;line.numCornerVertices=4;
                line.positionCount=6;line.SetPositions(new[]{new Vector3(.34f,-.26f,.36f),new Vector3(.39f,-.47f,.42f),new Vector3(.31f,-.72f,.43f),new Vector3(.32f,-.80f,.40f),new Vector3(.6f,-.80f,.38f),new Vector3(.8f,-.82f,.4f)});
                var crt=root.GetComponent<WorkshopCRT>();if(!crt)crt=root.AddComponent<WorkshopCRT>();crt.screen=renderer;
                crt.powerKey=Key("气压 65%",t,new Vector3(-.245f,-.329f,-.085f));crt.manualKey=Key("手动泵",t,new Vector3(.245f,-.329f,-.085f));
                var doc=root.GetComponent<UIDocument>();doc.visualTreeAsset=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root+"UI/WorkshopDashboard.uxml");doc.worldSpaceSize=new Vector2(620,465);
                PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/UI/WorkshopDashboard.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
            return "CRT terminal + utility and guarded launch control prefabs authored; "+meshIndex+" bevel mesh assets.";
        }
        static WorkshopButton Key(string title,Transform parent,Vector3 position)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(assets.buttonPrefab);go.name=title;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(-70,0,0);go.transform.localScale=Vector3.one*.43f;
            var b=go.GetComponent<WorkshopButton>();b.label.text=title;return b;
        }
        static GameObject Button(bool launch)
        {
            var root=new GameObject(launch?"Guarded launch control":"Enamel workshop key");var t=root.transform;var b=root.AddComponent<WorkshopButton>();
            Box("Cast housing",t,new Vector3(0,-.013f,0),new Vector3(.41f,.055f,.235f),.020f,launch?cream:ink);
            Box("Recessed label plate",t,new Vector3(.074f,.019f,0),new Vector3(.22f,.015f,.177f),.011f,cream);
            Cylinder("Cap socket",t,new Vector3(-.119f,.018f,0),new Vector3(.128f,.016f,.128f),metal,Quaternion.identity);
            Cylinder("Rubber collar",t,new Vector3(-.119f,.033f,0),new Vector3(.107f,.012f,.107f),rubber,Quaternion.identity);
            var cap=new GameObject("Spring-loaded enamel cap");cap.transform.SetParent(t,false);cap.transform.localPosition=new Vector3(-.119f,.057f,0);
            cap.AddComponent<MeshFilter>().sharedMesh=CapMesh();cap.AddComponent<MeshRenderer>().sharedMaterial=amber;b.cap=cap.transform;
            b.label=Label("试射",t,new Vector3(.073f,.033f,-.011f),new Vector2(.197f,.112f),.70f,ink.color,Quaternion.Euler(67,0,0));b.label.enableAutoSizing=true;b.label.fontSizeMin=.27f;b.label.fontSizeMax=.70f;b.label.textWrappingMode=TextWrappingModes.NoWrap;
            b.edge=Cylinder("Ready indicator",t,new Vector3(.168f,.031f,.085f),new Vector3(.018f,.006f,.018f),lens,Quaternion.identity).GetComponent<Renderer>();
            foreach(float x in new[]{-.184f,.184f})foreach(float z in new[]{-.094f,.094f})
            {Cylinder("Captive screw",t,new Vector3(x,.017f,z),new Vector3(.012f,.003f,.012f),metal,Quaternion.identity);Box("Screw slot",t,new Vector3(x,.0205f,z),new Vector3(.007f,.001f,.0018f),.0006f,rubber);}
            if(launch)
            {
                foreach(float x in new[]{-.18f,-.058f})Box("Protective guard",t,new Vector3(x,.067f,0),new Vector3(.014f,.105f,.135f),.006f,metal);
                for(int i=0;i<4;i++){var stripe=Box("Safety marking",t,new Vector3(.018f+i*.045f,.025f,-.102f),new Vector3(.024f,.003f,.011f),.001f,amber);stripe.transform.localRotation=Quaternion.Euler(0,-25,0);}
            }
            var trigger=root.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=new Vector3(0,.05f,0);trigger.size=new Vector3(.41f,.11f,.235f);
            return root;
        }
        public static string RefineCaps()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play before refining caps.");
            var mesh=CapMesh();
            foreach(string name in new[]{"PhysicalActionButton","LaunchActionButton"})
            {
                string path=Root+"Prefabs/UI/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                try { var cap=root.GetComponent<WorkshopButton>().cap;while(cap.childCount>0)Object.DestroyImmediate(cap.GetChild(0).gameObject);cap.localScale=Vector3.one;cap.GetComponent<MeshFilter>().sharedMesh=mesh;PrefabUtility.SaveAsPrefabAsset(root,path); }
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            var led=AssetDatabase.LoadAssetAtPath<Material>(Root+"Art/Materials/Terminal/Status lens.mat");led.shader=Shader.Find("Universal Render Pipeline/Unlit");EditorUtility.SetDirty(led);
            var brass=AssetDatabase.LoadAssetAtPath<Material>(Root+"Art/Materials/Terminal/Brushed brass.mat");brass.SetFloat("_Metallic",.65f);EditorUtility.SetDirty(brass);
            AssetDatabase.SaveAssets();return "Rounded mushroom caps, unlit status lenses and brass finish saved.";
        }
        static Mesh CapMesh()
        {
            var profile=new[]{new Vector2(0,-.022f),new Vector2(.040f,-.022f),new Vector2(.047f,-.017f),new Vector2(.050f,-.005f),new Vector2(.048f,.010f),new Vector2(.041f,.021f),new Vector2(.025f,.026f),new Vector2(0,.028f)};
            const int segments=48;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=segments;i++)
            {
                float theta=i*Mathf.PI*2/segments;var slope=profile[Mathf.Min(j+1,profile.Length-1)]-profile[Mathf.Max(j-1,0)];var n=new Vector2(slope.y,-slope.x).normalized;
                vertices.Add(new Vector3(Mathf.Cos(theta)*profile[j].x,profile[j].y,Mathf.Sin(theta)*profile[j].x));normals.Add(new Vector3(Mathf.Cos(theta)*n.x,n.y,Mathf.Sin(theta)*n.x));uv.Add(new Vector2((float)i/segments,(float)j/(profile.Length-1)));
            }
            for(int j=0;j<profile.Length-1;j++)for(int i=0;i<segments;i++){int k=j*(segments+1)+i;triangles.AddRange(new[]{k,k+segments+1,k+1,k+1,k+segments+1,k+segments+2});}
            var mesh=new Mesh{name="Rounded enamel mushroom cap"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            string path=Root+"Art/Models/Terminal/MushroomCap.asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){Object.DestroyImmediate(mesh);return existing;}AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Material Mat(string name,Color color,float smooth)
        {
            string path=Root+"Art/Materials/Terminal/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("JunkyardRocketClub/Soft Cartoon"));AssetDatabase.CreateAsset(mat,path);}
            mat.color=color;mat.SetFloat("_Smoothness",smooth);mat.SetFloat("_Grain",0);if(name=="Brushed brass")mat.SetFloat("_Metallic",.65f);if(name=="Status lens")mat.shader=Shader.Find("Universal Render Pipeline/Unlit");EditorUtility.SetDirty(mat);return mat;
        }
        static GameObject Save(GameObject go,string name){var result=PrefabUtility.SaveAsPrefabAsset(go,Root+"Prefabs/UI/"+name+".prefab");Object.DestroyImmediate(go);return result;}
        static TMP_Text Label(string text,Transform parent,Vector3 pos,Vector2 size,float font,Color color,Quaternion rotation)
        {
            var tmp=new GameObject(text).AddComponent<TextMeshPro>();tmp.transform.SetParent(parent,false);tmp.transform.localPosition=pos;tmp.transform.localRotation=rotation;tmp.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");tmp.fontSize=font;tmp.text=text;tmp.color=color;tmp.alignment=TextAlignmentOptions.Center;tmp.rectTransform.sizeDelta=size;return tmp;
        }
        static GameObject Cylinder(string name,Transform parent,Vector3 pos,Vector3 scale,Material material,Quaternion rotation)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localRotation=rotation;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;return go;}
        static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 size,float radius,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.AddComponent<MeshFilter>().sharedMesh=Rounded(size,radius);go.AddComponent<MeshRenderer>().sharedMaterial=material;return go;
        }
        static Mesh Store(Mesh mesh)
        {
            string path=Root+"Art/Models/Terminal/Mesh"+(meshIndex++).ToString("D3")+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Mesh Rounded(Vector3 size,float radius)
        {
            var v=new List<Vector3>();var norms=new List<Vector3>();var tris=new List<int>();var half=size*.5f;radius=Mathf.Min(radius,Mathf.Min(half.x,Mathf.Min(half.y,half.z))*.98f);var inner=half-Vector3.one*radius;
            var normals=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            foreach(var normal in normals)
            {
                var u=normal.y!=0?Vector3.right:Vector3.up;var w=Vector3.Cross(normal,u);
                float a=Vector3.Dot(half,new Vector3(Mathf.Abs(u.x),Mathf.Abs(u.y),Mathf.Abs(u.z))),b=Vector3.Dot(half,new Vector3(Mathf.Abs(w.x),Mathf.Abs(w.y),Mathf.Abs(w.z))),d=Vector3.Dot(half,new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z)));
                var ac=Coordinates(a,radius);var bc=Coordinates(b,radius);int start=v.Count,n=ac.Length;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {var raw=normal*d+u*ac[x]+w*bc[y];var clamped=new Vector3(Mathf.Clamp(raw.x,-inner.x,inner.x),Mathf.Clamp(raw.y,-inner.y,inner.y),Mathf.Clamp(raw.z,-inner.z,inner.z));var direction=(raw-clamped).normalized;v.Add(clamped+direction*radius);norms.Add(direction);}
                for(int y=0;y<n-1;y++)for(int x=0;x<n-1;x++){int k=start+y*n+x;tris.AddRange(new[]{k,k+1,k+n,k+1,k+n+1,k+n});}
            }
            var mesh=new Mesh{name="Bevelled ABS / metal"};mesh.SetVertices(v);mesh.SetNormals(norms);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();return Store(mesh);
        }
        static float[] Coordinates(float h,float r)=>new[]{-h,-h+r*.12f,-h+r*.38f,-h+r*.70f,-h+r,0,h-r,h-r*.70f,h-r*.38f,h-r*.12f,h};
        static Mesh ScreenMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var tr=new List<int>();const int nx=32,ny=24;
            for(int y=0;y<=ny;y++)for(int x=0;x<=nx;x++){float a=(float)x/nx,b=(float)y/ny;float px=a*2-1,py=b*2-1;v.Add(new Vector3(px*.382f,py*.2865f,-.024f*(1-px*px)*(1-py*py)));uv.Add(new Vector2(a,b));}
            for(int y=0;y<ny;y++)for(int x=0;x<nx;x++){int k=y*(nx+1)+x;tr.AddRange(new[]{k,k+nx+1,k+1,k+1,k+nx+1,k+nx+2});}
            var mesh=new Mesh{name="Convex CRT glass 32x24"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tr,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return Store(mesh);
        }
    }
}
