using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(240)]
    public sealed partial class HeightWorkshopUI:MonoBehaviour
    {
        enum SelectionMode { None,Place,Edit }
        HeightWorkshop owner;WorkshopSession S=>owner.session;
        UIDocument document;PanelSettings settings;GameObject panelObject;VisualElement root,hud;
        readonly Dictionary<Button,Action> commands=new Dictionary<Button,Action>();
        readonly Dictionary<string,Texture2D> partImages=new Dictionary<string,Texture2D>();
        readonly Dictionary<string,Button> tiles=new Dictionary<string,Button>();
        HeightCollectionPanel collection;FlightComparisonPlot plot;HeightBlueprintPreview thumbnails;
        RocketPartDefinition selected;PartKind category=PartKind.Fin;SelectionMode mode;
        string nodeKey,targetKey="root",lastReportId="";bool targetChosen,waterTab,confirmRisk,choosingReplacement;
        int count=3;float timer,toastUntil;string toastText="",lastNotice="";Action toastUndo;
        public bool CollectionOpen=>collection&&collection.IsOpen;
        public bool ModalOpen=>modalOpen||(owner.Friends&&owner.Friends.Watching);
        public bool ContextOpen=>mode!=SelectionMode.None;
        public UIDocument Document=>document;
        public RocketPartDefinition Selected=>selected;
        // Reuse the shipped phone presentation and callbacks in the native XR document.
        public bool Touch=>S.rig.touch||xrWorkspace;
        public bool LeftHanded=>Touch&&S.progress.data.uiLeftHanded;
        bool NarrowWindow=>Touch&&hud.resolvedStyle.width<520&&hud.resolvedStyle.height>=360;
        public bool ReduceMotion=>S.progress.data.uiReduceMotion;
        public HeightBlueprintPreview Thumbnails=>thumbnails;
#if UNITY_EDITOR
        // Device-safe-area simulation for Editor verification, in screen pixels.
        public Rect? EditorSafeArea { get; set; }
#endif
        public void Setup(HeightWorkshop workshop)
        {
            owner=workshop;panelObject=new GameObject("Height club · workshop interface");panelObject.transform.SetParent(transform,false);panelObject.SetActive(false);
            document=panelObject.AddComponent<UIDocument>();settings=Instantiate(owner.flow.dashboard.GetComponent<WorkshopCRT>().GetComponent<UIDocument>().panelSettings);
            settings.name="Height club screen UI";settings.targetTexture=null;settings.clearColor=false;settings.scale=1;settings.referenceResolution=Touch?new Vector2Int(952,440):new Vector2Int(1600,900);settings.match=1;
            document.panelSettings=settings;document.sortingOrder=20;document.visualTreeAsset=Resources.Load<VisualTreeAsset>("HeightWorkshop");panelObject.SetActive(true);
            root=document.rootVisualElement;hud=root.Q("height-hud");Show("modal-layer",false);root.styleSheets.Add(Resources.Load<StyleSheet>("HeightWorkshopStyles"));root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
            root.styleSheets.Add(Resources.Load<StyleSheet>("WorkshopSettings"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("LocaleStyles"));ClubLocale.Changed+=OnLocaleChanged;
            WorkshopControlSkin.Apply(root,Touch);
            Bind("modal-dismiss",CloseModal);
            root.Q("points").RegisterCallback<ClickEvent>(_=>OpenEconomy());root.Q("points").tooltip="金币、实验委托与收藏商店";
            root.Q("points").focusable=true;root.Q("points").tabIndex=0;root.Q("points").RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.Space){OpenEconomy();e.StopPropagation();}});
            SetSpatialConsole(!(S.rig.desktop||Touch));hud.EnableInClassList("touch",Touch);hud.EnableInClassList("desktop",S.rig.desktop&&!Touch);
            thumbnails=gameObject.AddComponent<HeightBlueprintPreview>();thumbnails.Setup(S);
            Bind("primary",Primary);Bind("countdown-cancel",()=>owner.Advance());Bind("bench-back",Back);Bind("undo",Undo);Bind("redo",()=>S.RedoDesign());
            Bind("toast-undo",()=>{if(toastUndo!=null){var action=toastUndo;toastUndo=null;if(Touch)toastUntil=0;action();}else if(!Touch)Undo();});
            Bind("camera-reset",()=>GetComponent<HeightWorkshopInput>()?.ResetView());Bind("clear",()=>{if(!QuickDetachSelected())ConfirmClear();});
            Bind("selection-close",CancelSelection);Bind("socket-list",SocketList);Bind("install",Install);Bind("replace-part",BeginReplacement);Bind("selection-adjust",ToggleSelectionDetails);
            Bind("placement-cancel",CancelSelection);Bind("placement-targets",SocketList);Bind("placement-info",PlacementInformation);Bind("placement-buy",BuySelected);Bind("placement-count",PlacementQuantity);
            Bind("remove-core",RemoveSelected);Bind("remove-module",RemoveSelected);
            Bind("add-another",()=>{nodeKey=null;Select(selected);});
            Bind("move-up",()=>MoveSelected(.02f));Bind("move-down",()=>MoveSelected(-.02f));Bind("rotate-left",()=>owner.RotateCore(category,-5));Bind("rotate-right",()=>owner.RotateCore(category,5));
            Bind("module-left",()=>owner.Build.MoveNode(nodeKey,Vector3.left*.01f));Bind("module-right",()=>owner.Build.MoveNode(nodeKey,Vector3.right*.01f));Bind("nozzle-mode",()=>owner.CycleNozzle());
            Bind("water-tab",()=>{waterTab=true;Refresh();});Bind("pressure-tab",()=>{waterTab=false;Refresh();});
            Bind("fill",()=>{S.BeginHeightAssemblyBatch();try{owner.FillSoda();}finally{S.EndHeightAssemblyBatch();}});Bind("less-water",()=>owner.SetFill(S.fill-.1f));Bind("more-water",()=>owner.SetFill(S.fill+.1f));
            Bind("pump",()=>{S.BeginDesignEdit();owner.Pump();});Bind("vent",()=>{S.BeginDesignEdit();owner.ReleasePressure();});
            SetupPreparation();Bind("preflight-checks",PreflightDetails);Bind("preflight-details",PreflightDetails);Bind("settings-open",Settings);Bind("principles-open",()=>OpenWaterRocketPrinciples());
            Bind("result-modify",()=>owner.Advance());Bind("retry-same",()=>owner.RetrySame());Bind("result-save",()=>collection.SaveCurrent());Bind("reward-details",RewardDetails);
            Bind("result-details",ToggleResultDetails);Bind("result-library",()=>collection.OpenLogs());Bind("view-follow",()=>owner.FlightCamera.SetWide(false));Bind("view-wide",()=>owner.FlightCamera.SetWide(true));
            SetupHighlightSharing();
            Bind("timing-apply",ApplyTiming);
            collection=gameObject.AddComponent<HeightCollectionPanel>();collection.Setup(owner,root);Bind("collection-open",collection.Open);
            plot=new FlightComparisonPlot{PaperTheme=true,ShowMoments=true};plot.AddToClassList("flight-plot");root.Q("result-plot").Add(plot);
            foreach(var kind in new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility})
            {var k=kind;var b=ActionButton(root.Q("categories"),CategoryName(k),()=>ChooseCategory(k),"category-"+k,"category-button");b.userData=k;}
            foreach(int n in new[]{1,2,3,4}){int quantity=n;var b=ActionButton(root.Q("quantities"),n+(n==1?" 件":" 片"),()=>{count=quantity;UpdateGhost();Refresh();},"quantity-"+n);b.userData=n;}
            root.RegisterCallback<KeyDownEvent>(KeyDown,TrickleDown.TrickleDown);hud.RegisterCallback<GeometryChangedEvent>(_=>{ApplySafeArea();RefreshLayout();});
            SetupArtwork();SetupResultPresentation();SetupMobileHud();SetupExperimentGoals();SetupMaterialBrowser();SetupHelpNudge();SetupRankings();ChooseCategory(PartKind.Fin);Refresh();
        }
        public static string CategoryName(PartKind kind)=>kind==PartKind.Connector?"连接":kind==PartKind.Utility?"功能":WorkshopShop.CategoryName(kind);
        void Bind(string name,Action action){var b=root.Q<Button>(name);commands[b]=action;b.clicked+=()=>{if(!b.enabledInHierarchy)return;InvokeUIAction(action,b);Refresh();};}
        public Button ActionButton(VisualElement parent,string text,Action action,string name=null,string style=null)
        {var b=new Button{name=name};ClubLocaleView.Set(b,text);if(style!=null)b.AddToClassList(style);parent.Add(b);commands[b]=action;if(xrWorkspace)ConfigureXRClickable(b,action);else b.clicked+=()=>{if(!b.enabledInHierarchy)return;InvokeUIAction(action,b);Refresh();};return b;}
        void InvokeUIAction(Action action,Button source=null)
        {
            XRRememberPopoverSource(source);
            int before=S.feedback.AudioEventCount;action();
            if(S.feedback.AudioEventCount==before)S.feedback.UIAudio();
        }
        public void Clear(VisualElement element){foreach(var b in element.Query<Button>().ToList())commands.Remove(b);element.Clear();}
        public static Label Label(VisualElement parent,string text,string style=null,string name=null)
        {var label=new Label{name=name,enableRichText=false};ClubLocaleView.Set(label,style=="blueprint-name"?ClubLocale.Raw(text):text);if(style!=null)label.AddToClassList(style);parent.Add(label);return label;}
        public Texture2D PartImage(RocketPartDefinition d)
        {if(!d)return null;if(!partImages.TryGetValue(d.id,out var image)){image=Resources.Load<Texture2D>("HeightUI/Parts/"+d.id)??d.previewImage;partImages[d.id]=image;}return image;}
        void Text(string name,string text){var label=UIElement(name) as Label;if(label==null)return;if(name=="object-name"||name=="result-title"||name=="work-name"&&!CollectionOpen)text=ClubLocale.Raw(text);ClubLocaleView.Set(label,text);if(name=="object-name"){label.tooltip=label.text;label.style.width=Mathf.Clamp(label.MeasureTextSize(label.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x+(Touch?24:40),Touch?112:160,Touch?240:320);}}
        void Show(string name,bool shown){var element=UIElement(name);if(element!=null){bool wasHidden=element.style.display.value==DisplayStyle.None;element.style.display=shown?DisplayStyle.Flex:DisplayStyle.None;if(shown&&wasHidden)EnterMotion(element);if(!shown){entryMotion.RemoveAll(m=>m.element==element);element.style.opacity=1;element.style.translate=StyleKeyword.Null;}}}
        void Button(string name,string text,bool enabled){var b=UIElement(name) as Button;if(b==null)return;if(text!=null)ClubLocaleView.Set(b,text);b.SetEnabled(enabled);}
        public static bool Visible(VisualElement e)
        {if(e==null)return false;for(var at=e;at!=null;at=at.parent)if(at.resolvedStyle.display==DisplayStyle.None||at.resolvedStyle.visibility==Visibility.Hidden)return false;return true;}
        public void Toast(string text,Action undo=null,bool important=false)
        {
            if(sharedWindowsOnly){S.Notify(text);return;}
            if(Touch&&undo==null){SetMobileStatus(text,important);RefreshToast();return;}
            toastText=text;toastUntil=Time.unscaledTime+(Touch?5:4);toastUndo=undo;RefreshToast();
        }
        void RefreshToast()
        {bool show=Time.unscaledTime<toastUntil&&(!Touch||toastUndo!=null)&&!CollectionOpen&&!modalOpen&&!ContextOpen&&S.phase!=SessionPhase.Flying&&S.phase!=SessionPhase.Countdown;Show("toast",show);Text("toast-message",toastText);Show("toast-undo",toastUndo!=null||!Touch&&S.CanUndo);if(Touch&&Time.unscaledTime>=toastUntil)toastUndo=null;}
        void Undo(){CancelSelection();S.UndoDesign();}
        void Back(){if(CollectionOpen){collection.Close();return;}CancelSelection();owner.Back();}
        void Primary()
        {
            if(modalOpen||CollectionOpen||S.Tabletop&&S.Tabletop.Spatial?.Held?.Grab?.isSelected==true)return;
            if(friends!=null&&friends.Active){if(friends.AssemblySurface)FriendPrimary();return;}
            if(owner.Step==HeightStep.Power&&!owner.AssemblyReady){owner.Back();ChooseCategory(S.bottle?PartKind.Nozzle:PartKind.Bottle);Toast("先修复高亮的连接问题，再试飞。");return;}
            if(owner.Step==HeightStep.Power&&owner.Mass>HeightCareerRules.Active.maximumMass){PreflightDetails();return;}
            if(owner.Step==HeightStep.Power&&owner.CanMount&&owner.PressureRisk.StartsWith("危险")&&!confirmRisk)
            {Confirm("准备好看它翻车了吗？","当前压力超过结构极限，可能爆裂。爆裂或损坏会损失材料；已回收的部件可以继续使用。","知道风险，继续",()=>{confirmRisk=true;owner.Advance();});return;}
            CancelSelection();owner.Advance();
        }
        public int FullRefreshCount {get;private set;}
        static readonly Unity.Profiling.ProfilerMarker RefreshMarker=new Unity.Profiling.ProfilerMarker("JRC.UI.FullRefresh");
        public void Refresh()
        {if(sharedWindowsOnly){RefreshSharedWindows();return;}if(xrRefreshing){xrRefreshPending=true;return;}FullRefreshCount++;xrRefreshing=true;try{using(RefreshMarker.Auto())RefreshCore();}finally{xrRefreshing=false;if(xrWorkspace&&root!=null&&S.progress!=null)RememberXRState();}}
        void RefreshCore()
        {
            if(root==null||S.progress==null)return;
            bool assemble=owner.CanAssemble||FriendAssemblySurface,power=owner.CanAddPower,countdown=S.phase==SessionPhase.Countdown,flying=S.phase==SessionPhase.Flying;
            bool landing=S.phase==SessionPhase.Result&&!owner.FlightCamera.ResultsReady,result=S.phase==SessionPhase.Result&&!landing,launch=owner.Step==HeightStep.Launch&&S.phase!=SessionPhase.Result;
            if(!owner.CanAssemble&&mode!=SelectionMode.None)CancelSelection(false);
            ApplySafeArea();ApplyPreferences();bool archive=CollectionOpen,watch=flying||landing;
            hud.EnableInClassList("placing",mode==SelectionMode.Place);hud.EnableInClassList("editing",mode==SelectionMode.Edit);hud.EnableInClassList("preparing",power||launch);hud.EnableInClassList("archive",archive);hud.EnableInClassList("results",result);
            Show("scene-shade",!watch);Show("top-bar",!countdown&&!watch&&!result);Show("brand",!Touch&&assemble&&!archive);Show("goal-mobile",Touch&&(assemble||power)&&!archive);Show("bench-back",archive||power||launch);Show("goal-note",!Touch&&assemble&&!archive);
            Text("work-name",archive?"俱乐部档案":S.ActiveDesignName);Text("points",S.progress.data.coins.ToString());Show("autosave",Touch);
            RefreshExperimentGoal();
            Show("selection-panel",assemble&&!archive);Show("part-context",assemble&&!archive&&(xrWorkspace?!modalOpen&&(XRMaterialPopoverOpen||mode==SelectionMode.Edit):mode!=SelectionMode.None&&(!Touch||mode==SelectionMode.Edit)));Show("socket-layer",assemble&&mode==SelectionMode.Place&&!archive&&!modalOpen);
            Show("placement-prompt",!Touch&&assemble&&mode==SelectionMode.Place&&S.progress.Owns(selected)&&!archive);Show("empty-bench",assemble&&!S.bottle&&!archive);Show("object-name",false);
            Show("workshop-tools",(assemble||power)&&!archive);Show("clear",assemble&&S.CanReset);Show("assembly-summary",!Touch&&assemble&&S.bottle&&!archive&&mode==SelectionMode.None);Show("power-panel",power&&!archive);Show("preflight-checks",(power||launch)&&!archive&&!watch&&!countdown&&!(Touch&&hud.resolvedStyle.width<620));Show("bottom",!archive&&!watch&&!result&&!countdown&&(xrWorkspace&&assemble?!XRMaterialPopoverOpen&&!S.Tabletop?.Spatial?.Held&&!modalOpen:mode==SelectionMode.None));
            Show("countdown-panel",countdown);Show("flight-panel",watch);Show("height-ruler",watch);Show("flight-lock",watch);Show("spectator-controls",flying);Show("result-panel",result&&!archive);
            Show("ranking-open",!archive&&!watch&&!countdown&&!result);Show("collection-open",!archive);Show("settings-open",!launch);Button("undo",null,S.CanUndo);Button("redo",null,S.CanRedo);Button("clear",null,assemble&&S.CanReset);
            string structural=owner.Build.Preflight(out var reason)?"接口完整":reason;Text("structure-status",!S.bottle?"先选择一个瓶身":!S.HasCustomNozzle?"缺少喷嘴 · 在材料盘选择喷嘴":structural);
            Text("mass-summary","起飞质量 "+(owner.Mass*1000).ToString("F0")+" g"+(Touch?"":"   ·   "+S.BuildCost+" 构筑成本"));
            RefreshPrimaryState(assemble,power,result,structural);
            Text("check-summary",!owner.AssemblyReady?"! "+(!S.HasCustomNozzle?"缺少有效喷嘴":structural):"✓ 连接完整   ✓ 喷嘴就绪"+(Touch?"":"\n起飞后不能修改结构或参数"));
            if(assemble){RefreshMaterials();RefreshSelection();RefreshSockets();}else ClearGhost();
            if(power)RefreshPreparation();if(countdown)Text("countdown",Mathf.CeilToInt(S.CountdownRemaining).ToString());
            if(watch)RefreshFlight(landing);else Show("record-beat",false);
            if(result&&!archive)RefreshResult();
            if(S.Notice!=null&&S.Notice!=lastNotice){lastNotice=S.Notice;Toast(S.Notice);}RefreshToast();RefreshLayout();RefreshMobileHud();RefreshPlacementBar();RefreshHelpNudge();RefreshRankingReceipt();RefreshRankingLayout();RefreshFriends();sceneShade?.SetFocus(BenchArea,!assemble&&!power);root.Query<HeightIcon>().ForEach(icon=>icon.RefreshColor());ClubLocaleView.ApplyTree(root);FitFriendButtons();RefreshXRWorkspace();
        }
        void RefreshPrimaryState(bool assemble,bool power,bool result,string structural)
        {
            string caption=result?"改一处，再试 →":assemble?"试飞准备 →":power?(!owner.AssemblyReady?"返回修复":owner.Mass>HeightCareerRules.Active.maximumMass?"查看超重原因":owner.PressureRisk.StartsWith("危险")?"冒险试飞":"上架并发射"):"点火发射！";
            Button("primary",S.IsTransferring?"火箭就位中…":caption,!S.IsTransferring&&(power&&(!owner.AssemblyReady||owner.Mass>HeightCareerRules.Active.maximumMass)||owner.PrimaryAvailable));
            Text("hint",power?(owner.Mass>HeightCareerRules.Active.maximumMass?"超出质量上限，请减少负重":!owner.AssemblyReady?"点击返回，定位并修复缺件":!owner.PowerReady?"先加水，再加压到至少 12 格":owner.PressureRisk.StartsWith("危险")?"可能爆裂，材料仍会保留":"结构已检查，准备好就发射"):assemble?"水量、压力将在下一步调节":"倒数前仍可返回调整");
            if(Touch&&assemble)Text("hint",owner.AssemblyReady?"起飞 "+(owner.Mass*1000).ToString("F0")+" g":!S.bottle?"先选择一个瓶身":!S.HasCustomNozzle?"还需要一个喷嘴":structural);
        }
        void ApplySafeArea()
        {
            if(settings.renderMode!=PanelRenderMode.ScreenSpaceOverlay||root.resolvedStyle.width<=0)return;var safe=Touch?WorkshopIOSDevice.ContentSafeArea(Screen.safeArea):Screen.safeArea;
            if(Touch)
            {
                // iPhone Duo reports unreliable DPI in some Unity versions. UIKit view points
                // preserve physical touch sizes across displays and Split View without guessing DPI.
                var points=WorkshopIOSDevice.ViewPoints;
                int referenceHeight=points.y>0?Mathf.Max(320,Mathf.RoundToInt(points.y*440/393)):440;
                if(settings.referenceResolution.y!=referenceHeight)settings.referenceResolution=new Vector2Int(952,referenceHeight);
            }
#if UNITY_EDITOR
            safe=EditorSafeArea??safe;
#endif
            float x=root.resolvedStyle.width/Mathf.Max(1,Screen.width),y=root.resolvedStyle.height/Mathf.Max(1,Screen.height);
            float left=safe.xMin*x,right=(Screen.width-safe.xMax)*x,top=(Screen.height-safe.yMax)*y,bottom=safe.yMin*y;
            hud.style.left=left;hud.style.right=right;hud.style.top=top;hud.style.bottom=bottom;
            // Controls stay inside the safe HUD; visual overlays extend back to the viewport.
            // Keep the HUD overflow visible so the camera cutout cannot leave an unshaded strip.
            foreach(var name in new[]{"scene-shade","modal-layer","camera-fade","mobile-menu-dismiss"})
            {var layer=root.Q(name);if(layer==null)continue;layer.style.left=-left;layer.style.right=-right;layer.style.top=-top;layer.style.bottom=-bottom;}
            var modalSafe=root.Q("modal-safe-area");modalSafe.style.left=left;modalSafe.style.right=right;modalSafe.style.top=top;modalSafe.style.bottom=bottom;
        }
        void ApplyPreferences()
        {
            bool friendSizing=friends!=null&&(friends.Active?!FriendAssemblySurface:modalOpen&&root.Q("modal-dialog").ClassListContains("friends-dialog"));
            float preference=Mathf.Clamp(S.progress.data.uiScale<=0?1:S.progress.data.uiScale,1,1.5f);settings.scale=xrWorkspace?1:friendSizing?1:preference;
            hud.EnableInClassList("friends-large",friendSizing&&preference>=1.25f);hud.EnableInClassList("left-handed",LeftHanded);hud.EnableInClassList("high-contrast",S.progress.data.uiHighContrast);
        }
        void RefreshLayout()
        {if(hud==null)return;hud.EnableInClassList("narrow",Touch&&hud.resolvedStyle.width<620);hud.EnableInClassList("compact",hud.resolvedStyle.width<(Touch?760:1400));hud.EnableInClassList("short",hud.resolvedStyle.height<(Touch?350:760));hud.EnableInClassList("window-narrow",NarrowWindow);hud.EnableInClassList("tiny-width",TinyWindow);root.Q("modal-dialog")?.EnableInClassList("settings-compact",hud.resolvedStyle.width<560);root.Q("modal-dialog")?.EnableInClassList("settings-short",Touch&&hud.resolvedStyle.height<330);collection?.Resize();}
        public Rect BenchArea
        {
            get
            {
                float w=Mathf.Max(1,hud.resolvedStyle.width),h=Mathf.Max(1,hud.resolvedStyle.height);float left=Touch?24:345,right=Touch?24:36,top=Touch?76:160,bottom=Touch?100:130;
                if(ContextOpen){if(LeftHanded)left=260;else right=Touch?260:320;bottom=Touch?100:130;}
                if(owner.Step==HeightStep.Power){left=Touch?28:40;right=Touch?340:460;top=Touch?72:150;bottom=Touch?100:160;}
                if(LeftHanded&&owner.Step==HeightStep.Power){left=340;right=28;}
                if(NarrowWindow)bottom=180;
                if(NarrowWindow&&(ContextOpen||owner.Step==HeightStep.Power))
                {left=24;right=24;top=76;bottom=ContextOpen?Mathf.Max(220,h*.45f)+32:h*.5f+110;}
                if(Touch&&mode==SelectionMode.Place){left=24;right=24;top=76;bottom=(NarrowWindow?180:100)+PlacementHeight+12;}
                if(Touch&&mode==SelectionMode.Edit&&!selectionDetails&&NarrowWindow){left=24;right=24;top=76;bottom=340;}
                var area=new Rect(left/w,1-(h-bottom)/h,Mathf.Max(.25f,(w-left-right)/w),Mathf.Max(.25f,(h-top-bottom)/h));
                if(Touch)
                {
                    float x=Mathf.Clamp01(left/w),y=Mathf.Clamp01(bottom/h);
                    area=new Rect(x,y,Mathf.Min(1-x,Mathf.Max(.1f,(w-left-right)/w)),Mathf.Min(1-y,Mathf.Max(.08f,(h-top-bottom)/h)));
                }
                if(settings.renderMode!=PanelRenderMode.ScreenSpaceOverlay)return area;
                // Camera viewport and full-screen shade use full panel coordinates, not safe HUD coordinates.
                var offset=root.WorldToLocal(hud.worldBound.position);float rw=Mathf.Max(1,root.resolvedStyle.width),rh=Mathf.Max(1,root.resolvedStyle.height);
                return new Rect((offset.x+area.x*w)/rw,(rh-offset.y-h+area.y*h)/rh,area.width*w/rw,area.height*h/rh);
            }
        }
        public void SetSpatialConsole(bool spatial)
        {settings.renderMode=spatial?PanelRenderMode.WorldSpace:PanelRenderMode.ScreenSpaceOverlay;settings.scaleMode=spatial?PanelScaleMode.ConstantPixelSize:PanelScaleMode.ScaleWithScreenSize;if(spatial){document.worldSpaceSize=new Vector2(1600,900);panelObject.transform.SetPositionAndRotation(new Vector3(-1.15f,1.55f,.05f),Quaternion.Euler(0,22,0));panelObject.transform.localScale=Vector3.one*.48f;}}
        public bool BlocksPointer(Vector2 screen)
        {
            if(root?.panel==null)return false;if(modalOpen||CollectionOpen)return true;
            if(Touch&&(MobileCategoryOpen||Time.unscaledTime<mobileMenuDismissUntil))return true;
            var point=ScreenPoint(screen);var picked=root.panel.Pick(point);if(picked!=null&&picked!=root&&!root.Contains(picked))return true;
            for(var at=picked;at!=null&&at!=root;at=at.parent)if(at is Button||at is Slider||at is TextField||at is Toggle||at is DropdownField||at.ClassListContains("screen-blocker"))return true;
            return false;
        }
        Vector2 ScreenPoint(Vector2 screen)=>RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(screen.x,Screen.height-screen.y));
        public Vector2 ElementScreenPoint(VisualElement element)
        {var p=element.worldBound.center;float scale=Screen.height/Mathf.Max(1,root.resolvedStyle.height);return new Vector2(p.x*scale,Screen.height-p.y*scale);}
        public Vector2 ButtonScreenPoint(string name)=>ElementScreenPoint(root.Q<Button>(name));
        public bool ButtonEnabled(string name)=>root.Q<Button>(name)?.enabledInHierarchy==true;
        public Vector3 ButtonWorldPoint(string name){if(xrWorkspace)return XRButtonWorldPoint(root.Q<Button>(name));var p=WorkshopSpatialUI.ElementBounds(root,root.Q<Button>(name)).center;var size=document.worldSpaceSize;return panelObject.transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));}
        // Reuse the same validated commands from the compact tabletop console.
        public bool ActivateCommand(string name)
        {if(xrWorkspace&&(name=="undo"||name=="redo"||name=="toast-undo"))return false;var b=root?.Q<Button>(name);if(b==null||!b.enabledInHierarchy||!commands.TryGetValue(b,out var action))return false;XRRememberPopoverSource(b);action();return true;}
        public bool RayInput(Ray ray,bool pressed,out float distance)
        {
            distance=0;if(sharedWindowsOnly)return false;if((S.rig.desktop&&!S.Tabletop)||(Touch&&!xrWorkspace)||root?.panel==null||settings.renderMode!=PanelRenderMode.WorldSpace||root.resolvedStyle.visibility!=Visibility.Visible)return false;
            if(xrWorkspace&&XRPopoverRay(ray,out var popupPoint,out distance,out _,out _,out _))
            {if(S.rig.desktop||S.rig.Simulated)XRDesktopPointer(popupPoint,pressed);return true;}
            var plane=new Plane(panelObject.transform.forward,panelObject.transform.position);if(!plane.Raycast(ray,out distance)||distance<0)return false;
            var p=panelObject.transform.InverseTransformPoint(ray.GetPoint(distance));var size=document.worldSpaceSize;var point=new Vector2(p.x*500+size.x/2,-p.y*500+size.y/2);
            if(point.x<0||point.y<0||point.x>size.x||point.y>size.y)return false;
            bool blocked=modalOpen||CollectionOpen||MobileCategoryOpen||root.Query<VisualElement>().ToList().Any(e=>Visible(e)&&e.enabledInHierarchy&&
                (e is Button||e is Slider||e is TextField||e is Toggle||e is DropdownField||e.ClassListContains("screen-blocker"))&&
                WorkshopSpatialUI.ElementContains(root,e,point));
            // Native headset input is routed by XRI. This bridge is only for the Editor mouse.
            if(xrWorkspace){if(S.rig.desktop||S.rig.Simulated)XRDesktopPointer(point,pressed);}
            else if(pressed){var b=commands.Keys.FirstOrDefault(k=>Visible(k)&&k.enabledInHierarchy&&WorkshopSpatialUI.ElementBounds(root,k).Contains(point));if(b!=null)commands[b]();}
            return blocked;
        }
        void Update(){if(sharedWindowsOnly){TickSharedWindows();return;}if(xrWorkspace)TickXRResponsiveUI();else{timer+=Time.unscaledDeltaTime;if(timer>=.1f){timer=0;ApplySafeArea();Refresh();}}PollShortcuts();}
        void LateUpdate(){if(sharedWindowsOnly){if(root!=null)UpdateMotion();return;}if(root==null||!owner.FlightCamera)return;TickMaterialBrowser();UpdateMotion();PositionXRPopovers();TickHighlightSharing();root.Q("camera-fade").style.opacity=ReduceMotion?0:owner.FlightCamera.Fade;PositionSockets();HighlightSelection();}
        void OnApplicationFocus(bool focused){if(!focused){CancelMaterialGesture();if(xrWorkspace)ClearXRContactFeedback();}}
        void OnApplicationPause(bool paused){if(paused){StopFriendBrowse();CancelMaterialGesture();highlightCancel=true;StopHighlightPlayback();}else if(modalOpen&&root.Q("modal-dialog").ClassListContains("friends-dialog"))ResumeFriendBrowse();}
        void OnLocaleChanged(){if(root==null)return;Refresh();ClubLocaleView.ApplyTree(root);}
        void OnDestroy(){ReleaseEconomyPreview();StopFriendBrowse();ClubLocale.Changed-=OnLocaleChanged;CancelRankingIdentityFlow();ReleaseRankingSource();AbortHighlightExport();ReleaseHighlightView();if(materialBrowser!=null)EndBrowserGesture();ClearGhost();if(panelObject)Destroy(panelObject);if(settings&&!sharedWindowsOnly)Destroy(settings);}
    }
}
