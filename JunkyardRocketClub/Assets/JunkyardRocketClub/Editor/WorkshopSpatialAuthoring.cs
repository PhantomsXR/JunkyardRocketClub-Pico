#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    // Local authoring for new spatial assets; never migrates/rebuilds the existing scene.
    public static class WorkshopSpatialAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        static WorkshopAssets assets;
        static Material Finish(string name,Color color)
        {
            var path=Root+"Art/Materials/Authored/"+name+".mat";var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing)return existing;
            var mat=new Material(Shader.Find("JunkyardRocketClub/Soft Cartoon"));mat.color=color;AssetDatabase.CreateAsset(mat,path);return mat;
        }
        static TMP_Text Text(Transform parent,string value,Vector3 position,Vector2 size,float font,Color color)
        {
            var go=new GameObject(value);go.transform.SetParent(parent,false);go.transform.localPosition=position;
            var text=go.AddComponent<TextMeshPro>();text.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");text.text=value;text.fontSize=font;text.color=color;text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=size;return text;
        }
        static GameObject Save(GameObject root,string name)
        {
            string path=Root+"Prefabs/"+name+".prefab";Directory.CreateDirectory(Path.GetDirectoryName(path));AssetDatabase.Refresh();
            PersistMaterials(root);var result=PrefabUtility.SaveAsPrefabAsset(root,path);Object.DestroyImmediate(root);return result;
        }
        static void PersistMaterials(GameObject root)
        {
            int index=0;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if(renderer is PanelRenderer)continue;
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var material=materials[i];if(!material||AssetDatabase.Contains(material))continue;
                    var path=Root+"Art/Materials/Authored/SpatialShelf-"+(index++)+".mat";
                    var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(saved){EditorUtility.CopySerialized(material,saved);EditorUtility.SetDirty(saved);}else{saved=new Material(material);AssetDatabase.CreateAsset(saved,path);}
                    materials[i]=saved;
                }
                renderer.sharedMaterials=materials;
            }
        }
        public static string RepairShelfMaterials()
        {
            assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");WorkshopAssets.Active=assets;
            string path=AssetDatabase.GetAssetPath(assets.shelfPrefab);var root=PrefabUtility.LoadPrefabContents(path);
            foreach(var old in root.transform.Cast<Transform>().Where(t=>t.name=="Kenney furniture/table").ToArray())Object.DestroyImmediate(old.gameObject);
            ShelfTable(root.transform);PersistMaterials(root);
            PrefabUtility.SaveAsPrefabAsset(root,path);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();return "Shelf materials persisted";
        }
        static void ShelfTable(Transform parent)
        {
            // Reuse the already-authored metre-scale model and its persistent material references.
            var source=assets.benchPrefab.transform.Cast<Transform>().First(t=>t.name=="Kenney furniture/table");var table=Object.Instantiate(source.gameObject,parent,false);
            table.name=source.name;table.transform.localPosition=Vector3.zero;table.transform.localRotation=Quaternion.identity;
            table.transform.localScale=Vector3.Scale(source.localScale,new Vector3(1.90f/2.65f,1.06f/.94f,.60f/1.16f));
        }
        static GameObject Card(string name,bool inspection)
        {
            var go=new GameObject(name);var document=go.AddComponent<UIDocument>();document.panelSettings=AssetDatabase.LoadAssetAtPath<PanelSettings>(Root+"UI/ClubWorldPanel.asset");
            document.visualTreeAsset=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root+"UI/PartCard.uxml");document.worldSpaceSize=new Vector2(440,360);document.pivot=Pivot.Center;
            go.AddComponent<WorkshopPartCard>().inspection=inspection;go.transform.localScale=Vector3.one*.5f;
            if(inspection){go.transform.position=new Vector3(.58f,1.39f,.10f);go.transform.rotation=Quaternion.Euler(0,13,0);go.transform.localScale=Vector3.one*.58f;}
            return Save(go,"UI/"+name);
        }
        [MenuItem("Junkyard Rocket Club/Author spatial shelf and liquids")]
        public static string Build()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play first.");
            assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");WorkshopAssets.Active=assets;
            assets.shopCardPrefab=Card("ShopPartCard",false);assets.partInfoPrefab=Card("PartInspector",true);
            var go=new GameObject("Reachable parts shelf");
            ShelfTable(go.transform);
            var collision=go.AddComponent<BoxCollider>();collision.center=new Vector3(0,1.03f,0);collision.size=new Vector3(1.90f,.055f,.60f);
            var deck=new GameObject("Display deck");deck.transform.SetParent(go.transform,false);deck.transform.localPosition=new Vector3(0,1.33f,.08f);
            var ink=Finish("ShelfInk",WorkshopArt.Ink);var cream=Finish("ShelfCream",WorkshopArt.Cream);
            for(int i=0;i<4;i++)WorkshopArt.Shape("Sample plinth",PrimitiveType.Cylinder,go.transform,new Vector3(-.69f+i*.46f,1.33f,.08f),new Vector3(.27f,.018f,.27f),cream);
            for(int i=0;i<4;i++)WorkshopArt.Shape("Display riser "+i,PrimitiveType.Cube,go.transform,new Vector3(-.69f+i*.46f,1.195f,.10f),new Vector3(.22f,.25f,.16f),cream);
            WorkshopArt.Shape("Category rail",PrimitiveType.Cube,go.transform,new Vector3(0,.81f,-.35f),new Vector3(1.90f,.11f,.16f),ink);
            WorkshopArt.Shape("Enamel header",PrimitiveType.Cube,go.transform,new Vector3(0,1.95f,.26f),new Vector3(1.82f,.28f,.035f),ink);
            Text(go.transform,"分类取料架",new Vector3(0,1.95f,.233f),new Vector2(1.75f,.24f),.75f,WorkshopArt.Cream);
            go.transform.position=new Vector3(-2.38f,0,1.35f);go.transform.rotation=Quaternion.Euler(0,-32,0);
            assets.shelfPrefab=Save(go,"Environment/PartsShelf");
            var can=new GameObject("Pourable liquid can");var body=can.AddComponent<Rigidbody>();body.mass=.24f;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            var capsule=can.AddComponent<CapsuleCollider>();capsule.radius=.068f;capsule.height=.24f;
            var grab=can.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.movementType=XRBaseInteractable.MovementType.VelocityTracking;grab.throwOnDetach=true;
            can.AddComponent<WorkshopLiquidContainer>();
            WorkshopArt.Shape("Can colour",PrimitiveType.Cylinder,can.transform,Vector3.zero,new Vector3(.135f,.105f,.135f),Finish("LiquidCan",new Color(.24f,.70f,.69f)));
            WorkshopArt.Shape("Can lid",PrimitiveType.Cylinder,can.transform,new Vector3(0,.113f,0),new Vector3(.14f,.008f,.14f),cream);
            WorkshopArt.Shape("Pour spout",PrimitiveType.Cylinder,can.transform,new Vector3(0,.133f,0),new Vector3(.047f,.012f,.047f),ink);
            Text(can.transform,"液体",new Vector3(0,0,-.070f),new Vector2(.13f,.10f),.49f,WorkshopArt.Cream);
            var prefab=Save(can,"Gameplay/PourableLiquid");
            var ids=new[]{"water","cola","soda"};var titles=new[]{"清水","可乐","汽水"};
            var descriptions=new[]{"轻便顺畅 · 无气泡增益","更重、喷射稍慢 · 气泡 +8 格","较重、喷射稍慢 · 气泡 +5 格"};
            var colors=new[]{new Color(.04f,.55f,.72f),new Color(.22f,.055f,.018f),new Color(.72f,.45f,.05f)};
            assets.liquids=new RocketLiquidDefinition[3];Directory.CreateDirectory(Root+"Data/Liquids");AssetDatabase.Refresh();
            for(int i=0;i<3;i++)
            {
                var path=Root+"Data/Liquids/"+ids[i]+".asset";var def=AssetDatabase.LoadAssetAtPath<RocketLiquidDefinition>(path);
                if(!def){def=ScriptableObject.CreateInstance<RocketLiquidDefinition>();AssetDatabase.CreateAsset(def,path);}
                def.id=ids[i];def.title=titles[i];def.description=descriptions[i];def.color=colors[i];def.density=i==1?1.04f:i==2?1.08f:1;def.flowEfficiency=i==0?1:i==1?.90f:.95f;def.carbonation=i==1?8:i==2?5:0;def.containerPrefab=prefab;EditorUtility.SetDirty(def);assets.liquids[i]=def;
            }
            // Preserve the existing dashboard prefab and only tune its world-space dimensions/pose.
            var pathUI=AssetDatabase.GetAssetPath(assets.dashboardPrefab);var dashboard=PrefabUtility.LoadPrefabContents(pathUI);
            dashboard.GetComponent<UIDocument>().worldSpaceSize=new Vector2(620,480);dashboard.transform.position=new Vector3(.57f,1.97f,.74f);dashboard.transform.localScale=Vector3.one*.67f;
            PrefabUtility.SaveAsPrefabAsset(dashboard,pathUI);PrefabUtility.UnloadPrefabContents(dashboard);
            EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();return "Spatial shelf, cards, three liquid definitions and pourable prefab authored";
        }
    }
}
#endif
