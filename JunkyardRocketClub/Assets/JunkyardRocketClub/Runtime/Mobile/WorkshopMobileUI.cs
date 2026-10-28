using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // The phone layer owns navigation only. Game information belongs to scene objects.
    [RequireComponent(typeof(UIDocument))]
    public sealed class WorkshopMobileUI:MonoBehaviour
    {
        WorkshopMobileController owner;UIDocument document;PanelSettings settings;VisualElement root,safe;Button back;
        public VisualElement Root=>root;
        public RocketPartDefinition SelectedDefinition=>owner.InspectedDefinition;
        public void Setup(WorkshopMobileController controller)
        {
            owner=controller;var assets=WorkshopAssets.Active;
            if(!assets.mobileUI||!assets.mobilePanel){Debug.LogError("Phone navigation assets are missing.");enabled=false;return;}
            document=GetComponent<UIDocument>();settings=Instantiate(assets.mobilePanel);document.panelSettings=settings;document.sortingOrder=100;
            document.visualTreeAsset=assets.mobileUI;root=document.rootVisualElement;root.style.unityFontDefinition=FontDefinition.FromSDFFont(assets.uiFont);
            if(assets.mobileStyles)root.styleSheets.Add(assets.mobileStyles);
            WorkshopControlSkin.Apply(root,true);
            root.pickingMode=PickingMode.Ignore;root.Q("phone-root").pickingMode=PickingMode.Ignore;safe=root.Q("safe");safe.pickingMode=PickingMode.Ignore;
            back=root.Q<Button>("back");Refresh();
        }
        // Compatibility entry points route to the real workshop, never to duplicate screen panels.
        public void Select(RocketPartDefinition definition,WorkshopPart actual=null)=>owner.Inspect(definition,actual?actual.transform:null);
        public void HideSelection()=>owner.CloseInspection();
        public void ClosePanels()=>owner.CloseInspection();
        public void OpenShop()=>owner.SetView(PhoneView.Supplies);
        public void OpenTools(){owner.SetView(PhoneView.Terminal);owner.flow.dashboard.OpenMenu("调校");}
        public void OpenReport()=>owner.SetView(PhoneView.Terminal);
        public bool BlocksWorldPoint(Vector2 point)
        {
            if(root?.panel==null)return false;
            var p=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(point.x,Screen.height-point.y));
            for(var e=root.panel.Pick(p);e!=null;e=e.parent)if(e.ClassListContains("hud-hit"))return true;
            return false;
        }
        public static Rect SafePanelRect(Rect screenSafe,Vector2 screenSize,Vector2 panelSize)
        {
            if(screenSize.x<=0||screenSize.y<=0)return new Rect(Vector2.zero,panelSize);
            return new Rect(screenSafe.x/screenSize.x*panelSize.x,(screenSize.y-screenSafe.yMax)/screenSize.y*panelSize.y,screenSafe.width/screenSize.x*panelSize.x,screenSafe.height/screenSize.y*panelSize.y);
        }
        void Update(){Refresh();}
        public void Refresh()
        {
            if(root==null)return;
            // The normal workbench and flight have no overlay at all.
            back.style.display=owner.CurrentView==PhoneView.Workbench||owner.CurrentView==PhoneView.Flight?DisplayStyle.None:DisplayStyle.Flex;
            var size=root.layout.size;if(!float.IsFinite(size.x)||size.x<1||size.y<1)return;
            var r=SafePanelRect(Screen.safeArea,new Vector2(Screen.width,Screen.height),size);
            safe.style.left=r.x+12;safe.style.top=r.y+12;safe.style.width=Mathf.Max(1,r.width-24);safe.style.height=Mathf.Max(1,r.height-24);
        }
        void OnDestroy(){if(settings)Destroy(settings);}
    }
}
