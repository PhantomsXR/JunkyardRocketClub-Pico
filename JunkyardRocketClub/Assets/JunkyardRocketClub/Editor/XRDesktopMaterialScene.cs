#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [MenuItem("Junkyard Rocket Club/XR Hologram/Apply desktop materials and remove projector (no build)")]
        public static void ApplyDesktopMaterialScene()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before updating the authored scene.");
            OpenAssemblyScene();var stage=PrefabUtility.LoadPrefabContents(StagePrefab);
            try
            {
                var layout=stage.GetComponent<XRAssemblySceneLayout>();
                if(layout.projector)UnityEngine.Object.DestroyImmediate(layout.projector);
                if(layout.editPreview)UnityEngine.Object.DestroyImmediate(layout.editPreview);
                layout.projector=null;layout.editPreview=null;
                layout.materialAnchor.name="Desktop material pickup anchor";
                layout.materialAnchor.localPosition=new Vector3(-.29f,1.047f,.14f);
                layout.assemblyAnchor.localPosition=new Vector3(.16f,1.105f,.24f);
                var fixture=stage.transform.Find("Baked PBR · Fixture");
                if(fixture)fixture.localPosition=new Vector3(.16f,1.047f,.24f);
                foreach(var plaque in stage.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Inlaid workflow plaque").ToArray())UnityEngine.Object.DestroyImmediate(plaque.gameObject);
                PrefabUtility.SaveAsPrefabAsset(stage,StagePrefab);
            }
            finally{PrefabUtility.UnloadPrefabContents(stage);}
            var scene=EditorSceneManager.GetActiveScene();EditorSceneManager.SaveScene(scene);
            Debug.Log("Desktop material pickup applied; projector and hologram edit previews removed. No build.");
        }
    }
}
#endif
