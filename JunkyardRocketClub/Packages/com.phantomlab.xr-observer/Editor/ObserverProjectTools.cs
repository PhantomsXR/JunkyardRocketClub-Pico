using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace XRObserver.Editor
{
    public static class ObserverProjectTools
    {
        public const string DemoFolder="Assets/XRObserverExample",DemoScene=DemoFolder+"/ObserverExample.unity";
        [MenuItem("XR Observer/Create isolated example assets")]
        public static void CreateExample()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");RequireSavedScenes();Directory.CreateDirectory(DemoFolder);AssetDatabase.Refresh();
            var material=AssetDatabase.LoadAssetAtPath<Material>(DemoFolder+"/Visual.mat");if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")??Shader.Find("Unlit/Color"));AssetDatabase.CreateAsset(material,DemoFolder+"/Visual.mat");}
            var visual=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());visual.GetComponent<Renderer>().sharedMaterial=material;visual.AddComponent<ObserverColorVisual>().target=visual.GetComponent<Renderer>();
            var prefab=PrefabUtility.SaveAsPrefabAsset(visual,DemoFolder+"/BoxVisual.prefab");UnityEngine.Object.DestroyImmediate(visual);
            var catalog=AssetDatabase.LoadAssetAtPath<ObserverVisualCatalog>(DemoFolder+"/Catalog.asset");if(!catalog){catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();AssetDatabase.CreateAsset(catalog,DemoFolder+"/Catalog.asset");}
            catalog.applicationId="com.example.xr-observer";catalog.contentRevision="1";catalog.visuals=new[]{new ObserverVisualCatalog.Entry{key="box",prefab=prefab}};catalog.Validate();EditorUtility.SetDirty(catalog);
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);var source=GameObject.CreatePrimitive(PrimitiveType.Cube);source.name="Source object";source.transform.position=Vector3.up*.6f;UnityEngine.Object.DestroyImmediate(source.GetComponent<Collider>());source.GetComponent<Renderer>().sharedMaterial=material;source.AddComponent<ObserverColorSource>().target=source.GetComponent<Renderer>();
                var entity=source.AddComponent<ObservableEntity>();entity.entityId="example-box";entity.visualKey="box";entity.state=source.GetComponent<ObserverColorSource>();
                var host=new GameObject("Observer Host").AddComponent<ObserverHost>();host.catalog=catalog;host.publisher=host.gameObject.AddComponent<ObserverPublisher>();host.publisher.entities=new[]{entity};
                var provider=TypeCache.GetTypesDerivedFrom<ObserverCertificateProvider>().FirstOrDefault(t=>!t.IsAbstract&&t.Name=="BouncyCastleObserverCertificateProvider");if(provider!=null)host.certificates=(ObserverCertificateProvider)host.gameObject.AddComponent(provider);
                var viewer=new GameObject("Observer Viewer").AddComponent<ObserverViewer>();viewer.catalog=catalog;viewer.mode=ObserverViewMode.Virtual3D;viewer.transform.position=Vector3.right*10;
                Camera("Source preview",new Vector3(0,1,-3),new Vector3(0,.5f,0),new Rect(0,0,.5f,1));Camera("Observer preview",new Vector3(10,1,-3),new Vector3(10,.5f,0),new Rect(.5f,0,.5f,1));
                var light=new GameObject("Example light").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(45,20,0);light.intensity=1.2f;EditorSceneManager.SaveScene(scene,DemoScene);
            }
            finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
            AssetDatabase.SaveAssets();
        }
        public static void RequireSavedScenes()
        {
            for(int i=0;i<SceneManager.sceneCount;i++)if(string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))throw new InvalidOperationException("Save untitled scenes before generating a separate observer scene. The SDK will not save or replace your current scene.");
        }
        static void Camera(string name,Vector3 position,Vector3 target,Rect rect){var c=new GameObject(name).AddComponent<Camera>();c.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));c.rect=rect;c.nearClipPlane=.03f;c.farClipPlane=6;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.18f,.22f,.24f);}
        [MenuItem("XR Observer/Open example scene")]
        public static void OpenExample(){if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first");if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save the current scene first");EditorSceneManager.OpenScene(DemoScene);}
        [MenuItem("XR Observer/Validate selected catalog")]
        public static void ValidateSelected(){if(Selection.activeObject is not ObserverVisualCatalog catalog)throw new InvalidOperationException("Select an ObserverVisualCatalog");catalog.Validate();Debug.Log("Observer visual catalog is read-only and valid");}
    }
}
