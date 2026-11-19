using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using Unity.XR.CoreUtils;
using JunkyardRocketClub.Multiplayer;
using XRObserver;
using XRObserver.Discovery;

namespace JunkyardRocketClub
{
    public sealed class XRPhoneObserver:MonoBehaviour
    {
        public UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline;
        public WorkshopAssets assets;public XROrigin origin;public PanelSettings panel;
        RocketPartDefinition[] catalog;ObserverDiscovery discovery;ObserverViewer viewer;JrcWorkshopReference tracker;JrcObserverPresentation visual;ObserverVisualCatalog content;
        VisualElement overlay,sheet,roomList,form,header;ScrollView joinScroll;TextField invite,password;Label status;Button connect,record,leave;XRObserverRecording recording;PanelSettings runtimePanel;float next;string error,spaceSession;bool busy,joinedLayout;
        public System.Collections.Generic.IReadOnlyList<ObserverOffer> AvailableRooms=>discovery?.Offers??Array.Empty<ObserverOffer>();
        public ObserverViewer Viewer=>viewer;public JrcObserverPresentation Visual=>visual;public JrcWorkshopReference Tracker=>tracker;
        async void Start()
        {
            if(!assets||!origin){enabled=false;Debug.LogError("Phone observer scene is missing its authored assets/origin.");return;}
            WorkshopAssets.Active=assets;if(pipeline)QualitySettings.renderPipeline=pipeline;catalog=gameObject.AddComponent<HeightPartCatalog>().Load(assets.parts);Application.targetFrameRate=60;Screen.sleepTimeout=SleepTimeout.NeverSleep;
            var card=Resources.Load<XRWorkshopCard>(XRWorkshopCard.Resource);
            tracker=origin.gameObject.AddComponent<JrcWorkshopReference>();tracker.Setup(origin.CameraFloorOffsetObject.transform,true);tracker.Request(true);
            _ = XRAvatarCatalog.PrepareAsync();_ = XRAvatarParts.PrepareAsync();
            content=JrcObserverContent.CreateCatalog(catalog,assets.matchWorld);viewer=gameObject.AddComponent<ObserverViewer>();viewer.catalog=content;viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.alignment=tracker;
            // The card relates two independent SLAM spaces. Do not rotate the
            // already reference-local world again to make it face the card.
            viewer.followReferenceRotation=false;
            viewer.requireSourceWorld=true;
            visual=gameObject.AddComponent<JrcObserverPresentation>();visual.Setup(viewer,catalog,card);
            recording=origin.Camera.gameObject.AddComponent<XRObserverRecording>();
            discovery=new ObserverDiscovery(content.Signature);discovery.Changed+=Rooms;BuildUI();
            try{await discovery.BrowseAsync();if(this)Rooms();}catch(Exception exception){error=exception.Message;}
        }
        void BuildUI()
        {
            var document=gameObject.AddComponent<UIDocument>();runtimePanel=Instantiate(panel);document.panelSettings=runtimePanel;var root=document.rootVisualElement;overlay=root;root.name="observer-overlay";
            // Observer copy is Chinese regardless of the workshop's selected locale.
            // The bundled dynamic font retains its source and CJK/name fallbacks,
            // so room names and input text can add glyphs after a clean iOS build.
            var font=Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Localization/Fonts/zh-Hans-UI");
            if(!font)font=assets.uiFont;
            if(font)root.style.unityFontDefinition=FontDefinition.FromSDFFont(font);
            root.pickingMode=PickingMode.Ignore;
            root.RegisterCallback<GeometryChangedEvent>(_=>LayoutOverlay());
            record=new Button(()=>{if(recording.State==XRObserverRecording.Phase.Recording)recording.Stop();else if(recording.SavePending)recording.Save();else recording.Begin(origin.Camera);}){name="observer-record",text="录像"};
            record.name="observer-record";StyleButton(record);record.style.position=Position.Absolute;record.style.width=116;record.style.display=DisplayStyle.None;root.Add(record);
            sheet=new VisualElement{name="observer-join-panel"};sheet.style.position=Position.Absolute;sheet.style.backgroundColor=new Color(.055f,.105f,.115f,.96f);sheet.style.paddingLeft=16;sheet.style.paddingRight=16;sheet.style.paddingTop=12;sheet.style.paddingBottom=12;Round(sheet,20);root.Add(sheet);
            header=new VisualElement();header.style.flexDirection=FlexDirection.Row;header.style.alignItems=Align.Center;header.style.flexShrink=0;sheet.Add(header);
            status=new Label("选择房间"){name="observer-status"};status.style.color=Color.white;status.style.fontSize=24;status.style.flexGrow=1;status.style.flexShrink=1;status.style.whiteSpace=WhiteSpace.Normal;status.style.unityFontStyleAndWeight=FontStyle.Bold;header.Add(status);
            leave=new Button(Disconnect){name="disconnect",text="断开"};StyleButton(leave);leave.style.width=84;leave.style.marginLeft=12;leave.style.display=DisplayStyle.None;header.Add(leave);
            joinScroll=new ScrollView(ScrollViewMode.Vertical){name="observer-join-scroll"};joinScroll.style.flexShrink=1;joinScroll.style.marginTop=8;joinScroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;sheet.Add(joinScroll);
            joinScroll.verticalScroller.style.width=4;joinScroll.verticalScroller.style.minWidth=4;joinScroll.verticalScroller.lowButton.style.display=joinScroll.verticalScroller.highButton.style.display=DisplayStyle.None;
            var scrollThumb=joinScroll.verticalScroller.Q(className:"unity-base-slider__dragger");if(scrollThumb!=null){scrollThumb.style.width=4;scrollThumb.style.minWidth=4;Round(scrollThumb,2);}
            form=new VisualElement();joinScroll.Add(form);
            roomList=new VisualElement{name="observer-rooms"};form.Add(roomList);invite=new TextField{label="邀请地址",name="observer-invite"};password=new TextField{label="密码",name="observer-password",isPasswordField=true};form.Add(invite);form.Add(password);
            foreach(var field in new[]{invite,password})
            {
                field.style.flexDirection=FlexDirection.Column;field.style.flexShrink=0;field.style.marginTop=8;field.style.marginBottom=0;field.style.color=Color.white;field.style.fontSize=22;
                field.labelElement.style.minWidth=0;field.labelElement.style.marginBottom=6;field.labelElement.style.color=new Color(.83f,.92f,.92f);field.labelElement.style.fontSize=20;
                var input=field.Q(className:"unity-text-field__input");if(input!=null){input.style.minHeight=46;input.style.color=Color.white;input.style.backgroundColor=new Color(.13f,.22f,.24f);input.style.paddingLeft=14;input.style.paddingRight=14;Round(input,23);}
            }
            connect=new Button(()=>_ = Connect(invite.value,password.value)){name="observer-connect",text="观战"};StyleButton(connect);connect.style.marginTop=12;connect.style.backgroundColor=new Color(.22f,.46f,.39f);form.Add(connect);LayoutOverlay();
        }
        static void StyleButton(Button button)
        {
            button.style.minHeight=46;button.style.flexShrink=0;button.style.fontSize=22;button.style.color=Color.white;button.style.backgroundColor=new Color(.14f,.25f,.27f);
            button.style.borderTopWidth=button.style.borderBottomWidth=button.style.borderLeftWidth=button.style.borderRightWidth=0;Round(button,23);
        }
        void LayoutOverlay()
        {
            if(overlay==null||sheet==null)return;
            float width=overlay.layout.width,height=overlay.layout.height;if(!float.IsFinite(width)||width<1||height<1)return;
            bool portrait=Screen.width<Screen.height;
            var resolution=portrait?new Vector2Int(540,960):new Vector2Int(960,540);if(runtimePanel.referenceResolution!=resolution){runtimePanel.referenceResolution=resolution;return;}
            var safe=Screen.safeArea;float sx=width/Mathf.Max(1,Screen.width),sy=height/Mathf.Max(1,Screen.height);
            float left=16+safe.xMin*sx,right=16+(Screen.width-safe.xMax)*sx,top=16+(Screen.height-safe.yMax)*sy,bottom=16+safe.yMin*sy;
            sheet.style.left=left;sheet.style.width=Mathf.Min(joinedLayout?360:portrait?440:340,width-left-right);
            sheet.style.maxHeight=joinedLayout?120:portrait?height*.46f:height-top-bottom;
            sheet.style.top=portrait&&!joinedLayout?StyleKeyword.Auto:new StyleLength(top);sheet.style.bottom=portrait&&!joinedLayout?new StyleLength(bottom):StyleKeyword.Auto;
            record.style.top=top;record.style.right=right;
        }
        static void Round(VisualElement element,float radius){element.style.borderTopLeftRadius=radius;element.style.borderTopRightRadius=radius;element.style.borderBottomLeftRadius=radius;element.style.borderBottomRightRadius=radius;}
        void Rooms()
        {
            if(roomList==null)return;roomList.Clear();
            foreach(var room in discovery.Offers.Where(r=>r.compatible).Take(4))
            {var offer=room;var button=new Button(()=>{invite.value=offer.Invite;_ = Connect(offer.Invite,password.value);}){text=room.name};StyleButton(button);button.style.marginBottom=6;roomList.Add(button);}
        }
        public async Task Connect(string address,string secret=null)
        {
            if(busy)return;busy=true;error=null;
            try
            {
                Disconnect();await viewer.Connect(address,secret);
            }
            catch(Exception exception){error=exception.Message;Disconnect();}
            finally{busy=false;}
        }
        public void Disconnect()
        {if(recording)recording.Stop();if(viewer)viewer.Disconnect();}
        void Update()
        {
            discovery?.Tick();if(status==null||Time.unscaledTime<next)return;next=Time.unscaledTime+.2f;
            bool joined=viewer&&viewer.Connected;
            if(joined&&spaceSession!=viewer.SessionId)
            {
                if(spaceSession!=null)tracker.ResetAlignment();
                spaceSession=viewer.SessionId;
            }
            bool tracking=ARSession.state==ARSessionState.SessionTracking;
#if UNITY_EDITOR
            tracking=true;
#endif
            if(visual.CardRoot&&viewer.Connected)visual.CardRoot.gameObject.SetActive(tracker.Ready&&tracking&&!viewer.WaitingForReference);
            string message=error??viewer?.Failure??(ARSession.state==ARSessionState.Unsupported?"设备不支持 AR":busy?"连接中":!joined?"选择房间":!tracker.Ready?tracker.Failure??"对准定位卡":!tracking?"恢复相机追踪":viewer.WaitingForReference?"等待玩家定位":"观战中");
            status.text=DisplayFailure(message);joinScroll.style.display=joined?DisplayStyle.None:DisplayStyle.Flex;
            leave.style.display=joined?DisplayStyle.Flex:DisplayStyle.None;connect.SetEnabled(!busy);
            if(joinedLayout!=joined){joinedLayout=joined;LayoutOverlay();}
            bool canRecord=joined&&tracker.Ready&&tracking&&!viewer.WaitingForReference;
            if(!joined)recording.Stop();
            record.style.display=canRecord||recording.Busy?DisplayStyle.Flex:DisplayStyle.None;
            record.text=recording.State switch{XRObserverRecording.Phase.Starting=>"准备中",XRObserverRecording.Phase.Recording=>"停止录像",XRObserverRecording.Phase.Finishing or XRObserverRecording.Phase.Saving=>"保存中",XRObserverRecording.Phase.Saved=>"已保存",_=>recording.SavePending?"重试保存":"录像"};
            record.SetEnabled(recording.State is not (XRObserverRecording.Phase.Starting or XRObserverRecording.Phase.Finishing or XRObserverRecording.Phase.Saving));
            record.style.backgroundColor=recording.State==XRObserverRecording.Phase.Recording?new Color(.7f,.16f,.14f,.95f):new Color(.08f,.13f,.15f,.94f);
            if(recording.State==XRObserverRecording.Phase.Failed)status.text=recording.Failure;
        }
        static string DisplayFailure(string value)=>value switch
        {
            "Incorrect observer password"=>"房间密码错误，请重试",
            "Observer capacity reached"=>"暂时无法观战此房间",
            "Observer project or content revision does not match" or "Observer project/content handshake failed"=>"游戏、材料或规则版本不同，无法加入",
            "Unknown observer protocol" or "Invalid observer packet"=>"观战版本不同，请更新客户端",
            "Observer connection timed out"=>"房间连接已关闭，请检查邀请地址后重试",
            "Use the complete local observer invite" or "Invalid certificate fingerprint"=>"请使用房主完整的观战邀请地址",
            _=>value
        };
        void OnDestroy(){Disconnect();discovery?.Dispose();if(tracker)tracker.Request(false);if(content)Destroy(content);if(runtimePanel)Destroy(runtimePanel);}
    }
}
