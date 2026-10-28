using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;
namespace JunkyardRocketClub.Editor
{
    // All scene/model/material mutations use Unity's asset APIs, with explicit scoped targets.
    public static class WorkshopLakesideAuthoring
    {
        const string R="Assets/JunkyardRocketClub/";
        static WorkshopAssets assets;
        static Dictionary<string,Material> finishes=new Dictionary<string,Material>();
        static Material Mat(string name,Color color,bool timber=false)
        {
            string path=R+"Art/Materials/Lakeside/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find(timber?"JunkyardRocketClub/Workshop Timber":"JunkyardRocketClub/Soft Cartoon"));AssetDatabase.CreateAsset(m,path);}
            m.shader=Shader.Find(timber?"JunkyardRocketClub/Workshop Timber":"JunkyardRocketClub/Soft Cartoon");m.color=color;m.SetFloat("_Smoothness",name=="Brass"||name=="Steel"?.64f:name=="Ivory"||name=="Cabinet"?.40f:name=="Glove"?.12f:.20f);m.SetFloat("_Metallic",name=="Brass"?.48f:name=="Steel"?.8f:0);m.enableInstancing=true;
            if(timber){m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(R+"Art/Textures/PolyHaven/wood_table_001_diff_2k.jpg"));m.SetTexture("_GrainNormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(R+"Art/Textures/PolyHaven/wood_table_001_nor_gl_2k.jpg"));m.SetFloat("_GrainMix",.72f);m.SetFloat("_GrainScale",1.15f);}
            EditorUtility.SetDirty(m);finishes[name]=m;return m;
        }
        // Correct existing prefabs as well as newly authored scenes; preserve tree models and scale.
        public static int MoveTreesToShore(GameObject root)
        {
            var lake=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Lake with wind ripples");
            if(!lake)return 0;
            var water=lake.GetComponent<Renderer>().bounds;int moved=0;const float margin=.8f;
            foreach(var tree in lake.parent.Cast<Transform>().Where(t=>t.name=="LayeredPine"))
            {
                var bounds=WorkshopArt.VisibleModelBounds(tree.gameObject);
                float nearX=Mathf.Max(0,Mathf.Abs(bounds.center.x-water.center.x)-bounds.extents.x-margin);
                float nearZ=Mathf.Max(0,Mathf.Abs(bounds.center.z-water.center.z)-bounds.extents.z-margin);
                if(nearX*nearX/(water.extents.x*water.extents.x)+nearZ*nearZ/(water.extents.z*water.extents.z)>=1)continue;
                var position=tree.position;
                if(position.z>=water.max.z)
                    position.z+=water.max.z+margin-bounds.min.z;
                else
                {
                    float edge=water.extents.x*Mathf.Sqrt(Mathf.Max(0,1-nearZ*nearZ/(water.extents.z*water.extents.z)));
                    float side=position.x<water.center.x?-1:1;
                    position.x+=side*(edge+bounds.extents.x+margin+.05f-Mathf.Abs(bounds.center.x-water.center.x));
                }
                tree.position=position;moved++;
            }
            return moved;
        }
        static GameObject Model(string name,Transform parent)
        {
            var root=new GameObject(name);root.transform.SetParent(parent,false);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(R+"Art/Models/Lakeside/"+name+".fbx");
            var child=Object.Instantiate(source,root.transform,false);child.transform.localScale=Vector3.Scale(child.transform.localScale,new Vector3(-1,1,1));
            foreach(var r in root.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>finishes[m.name.Replace("Lakeside_","")]).ToArray();
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return root;
        }
        static void Edit(GameObject prefab,Action<GameObject> operation)
        {var path=AssetDatabase.GetAssetPath(prefab);var root=PrefabUtility.LoadPrefabContents(path);try{operation(root);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);WorkshopEditorTextEvents.PurgeDestroyedTargets();}}
        [MenuItem("Junkyard Rocket Club/Environment/Repair terminal desk support")]
        public static void RepairTerminalSupport()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring.");
            var catalog=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(R+"Data/WorkshopAssets.asset");
            var previous=WorkshopAssets.Active;WorkshopAssets.Active=catalog;
            try
            {
                Edit(catalog.benchPrefab,TerminalSupport);
                Edit(catalog.dashboardPrefab,root=>{var p=root.transform.position;p.z=.75f;root.transform.position=p;});
                AssetDatabase.SaveAssets();
            }
            finally{WorkshopAssets.Active=previous;}
        }
        static void TerminalSupport(GameObject bench)
        {
            var old=bench.transform.Find("Terminal desk support");if(old)Object.DestroyImmediate(old.gameObject);
            var bridge=bench.transform.Find("Pump bridge");
            if(bridge){var scale=bridge.localScale;scale.z=.62f;bridge.localScale=scale;}
            var support=new GameObject("Terminal desk support").transform;support.SetParent(bench.transform,false);
            var oak=AssetDatabase.LoadAssetAtPath<Material>(R+"Art/Materials/Lakeside/OakLight.mat");
            var dark=AssetDatabase.LoadAssetAtPath<Material>(R+"Art/Materials/Lakeside/OakDark.mat");
            var steel=AssetDatabase.LoadAssetAtPath<Material>(R+"Art/Materials/Lakeside/Steel.mat");
            // The terminal feet sit at y=.9986, beyond the original desktop's back edge.
            // Seat the shelf on the desktop and brace its overhang into a rear timber rail.
            Box("Terminal shelf",support,new Vector3(1.10f,.9766f,.94f),new Vector3(.76f,.044f,.68f),oak,true);
            Box("Desktop seating rail",support,new Vector3(.95f,.9473f,.54f),new Vector3(.70f,.0146f,.28f),dark);
            Box("Rear mounting rail",support,new Vector3(.95f,.79f,.535f),new Vector3(.70f,.28f,.07f),dark);
            foreach(float x in new[]{.75f,1.20f})
            {
                Box("Shelf bracket plate",support,new Vector3(x,.79f,.578f),new Vector3(.065f,.28f,.016f),steel);
                var a=new Vector3(x,.685f,.586f);var b=new Vector3(x,.9396f,1.18f);
                var brace=Box("Shelf diagonal brace",support,(a+b)*.5f,new Vector3(.035f,Vector3.Distance(a,b),.035f),steel);
                brace.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
            }
        }
        static GameObject Box(string name,Transform parent,Vector3 p,Vector3 s,Material mat,bool collision=false)
        {return WorkshopArt.Shape(name,PrimitiveType.Cube,parent,p,s,mat,collision);}
        static TMP_Text Text(Transform parent,string text,Vector3 p,Vector2 s,float font,Color color,Quaternion rotation)
        {var label=new GameObject(text).AddComponent<TextMeshPro>();label.transform.SetParent(parent,false);label.transform.localPosition=p;label.transform.localRotation=rotation;label.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");label.text=text;label.fontSize=font;label.color=color;if(font>=.80f)label.fontStyle=FontStyles.Bold;label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=s;return label;}
        public static string Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring.");
            WorkshopEditorTextEvents.PurgeDestroyedTargets();
            Directory.CreateDirectory(R+"Art/Materials/Lakeside");AssetDatabase.Refresh();finishes.Clear();
            assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(R+"Data/WorkshopAssets.asset");WorkshopAssets.Active=assets;
            var ti=(TextureImporter)AssetImporter.GetAtPath(R+"Art/Textures/PolyHaven/wood_table_001_diff_2k.jpg");ti.wrapMode=TextureWrapMode.Repeat;ti.maxTextureSize=2048;ti.SaveAndReimport();
            ti=(TextureImporter)AssetImporter.GetAtPath(R+"Art/Textures/PolyHaven/wood_table_001_nor_gl_2k.jpg");ti.textureType=TextureImporterType.NormalMap;ti.wrapMode=TextureWrapMode.Repeat;ti.maxTextureSize=2048;ti.SaveAndReimport();
            Mat("Oak",new Color(.79f,.54f,.31f),true);Mat("OakLight",new Color(.92f,.70f,.44f),true);Mat("OakDark",new Color(.44f,.27f,.15f),true);
            Mat("Steel",new Color(.61f,.65f,.67f));Mat("Ink",new Color(.055f,.11f,.12f));Mat("Cutting mat",new Color(.09f,.34f,.28f));Mat("Brass",new Color(.64f,.49f,.25f));Mat("Ivory",new Color(.94f,.89f,.75f));Mat("Cabinet",new Color(.85f,.75f,.56f));Mat("Red",new Color(.94f,.19f,.07f));Mat("Blue",new Color(.08f,.35f,.63f));
            Mat("Leaf",new Color(.17f,.38f,.16f));Mat("LeafLight",new Color(.29f,.49f,.21f));Mat("Lawn",new Color(.48f,.63f,.31f));Mat("Stone",new Color(.33f,.46f,.59f));Mat("Glove",new Color(.97f,.98f,.97f));Mat("Snow",new Color(.89f,.95f,.95f));
            Sky();Bottles();Springs();Gloves();SupplyBottles();Lighting();Pads();Edit(assets.environmentPrefab,Environment);Edit(assets.benchPrefab,Bench);Edit(assets.shelfPrefab,Shelf);
            Edit(assets.dashboardPrefab,Terminal);
            Edit(assets.shopCardPrefab,root=>{root.transform.localScale=Vector3.one*.40f;root.GetComponent<UIDocument>().worldSpaceSize=new Vector2(340,110);});
            Edit(assets.partInfoPrefab,root=>{root.transform.position=new Vector3(-.56f,1.43f,.19f);root.transform.rotation=Quaternion.Euler(0,-10,0);root.transform.localScale=Vector3.one*.68f;root.GetComponent<UIDocument>().worldSpaceSize=new Vector2(440,360);});
            foreach(var part in assets.parts.Where(p=>p.kind==PartKind.Fin||p.kind==PartKind.Nose||p.kind==PartKind.Bottle))
            {
                if(part.kind==PartKind.Fin)
                {part.color=part.id.StartsWith("04")?finishes["Red"].color:finishes["Blue"].color;EditorUtility.SetDirty(part);Edit(part.visualPrefab,root=>{foreach(var r in root.GetComponentsInChildren<MeshRenderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>part.id.StartsWith("04")?finishes["Red"]:finishes["Blue"]).ToArray();});}
                else if(part.kind==PartKind.Nose)Edit(part.visualPrefab,root=>{foreach(var r in root.GetComponentsInChildren<MeshRenderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>finishes["Ivory"]).ToArray();foreach(var name in new[]{"Brass cone collar","Cone seating sleeve"}){var old=root.transform.Find(name);if(old)Object.DestroyImmediate(old.gameObject);}WorkshopArt.Shape("Cone seating sleeve",PrimitiveType.Cylinder,root.transform,new Vector3(0,-.015f,0),new Vector3(.131f,.025f,.131f),finishes["Ivory"]);WorkshopArt.Shape("Brass cone collar",PrimitiveType.Cylinder,root.transform,new Vector3(0,.008f,0),new Vector3(.133f,.006f,.133f),finishes["Brass"]);});
                else if(part.kind==PartKind.Bottle)Edit(part.visualPrefab,root=>{foreach(var r in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.Contains("BottleCap")))r.sharedMaterial=finishes[part.id.StartsWith("01")?"Blue":"Red"];});
            }
                        AssetDatabase.SaveAssets();return "Lakeside environment, timber rack, workbench, part colours and terminal poses saved.";
        }
        static void Sky()
        {
            string path=R+"Art/Textures/PolyHaven/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureShape=TextureImporterShape.Texture2D;importer.maxTextureSize=2048;importer.sRGBTexture=false;importer.wrapMode=TextureWrapMode.Repeat;importer.SaveAndReimport();
            string mp=R+"Art/Materials/Lakeside/Daylight Sky.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(mp);if(!material){material=new Material(Shader.Find("Skybox/Panoramic"));AssetDatabase.CreateAsset(material,mp);}
            material.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(path));material.SetFloat("_Exposure",1.0f);material.SetFloat("_Rotation",155);material.SetColor("_Tint",new Color(.5f,.5f,.5f));assets.skyMaterial=material;EditorUtility.SetDirty(material);EditorUtility.SetDirty(assets);
        }
        static void Bottles()
        {
            var glass=WorkshopAssets.Get<Material>("Materials/GlassBottle");glass.SetFloat("_GlassOpacity",.065f);glass.SetFloat("_EdgeOpacity",.24f);glass.SetFloat("_GlassSmoothness",.86f);glass.SetFloat("_EdgePower",4.5f);EditorUtility.SetDirty(glass);
            foreach(var def in assets.parts.Where(p=>p.kind==PartKind.Bottle))Edit(def.visualPrefab,root=>
            {
                while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);root.transform.localScale=Vector3.one;
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(R+"Art/Models/Lakeside/RocketPET.fbx");var metric=new GameObject("PET metre proportions").transform;metric.SetParent(root.transform,false);var bottle=Object.Instantiate(source,metric,false);
                var tint=Object.Instantiate(glass);tint.name="PET glass "+def.id;string path=R+"Art/Materials/Lakeside/"+tint.name+".mat";
                tint.SetColor("_GlassTint",def.id.StartsWith("09")?new Color(.045f,.61f,.30f):def.id.StartsWith("02")?new Color(.30f,.53f,.055f):def.id.StartsWith("10")?new Color(.13f,.71f,.81f):new Color(.79f,.90f,.93f));tint.SetFloat("_GlassOpacity",def.id.StartsWith("02")||def.id.StartsWith("09")?.26f:def.id.StartsWith("10")?.18f:.060f);tint.SetFloat("_EdgeOpacity",.24f);
                var saved=AssetDatabase.LoadAssetAtPath<Material>(path);if(saved){EditorUtility.CopySerialized(tint,saved);Object.DestroyImmediate(tint);tint=saved;}else AssetDatabase.CreateAsset(tint,path);
                float width=(def.model=="BottleLarge"?1.40f:1.18f)*def.visualScale.x;
                metric.localScale=new Vector3(-width,def.height/.32f,width);
                foreach(var r in bottle.GetComponentsInChildren<MeshRenderer>())
                {r.sharedMaterial=r.name.Contains("shell")?tint:r.name.Contains("label")?finishes["Ivory"]:finishes[def.id.StartsWith("01")?"Blue":def.id.StartsWith("09")?"Leaf":"Red"];if(r.name.Contains("shell"))r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
                Text(root.transform,"JRC",new Vector3(0,def.height*.123f,-.0555f*width),new Vector2(.055f,.022f),.19f,finishes["Ink"].color,Quaternion.identity);
            });
        }
        static void Springs()
        {
            foreach(var part in assets.parts.Where(p=>p.kind==PartKind.Weight))Edit(part.visualPrefab,root=>
            {while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);var model=Model("MetalSpring",root.transform);model.transform.localScale=Vector3.one*(part.id.StartsWith("22")?1:1.28f);foreach(var r in model.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=finishes["Steel"];});
        }
        static void Gloves()
        {
            var root=new GameObject("White workshop glove");try
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(R+"Art/Models/Lakeside/WorkshopGlove.fbx");var model=Object.Instantiate(source,root.transform,false);model.transform.localScale=Vector3.Scale(model.transform.localScale,new Vector3(-1,1,1));
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>finishes["Glove"]).ToArray();
                var sleeve=WorkshopArt.Shape("Cloth sleeve",PrimitiveType.Capsule,root.transform,new Vector3(0,-.01f,-.132f),new Vector3(.074f,.11f,.074f),finishes["Glove"]);sleeve.transform.localRotation=Quaternion.Euler(90,0,0);
                assets.glovePrefab=PrefabUtility.SaveAsPrefabAsset(root,R+"Prefabs/Gameplay/WorkshopGlove.prefab");EditorUtility.SetDirty(assets);
            }finally{Object.DestroyImmediate(root);}
        }
        static void SupplyBottles()
        {
            Edit(assets.liquids[0].containerPrefab,root=>
            {
                while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                var metric=new GameObject("Upright PET supply").transform;metric.SetParent(root.transform,false);metric.localRotation=Quaternion.Euler(180,0,0);metric.localScale=new Vector3(-1.0f,.28f/.32f,1.0f);
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(R+"Art/Models/Lakeside/RocketPET.fbx");var model=Object.Instantiate(source,metric,false);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=r.name.Contains("shell")?WorkshopAssets.Get<Material>("Materials/GlassBottle"):r.name.Contains("label")?finishes["Blue"]:finishes["Ink"];
                var container=root.GetComponent<WorkshopLiquidContainer>();model.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="Bottle label").enabled=false;container.labelBand=MetricCylinder("Supply label band",root.transform,new Vector3(0,-.025f,0),new Vector3(.111f,.060f,.111f),finishes["Blue"],true);
                container.liquidVolume=MetricCylinder("Supply fluid",root.transform,new Vector3(0,-.020f,0),new Vector3(.092f,.110f,.092f));
                container.liquidSurface=MetricCylinder("Supply meniscus",root.transform,new Vector3(0,.045f,0),new Vector3(.092f,.0003f,.092f));
                container.titleLabel=Text(root.transform,"清水",new Vector3(0,-.034f,-.056f),new Vector2(.098f,.040f),.30f,finishes["Ivory"].color,Quaternion.identity);container.titleLabel.name="Fluid title";
                container.formulaLabel=Text(root.transform,"H2O",new Vector3(0,.012f,-.0565f),new Vector2(.104f,.033f),.24f,finishes["Ivory"].color,Quaternion.identity);container.formulaLabel.name="Fluid formula";
                var collider=root.GetComponent<CapsuleCollider>();collider.height=.28f;collider.radius=.06f;
            });
        }
        static Renderer MetricCylinder(string name,Transform parent,Vector3 position,Vector3 size,Material paint=null,bool open=false)
        {
            var go=WorkshopArt.Shape(name,PrimitiveType.Cylinder,parent,position,size,paint?paint:WorkshopAssets.Get<Material>("Materials/BottleWater"));
            var filter=go.GetComponent<MeshFilter>();var mesh=Object.Instantiate(filter.sharedMesh);
            if(open){var vertices=mesh.vertices;var triangles=mesh.triangles;var kept=new List<int>();for(int i=0;i<triangles.Length;i+=3){var n=Vector3.Cross(vertices[triangles[i+1]]-vertices[triangles[i]],vertices[triangles[i+2]]-vertices[triangles[i]]).normalized;if(Mathf.Abs(n.y)<.5f)kept.AddRange(new[]{triangles[i],triangles[i+1],triangles[i+2]});}mesh.triangles=kept.ToArray();}
            mesh.vertices=mesh.vertices.Select(v=>Vector3.Scale(v,size)).ToArray();mesh.normals=mesh.normals.Select(n=>new Vector3(n.x/size.x,n.y/size.y,n.z/size.z).normalized).ToArray();mesh.RecalculateBounds();mesh.name=name+" metre mesh";
            string path=R+"Art/Models/Lakeside/"+name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);}else{saved=mesh;AssetDatabase.CreateAsset(saved,path);}filter.sharedMesh=saved;go.transform.localScale=Vector3.one;var renderer=go.GetComponent<Renderer>();renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return renderer;
        }
        static void Lighting()
        {
            var renderer=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var feature=renderer.rendererFeatures.OfType<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if(!feature){feature=ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>();feature.name="Workshop contact shadows";AssetDatabase.AddObjectToAsset(feature,renderer);renderer.rendererFeatures.Add(feature);}
            var so=new SerializedObject(feature);var settings=so.FindProperty("m_Settings");settings.FindPropertyRelative("Source").enumValueIndex=0;settings.FindPropertyRelative("AfterOpaque").boolValue=true;
            settings.FindPropertyRelative("Downsample").boolValue=false;settings.FindPropertyRelative("Intensity").floatValue=.55f;settings.FindPropertyRelative("Radius").floatValue=.08f;settings.FindPropertyRelative("Samples").enumValueIndex=1;settings.FindPropertyRelative("BlurQuality").enumValueIndex=0;settings.FindPropertyRelative("Falloff").floatValue=40;
            so.ApplyModifiedPropertiesWithoutUndo();feature.SetActive(true);EditorUtility.SetDirty(feature);renderer.SetDirty();EditorUtility.SetDirty(renderer);
        }
        static void Pads()
        {
            foreach(var prefab in new[]{assets.buttonPrefab,assets.launchButtonPrefab})Edit(prefab,root=>
            {
                var b=root.GetComponent<WorkshopButton>();bool launch=prefab==assets.launchButtonPrefab;
                while(root.transform.childCount>0)Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                float width=launch?.46f:.32f;
                Box("Cast housing",root.transform,new Vector3(0,-.008f,0),new Vector3(width+.035f,.042f,.24f),finishes["Ink"]);
                Box("Rubber collar",root.transform,new Vector3(0,.012f,0),new Vector3(width+.012f,.022f,.217f),finishes["Brass"]);
                var cap=Box("Spring-loaded enamel cap",root.transform,new Vector3(0,.042f,0),new Vector3(width,.042f,.205f),finishes[launch?"Red":"Blue"]);var mesh=Object.Instantiate(cap.GetComponent<MeshFilter>().sharedMesh);mesh.vertices=mesh.vertices.Select(v=>Vector3.Scale(v,cap.transform.localScale)).ToArray();mesh.normals=mesh.normals.Select(n=>new Vector3(n.x/cap.transform.localScale.x,n.y/cap.transform.localScale.y,n.z/cap.transform.localScale.z).normalized).ToArray();mesh.RecalculateBounds();
                mesh.name=launch?"LaunchPad":"UtilityPad";string mp=R+"Art/Models/Lakeside/"+mesh.name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(mp);if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);}else{saved=mesh;AssetDatabase.CreateAsset(saved,mp);}cap.GetComponent<MeshFilter>().sharedMesh=saved;cap.transform.localScale=Vector3.one;b.cap=cap.transform;
                Icons(cap.transform,launch,width);
                b.label=Text(cap.transform,launch?"试 射":"工具",new Vector3(0,.023f,-.004f),new Vector2(width-.055f,.13f),launch?1.10f:.88f,finishes["Ivory"].color,Quaternion.Euler(90,0,0));b.label.enableAutoSizing=true;b.label.fontSizeMin=.28f;b.label.fontSizeMax=launch?1.10f:.88f;b.label.textWrappingMode=TextWrappingModes.NoWrap;
                b.edge=WorkshopArt.Shape("Ready indicator",PrimitiveType.Sphere,root.transform,new Vector3(width*.43f,.022f,.102f),new Vector3(.017f,.008f,.017f),finishes["Ivory"]).GetComponent<Renderer>();
                var trigger=root.GetComponent<BoxCollider>();trigger.center=new Vector3(0,.05f,0);trigger.size=new Vector3(width,.105f,.23f);
                for(int i=-1;i<=1;i+=2)Box("Housing fastener",root.transform,new Vector3(i*(width*.5f+.010f),.015f,-.093f),new Vector3(.010f,.004f,.010f),finishes["Brass"]);
            });
        }
        static void Terminal(GameObject root)
        {
            root.transform.position=new Vector3(1.08f,1.608f,.75f);root.transform.rotation=Quaternion.Euler(0,13,0);root.transform.localScale=Vector3.one*1.10f;
            var terminal=root.GetComponent<WorkshopCRT>();foreach(var key in new[]{terminal.powerKey,terminal.manualKey}){key.transform.localScale=Vector3.one*.36f;key.cap.GetComponent<Renderer>().sharedMaterial=finishes["Ink"];}
            foreach(string name in new[]{"Pedestal neck","Pedestal foot","Anti-slip foot","Carry grip","Handle riser"})
                foreach(var t in root.transform.Cast<Transform>().Where(t=>t.name==name).ToArray())Object.DestroyImmediate(t.gameObject);
            Box("Pedestal neck",root.transform,new Vector3(0,-.432f,.18f),new Vector3(.35f,.13f,.27f),finishes["Cabinet"]);
            Box("Pedestal foot",root.transform,new Vector3(0,-.518f,.12f),new Vector3(.69f,.045f,.46f),finishes["Cabinet"]);
            for(int side=-1;side<=1;side+=2)Box("Anti-slip foot",root.transform,new Vector3(side*.24f,-.547f,.12f),new Vector3(.075f,.014f,.35f),finishes["Ink"]);
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="ABS cabinet"||r.name=="Lower controls rail"))r.sharedMaterial=finishes["Cabinet"];
            var oldBezel=root.transform.Find("Ivory face bezel");if(oldBezel)Object.DestroyImmediate(oldBezel.gameObject);
            var cabinet=root.transform.Find("ABS cabinet").GetComponent<MeshFilter>();var bezelMesh=Object.Instantiate(cabinet.sharedMesh);var resize=new Vector3(1.02f/.94f,.83f/.75f,.040f/.36f);bezelMesh.vertices=bezelMesh.vertices.Select(v=>Vector3.Scale(v,resize)).ToArray();bezelMesh.normals=bezelMesh.normals.Select(n=>new Vector3(n.x/resize.x,n.y/resize.y,n.z/resize.z).normalized).ToArray();bezelMesh.RecalculateBounds();bezelMesh.name="Ivory CRT front bezel";
            string bezelPath=R+"Art/Models/Lakeside/CRTBezel.asset";var savedBezel=AssetDatabase.LoadAssetAtPath<Mesh>(bezelPath);if(savedBezel){EditorUtility.CopySerialized(bezelMesh,savedBezel);Object.DestroyImmediate(bezelMesh);}else{savedBezel=bezelMesh;AssetDatabase.CreateAsset(savedBezel,bezelPath);}
            var bezel=new GameObject("Ivory face bezel");bezel.transform.SetParent(root.transform,false);bezel.transform.localPosition=new Vector3(0,.017f,-.041f);bezel.AddComponent<MeshFilter>().sharedMesh=savedBezel;bezel.AddComponent<MeshRenderer>().sharedMaterial=finishes["Cabinet"];
            var cable=root.transform.Find("Braided power cable").GetComponent<LineRenderer>();cable.SetPositions(new[]{new Vector3(.34f,-.26f,.36f),new Vector3(.39f,-.41f,.42f),new Vector3(.31f,-.52f,.43f),new Vector3(.32f,-.54f,.40f),new Vector3(.6f,-.54f,.38f),new Vector3(.8f,-.54f,.4f)});
            Box("Mission note",root.transform,new Vector3(.49f,.07f,-.034f),new Vector3(.17f,.23f,.008f),finishes["OakLight"]);
            Text(root.transform,"实验\n探索\n更高!",new Vector3(.49f,.07f,-.042f),new Vector2(.16f,.21f),.45f,finishes["Ink"].color,Quaternion.identity);
        }
        static void Icons(Transform cap,bool launch,float width)
        {
            // White enamel inlays are real geometry, mounted on the moving button cap.
            var icon=new GameObject(launch?"Glyph Launch":"Glyph Undo").transform;icon.SetParent(cap,false);icon.localPosition=new Vector3(launch?-.135f:-.076f,.026f,0);
            if(launch)
            {
                // A rounded body with a genuine open porthole, separate fins and an exhaust flame.
                var points=new List<Vector3>();var triangles=new List<int>();const int segments=48;
                for(int i=0;i<segments;i++){float a=i*Mathf.PI*2/segments;points.Add(new Vector3(Mathf.Sin(a)*.019f,0,.012f+Mathf.Cos(a)*.046f));}
                for(int i=0;i<segments;i++){float a=i*Mathf.PI*2/segments;points.Add(new Vector3(Mathf.Sin(a)*.0065f,0,.023f+Mathf.Cos(a)*.0065f));}
                for(int i=0;i<segments;i++){int n=(i+1)%segments;triangles.AddRange(new[]{i,n,n+segments,i,n+segments,i+segments});}
                foreach(int side in new[]{-1,1}){int k=points.Count;points.AddRange(new[]{new Vector3(side*.013f,0,.006f),new Vector3(side*.034f,0,-.028f),new Vector3(side*.013f,0,-.022f)});triangles.AddRange(side<0?new[]{k,k+2,k+1}:new[]{k,k+1,k+2});}
                int flame=points.Count;points.AddRange(new[]{new Vector3(-.006f,0,-.037f),new Vector3(0,0,-.053f),new Vector3(.006f,0,-.037f)});triangles.AddRange(new[]{flame,flame+2,flame+1});
                var mesh=new Mesh{name="Rocket enamel stencil"};mesh.SetVertices(points);mesh.triangles=triangles.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                string path=R+"Art/Models/Lakeside/RocketStencil.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){saved.Clear();saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;saved.RecalculateNormals();saved.RecalculateBounds();EditorUtility.SetDirty(saved);Object.DestroyImmediate(mesh);}else{saved=mesh;AssetDatabase.CreateAsset(saved,path);}icon.gameObject.AddComponent<MeshFilter>().sharedMesh=saved;icon.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finishes["Ivory"];
            }
            else
            {
                for(int variant=0;variant<2;variant++)
                {
                    var arrow=new GameObject(variant==0?"Undo arrow":"Reset arrow").transform;arrow.SetParent(icon,false);var points=new List<Vector3>();for(int i=0;i<27;i++){float a=Mathf.Lerp(40,variant==0?260:340,i/26f)*Mathf.Deg2Rad;points.Add(new Vector3(Mathf.Cos(a)*.028f,0,Mathf.Sin(a)*.028f));}
                    var line=WorkshopArt.Line("Enamel arrow",arrow,points.ToArray(),finishes["Ivory"].color,.0045f);line.useWorldSpace=false;line.sharedMaterial=finishes["Ivory"];
                    var end=points[0];var tip=WorkshopArt.Line("Arrow head",arrow,new[]{end+new Vector3(-.018f,0,.004f),end,end+new Vector3(.004f,0,.018f)},finishes["Ivory"].color,.0045f);tip.useWorldSpace=false;tip.sharedMaterial=finishes["Ivory"];arrow.gameObject.SetActive(variant==0);
                }
            }
            icon.gameObject.SetActive(false);
        }
        static void Environment(GameObject root)
        {
            foreach(var t in root.transform.Cast<Transform>().Where(t=>t.name=="Lakeside scenery"||t.name=="Workshop concrete"||t.name.Contains("tree_oak")||t.name.Contains("tree_pine")).ToArray())Object.DestroyImmediate(t.gameObject);
            var garden=root.transform.Cast<Transform>().FirstOrDefault(t=>t.name=="Garden lawn");
            if(garden){garden.localScale=new Vector3(150,.2f,150);garden.GetComponent<Renderer>().sharedMaterial=finishes["Lawn"];}
            var scenery=new GameObject("Lakeside scenery").transform;scenery.SetParent(root.transform,false);
            Model("OpenClubhouse",scenery);WorkshopWorldEnvironment.OpenWorkshop(scenery);
            var ambience=new GameObject("Lakeside ambience");ambience.transform.SetParent(scenery,false);ambience.transform.localPosition=new Vector3(0,1.5f,9);
            ambience.AddComponent<WorkshopAmbience>().clip=AssetDatabase.LoadAssetAtPath<AudioClip>(R+"Audio/lakeside-ambience.wav");
            Box("Workshop floor physics",scenery,new Vector3(0,-.03f,-.5f),new Vector3(4.9f,.06f,3.16f),finishes["OakDark"],true).GetComponent<Renderer>().enabled=false;
            var shrub=root.transform.Cast<Transform>().FirstOrDefault(t=>t.name.Contains("nature/plant_bush"));
            if(shrub)foreach(float side in new[]{-1f,1f})
            {
                Box("Wood herb planter",scenery,new Vector3(side*2.15f,.81f,-.68f),new Vector3(.28f,.20f,.29f),finishes["OakDark"]);
                var plant=Object.Instantiate(shrub.gameObject,scenery,false);plant.name="Potted workshop greenery";plant.transform.localPosition=new Vector3(side*2.15f,.915f,-.68f);plant.transform.localScale=shrub.localScale*.70f;
            }
            var plants=root.transform.Cast<Transform>().Where(t=>t.name.Contains("nature/plant")||t.name.Contains("nature/grass")).ToArray();
            if(plants.Length>0)for(int i=0;i<72;i++)
            {
                float side=i%2==0?-1:1;float z=1.9f+(i/2%18)*.49f;float x=side*(1.08f+(i/36)*1.2f+(i%5)*.16f);
                var plant=Object.Instantiate(plants[i%plants.Length].gameObject,scenery,false);plant.name="Garden border planting "+i;plant.transform.localPosition=new Vector3(x,.025f,z);plant.transform.localScale=plants[i%plants.Length].localScale*(.75f+(i%4)*.13f);plant.transform.localRotation=Quaternion.Euler(0,i*137.5f,0);
            }
            Model("AlpineRidge",scenery).transform.localScale=new Vector3(1,.90f,1.10f);
            var lake=WorkshopArt.Shape("Lake with wind ripples",PrimitiveType.Cylinder,scenery,new Vector3(0,.023f,23),new Vector3(52,.009f,25),finishes["Blue"]);
            var water=AssetDatabase.LoadAssetAtPath<Material>(R+"Art/Materials/Lakeside/Lake.mat");if(!water){water=new Material(Shader.Find("JunkyardRocketClub/Lakeside Water"));AssetDatabase.CreateAsset(water,R+"Art/Materials/Lakeside/Lake.mat");}lake.GetComponent<Renderer>().sharedMaterial=water;WorkshopStylizedWaterAuthoring.ConfigureSurface(lake);
            for(int i=0;i<48;i++)
            {
                float x,z,scale;
                if(i<20){x=(i%2==0?-1:1)*(5.5f+i%5*2.3f);z=3+i/2*2.25f;scale=.85f+i%4*.22f;}
                else {x=-39+(i-20)*2.85f;z=36+(i%3)*2.6f;scale=1.45f+i%5*.24f;}
                var tree=Model("LayeredPine",scenery);tree.transform.localPosition=new Vector3(x,0,z);tree.transform.localScale=Vector3.one*scale;tree.transform.localRotation=Quaternion.Euler(0,i*137.5f,0);
            }
            MoveTreesToShore(root);
            // Hand-carved club sign sits to the side, leaving the flight corridor open.
            Box("Club timber sign",scenery,new Vector3(-1.68f,2.34f,.73f),new Vector3(1.82f,.35f,.06f),finishes["OakLight"]);
            Text(scenery,"旧物火箭俱乐部",new Vector3(-1.42f,2.38f,.692f),new Vector2(1.23f,.19f),1.12f,finishes["Ink"].color,Quaternion.identity);
            Text(scenery,"动手 · 探索 · 飞得更高",new Vector3(-1.68f,2.25f,.689f),new Vector2(1.60f,.07f),.43f,finishes["Ink"].color,Quaternion.identity);
            var insignia=new GameObject("Carved rocket insignia");insignia.transform.SetParent(scenery,false);insignia.transform.localPosition=new Vector3(-1.99f,2.34f,.660f);insignia.transform.localRotation=Quaternion.Euler(-90,0,-28);insignia.transform.localScale=Vector3.one*2.45f;insignia.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(R+"Art/Models/Lakeside/RocketStencil.asset");insignia.AddComponent<MeshRenderer>().sharedMaterial=finishes["Ink"];
            Box("Little ideas hanging board",scenery,new Vector3(-.48f,2.23f,.84f),new Vector3(.62f,.29f,.045f),finishes["OakLight"]);
            Text(scenery,"小小的创意\n也能飞向大大的天空!",new Vector3(-.48f,2.23f,.814f),new Vector2(.57f,.24f),.42f,finishes["Ink"].color,Quaternion.identity);
            Box("Small rockets big dreams sign",scenery,new Vector3(2.65f,2.06f,1.30f),new Vector3(.83f,.31f,.065f),finishes["Oak"]);
            Text(scenery,"Small Rockets\nBig Dreams",new Vector3(2.65f,2.06f,1.263f),new Vector2(.78f,.27f),.48f,finishes["Ink"].color,Quaternion.identity);
            for(int side=-1;side<=1;side+=2)
            {
                var rope=WorkshopArt.Line("Sign suspension",scenery,new[]{new Vector3(-1.68f+side*.65f,2.51f,.74f),new Vector3(-1.68f+side*.65f,2.96f,.74f)},finishes["Ink"].color,.008f);rope.sharedMaterial=finishes["Ink"];
            }
            // Two small static lanterns provide warm fill; no flashing lights or camera motion.
            foreach(float x in new[]{-2.18f,2.18f})
            {
                Box("Lantern bracket",scenery,new Vector3(x,2.20f,.55f),new Vector3(.10f,.035f,.19f),finishes["Ink"]);
                var light=new GameObject("Warm workshop lamp").AddComponent<Light>();light.transform.SetParent(scenery,false);light.transform.localPosition=new Vector3(x,2.1f,.45f);light.type=LightType.Point;light.range=3.8f;light.intensity=.45f;light.color=new Color(1,.73f,.43f);light.shadows=LightShadows.None;
                WorkshopArt.Shape("Lantern glass",PrimitiveType.Cylinder,scenery,new Vector3(x,2.17f,.49f),new Vector3(.095f,.065f,.095f),finishes["Ivory"]);
            }
        }
        static void Bench(GameObject root)
        {
            foreach(var t in root.transform.Cast<Transform>().Where(t=>t.name.StartsWith("Bench supply ")||t.name=="Workshop drawing paper"||t.name.StartsWith("Printed rocket")||t.name.StartsWith("Printed blueprint")||t.name=="我的设计"||t.name.StartsWith("GOOD\nIDEAS")||t.name=="Bench stories"||t.name=="Design checklist"||t.name=="Pump bridge"||t.name=="BenchStories"||t.name=="BottleFixture"||t.name=="Build cradle"||t.name=="Mat grid").ToArray())Object.DestroyImmediate(t.gameObject);
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial&&r.sharedMaterial.HasProperty("_Grain")&&r.sharedMaterial.GetFloat("_Grain")>.5f))r.sharedMaterial=finishes["OakLight"];
            var table=root.transform.Cast<Transform>().First(t=>t.name=="Kenney furniture/table");foreach(var r in table.GetComponentsInChildren<MeshRenderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>m.name.Contains("Wood")||m.name.Contains("wood")?finishes["Oak"]:m).ToArray();
            var fascia=root.transform.Find("Bench fascia");if(fascia)fascia.GetComponent<Renderer>().sharedMaterial=finishes["OakDark"];foreach(var label in root.GetComponentsInChildren<TMP_Text>().Where(t=>t.name.StartsWith("Label 旧物")))label.gameObject.SetActive(false);
            var mat=root.transform.Find("Assembly mat");mat.localPosition=new Vector3(0,.963f,.12f);mat.localScale=new Vector3(1.03f,.018f,.66f);mat.GetComponent<Renderer>().sharedMaterial=finishes["Cutting mat"];
            var grid=Mat("Mat ink",new Color(.32f,.53f,.46f));
            for(int i=0;i<21;i++)
            {
                float x=-.50f+i*.05f;var line=WorkshopArt.Line("Mat grid",root.transform,new[]{new Vector3(x,.975f,-.20f),new Vector3(x,.975f,.44f)},grid.color,i%5==0?.0018f:.0007f);line.sharedMaterial=grid;
            }
            for(int i=0;i<14;i++){float z=-.20f+i*.05f;var line=WorkshopArt.Line("Mat grid",root.transform,new[]{new Vector3(-.50f,.975f,z),new Vector3(.50f,.975f,z)},grid.color,i%5==0?.0018f:.0007f);line.sharedMaterial=grid;}
            var stories=Model("BenchStories",root.transform);stories.name="BenchStories";
            // Clipboard lives on the left front, clear of the reusable part tray.
            foreach(var t in stories.GetComponentsInChildren<Transform>().Where(t=>t.name.IndexOf("clipboard",StringComparison.OrdinalIgnoreCase)>=0||t.name.IndexOf("worksheet",StringComparison.OrdinalIgnoreCase)>=0||t.name.IndexOf("binder",StringComparison.OrdinalIgnoreCase)>=0))t.position+=new Vector3(0,0,-.165f);
            Model("BottleFixture",root.transform);Box("Pump bridge",root.transform,new Vector3(1.50f,.95f,.28f),new Vector3(.42f,.06f,.70f),finishes["OakLight"]);
            var tray=root.transform.Find("Parts tray");if(tray){tray.localScale=new Vector3(.66f,.03f,.48f);tray.localPosition=new Vector3(-.85f,.97f,.24f);tray.GetComponent<Renderer>().sharedMaterial=finishes["OakDark"];}
            Box("Workshop drawing paper",root.transform,new Vector3(.80f,.988f,-.18f),new Vector3(.31f,.006f,.35f),finishes["Ivory"]);
            var diagram=new[]{new Vector3(.80f,.994f,-.065f),new Vector3(.763f,.994f,-.13f),new Vector3(.763f,.994f,-.29f),new Vector3(.837f,.994f,-.29f),new Vector3(.837f,.994f,-.13f),new Vector3(.80f,.994f,-.065f)};
            var outline=WorkshopArt.Line("Printed rocket blueprint",root.transform,diagram,finishes["Ink"].color,.0015f);outline.sharedMaterial=finishes["Ink"];outline.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int i=0;i<4;i++){float z=-.13f-i*.04f;var line=WorkshopArt.Line("Printed blueprint dimensions",root.transform,new[]{new Vector3(.73f,.994f,z),new Vector3(.87f,.994f,z)},finishes["Ink"].color,.0007f);line.sharedMaterial=finishes["Ink"];}
            Text(root.transform,"我的设计",new Vector3(.80f,.997f,-.025f),new Vector2(.28f,.06f),.22f,finishes["Ink"].color,Quaternion.Euler(90,0,0));
            Text(root.transform,"GOOD\nIDEAS\nFLY HIGHER",new Vector3(1.04f,1.050f,-.185f),new Vector2(.088f,.10f),.18f,finishes["Ink"].color,Quaternion.identity);
            foreach(var prefix in new[]{"01","03","04"})
            {
                var def=assets.parts.First(p=>p.id.StartsWith(prefix));var sample=Object.Instantiate(def.visualPrefab,root.transform,false);sample.name="Bench supply "+def.id;sample.AddComponent<WorkshopStockSample>().definition=def;
                sample.transform.localPosition=prefix=="01"?new Vector3(-1.14f,1.06f,-.08f):prefix=="03"?new Vector3(-.64f,1.015f,-.23f):new Vector3(-.68f,1.02f,.15f);
                if(prefix=="01")sample.transform.localRotation=Quaternion.Euler(0,0,90);var bounds=WorkshopArt.VisualBounds(sample);sample.transform.position+=Vector3.up*(.997f-bounds.min.y);
            }
            TerminalSupport(root);
            var clipboard=new GameObject("Design checklist");clipboard.transform.SetParent(root.transform,false);clipboard.transform.localPosition=new Vector3(-1.05f,1.016f,-.285f);clipboard.transform.localRotation=Quaternion.Euler(90,0,0);
            var text=Text(clipboard.transform,"",Vector3.zero,new Vector2(.29f,.35f),.28f,finishes["Ink"].color,Quaternion.identity);text.alignment=TextAlignmentOptions.TopLeft;text.textWrappingMode=TextWrappingModes.Normal;clipboard.AddComponent<WorkshopChecklist>().label=text;
        }
        static void Shelf(GameObject root)
        {
            foreach(var t in root.transform.Cast<Transform>().Where(t=>t.name!="Display deck"&&t.GetComponent<TMP_Text>()==null).ToArray())Object.DestroyImmediate(t.gameObject);
            foreach(var t in root.GetComponentsInChildren<TMP_Text>())t.transform.localPosition=new Vector3(0,1.88f,-.14f);
            var header=root.GetComponentInChildren<TMP_Text>();header.fontSize=.40f;header.rectTransform.sizeDelta=new Vector2(1.73f,.08f);header.color=finishes["Ink"].color;
            Model("TimberSupplyRack",root.transform);
            var collision=root.GetComponent<BoxCollider>();collision.center=new Vector3(0,1.33f,.10f);collision.size=new Vector3(1.85f,.06f,.46f);
            root.transform.Find("Display deck").localPosition=new Vector3(0,1.345f,.03f);
            // Honest inventory silhouettes on the lower rack: these are labelled category samples.
            int i=0;foreach(var id in new[]{"04","22","06","03"})
            {
                var def=assets.parts.First(p=>p.id.StartsWith(id));for(int j=0;j<2;j++)
                {var sample=Object.Instantiate(def.visualPrefab,root.transform,false);sample.name="Rack stock "+def.id+" "+j;sample.AddComponent<WorkshopStockSample>().definition=def;sample.transform.localPosition=new Vector3(-.74f+i*.21f,.81f,.03f);var b=WorkshopArt.VisualBounds(sample);sample.transform.position+=Vector3.up*(root.transform.TransformPoint(new Vector3(0,.79f,0)).y-b.min.y);i++;}
            }
            for(int j=0;j<3;j++)Box("Upper shelf storage box",root.transform,new Vector3(-.50f+j*.45f,2.00f,.09f),new Vector3(.35f,.21f,.28f),finishes[j%2==0?"OakLight":"Ivory"]);
            Box("Category ledge",root.transform,new Vector3(0,.63f,-.28f),new Vector3(1.88f,.055f,.23f),finishes["OakLight"]);
            Box("Supply header",root.transform,new Vector3(0,1.88f,-.10f),new Vector3(1.85f,.12f,.034f),finishes["OakLight"]);
            root.transform.position=new Vector3(-1.34f,0,.65f);root.transform.rotation=Quaternion.Euler(0,-17,0);
        }
    }
}
