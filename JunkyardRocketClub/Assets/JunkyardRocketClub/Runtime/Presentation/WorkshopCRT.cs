using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // A dedicated offscreen panel keeps CRT post-processing local to this prop.
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-50)]
    public sealed class WorkshopCRT:MonoBehaviour
    {
        public Renderer screen;
        public WorkshopButton powerKey,manualKey;
        public RenderTexture Texture=>texture;
        RenderTexture texture;
        PanelSettings settings,source;
        Material material;
        UIDocument document;
        void Awake(){Create();}
        void Create()
        {
            if(texture)return;
            document=GetComponent<UIDocument>();source=document.panelSettings;
            bool phone=WorkshopPlatform.TouchControls;texture=new RenderTexture(phone?620:1240,phone?465:930,0,RenderTextureFormat.ARGB32){name="CRT terminal image",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};texture.Create();
            settings=Instantiate(source);settings.name="CRT isolated panel";settings.renderMode=PanelRenderMode.ScreenSpaceOverlay;
            settings.targetTexture=texture;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=phone?1:2;
            settings.clearColor=true;settings.colorClearValue=new Color(.01f,.025f,.018f,1);
            document.panelSettings=settings;
            document.rootVisualElement.pickingMode=PickingMode.Ignore;
            if(phone)
            {
                // This panel is a texture on a prop. Only the scene ray router may activate it.
                // Native overlay events use display coordinates and could otherwise click it twice.
                document.rootVisualElement.RegisterCallback<PointerDownEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
                document.rootVisualElement.RegisterCallback<PointerUpEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
                document.rootVisualElement.RegisterCallback<ClickEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
            }
            material=new Material(screen.sharedMaterial);material.name="CRT live phosphor";material.SetTexture("_MainTex",texture);screen.sharedMaterial=material;
        }
        public void Setup(WorkshopFlow flow)
        {
            Create();powerKey.pressMetres=.006f;manualKey.pressMetres=.006f;powerKey.Configure(h=>flow.session.CyclePower(h),flow.session.feedback);
            manualKey.Configure(h=>flow.dashboard.ToggleMenu(),flow.session.feedback);ClubLocaleView.Set(manualKey.label,"菜单");manualKey.name="终端菜单";
            var input=screen.gameObject.AddComponent<WorkshopScreenInput>();input.dashboard=flow.dashboard;
            var collider=screen.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=screen.GetComponent<MeshFilter>().sharedMesh;
            var touch=screen.gameObject.AddComponent<BoxCollider>();touch.isTrigger=true;touch.center=Vector3.back*.02f;touch.size=new Vector3(.764f,.573f,.015f);
        }
        public void Refresh(WorkshopSession session)
        {
            bool available=session.CanEdit;
            powerKey.SetAvailable(available);manualKey.SetAvailable(!session.IsPaused);
            ClubLocaleView.Set(powerKey.label,"气压 "+Mathf.RoundToInt(session.launchPower*100)+"%");
        }
        void OnDestroy()
        {
            if(document&&source)document.panelSettings=source;
            if(material)Destroy(material);if(settings)Destroy(settings);
            if(texture){texture.Release();Destroy(texture);}
        }
    }
}
