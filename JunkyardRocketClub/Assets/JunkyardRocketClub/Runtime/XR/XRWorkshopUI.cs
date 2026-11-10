using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub
{
    // Game-command facade. MR sessions instantiate XRToolkitWorkshopUI only.
    // Legacy widget members remain for archived Editor diagnostics, never rendering.
    public sealed partial class XRWorkshopUI:MonoBehaviour
    {
        public XRWorkshopController Controller {get;private set;}
        public Canvas Surface {get;private set;}
        public Canvas Popover {get;private set;}
        public bool PopoverOpen=>Toolkit?Toolkit.PopoverOpen:Popover&&Popover.gameObject.activeSelf;
        bool legacyMaterialPopover;public bool MaterialPopover {get=>Toolkit?Toolkit.MaterialPopover:legacyMaterialPopover;private set=>legacyMaterialPopover=value;}
        bool legacyArchiveOpen;public bool ArchiveOpen {get=>Toolkit?Toolkit.ArchiveOpen:legacyArchiveOpen;private set=>legacyArchiveOpen=value;}
        public IReadOnlyDictionary<string,Button> Buttons=>buttons;
        public IReadOnlyDictionary<string,Slider> Sliders=>sliders;
        public TMP_InputField ActiveInput {get;private set;}
        readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
        readonly Dictionary<string,Slider> sliders=new Dictionary<string,Slider>();
        readonly Dictionary<string,string> textSources=new Dictionary<string,string>();
        readonly Dictionary<string,TMP_Text> labels=new Dictionary<string,TMP_Text>();
        readonly Dictionary<Button,RectTransform> buttonAnchors=new Dictionary<Button,RectTransform>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        RectTransform materials,phasePanel,popup;ScrollRect materialScroll;TMP_Text wallet,status;Button primary;RectTransform sourceAnchor;
        string phaseKey="";float next;int locale=-1;bool ready,categoryOpen;
        bool HighContrast=>Controller&&S.progress!=null&&S.progress.data.uiHighContrast;
        Color Ink=>ColorFor(XRUIColorRole.Text);Color Paper=>Ink;Color Gold=>ColorFor(XRUIColorRole.Action);Color Muted=>ColorFor(XRUIColorRole.SecondaryText);
        HeightWorkshop Club=>Controller.Club;WorkshopSession S=>Controller.Session;XRTabletopWorkshop Table=>Controller.Table;
        Material glassMaterial;RectTransform utilityDock;
        readonly Dictionary<TMP_Text,XRUIColorRole> textRoles=new Dictionary<TMP_Text,XRUIColorRole>();
        public XRToolkitWorkshopUI Toolkit {get;private set;}
        public void Setup(XRWorkshopController controller,Transform anchor)
        {Controller=controller;InitializePalette();Toolkit=gameObject.AddComponent<XRToolkitWorkshopUI>();Toolkit.Setup(this,anchor);}
        void SetupLegacyUGUI(XRWorkshopController controller,Transform anchor)
        {
            Controller=controller;InitializePalette();var shader=Resources.Load<Shader>("XRSpatialGlass");
            if(!shader)throw new InvalidOperationException("XRSpatialGlass shader is missing.");
            glassMaterial=new Material(shader){name="XR spatial glass · shared"};owned.Add(glassMaterial);
            Surface=CreateCanvas("XR UI · material surface",anchor,new Vector2(1100,620));
            Surface.transform.localPosition=Vector3.zero;Surface.transform.localRotation=Quaternion.identity;
            BuildRadialLayout();
            ShowMaterials();ready=true;RefreshNow();
        }
        Canvas CreateCanvas(string name,Transform parent,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));var rect=(RectTransform)go.transform;rect.SetParent(parent,false);rect.sizeDelta=size;rect.localScale=Vector3.one*.00064f*Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=Controller.Session.rig.view;canvas.sortingOrder=25;canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.TexCoord2|AdditionalCanvasShaderChannels.TexCoord3|AdditionalCanvasShaderChannels.Normal|AdditionalCanvasShaderChannels.Tangent;
            var ray=go.AddComponent<TrackedDeviceGraphicRaycaster>();ray.checkFor3DOcclusion=false;ray.checkFor2DOcclusion=false;
            // Fingers naturally pass a few millimetres through a virtual surface.
            // Keep native poke/capture alive during that follow-through instead
            // of culling the graphic as soon as the fingertip crosses its plane.
            ray.ignoreReversedGraphics=false;RegisterInputCanvas(canvas);return canvas;
        }
        RectTransform Rect(Transform parent,string name,Vector2 at,Vector2 size)
        {var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=parent is RectTransform owner?owner.pivot:Vector2.one*.5f;r.pivot=Vector2.one*.5f;r.anchoredPosition=at;r.sizeDelta=size;return r;}
        RectTransform Box(Transform parent,string name,Vector2 at,Vector2 size,Color color,bool hit=true)
        {var r=Rect(parent,name,at,size);var image=r.gameObject.AddComponent<XRSpatialUISurface>();image.material=glassMaterial;image.color=color;image.Radius=name=="Track"?5:name=="Handle"?30:name=="Popover card"?30:Mathf.Min(size.y*.5f,32);image.Container=name=="XR materials"||name=="XR phase content"||name=="XR utility dock"||name=="Popover card";image.ColorRole=image.Container?XRUIColorRole.Surface:name=="Track"?XRUIColorRole.Track:name=="Handle"?XRUIColorRole.Thumb:name=="Progress"?XRUIColorRole.Progress:name=="Replay event marker"?XRUIColorRole.EventMarker:XRUIColorRole.Control;image.WhiteOutline=!image.Container&&name!="Track"&&name!="Handle"&&name!="Progress"&&name!="Replay event marker";image.Contrast=Opaque;image.raycastTarget=hit;if(IsWindow(parent)){image.Refined=true;image.StrokeWidth=.65f;image.Radius=image.Container?18:Mathf.Min(12,size.y*.5f);image.ColorRole=image.Container?XRUIColorRole.WindowSurface:name=="Track"?XRUIColorRole.Track:name=="Handle"?XRUIColorRole.Thumb:XRUIColorRole.WindowControl;image.color=ColorFor(image.ColorRole);}return r;}
        TMP_Text MakeText(Transform parent,string id,string text,Vector2 at,Vector2 size,int fontSize,XRUIColorRole role=XRUIColorRole.Text)
        {if(IsWindow(parent)){fontSize=WindowFontSize(fontSize);role=WindowTextRole(role);}var r=Rect(parent,id,at,size);var label=r.gameObject.AddComponent<TextMeshProUGUI>();label.font=Table.RuntimeFont?Table.RuntimeFont:ClubLocaleFonts.TMP;label.fontSize=fontSize;label.fontStyle=FontStyles.Normal;label.fontWeight=FontWeight.Regular;label.color=ColorFor(role);label.text=ClubLocale.Translate(text??"");label.alignment=TextAlignmentOptions.MidlineLeft;label.textWrappingMode=TextWrappingModes.Normal;label.raycastTarget=false;label.margin=IsWindow(parent)?new Vector4(2,1,2,1):new Vector4(8,2,8,2);labels[id]=label;textSources[id]=text??"";textRoles[label]=role;return label;}
        Button MakeButton(Transform parent,string id,string title,Action action,Vector2 at,Vector2 size)
        {
            var r=Box(parent,id,at,size,ControlFill);var button=r.gameObject.AddComponent<Button>();button.targetGraphic=r.GetComponent<XRSpatialUISurface>();button.transition=Selectable.Transition.None;button.navigation=new Navigation{mode=Navigation.Mode.None};
            var label=MakeText(r,id+"-label",title,Vector2.zero,size-new Vector2(8,4),21,XRUIColorRole.Text);label.alignment=TextAlignmentOptions.Center;label.fontWeight=IsWindow(parent)?FontWeight.Regular:FontWeight.Medium;label.margin=new Vector4(2,0,2,0);
            var feedback=r.gameObject.AddComponent<XRUGUIButtonFeedback>();feedback.Setup(r.GetComponent<XRSpatialUISurface>(),button);StyleButton(button);
            button.onClick.AddListener(()=>{if(!button.interactable)return;if(!Popover||!r.IsChildOf(Popover.transform))sourceAnchor=r;S.feedback.UIAudio();action();});buttons[id]=button;return button;
        }
        void ForgetControls(Transform parent)
        {foreach(var b in parent.GetComponentsInChildren<Button>(true)){if(buttons.TryGetValue(b.name,out var tracked)&&tracked==b)buttons.Remove(b.name);}foreach(var slider in parent.GetComponentsInChildren<Slider>(true))sliders.Remove(slider.name);foreach(var label in parent.GetComponentsInChildren<TMP_Text>(true)){textRoles.Remove(label);if(labels.TryGetValue(label.name,out var current)&&current==label){labels.Remove(label.name);textSources.Remove(label.name);}}}
        void Clear(Transform parent)
        {ForgetControls(parent);foreach(Transform child in parent){child.gameObject.SetActive(false);Destroy(child.gameObject);}}
        void SetText(string id,string text){textSources[id]=text;if(labels.TryGetValue(id,out var label)&&label&&label.text!=text)label.text=ClubLocale.Translate(text);}
        public void ShowMaterials()
        {if(Toolkit){Toolkit.ShowMaterials();return;}
            if(!materials||S.progress==null)return;
            SwitchMaterialRow(false);
        }
        public void RefreshOwnership()
        {if(Toolkit){Toolkit.Refresh();return;}foreach(var definition in S.shop.catalog)if(labels.TryGetValue("material-access-"+definition.id,out var label)&&label)SetText(label.name,S.progress.Owns(definition)?"已拥有 · 可取用":S.progress.HasPartAccess(definition)?S.progress.UnlockPrice(definition)+" 金币":S.progress.PartAccessText(definition));}
        void BeginPopover(string title,RectTransform anchor=null,float height=360,float width=480,bool centered=true)
        {
            Pose? previousPose=centered&&Popover&&!MaterialPopover?new Pose(((RectTransform)Popover.transform).TransformPoint(((RectTransform)Popover.transform).rect.center),Popover.transform.rotation):null;
            ClosePopover();sourceAnchor=anchor?anchor:sourceAnchor;Popover=CreateCanvas("XR UI · local popover",Surface.transform.parent,new Vector2(width,height));Popover.sortingOrder=35;
            Popover.transform.localScale*=.82f;
            var root=(RectTransform)Popover.transform;root.pivot=new Vector2(.5f,0);root.localRotation=Surface.transform.localRotation*Quaternion.Euler(-55,0,0);
            if(centered||S.phase==SessionPhase.Result)
            {var head=S.rig.view.transform;root.rotation=previousPose?.rotation??head.rotation;root.position=(previousPose?.position??head.TransformPoint(new Vector3(0,0,.42f)))-root.up*(height*root.lossyScale.y*.5f);}
            else PositionLocalPopover(root,sourceAnchor);
            popup=Box(root,"Popover card",new Vector2(0,height*.5f),new Vector2(width,height),Glass,true);
            var heading=MakeText(popup,"popover-title",title,new Vector2(-18,height*.5f-27),new Vector2(width-72,40),width<400?20:23,XRUIColorRole.Text);heading.fontWeight=FontWeight.Medium;
            var close=MakeButton(popup,"popover-close","",ClosePopover,new Vector2(width*.5f-30,height*.5f-27),new Vector2(44,44));close.GetComponent<XRSpatialUISurface>().QuietOutline=true;var closeIcon=Rect(close.transform,"Close icon",Vector2.zero,new Vector2(18,18)).gameObject.AddComponent<XRSpatialUIIcon>();closeIcon.Symbol="close";closeIcon.color=ColorFor(XRUIColorRole.WindowIcon);closeIcon.raycastTarget=false;WindowRule(popup,"Window header divider",height*.5f-53,width-48);MaterialPopover=false;ArchiveOpen=false;
        }
        public void ClosePopover()
        {if(Toolkit){Toolkit.ClosePopover();return;}
            StopRoomWindow();MaterialPopover=false;ArchiveOpen=false;categoryOpen=false;ResetHoverPreview();
            if(Popover)
            {
                var old=Popover;Popover=null;var tether=old.GetComponent<XRTagTether>();
                if(tether){ForgetControls(old.transform);tether.Dismiss();}else{Clear(old.transform);old.gameObject.SetActive(false);Destroy(old.gameObject);}
            }
            ActiveInput=null;Table.Workspace?.CloseKeyboard();
        }
        public void ShowCategories()
        {if(Toolkit){Toolkit.ShowCategories();return;}
            Controller.CancelSelection();SwitchMaterialRow(true);
        }
        public void ShowMaterial(RocketPartDefinition definition,RectTransform anchor)
        {if(Toolkit){Toolkit.Material(definition);return;}
            bool quantity=definition.kind==PartKind.Fin||definition.kind==PartKind.Weight;float height=quantity?204:148;
            BeginMaterialTag(definition.title,anchor,height);
            MakeText(popup,"material-parameters",XRMaterialCard.Parameters(definition),new Vector2(0,height*.5f-63),new Vector2(242,28),17,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
            if(quantity)for(int i=1;i<=4;i++)
            {
                int count=i;var choice=MakeButton(popup,"quantity-"+i,i.ToString(),()=>Controller.SetQuantity(count),new Vector2(-93+(i-1)*62,-4),new Vector2(42,42));
                var surface=choice.GetComponent<XRSpatialUISurface>();surface.Circular=true;surface.WhiteOutline=true;surface.SetVerticesDirty();StyleButton(choice,Controller.Quantity==count);
            }
            var info=MakeButton(popup,"material-info","i",()=>ShowMaterialDetails(definition,anchor),new Vector2(108,height*.5f-25),new Vector2(42,42));info.GetComponent<XRSpatialUISurface>().Circular=true;
            MakeButton(popup,"material-select",S.progress.Owns(definition)?"取用":S.progress.HasPartAccess(definition)?"解锁 · "+S.progress.UnlockPrice(definition)+" 币":"解锁条件",()=>Controller.ChooseMaterial(),new Vector2(34,-height*.5f+28),new Vector2(172,44));
        }
        void BeginMaterialTag(string title,RectTransform anchor,float height)
        {
            ClosePopover();sourceAnchor=anchor?anchor:sourceAnchor;Popover=CreateCanvas("XR material · tethered price tag",Surface.transform.parent,new Vector2(276,height));Popover.sortingOrder=35;Popover.transform.localScale*=.82f;
            var root=(RectTransform)Popover.transform;root.pivot=new Vector2(.5f,0);PositionLocalPopover(root,sourceAnchor);
            popup=Rect(root,"Material price tag",new Vector2(0,height*.5f),new Vector2(276,height));var tag=popup.gameObject.AddComponent<XRPriceTagGraphic>();TrackWindowGraphic(tag,XRUIColorRole.WindowSurface);
            MakeText(popup,"popover-title",title,new Vector2(-20,height*.5f-25),new Vector2(190,36),20,XRUIColorRole.Text).fontWeight=FontWeight.Medium;
            Popover.gameObject.AddComponent<XRTagTether>().Setup(sourceAnchor,tag);MaterialPopover=true;ArchiveOpen=false;
        }
        void ShowMaterialDetails(RocketPartDefinition definition,RectTransform anchor)
        {
            BeginMaterialTag(definition.title,anchor,288);
            MakeText(popup,"material-description",definition.description,new Vector2(0,18),new Vector2(242,145),18,XRUIColorRole.Text);
            MakeButton(popup,"material-info-back","返回",()=>ShowMaterial(definition,anchor),new Vector2(0,-108),new Vector2(172,44));
        }
        public void ShowInformation(string title,string text)
        {if(Toolkit){Toolkit.Information(title,text);return;}BeginPopover(title);MakeText(popup,"information",text,new Vector2(0,-2),new Vector2(440,235),19,XRUIColorRole.Text);}
        public void Confirm(string title,string text,Action action,string confirmLabel="确认")
        {if(Toolkit){Toolkit.Confirm(title,text,action,confirmLabel);return;}BeginPopover(title,null,310,480,true);MakeText(popup,"confirm-copy",text,new Vector2(0,5),new Vector2(430,145),20,XRUIColorRole.Text);MakeButton(popup,"confirm",confirmLabel,()=>{ClosePopover();action();},new Vector2(0,-105),new Vector2(420,62));}
        public Vector3 ButtonWorldPoint(string id)=>Toolkit?Toolkit.ButtonWorldPoint(id):buttons.TryGetValue(id,out var b)&&b?b.transform.position:Vector3.zero;
        public void RefreshNow(){if(Toolkit){Toolkit.Refresh();return;}if(!ready)return;RefreshState();}
        void Update(){if(!ready||!Controller.Table||S.progress==null)return;UpdateMaterialPreview();TickMobileWindows();if(Time.unscaledTime>=next){next=Time.unscaledTime+.05f;RefreshState();}if(Table.Reviewing&&sliders.TryGetValue("replay-time",out var replay)&&replay&&!replay.GetComponent<XRUGUISliderGesture>().Dragging)replay.SetValueWithoutNotify(Table.Duration>0?Table.ReviewTime/Table.Duration:0);}
        void RefreshState()
        {
            if(S.progress==null)return;
            RefreshPaletteIfNeeded();
            SetText("points-label",S.progress.data.coins.ToString());wallet.color=Ink;
            SetText("notice",S.phase==SessionPhase.Countdown?"倒计时 · 轻触中央取消":Table.Spatial?.PlacementHint??(string.IsNullOrWhiteSpace(S.Notice)?"按住圆环 · 滑动旋转":S.Notice));float desired=.00064f*Mathf.Clamp(S.progress.data.uiScale,1,1.5f);if(!Mathf.Approximately(Surface.transform.localScale.x,desired))Surface.transform.localScale=Vector3.one*desired;
            string key=S.phase+"/"+Club.Step+"/"+Table.Reviewing+"/"+ResultPresentationReady;
            if(key!=phaseKey){phaseKey=key;ClosePopover();RebuildPhase();}RefreshResultData();
            primary.interactable=Club.PrimaryAvailable&&!Controller.InputBlocked&&!Table.Spatial?.Held&&!PowerDragging;
            SetText("primary-label",S.phase==SessionPhase.Result?"查看结果":S.phase==SessionPhase.Countdown?"取消倒数":Club.PrimaryText.Replace("→","").Trim());
            SetText("live-height",(S.phase==SessionPhase.Result?S.lastHeight:Mathf.Max(0,S.LiveHeight)).ToString("F1")+" m");SetText("countdown",Mathf.CeilToInt(S.CountdownRemaining).ToString());
            SetText("review-clock",Table.ReviewTime.ToString("F1")+" / "+Table.Duration.ToString("F1")+" 秒");SetText("replay-toggle-label",Table.Playing?"暂停":"播放");
            UpdateRadialVisibility();RefreshSelectionStyles();
            if(locale!=ClubLocale.Generation){locale=ClubLocale.Generation;foreach(var item in labels)if(item.Value){item.Value.font=Table.RuntimeFont?Table.RuntimeFont:ClubLocaleFonts.TMP;if(textSources.TryGetValue(item.Key,out var source))item.Value.text=ClubLocale.Translate(source);}}
        }
        void OnDestroy(){DisposeRoomBrowser();if(Surface)Destroy(Surface.gameObject);if(Popover)Destroy(Popover.gameObject);foreach(var item in owned)if(item)Destroy(item);}
    }
    public sealed class XRUGUISliderGesture:MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IEndDragHandler
    {public bool Dragging {get;private set;}public Action Commit;public void OnPointerDown(PointerEventData e){Dragging=true;}public void OnPointerUp(PointerEventData e){Dragging=false;Commit?.Invoke();}public void OnEndDrag(PointerEventData e){Dragging=false;Commit?.Invoke();}void OnDisable(){Dragging=false;}}
}
