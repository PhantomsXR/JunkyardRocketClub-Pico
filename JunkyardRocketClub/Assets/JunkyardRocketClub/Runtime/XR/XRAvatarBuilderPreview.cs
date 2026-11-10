using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JunkyardRocketClub
{
    // Render only when a choice or view angle changes. The preview never adds
    // physical interaction targets or a visible local body to the MR scene.
    public sealed class XRAvatarBuilderPreview:MonoBehaviour
    {
        GameObject stage;XRTabletopAvatar avatar;Camera view;Light key;RenderTexture image;float yaw;
        public RenderTexture Image=>image;
        public XRTabletopAvatar Avatar=>avatar;
        public int RenderCount {get;private set;}
        public void Setup()
        {
            stage=new GameObject("Avatar builder · isolated preview");stage.hideFlags=HideFlags.DontSave;stage.transform.position=new Vector3(0,-50,0);
            avatar=Instantiate(XRAvatarCatalog.Active.Resolve("crew").prefab,stage.transform).GetComponent<XRTabletopAvatar>();avatar.enabled=false;avatar.nameTag.gameObject.SetActive(false);
            var cameraObject=new GameObject("Avatar builder camera");cameraObject.transform.SetParent(stage.transform,false);view=cameraObject.AddComponent<Camera>();view.enabled=false;view.cullingMask=1<<31;view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=Color.clear;view.stereoTargetEye=StereoTargetEyeMask.None;view.nearClipPlane=.01f;view.farClipPlane=10;view.fieldOfView=38;view.GetUniversalAdditionalCameraData().allowXRRendering=false;view.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            view.transform.localPosition=new Vector3(0,1.43f,2.25f);view.transform.localRotation=Quaternion.LookRotation(new Vector3(0,-.10f,-2.25f));
            var lightObject=new GameObject("Avatar builder key");lightObject.transform.SetParent(stage.transform,false);key=lightObject.AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.1f;key.cullingMask=1<<31;key.transform.localRotation=Quaternion.Euler(35,145,0);key.enabled=false;
            image=new RenderTexture(288,352,24,RenderTextureFormat.ARGB32){name="Avatar builder · on demand",antiAliasing=1};image.Create();view.targetTexture=image;
            Hide();
        }
        void Hide(){if(avatar)foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=true;}
        public void Rotate(float degrees,XRAvatarRecipe recipe){yaw=Mathf.Repeat(yaw+degrees,360);Render(recipe);}
        public void Render(XRAvatarRecipe recipe)
        {
            if(!avatar)Setup();var previousSun=RenderSettings.sun;
            try
            {
                var pose=new XRTabletopPose{sequence=RenderCount+1,reference=1,headTracked=true,leftTracked=true,rightTracked=true,head=new Vector3(0,1.6f,0),left=new Vector3(-.24f,1.16f,.22f),right=new Vector3(.24f,1.16f,.22f),customAvatar=true,appearance=recipe.Copy()};
                avatar.transform.localRotation=Quaternion.Euler(0,yaw,0);avatar.Apply(pose);avatar.Assembly.AnimateChanges=false;avatar.ConfigurationPose();
                foreach(var t in avatar.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=false;
                avatar.nameTag.GetComponent<Renderer>().forceRenderingOff=true;key.enabled=true;RenderSettings.sun=key;view.Render();RenderCount++;
            }
            finally{RenderSettings.sun=previousSun;key.enabled=false;Hide();}
        }
        void OnDestroy()
        {if(view)view.targetTexture=null;if(stage){if(Application.isPlaying)Destroy(stage);else DestroyImmediate(stage);}if(image){image.Release();if(Application.isPlaying)Destroy(image);else DestroyImmediate(image);}}
    }
}
