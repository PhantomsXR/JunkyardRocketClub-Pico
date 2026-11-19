using UnityEditor.SceneManagement;
public static class PortableBootstrap {
 public static void GenerateARExample(){
  EditorSceneManager.OpenScene("Assets/EmptyBaseline.unity");
  UnityEditor.Selection.activeObject=UnityEditor.AssetDatabase.LoadAssetAtPath<XRObserver.ObserverVisualCatalog>("Assets/XRObserverExample/Catalog.asset");
  XRObserver.ARFoundation.Editor.ObserverARViewerTemplate.Create();
  if(EditorSceneManager.GetActiveScene().path!="Assets/EmptyBaseline.unity")throw new System.Exception("AR example modified active scene");
  var scene=EditorSceneManager.OpenScene("Assets/XRObserverViewer/ARObserver.unity");
  foreach(var r in scene.GetRootGameObjects())foreach(var c in r.GetComponentsInChildren<UnityEngine.Component>(true))if(c==null)throw new System.Exception("Missing AR sample component");
  var viewer=UnityEngine.Object.FindAnyObjectByType<XRObserver.ObserverViewer>();
  if(viewer==null||viewer.mode!=XRObserver.ObserverViewMode.AlignedMixedReality||viewer.alignment==null||UnityEngine.Object.FindAnyObjectByType<UnityEngine.XR.ARFoundation.ARTrackedImageManager>()==null)throw new System.Exception("AR example serialization missing");
  UnityEngine.Debug.Log("PORTABLE_AR_EXAMPLE_PASS: all three archives installed, AR template serialized/reloaded, active scene preserved");
 }
 public static void GenerateExample(){
  EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),"Assets/EmptyBaseline.unity");
  XRObserver.Editor.ObserverProjectTools.CreateExample();
  if(EditorSceneManager.GetActiveScene().path!="Assets/EmptyBaseline.unity")throw new System.Exception("Example modified active scene");
  var scene=EditorSceneManager.OpenScene(XRObserver.Editor.ObserverProjectTools.DemoScene);
  foreach(var r in scene.GetRootGameObjects())foreach(var c in r.GetComponentsInChildren<UnityEngine.Component>(true))if(c==null)throw new System.Exception("Missing sample component");
  if(UnityEngine.Object.FindAnyObjectByType<XRObserver.ObserverHost>()==null||UnityEngine.Object.FindAnyObjectByType<XRObserver.ObserverViewer>()==null)throw new System.Exception("Example host/viewer serialization missing");
  UnityEngine.Debug.Log("PORTABLE_EXAMPLE_PASS: asset generation, catalog validation, serialized scene reload, active scene preserved");
 }
}