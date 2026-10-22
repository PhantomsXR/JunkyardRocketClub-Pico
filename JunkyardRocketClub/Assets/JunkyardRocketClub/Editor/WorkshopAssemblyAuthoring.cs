using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopAssemblyAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        [MenuItem("Junkyard Rocket Club/Assembly/Author exploded inspector")]
        public static string Build()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play before authoring.");
            var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");
            if(!assets.assemblyOutlineMaterial)
            {
                var shader=Shader.Find("JRC/AssemblySelectionOutline");if(!shader)throw new System.InvalidOperationException("Selection outline shader not imported.");
                var material=new Material(shader);AssetDatabase.CreateAsset(material,Root+"Art/Materials/AssemblyOutline.mat");assets.assemblyOutlineMaterial=material;
            }
            var source=assets.partInfoPrefab.GetComponent<UIDocument>();
            var go=new GameObject("Assembly component inspector");
            try
            {
                var doc=go.AddComponent<UIDocument>();doc.panelSettings=source.panelSettings;doc.worldSpaceSize=new Vector2(440,355);doc.sortingOrder=15;
                var component=go.AddComponent<WorkshopAssemblyPanel>();component.layout=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root+"UI/AssemblyInspector.uxml");component.styles=AssetDatabase.LoadAssetAtPath<StyleSheet>(Root+"UI/AssemblyInspector.uss");doc.visualTreeAsset=component.layout;
                assets.assemblyInspectorPrefab=PrefabUtility.SaveAsPrefabAsset(go,Root+"Prefabs/UI/AssemblyInspector.prefab");EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
            }
            finally{Object.DestroyImmediate(go);}
            int count=RefreshPartPreviews(false);
            return "AssemblyInspector prefab authored; "+count+" real-model thumbnails imported.";
        }
        [MenuItem("Junkyard Rocket Club/Assembly/Repair fin attachment orientation")]
        public static string RepairFinOrientation()
        {
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play before authoring.");
            var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");
            var prefabs=assets.parts.Where(d=>d.kind==PartKind.Fin).Select(d=>d.visualPrefab)
                .Concat(new[]{assets.benchPrefab,assets.shelfPrefab}).Where(p=>p).Distinct();
            int count=0;
            foreach(var prefab in prefabs)
            {
                string path=AssetDatabase.GetAssetPath(prefab);var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Kenney space/SeparatedFin"))
                    {t.localRotation=Quaternion.Euler(0,180,0);count++;}
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            int thumbnails=RefreshPartPreviews(true);AssetDatabase.SaveAssets();
            return count+" fin visuals corrected; "+thumbnails+" catalogue thumbnails refreshed. Assembly poses preserved.";
        }
        static int RefreshPartPreviews(bool finsOnly)
        {
            var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");
            int count=0;Directory.CreateDirectory(Root+"Art/UI/PartPreviews");
            foreach(var d in assets.parts)
            {
                if(!d.visualPrefab||(finsOnly?d.kind!=PartKind.Fin:d.previewImage!=null))continue;
                var preview=new PreviewRenderUtility();GameObject model=null;
                try
                {
                    model=Object.Instantiate(d.visualPrefab);preview.AddSingleGO(model);
                    var renderers=model.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                    float radius=Mathf.Max(.04f,bounds.extents.magnitude);preview.camera.fieldOfView=34;preview.camera.nearClipPlane=.005f;preview.camera.farClipPlane=10;
                    preview.camera.transform.position=bounds.center+new Vector3(.45f,.20f,-1).normalized*radius*3.6f;preview.camera.transform.LookAt(bounds.center);
                    preview.camera.clearFlags=CameraClearFlags.Color;preview.camera.backgroundColor=new Color(.07f,.18f,.13f);preview.lights[0].intensity=1.4f;preview.lights[0].transform.rotation=Quaternion.Euler(35,25,0);preview.lights[1].intensity=.8f;
                    preview.BeginStaticPreview(new Rect(0,0,192,128));preview.Render(true);var texture=preview.EndStaticPreview();
                    string path=Root+"Art/UI/PartPreviews/"+d.id+".png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
                    AssetDatabase.ImportAsset(path);d.previewImage=AssetDatabase.LoadAssetAtPath<Texture2D>(path);EditorUtility.SetDirty(d);count++;
                }
                finally{preview.Cleanup();}
            }
            AssetDatabase.SaveAssets();return count;
        }
    }
}
