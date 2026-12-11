using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // Native retained-mode world UI. No Canvas, GraphicRaycaster or render texture
    // is created by this presentation. The compatibility facade owns game commands.
    public sealed partial class XRToolkitWorkshopUI:MonoBehaviour
    {
        [Serializable]sealed class DocumentColliderReference{public Collider m_WorldSpaceCollider;}
        public sealed class Surface
        {
            public UIDocument Document;public VisualElement Root;public Vector2 Size;public Vector3 Offset;public Quaternion Rotation;public bool TableAligned;public bool Visible=true;
            public float IntroAt=-1,CloseAt,ExitAlpha=1;public bool Closing,InputReady=true,Passive;public Vector3 MotionOffset;public VisualElement Source;
            public Vector2 AuthoredSize;public Vector3 AuthoredScale;public bool ViewFitPending,ViewFitInside,WindowAnchored;public string ViewFitSource;
            public readonly List<VisualElement> Targets=new();
            public Transform Transform=>Document.transform;
        }
        XRWorkshopUI facade;XRWorkshopController Controller=>facade.Controller;WorkshopSession S=>Controller.Session;HeightWorkshop Club=>Controller.Club;XRTabletopWorkshop Table=>Controller.Table;
        PanelSettings settings;Transform anchor;StyleSheet sheet;readonly List<Surface> surfaces=new();
        readonly List<(VisualElement element,XRUIColorRole role,int kind)> themed=new();readonly List<VisualElement> targets=new();readonly Dictionary<int,XRPokeInteractor> captured=new();
        readonly List<XRToolkitScrollGesture> scrollGestures=new();
        XRPokeInteractor[] pokes;public int PointerDownCount {get;private set;}
        readonly Dictionary<string,Label> labels=new();public readonly Dictionary<string,Button> Buttons=new();public readonly Dictionary<string,int> Clicks=new();
        public Surface Popup {get;private set;}public Surface Result {get;private set;}
        public IReadOnlyList<Surface> Surfaces=>surfaces;public TextField ActiveInput {get;private set;}
        public bool PopoverOpen=>Popup!=null;public bool MaterialPopover {get;private set;}public bool ArchiveOpen {get;private set;}
        public bool MaterialsExpanded {get;private set;}public bool MenuExpanded {get;private set;}public bool QuickDetachMode {get;private set;}
        public bool PowerDragging=>waterArc?.Dragging==true||pressureArc?.Dragging==true;
        public bool ResultReady=>Club.FlightCamera.ResultsReady&&(!Table.Effects||Time.unscaledTime>=Table.Effects.BurstHoldUntil)||S.phase==SessionPhase.Result&&settlementArrivedAt>=0&&Time.unscaledTime-settlementArrivedAt>=2.5f;
        public bool ResultWindowOpen=>!TutorialActive&&!RoomMode&&!AvatarEditing&&Result!=null&&!Result.Closing&&S.phase==SessionPhase.Result&&ResultReady;
        // Catalog tags are contextual controls, not a full window. Full windows
        // own the entire UI/input layer, in both solo and network sessions.
        public bool WindowFocused=>RoomConnectionShowing||closingRoomVoice!=null||Popup!=null&&!MaterialPopover||ResultWindowOpen||RoomPhaseWindowOpen;
        Surface FocusWindow=>RoomConnectionShowing?roomConnectionSurface:Popup!=null&&!MaterialPopover?Popup:closingRoomVoice??(RoomPhaseWindowOpen?roomPhaseWindow:ResultWindowOpen?Result:null);
        public bool DesktopUIVisible=>!CarryingRoomRocket&&!WindowFocused&&(RoomMode?RoomControlsVisible:S.phase!=SessionPhase.Countdown&&S.phase!=SessionPhase.Flying&&!(S.phase==SessionPhase.Result&&!ResultReady));
        public FlightReport DisplayedResult {get;private set;}
        public bool MaterialCategoriesVisible=>MaterialsExpanded&&categories&&!rowChanging&&!rowEntering;public bool MaterialRowTransitioning=>rowChanging||rowEntering||pageSliding;
        public const int MaterialItemsPerPage=4;
        public int MaterialPage {get;private set;}public int MaterialPages=>Mathf.Max(1,Mathf.CeilToInt(MaterialCatalog.Count(d=>d.kind==Controller.Category)/(float)MaterialItemsPerPage));
        XRUIColorPalette lastPalette;int paletteRevision,libraryRevision,locale=-1;bool contrast,transparency,ready;float next;string state;
        Color Colour(XRUIColorRole role)=>facade.ActivePalette.Resolve(role,S.progress.data.uiHighContrast,S.progress.data.uiReduceTransparency);
        float PresentationScale=>Mathf.Clamp(S.progress.data.uiScale,1,1.5f)*XRDisplayPolicy.WorkspaceScale;
        public void Setup(XRWorkshopUI owner,Transform parent)
        {
            facade=owner;anchor=parent;sheet=Resources.Load<StyleSheet>("XRUI/XRToolkitWorkshop");
            settings=Instantiate(Club.flow.dashboard.GetComponent<WorkshopCRT>().GetComponent<UIDocument>().panelSettings);settings.name="MR tabletop · UI Toolkit";settings.renderMode=PanelRenderMode.WorldSpace;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;settings.targetTexture=null;JsonUtility.FromJsonOverwrite("{\"m_ColliderUpdateMode\":1}",settings);
            if(!Application.isEditor&&UnityEngine.XR.XRSettings.enabled)UnityEngine.XR.XRSettings.eyeTextureResolutionScale=XRDisplayPolicy.EyeResolutionScale(PlayerPrefs.GetInt("JRC.XR.HighQuality",1)!=0);
            pokes=S.rig.NativeOrigin.GetComponentsInChildren<XRPokeInteractor>(true);BuildBench();BindNotifications();ready=true;Refresh();
#if UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR
            gameObject.AddComponent<XRQuestUIDiagnostics>().Setup(this,S);
#endif
        }
        Surface NewSurface(string id,Vector2 size)
        {
            var go=new GameObject("UI Toolkit · "+id);go.layer=5;go.SetActive(false);go.transform.SetParent(transform,false);var doc=go.AddComponent<UIDocument>();doc.panelSettings=settings;doc.worldSpaceSize=size;doc.pivotReferenceSize=PivotReferenceSize.Layout;doc.pivot=Pivot.Center;doc.sortingOrder=30;go.transform.localScale=Vector3.one*.32f*PresentationScale;go.SetActive(true);
            var root=doc.rootVisualElement;root.name=id;root.AddToClassList("xrkit");root.pickingMode=PickingMode.Ignore;root.style.width=size.x;root.style.height=size.y;root.styleSheets.Add(sheet);WorkshopControlSkin.Apply(root,true);root.style.unityFontDefinition=FontDefinition.FromSDFFont(ClubLocaleFonts.UI);
            var hit=go.GetComponent<BoxCollider>();if(!hit)hit=go.AddComponent<BoxCollider>();hit.isTrigger=true;float scale=go.transform.lossyScale.z;hit.size=new Vector3(size.x/500,size.y/500,.05f/scale);hit.center=new Vector3(0,0,-.01f/scale);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new DocumentColliderReference{m_WorldSpaceCollider=hit}),doc);
            var touch=go.AddComponent<XRSimpleInteractable>();touch.enabled=false;touch.interactionLayers=~0;touch.colliders.Clear();touch.colliders.Add(hit);var depth=go.AddComponent<XRPokeFilter>();depth.pokeCollider=hit;depth.pokeInteractable=touch;depth.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData{pokeDirection=PokeAxis.Z,enablePokeAngleThreshold=false,interactionDepthOffset=.002f});
            var surface=new Surface{Document=doc,Root=root,Size=size};surfaces.Add(surface);go.AddComponent<XRToolkitDocumentFilter>().Setup(doc,touch,hand=>HitSurface(surface,hand.GetAttachTransform(null).position));touch.enabled=true;return surface;
        }
        void Show(Surface surface,bool visible)
        {
            if(visible&&FocusWindow!=null&&surface!=FocusWindow&&surface!=windowGuide)visible=false;
            if(surface.Visible==visible)return;surface.Visible=visible;surface.Root.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
            if(!visible)surface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();var hit=surface.Document.GetComponent<BoxCollider>();if(hit)hit.enabled=visible&&surface.InputReady;var touch=surface.Document.GetComponent<XRSimpleInteractable>();if(touch)touch.enabled=visible&&surface.InputReady;
        }
        void Remove(Surface surface)
        {
            if(surface==null)return;if(closingRoomVoice==surface)closingRoomVoice=null;centeredSlots.Remove(surface);foreach(var id in memberTiles.Where(p=>p.Value==surface).Select(p=>p.Key).ToArray())memberTiles.Remove(id);Forget(surface.Root);contentMotion.Remove(surface);surface.Document.gameObject.SetActive(false);Destroy(surface.Document.gameObject);surfaces.Remove(surface);
        }
        void Forget(VisualElement root)
        {
            ForgetMicroMotion(root);
            bool In(VisualElement e)=>e==root||root.Contains(e);
            foreach(var id in Buttons.Where(p=>In(p.Value)).Select(p=>p.Key).ToArray())Buttons.Remove(id);
            foreach(var id in labels.Where(p=>In(p.Value)).Select(p=>p.Key).ToArray())labels.Remove(id);
            themed.RemoveAll(p=>In(p.element));targets.RemoveAll(In);foreach(var surface in surfaces)surface.Targets.RemoveAll(In);
        }
        void Theme(VisualElement e,XRUIColorRole role,int kind=0){themed.Add((e,role,kind));Paint(e,role,kind);}
        void Paint(VisualElement e,XRUIColorRole role,int kind){var c=Colour(role);if(kind==0)e.style.color=c;else if(kind==1)e.style.backgroundColor=c;else{e.style.borderLeftColor=e.style.borderRightColor=e.style.borderTopColor=e.style.borderBottomColor=c;}e.MarkDirtyRepaint();}
        Label Text(VisualElement parent,string id,string text,int size=16,bool muted=false,XRUIColorRole? ink=null)
        {
            var label=new Label{name=id,pickingMode=PickingMode.Ignore,enableRichText=false};label.AddToClassList("copy");ClubLocaleView.Set(label,text);label.style.fontSize=size;parent.Add(label);Theme(label,ink??(muted?XRUIColorRole.WindowMuted:XRUIColorRole.WindowText));labels[id]=label;return label;
        }
        void Set(string id,string text){if(labels.TryGetValue(id,out var l))ClubLocaleView.Set(l,text);}
        Button Button(VisualElement parent,string id,string title,Action action,bool enabled=true,Button instance=null)
        {
            var b=instance??new Button();b.name=id;b.AddToClassList("control");ClubLocaleView.Set(b,title);parent.Add(b);Buttons[id]=b;b.SetEnabled(enabled);Theme(b,XRUIColorRole.WindowText);Theme(b,XRUIColorRole.WindowRule,2);
            var sheen=new VisualElement{pickingMode=PickingMode.Ignore};sheen.AddToClassList("interaction-sheen");b.Add(sheen);Theme(sheen,XRUIColorRole.WindowIcon,1);Theme(b,XRUIColorRole.WindowSection,1);
            b.clickable=new XRNearClickable(()=>{if(!b.enabledInHierarchy)return;if(Popup==null||!Popup.Root.Contains(b))sourceButton=b;Clicks[id]=Clicks.GetValueOrDefault(id)+1;int audio=S.feedback.AudioEventCount;action();if(S.feedback.AudioEventCount==audio)S.feedback.UIAudio(UICue(id));});Track(b);return b;
        }
        void MakePrimary(Button button)
        {
            themed.RemoveAll(t=>t.element==button);button.AddToClassList("primary-action");Theme(button,XRUIColorRole.ActionText);Theme(button,XRUIColorRole.Action,1);Theme(button,XRUIColorRole.Action,2);
        }
        void SkinValueSlider(Slider slider)
        {
            WorkshopControlSkin.ApplySlider(slider);Theme(slider,XRUIColorRole.WindowText);
            var rail=slider.Q(className:"unity-base-slider__tracker");var fill=slider.Q(className:"unity-base-slider__fill");var knob=slider.Q(className:"unity-base-slider__dragger");
            if(rail!=null)Theme(rail,XRUIColorRole.Track,1);if(fill!=null)Theme(fill,XRUIColorRole.Progress,1);if(knob!=null){Theme(knob,XRUIColorRole.Thumb,1);Theme(knob,XRUIColorRole.WindowRule,2);}
            var input=slider.Q("unity-text-input");if(input!=null)SkinSpatialControl(input);var numeric=slider.Q<FloatField>();if(numeric!=null)SkinSpatialControl(numeric);foreach(var line in slider.Query(className:"club-grip-line").ToList())Theme(line,XRUIColorRole.WindowInput,1);
        }
        void Track(VisualElement element)
        {
            SkinSpatialControl(element);
            if(element is Slider slider&&slider.GetFirstAncestorOfType<Scroller>()==null)SkinValueSlider(slider);
            targets.Add(element);var surface=surfaces.First(s=>s.Root==element||s.Root.Contains(element));surface.Targets.Add(element);
            if(element is Button button&&button.clickable is XRNearClickable click)
            {
                click.ReleaseDepth=id=>{if(!this||!surface.Document)return null;var hand=ResolvePointer(id);if(!hand||!S.rig.IsInteractorTracked(hand.transform))return null;return Vector3.Dot(hand.GetAttachTransform(null).position-surface.Transform.position,-surface.Transform.forward);};
                click.ContactDepth=id=>{
                var hand=ResolvePointer(id);if(!hand||!S.rig.IsInteractorTracked(hand.transform)||!surface.Visible||surface.Closing||!HeightWorkshopUI.Visible(element))return null;
                var p=surface.Transform.InverseTransformPoint(hand.GetAttachTransform(null).position);
                var pixels=new Vector2(p.x*500+surface.Size.x*.5f,surface.Size.y*.5f-p.y*500);
                if(!element.ContainsPoint(surface.Root.ChangeCoordinatesTo(element,pixels)))return null;
                return Vector3.Dot(hand.GetAttachTransform(null).position-surface.Transform.position,-surface.Transform.forward);
                };
            }
            element.RegisterCallback<PointerDownEvent>(e=>{if(e.pointerId>=PointerId.trackedPointerIdBase&&!surface.Document.GetComponent<XRToolkitDocumentFilter>().AllowsPress(ResolvePointer(e.pointerId))){e.StopImmediatePropagation();return;}if(XRToolkitScrollGesture.BlockPress(e.pointerId)){e.StopImmediatePropagation();return;}CaptureOwner(element,e.pointerId,e.localPosition);},TrickleDown.TrickleDown);element.RegisterCallback<PointerUpEvent>(e=>captured.Remove(e.pointerId));element.RegisterCallback<PointerCaptureOutEvent>(e=>captured.Remove(e.pointerId));
            InstallControlMotion(element);
        }
        void CaptureOwner(VisualElement element,int pointer,Vector3 local)
        {
            if(pointer<PointerId.trackedPointerIdBase)return;PointerDownCount++;
            var surface=surfaces.FirstOrDefault(s=>s.Root==element||s.Root.Contains(element));if(surface==null)return;var p=surface.Root.WorldToLocal(element.LocalToWorld(local));
            var world=surface.Transform.TransformPoint(new Vector3((p.x-surface.Size.x*.5f)/500,(surface.Size.y*.5f-p.y)/500,0));
            XRPokeInteractor owner=ResolvePointer(pointer);if(owner){captured[pointer]=owner;return;}float best=float.PositiveInfinity;foreach(var poke in pokes){if(!poke||!poke.isActiveAndEnabled)continue;float distance=(poke.GetAttachTransform(null).position-world).sqrMagnitude;if(distance<best){best=distance;owner=poke;}}if(owner)captured[pointer]=owner;
        }
        XRPokeInteractor ResolvePointer(int pointer)
        {foreach(var poke in pokes)if(poke&&UnityEngine.XR.Interaction.Toolkit.UI.XRUIToolkitManager.IsPointer(poke,pointer))return poke;return captured.GetValueOrDefault(pointer);}
        TextField Input(VisualElement parent,string id,string value,string label=null)
        {
            var field=new TextField(label){name=id,value=value??"",maxLength=id=="import-code"?65536:24};field.AddToClassList("entry");parent.Add(field);Track(field);Theme(field,XRUIColorRole.WindowText);Theme(field,XRUIColorRole.WindowRule,2);
            var input=field.Q(className:"unity-text-input");if(input!=null){Theme(input,XRUIColorRole.WindowText);Theme(input,XRUIColorRole.WindowRule,2);}
            field.RegisterCallback<ClickEvent>(_=>{ActiveInput=field;Table.Workspace.OpenKeyboard(field);});return field;
        }
        ScrollView Body(Surface surface)
        {
            var scroll=new ScrollView(ScrollViewMode.Vertical){name="window-body"};scroll.AddToClassList("body");scroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;scroll.verticalScrollerVisibility=ScrollerVisibility.Auto;scroll.touchScrollBehavior=ScrollView.TouchScrollBehavior.Clamped;scroll.scrollDecelerationRate=0;surface.Root.Add(scroll);Track(scroll);scrollGestures.Add(new XRToolkitScrollGesture(scroll,surface.Root,surface.Transform,ResolvePointer,f=>S.rig.IsInteractorTracked(f.transform),()=>surface.Visible&&!surface.Closing));
            return scroll;
        }
        static bool Visible(VisualElement e){for(var p=e;p!=null;p=p.parent)if(p.resolvedStyle.display==DisplayStyle.None||p.resolvedStyle.visibility==Visibility.Hidden)return false;return e.panel!=null;}
        public Vector3 WorldPoint(VisualElement element)
        {
            var surface=surfaces.First(s=>s.Root==element||s.Root.Contains(element));var p=surface.Root.WorldToLocal(element.LocalToWorld(element.contentRect.center));return surface.Transform.TransformPoint(new Vector3((p.x-surface.Size.x*.5f)/500,(surface.Size.y*.5f-p.y)/500,0));
        }
        public bool IsReady(VisualElement element){var s=surfaces.FirstOrDefault(p=>p.Root==element||p.Root.Contains(element));return s!=null&&s.Visible&&s.InputReady&&!s.Closing&&element.enabledInHierarchy;}
        public Vector3 ButtonWorldPoint(string id)=>Buttons.TryGetValue(id,out var b)&&b.panel!=null?WorldPoint(b):Vector3.zero;
        public bool BlocksObjectInteraction(XRPokeInteractor finger)
        {
            if(!finger||!S.rig.IsInteractorTracked(finger.transform))return false;if(XRToolkitScrollGesture.OwnsHand(finger)||captured.Values.Any(owner=>owner==finger))return true;
            var point=finger.GetAttachTransform(null).position;
            foreach(var surface in surfaces)if(!surface.Passive&&surface!=ringSurface&&HitSurface(surface,point))return true;return false;
        }
        bool HitSurface(Surface surface,Vector3 point)
        {
            if(surface==ringSurface&&!ring.Dragging&&Table.Assembly.NearMountedPart(point))return false;
            if(!surface.Visible||!surface.InputReady||surface.Closing||surface.IntroAt>=0||!surface.Document.gameObject.activeInHierarchy)return false;var local=surface.Transform.InverseTransformPoint(point);float distance=local.z*surface.Transform.lossyScale.z;if(distance<-.045f||distance>.025f)return false;
            var p=new Vector2(local.x*500+surface.Size.x*.5f,-local.y*500+surface.Size.y*.5f);var world=surface.Root.LocalToWorld(p);
            foreach(var target in surface.Targets)
            {
                if(!Visible(target)||!target.enabledInHierarchy)continue;if(!target.ContainsPoint(target.WorldToLocal(world)))continue;
                bool clipped=false;for(var parent=target.parent;parent!=surface.Root&&parent!=null;parent=parent.parent)if((parent.style.overflow.value==Overflow.Hidden||parent.ClassListContains("unity-scroll-view__content-viewport"))&&!parent.ContainsPoint(parent.WorldToLocal(world))){clipped=true;break;}
                if(!clipped)return true;
            }
            return false;
        }
        public Surface Window(string title,float height=540,float width=480,bool material=false)
        {
            Pose? prior=Popup!=null&&!MaterialPopover?new Pose(Popup.Transform.position,Popup.Transform.rotation):null;ClosePopover();Popup=NewSurface("window",new Vector2(width,height));MaterialPopover=material;Popup.Root.AddToClassList("window");Theme(Popup.Root,XRUIColorRole.WindowSurface,1);Theme(Popup.Root,XRUIColorRole.WindowRule,2);
            var head=S.rig.view.transform;Popup.Transform.SetPositionAndRotation(prior?.position??head.TransformPoint(Vector3.forward*.42f),WithoutRoll(prior?.rotation??head.rotation));Popup.Transform.localScale*=.82f;Popup.WindowAnchored=prior.HasValue;
            var heading=new VisualElement();heading.AddToClassList("heading");Popup.Root.Add(heading);Text(heading,"popover-title",title,21);var close=Button(heading,"popover-close","",ClosePopover);close.AddToClassList("close");var icon=new HeightIcon("close");icon.AddToClassList("close-icon");close.Add(icon);Theme(icon,XRUIColorRole.WindowIcon);Rule(Popup.Root,"window-heading-rule");FrameWindow(Popup);return Popup;
        }
        public void ClosePopover(){ArchiveOpen=false;MaterialPopover=false;ActiveInput=null;captured.Clear();if(Popup==mobileSurface){CloseMobileChoices();Popup=null;mobileUI?.CloseSharedWindows();if(mobileSurface!=null)Show(mobileSurface,false);}else if(Popup!=null){var old=Popup;Popup=null;Dismiss(old);}Table.Workspace.CloseKeyboard();}
        public void Information(string title,string text)=>OpenMobileDialog(view=>view.OpenSharedInformation(title,text));
        public void Confirm(string title,string copy,Action action,string confirmLabel="确认")
        {
            OpenMobileDialog(view=>view.OpenSharedConfirmation(title,copy,confirmLabel,action));
            // Retain the public MR command key while using the shipped mobile dialog.
            if(Buttons.TryGetValue("modal-confirm",out var confirm)){Buttons["confirm"]=confirm;confirm.clicked+=()=>Clicks["confirm"]=Clicks.GetValueOrDefault("confirm")+1;}
        }
        void Section(VisualElement parent,string title,string id,string text,XRUIColorRole? ink=null){if(string.IsNullOrEmpty(text))return;var section=new VisualElement();section.AddToClassList("detail-section");parent.Add(section);Rule(section,id+"-rule");Text(section,id+"-heading",title,15).AddToClassList("section");Text(section,id,text,15,true,ink);}
        public void Refresh()
        {
            if(!ready||S.progress==null||Table.Spatial==null)return;ObserveSettlement();RefreshRoomConnection();RefreshTheme();RefreshRoomPhases();RefreshBench();SyncMaterialTag();RefreshResult();SyncMobileVisibility();RefreshRoomVoice();RefreshTutorial();RefreshFreeRoomPlacement();ApplyWindowFocus();
        }
        void ApplyWindowFocus()
        {
            var focus=FocusWindow;if(focus==null)return;
            foreach(var surface in surfaces)if(surface!=focus&&surface!=windowGuide&&!surface.Closing)Show(surface,false);
            ClearPartApproach();if(goalTether)goalTether.enabled=false;
        }
        void RefreshTheme()
        {
            XRAvatarAssembly.ReduceMotion=S.progress.data.uiReduceMotion;
            var palette=facade.ActivePalette;int rev=facade.PaletteLibrary?facade.PaletteLibrary.Revision:0;
            if(lastPalette==palette&&paletteRevision==palette.Revision&&libraryRevision==rev&&contrast==S.progress.data.uiHighContrast&&transparency==S.progress.data.uiReduceTransparency&&locale==ClubLocale.Generation)return;
            lastPalette=palette;paletteRevision=palette.Revision;libraryRevision=rev;contrast=S.progress.data.uiHighContrast;transparency=S.progress.data.uiReduceTransparency;locale=ClubLocale.Generation;
            foreach(var item in themed)Paint(item.element,item.role,item.kind);RefreshTextSelectionColours();foreach(var surface in surfaces){ClubLocaleView.ApplyTree(surface.Root);surface.Root.EnableInClassList("reduced-motion",S.progress.data.uiReduceMotion);surface.Document.GetComponent<XRToolkitTagTether>()?.SetTint(Colour(XRUIColorRole.WindowIcon));foreach(var tag in surface.Root.Query<XRToolkitPriceTag>().ToList())tag.MarkDirtyRepaint();}waterArc?.MarkDirtyRepaint();pressureArc?.MarkDirtyRepaint();ring?.RefreshAppearance();foreach(var plot in surfaces.SelectMany(s=>s.Root.Query<FlightComparisonPlot>().ToList()))plot.ApplyPalette(palette,contrast,transparency);if(mobileUI){mobileSelected.Clear();SyncMobileTree();}if(AvatarEditing)RefreshAvatarSelection();
        }
        void CancelLostPointers()
        {
            int lost=-1;foreach(var pair in captured)if(!pair.Value||!pair.Value.isActiveAndEnabled||!S.rig.IsInteractorTracked(pair.Value.transform)){lost=pair.Key;break;}
            if(lost<0)return;foreach(var target in targets)if(target.HasPointerCapture(lost))target.ReleasePointer(lost);captured.Remove(lost);
        }
        void Update(){if(!ready||!facade||Table.Spatial==null)return;for(int i=scrollGestures.Count-1;i>=0;i--){var gesture=scrollGestures[i];gesture.Tick(Time.unscaledDeltaTime);if(!gesture.Attached)scrollGestures.RemoveAt(i);}CancelLostPointers();TickRokidMenuPlacement();TickWalletFeedback();AnimatePresentation();TickMicroMotion();TickResultRewardAudio();AnimateCenteredTiles();AnimateRow();if(roomConnectionSurface!=null&&roomConnectionSurface.Visible)roomConnectionSpinner?.MarkDirtyRepaint();SyncMaterialTag();TickMemberVoiceTooltip();RefreshPartApproach();PositionAssemblyGoal();PositionWallet();PositionTutorial();TickNotification();if(!XRDisplayPolicy.PicoDevice)TickWindowGuide();if(Time.unscaledTime<next)return;next=Time.unscaledTime+.05f;Refresh();}
        void LateUpdate()
        {
            UpdateFriendsWindowDepth();
            if(XRDisplayPolicy.PicoDevice&&ready&&facade&&Table.Spatial!=null)TickWindowGuide();
        }
        void OnDestroy(){DisposeNotifications();EndAvatarEditing(false);DisposeAssemblyGoal();DisposeTutorial();DisposePartApproach();foreach(var s in surfaces.ToArray())Remove(s);if(mobileUI)Destroy(mobileUI);if(friendsWindowDepthMesh)Destroy(friendsWindowDepthMesh);if(friendsWindowDepthMaterial)Destroy(friendsWindowDepthMaterial);if(settings)Destroy(settings);}
    }
}
