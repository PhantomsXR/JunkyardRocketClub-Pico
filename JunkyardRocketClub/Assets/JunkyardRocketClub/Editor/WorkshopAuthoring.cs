#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        public static string Status="Idle";
        static WorkshopAssets assets;
        static Queue<Action> steps;
        static readonly Dictionary<Material,Material> persisted=new Dictionary<Material,Material>();
        static int materialIndex;
        static T Save<T>(T value,string path) where T:UnityEngine.Object
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));AssetDatabase.Refresh();
            var previous=AssetDatabase.LoadAssetAtPath<T>(path);
            if(previous){EditorUtility.CopySerialized(value,previous);UnityEngine.Object.DestroyImmediate(value);EditorUtility.SetDirty(previous);return previous;}
            AssetDatabase.CreateAsset(value,path);return value;
        }
        [MenuItem("Junkyard Rocket Club/Author prefabs and migrate resources")]
        public static void Begin()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring.");
            Status="Preparing";steps=new Queue<Action>();
            steps.Enqueue(Migrate);steps.Enqueue(BuildStatic);steps.Enqueue(BuildSharedPrefabs);
            steps.Enqueue(BuildUI);
            foreach(var id in Enumerable.Range(0,30)){int n=id;steps.Enqueue(()=>BuildPart(n));}
            steps.Enqueue(Finish);EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            if(steps.Count==0){EditorApplication.update-=Tick;return;}
            try{steps.Dequeue()();}catch(Exception e){Status="Failed: "+e;steps.Clear();EditorApplication.update-=Tick;Debug.LogException(e);}
        }
        static void Migrate()
        {
            Status="Migrating GUID-preserving asset paths";
            assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");
            if(!assets)assets=Save(ScriptableObject.CreateInstance<WorkshopAssets>(),Root+"Data/WorkshopAssets.asset");
            string old=Root+"Resources/";
            if(AssetDatabase.IsValidFolder(old.TrimEnd('/')))
            {
                assets.references=(assets.references??Array.Empty<WorkshopAssets.Entry>()).Concat(AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith(old)&&!AssetDatabase.IsValidFolder(p))
                    .Select(p=>new WorkshopAssets.Entry{key=p.Substring(old.Length, p.Length-old.Length-Path.GetExtension(p).Length),asset=AssetDatabase.LoadMainAssetAtPath(p)})
                    .Where(e=>e.asset)).GroupBy(e=>e.key+"|"+e.asset.GetType().FullName).Select(g=>g.Last()).ToArray();
                var moves=new[]{("Art","Art/Textures"),("Audio","Audio"),("Fonts","Art/Fonts"),("Materials","Art/Materials"),("Models","Art/Models"),("Parts","Data/Parts"),("ThirdParty","ThirdParty")};
                foreach(var move in moves)
                {
                    string destination=Root+move.Item2;
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));AssetDatabase.Refresh();
                    if(AssetDatabase.IsValidFolder(old+move.Item1))
                    {
                        string error=AssetDatabase.MoveAsset(old+move.Item1,destination);
                        if(!string.IsNullOrEmpty(error))throw new IOException(error);
                    }
                }
                if(!AssetDatabase.GetAllAssetPaths().Any(p=>p.StartsWith(old)&&!AssetDatabase.IsValidFolder(p)))AssetDatabase.DeleteAsset(old.TrimEnd('/'));
            }
            assets.parts=AssetDatabase.FindAssets("t:RocketPartDefinition",new[]{Root+"Data/Parts"}).Select(g=>AssetDatabase.LoadAssetAtPath<RocketPartDefinition>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(d=>d.id).ToArray();
            WorkshopAssets.Active=assets;EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
        }
        static void PersistMaterials(GameObject go)
        {
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if(r is PanelRenderer)continue;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    var m=mats[i];if(!m||AssetDatabase.Contains(m))continue;
                    if(!persisted.TryGetValue(m,out var result))
                    {
                        result=Save(new Material(m),Root+"Art/Materials/Authored/Finish-"+(materialIndex++).ToString("D3")+".mat");
                        persisted.Add(m,result);
                    }
                    mats[i]=result;
                }
                r.sharedMaterials=mats;
            }
        }
        static GameObject Prefab(GameObject go,string name)
        {
            PersistMaterials(go);string path=Root+"Prefabs/"+name+".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(path));AssetDatabase.Refresh();
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,path);UnityEngine.Object.DestroyImmediate(go);return prefab;
        }
        static void BuildStatic()
        {
            Status="Baking editable environment and workbench";
            persisted.Clear();materialIndex=0;
            var temp=new GameObject("Authoring context").AddComponent<WorkshopBoot>();temp.assets=assets;
            assets.environmentPrefab=Prefab(temp.BuildStatic(false),"Environment/Garden");
            assets.benchPrefab=Prefab(temp.BuildStatic(true),"Environment/Workbench");
            UnityEngine.Object.DestroyImmediate(temp.gameObject);
        }
        static void BuildSharedPrefabs()
        {
            Status="Authoring Rigidbody, collider and button prefabs";
            var part=new GameObject("Grabbable rocket part");part.AddComponent<WorkshopPart>();
            var box=part.AddComponent<BoxCollider>();box.size=new Vector3(.15f,.36f,.15f);
            var body=part.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.mass=.02f;
            body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.maxAngularVelocity=20;body.linearDamping=.08f;body.angularDamping=.15f;
            var grab=part.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.movementType=UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.VelocityTracking;grab.colliders.Add(box);
            var friction=Save(new PhysicsMaterial("Workshop parts"){staticFriction=.65f,dynamicFriction=.48f,bounciness=.08f},Root+"Data/WorkshopPart.physicMaterial");
            box.sharedMaterial=friction;assets.partPrefab=Prefab(part,"Gameplay/GrabbablePart");
            var button=new GameObject("Club action button");var component=button.AddComponent<WorkshopButton>();
            WorkshopArt.Shape("Button base",PrimitiveType.Cube,button.transform,Vector3.down*.02f,new Vector3(.44f,.055f,.225f),WorkshopArt.InkMat);
            component.cap=WorkshopArt.Shape("Button cap",PrimitiveType.Cube,button.transform,Vector3.zero,new Vector3(.42f,.045f,.205f),WorkshopArt.OrangeMat).transform;
            var trigger=button.AddComponent<BoxCollider>();trigger.size=new Vector3(.44f,.10f,.225f);trigger.isTrigger=true;
            component.edge=WorkshopArt.Shape("Hover rim",PrimitiveType.Cube,button.transform,new Vector3(0,-.011f,0),new Vector3(.435f,.015f,.22f),WorkshopArt.UI(new Color(1,.82f,.40f))).GetComponent<Renderer>();component.edge.enabled=false;
            var label=new GameObject("Action label").AddComponent<TextMeshPro>();label.transform.SetParent(button.transform,false);label.transform.localPosition=new Vector3(0,.033f,-.015f);label.transform.localRotation=Quaternion.Euler(65,0,0);
            label.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");label.fontSize=.77f;label.enableAutoSizing=true;label.fontSizeMin=.31f;label.fontSizeMax=.77f;label.textWrappingMode=TextWrappingModes.NoWrap;
            label.alignment=TextAlignmentOptions.Center;label.color=WorkshopArt.Cream;label.rectTransform.sizeDelta=new Vector2(.39f,.14f);label.text="试射";component.label=label;
            assets.buttonPrefab=Prefab(button,"UI/PhysicalActionButton");
        }
        static void BuildUI()
        {
            Status="Authoring native world space UI Toolkit";
            string fontPath=Root+"Art/Fonts/ClubUIChinese.asset";
            assets.uiFont=AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(fontPath);
            if(!assets.uiFont)
            {
                var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/ThirdParty/Noto/NotoSansCJKsc-Regular.otf");
                assets.uiFont=UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(source,64,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048,UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic);
                assets.uiFont.name="Club UI Chinese";AssetDatabase.CreateAsset(assets.uiFont,fontPath);
                AssetDatabase.AddObjectToAsset(assets.uiFont.material,assets.uiFont);
                foreach(var texture in assets.uiFont.atlasTextures)AssetDatabase.AddObjectToAsset(texture,assets.uiFont);
            }
            string characters=string.Join("",Directory.GetFiles(Root+"Runtime","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText));
            assets.uiFont.TryAddCharacters(new string(characters.Where(c=>c>=' ').Distinct().ToArray()),out string missing);
            string ussPath=Root+"UI/WorkshopDashboard.uss";
            string uss=File.ReadAllText(ussPath);
            if(!uss.Contains("-unity-font-definition:")){uss=uss.Replace(".dashboard {", ".dashboard { -unity-font-definition: url('../Art/Fonts/ClubUIChinese.asset');");File.WriteAllText(ussPath,uss);AssetDatabase.ImportAsset(ussPath,ImportAssetOptions.ForceSynchronousImport);}
            EditorUtility.SetDirty(assets.uiFont);EditorUtility.SetDirty(assets.uiFont.material);foreach(var texture in assets.uiFont.atlasTextures)EditorUtility.SetDirty(texture);
            var settings=AssetDatabase.LoadAssetAtPath<PanelSettings>(Root+"UI/ClubWorldPanel.asset");
            if(!settings)settings=Save(ScriptableObject.CreateInstance<PanelSettings>(),Root+"UI/ClubWorldPanel.asset");
            settings.renderMode=PanelRenderMode.WorldSpace;settings.scaleMode=PanelScaleMode.ConstantPixelSize;
            settings.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root+"UI/ClubRuntimeTheme.tss");
            var serialized=new SerializedObject(settings);serialized.FindProperty("m_PixelsPerUnit").floatValue=500;
            serialized.FindProperty("m_ColliderIsTrigger").boolValue=true;serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(settings);
            var dashboard=new GameObject("Club task dashboard");dashboard.transform.position=new Vector3(.90f,2.05f,.34f);
            WorkshopArt.Shape("Panel case",PrimitiveType.Cube,dashboard.transform,new Vector3(0,0,.045f),new Vector3(1.33f,.98f,.065f),WorkshopArt.Wood(new Color(.38f,.25f,.15f)));
            WorkshopArt.Shape("Ivory rim",PrimitiveType.Cube,dashboard.transform,new Vector3(0,0,.032f),new Vector3(1.28f,.94f,.025f),WorkshopArt.CreamMat);
            var doc=dashboard.AddComponent<UIDocument>();doc.panelSettings=settings;doc.visualTreeAsset=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root+"UI/WorkshopDashboard.uxml");
            doc.worldSpaceSizeMode=WorldSpaceSizeMode.Fixed;doc.worldSpaceSize=new Vector2(620,450);doc.pivot=Pivot.Center;
            dashboard.AddComponent<WorkshopDashboard>();
            for(int i=0;i<2;i++)WorkshopArt.Shape("Panel bracket",PrimitiveType.Cylinder,dashboard.transform,new Vector3(-.45f+i*.9f,-.75f,.06f),new Vector3(.028f,.31f,.028f),WorkshopArt.InkMat);
            assets.dashboardPrefab=Prefab(dashboard,"UI/WorkshopDashboard");
        }
        static void BuildPart(int index)
        {
            if(index>=assets.parts.Length)return;
            var def=assets.parts[index];Status="Authoring visual prefab: "+def.id;
            def.visualPrefab=null;
            var host=new GameObject("Visual authoring");var visual=WorkshopArt.PartVisual(def,host.transform);visual.transform.SetParent(null);
            def.visualPrefab=Prefab(visual,"Parts/"+def.id);UnityEngine.Object.DestroyImmediate(host);EditorUtility.SetDirty(def);
        }
        static void Finish()
        {
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();boot.assets=assets;
            if(boot.environmentInstance)UnityEngine.Object.DestroyImmediate(boot.environmentInstance);
            if(boot.benchInstance)UnityEngine.Object.DestroyImmediate(boot.benchInstance);
            boot.environmentInstance=(GameObject)PrefabUtility.InstantiatePrefab(assets.environmentPrefab);
            boot.benchInstance=(GameObject)PrefabUtility.InstantiatePrefab(assets.benchPrefab);
            EditorUtility.SetDirty(boot);EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);
            Status="Complete: "+assets.parts.Length+" visual prefabs, scene-linked catalog, native UI";
            Debug.Log(Status);
        }
    }
}
#endif
