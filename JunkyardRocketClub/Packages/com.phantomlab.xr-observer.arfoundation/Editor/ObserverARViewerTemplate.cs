using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
namespace XRObserver.ARFoundation.Editor
{
    public static class ObserverARViewerTemplate
    {
        public static void ConfigureCameraPose(TrackedPoseDriver driver)
        {
            var position=new InputAction("Position",binding:"<XRHMD>/centerEyePosition",expectedControlType:"Vector3");
            position.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotation=new InputAction("Rotation",binding:"<XRHMD>/centerEyeRotation",expectedControlType:"Quaternion");
            rotation.AddBinding("<HandheldARInputDevice>/deviceRotation");
            driver.positionInput=new InputActionProperty(position);driver.rotationInput=new InputActionProperty(rotation);
            // HandheldARInputDevice exposes pose but no trackingState control.
            // Let the driver infer valid axes from its resolved pose controls.
            driver.trackingStateInput=new InputActionProperty(new InputAction("Tracking State",expectedControlType:"Integer"));
        }
        [MenuItem("XR Observer/Create AR viewer scene from selected catalog")]
        public static void Create()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first");if(Selection.activeObject is not ObserverVisualCatalog catalog)throw new InvalidOperationException("Select the project's visual catalog first");catalog.Validate();XRObserver.Editor.ObserverProjectTools.RequireSavedScenes();
            Directory.CreateDirectory("Assets/XRObserverViewer");var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);new GameObject("AR Session",typeof(ARSession),typeof(ARInputManager));var rig=new GameObject("Observer XR Origin").AddComponent<XROrigin>();var offset=new GameObject("Observer camera offset");offset.transform.SetParent(rig.transform,false);rig.CameraFloorOffsetObject=offset;rig.CameraYOffset=0;
                var camera=new GameObject("Observer AR Camera").AddComponent<Camera>();camera.transform.SetParent(offset.transform,false);camera.nearClipPlane=.03f;camera.farClipPlane=100;camera.tag="MainCamera";rig.Camera=camera;camera.gameObject.AddComponent<ARCameraManager>();camera.gameObject.AddComponent<ARCameraBackground>();
                ConfigureCameraPose(camera.gameObject.AddComponent<TrackedPoseDriver>());
                var manager=rig.gameObject.AddComponent<ARTrackedImageManager>();var images=rig.gameObject.AddComponent<TrackedImageObserverAlignment>();images.enabled=false;images.imageManager=manager;
                var alignment=rig.gameObject.AddComponent<MaintainedImageObserverAlignment>();alignment.observations=images;alignment.retainInTrackedSession=true;
                var viewer=new GameObject("Read-only AR observer").AddComponent<ObserverViewer>();viewer.catalog=catalog;viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.alignment=alignment;
                EditorSceneManager.SaveScene(scene,"Assets/XRObserverViewer/ARObserver.unity");
            }
            finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
            Debug.Log("AR viewer scene created. Assign the image library, matching reference ID/image name, phone provider and AR camera renderer in your project's own build profile. No app UI, loaders, input rig or graphics settings were changed.");
        }
    }
}
