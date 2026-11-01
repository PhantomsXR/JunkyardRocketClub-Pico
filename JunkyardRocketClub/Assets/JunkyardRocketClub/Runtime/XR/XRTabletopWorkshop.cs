using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(250)]
    public sealed class XRTabletopWorkshop:MonoBehaviour
    {
        public WorkshopSession Session {get;private set;}
        public Transform Board {get;private set;}
        public XRTabletopConsole Console {get;private set;}
        public XRSoloWorkspace Workspace {get;private set;}
        public XRSpatialWorkbench Spatial {get;private set;}
        public float Range {get;private set;}=XRTabletopSpace.DefaultRange;
        public bool Reviewing {get;private set;}
        public bool Playing {get;private set;}
        public float ReviewTime {get;private set;}
        public string SelectedId {get;private set;}
        public IReadOnlyList<XRTabletopFlight> Flights=>flights;
        public float Duration=>flights.Select(a=>a.Clip.duration).DefaultIfEmpty(0).Max();
        public bool ToolsOpen {get;private set;}
        readonly List<XRTabletopFlight> flights=new List<XRTabletopFlight>();
        readonly List<TMP_Text> ticks=new List<TMP_Text>();
        readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();
        readonly List<Material> materials=new List<Material>();
        HeightMatchReplay recording;WorkshopPart[] recordedParts;string liveRun;int epoch=-1;bool wasFriend,ready;
        float nextSample,refresh;SessionPhase previousPhase;TMP_Text rulerTitle;GameObject root;bool detailed,joining;
        TMP_FontAsset textFont;
        public TMP_FontAsset RuntimeFont=>textFont;
        Transform detailAnchor;XRTabletopFlight detail;HeightWorkshop Club=>Session.heightWorkshop;
        public string LastError {get;private set;}
        public GameObject AvatarPrefab {get;private set;}
        static readonly Color[] Colors={new Color(.20f,.47f,.94f),new Color(.91f,.45f,.22f),new Color(.64f,.38f,.85f),new Color(.22f,.71f,.55f)};
        public void Setup(WorkshopBoot boot)
        {
            Session=boot.session;Session.Tabletop=this;Application.targetFrameRate=72;
#if UNITY_EDITOR
            Application.runInBackground=true;
#endif
            AvatarPrefab=boot.tabletopAvatarPrefab;
            Session.rig.transform.position=new Vector3(0,0,-.35f);
            if(Session.rig.desktop||Session.rig.touch)
            {Session.rig.view.transform.SetPositionAndRotation(new Vector3(1.0f,1.85f,-1.0f),Quaternion.LookRotation(new Vector3(-1.0f,-.50f,1.65f)));Session.rig.view.fieldOfView=54;}
            Club.GetComponent<HeightWorkshopInput>().enabled=false;
            Club.FlightCamera.ReturnToBench(true);Club.Tutorial.enabled=false;
            foreach(var r in Session.GetComponentsInChildren<Renderer>(true))if(!r.GetComponentInParent<WorkshopPart>())Hide(r);
            Club.flow.dashboard.GetComponent<UIDocument>().rootVisualElement.style.visibility=Visibility.Hidden;Club.flow.primary.gameObject.SetActive(false);
            Club.UI.SetSpatialConsole(true);var ui=Club.UI.Document.transform;ui.SetPositionAndRotation(new Vector3(-1.05f,1.58f,.38f),Quaternion.Euler(0,30,0));ui.localScale=Vector3.one*.34f;
            Club.UI.Document.rootVisualElement.style.visibility=Visibility.Hidden;
            var look=GetComponent<WorkshopLookDevelopment>();if(look)look.enabled=false;
            var sourceFont=WorkshopAssets.Active.uiFont.sourceFontFile;
            if(sourceFont){textFont=TMP_FontAsset.CreateFontAsset(sourceFont);textFont.name="Tabletop runtime CJK";}
            BuildTable();Workspace=gameObject.AddComponent<XRSoloWorkspace>();Workspace.Setup(this,boot.tabletopKeyboardPrefab);Console=gameObject.AddComponent<XRTabletopConsole>();Console.Setup(this);Spatial=gameObject.AddComponent<XRSpatialWorkbench>();Spatial.Setup(this);ready=true;
            gameObject.AddComponent<XRTabletopPresence>().Setup(this);
        }
        public void Reveal(Transform source){foreach(var r in source.GetComponentsInChildren<Renderer>(true))if(hidden.Remove(r,out bool old))r.forceRenderingOff=old;}
        void Hide(Renderer r){if(!r)return;if(!hidden.ContainsKey(r))hidden.Add(r,r.forceRenderingOff);r.forceRenderingOff=true;}
        Material Mat(Color c){var m=WorkshopArt.Material(c);materials.Add(m);return m;}
        void BuildTable()
        {
            root=new GameObject("XR tabletop · presentation only");root.transform.SetParent(transform,false);
            var blue=Mat(new Color(.18f,.32f,.52f));var surface=Mat(new Color(.71f,.80f,.87f));var grey=Mat(new Color(.29f,.35f,.42f));
            var top=WorkshopArt.Shape("Open round trial table",PrimitiveType.Cylinder,root.transform,new Vector3(0,1.01f,.72f),new Vector3(1.24f,.035f,1.24f),surface);
            var temporaryCollider=top.GetComponent<Collider>();if(temporaryCollider)temporaryCollider.enabled=false;
            var topCollider=top.AddComponent<MeshCollider>();topCollider.sharedMesh=top.GetComponent<MeshFilter>().sharedMesh;
            WorkshopArt.Shape("Table column",PrimitiveType.Cylinder,root.transform,new Vector3(0,.50f,.72f),new Vector3(.13f,.49f,.13f),blue);
            WorkshopArt.Shape("Stable foot",PrimitiveType.Cylinder,root.transform,new Vector3(0,.025f,.72f),new Vector3(.60f,.025f,.60f),grey);
            WorkshopArt.Shape("Personal assembly jig",PrimitiveType.Cylinder,root.transform,new Vector3(0,1.03f,.10f),new Vector3(.25f,.025f,.25f),blue);
            WorkshopArt.Shape("Prototype room floor",PrimitiveType.Cylinder,root.transform,new Vector3(0,-.015f,.5f),new Vector3(8,.01f,8),grey);
            Board=new GameObject("Shared display coordinates").transform;Board.SetParent(root.transform,false);Board.position=new Vector3(0,1.06f,.72f);
            detailAnchor=new GameObject("Read-only inspection anchor").transform;detailAnchor.SetParent(root.transform,false);detailAnchor.position=new Vector3(.40f,1.40f,.08f);
            rulerTitle=Text(root.transform,"",.018f,new Vector2(.52f,.08f),Color.white);rulerTitle.transform.position=new Vector3(0,1.10f,1.28f);
            for(int i=0;i<=4;i++)
            {
                float y=i*XRTabletopSpace.Height/4;
                var line=WorkshopArt.Line("Height guide",Board,new[]{new Vector3(-.28f,y,0),new Vector3(.28f,y,0)},new Color(.45f,.58f,.70f),.001f);line.useWorldSpace=false;
                var text=Text(Board,"",.025f,new Vector2(.15f,.05f),new Color(.12f,.20f,.30f));text.transform.localPosition=new Vector3(-.35f,y,0);ticks.Add(text);
            }
        }
        public static TMP_Text Text(Transform parent,string value,float metres,Vector2 size,Color color)
        {
            var go=new GameObject("Tabletop label");go.transform.SetParent(parent,false);var t=go.AddComponent<TextMeshPro>();
            var table=parent.GetComponentInParent<XRTabletopWorkshop>();
            t.font=table&&table.textFont?table.textFont:WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese")??TMP_Settings.defaultFontAsset;
            t.fontSize=1;t.text="100 m";t.color=color;t.alignment=TextAlignmentOptions.Center;t.ForceMeshUpdate();
            float glyphHeight=t.GetRenderedValues().y;t.fontSize=glyphHeight>.00001f?metres/glyphHeight:metres*40;t.text=value;
            t.rectTransform.sizeDelta=size;t.textWrappingMode=TextWrappingModes.NoWrap;return t;
        }
        void Start()
        {
            previousPhase=Session.phase;
            foreach(var r in Session.GetComponentsInChildren<Renderer>(true))
                if(!r.transform.IsChildOf(root.transform)&&!r.GetComponentInParent<WorkshopPart>()&&!(Spatial&&Spatial.Owns(r.transform))&&!(Workspace?.Tablet&&r.transform.IsChildOf(Workspace.Tablet)))Hide(r);
            Session.rig.view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing=false;
            Render(0,false);
            if(Spatial)Console.Document.gameObject.SetActive(false);
        }
        public void ToggleTools()
        {
            if(ToolsOpen)Club.UI.ActivateCommand("modal-dismiss");
            ToolsOpen=!ToolsOpen;Club.UI.Document.rootVisualElement.style.visibility=ToolsOpen?Visibility.Visible:Visibility.Hidden;
            if(!ToolsOpen)Workspace?.CloseKeyboard();
            Console.Refresh();
        }
        public void OpenWorkspace(string command=null){if(!ToolsOpen)ToggleTools();if(!string.IsNullOrEmpty(command))Club.UI.ActivateCommand(command);}
        public void ShowRoomBrowser(){if(!ToolsOpen)ToggleTools();Club.UI.ActivateCommand("friends-open");}
        public bool RayInput(Ray ray,bool press,out float distance){distance=0;return Console!=null&&Console.RayInput(ray,press,out distance);}
        public bool TryScreenAnchor(string id,out Vector3 point)
        {point=default;var a=flights.FirstOrDefault(f=>f.Id==id);if(a==null)return false;point=Session.rig.view.WorldToScreenPoint(a.MarkerPosition);return point.z>0;}
        public void SelectFlight(string id){if(!flights.Any(a=>a.Id==id))return;SelectedId=id;RefreshDetail();Console.Refresh();}
        public void Seek(float seconds)
        {if(!Reviewing)return;Playing=false;ReviewTime=Mathf.Clamp(seconds,0,Duration);RefreshDetail();Render(ReviewTime,true);Console.Refresh();}
        public void TogglePlayback(){if(!Reviewing)return;if(ReviewTime>=Duration)ReviewTime=0;Playing=!Playing;Console.Refresh();}
        public void ToggleDetail(){if(!Reviewing)return;detailed=!detailed;RefreshDetail();Console.Refresh();}
        public void RotateDetail(){detailAnchor.Rotate(Vector3.up,30,Space.World);}
        public void SetDetailAngle(float degrees){if(Reviewing)detailAnchor.rotation=Quaternion.Euler(0,degrees,0);}
        public float DetailAngle=>detailAnchor?detailAnchor.eulerAngles.y:0;
        void RefreshDetail()
        {
            var source=flights.FirstOrDefault(a=>a.Id==SelectedId);
            if(!Reviewing||!detailed||source==null){detail?.Dispose();detail=null;return;}
            if(detail==null||detail.Clip!=source.Clip){detail?.Dispose();detail=new XRTabletopFlight(Session,Board,source.Id,"放大观察 · 只读",source.Clip,0,Color.white);}
            detail.Inspect(detailAnchor,ReviewTime);
        }
        public void FitReplay()
        {if(!Reviewing)return;Range=flights.Select(a=>a.FitRange()).DefaultIfEmpty(XRTabletopSpace.DefaultRange).Max();Render(ReviewTime,true);Console.Refresh();}
        void ClearFlights()
        {detail?.Dispose();detail=null;foreach(var a in flights)a.Dispose();flights.Clear();Reviewing=Playing=detailed=false;ReviewTime=0;SelectedId=null;Range=XRTabletopSpace.DefaultRange;}
        public void BeginReplays(IReadOnlyDictionary<string,HeightMatchReplay> clips,HeightMatchSnapshot state=null)
        {
            ClearFlights();int slot=0;
            foreach(var item in clips.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                string name=state?.members.FirstOrDefault(p=>HeightMatchModes.ReplayKey(state,p)==item.Key)?.name??"我的火箭";
                flights.Add(new XRTabletopFlight(Session,Board,item.Key,((char)('A'+slot))+" "+name,item.Value,slot,Colors[slot%Colors.Length]));slot++;
            }
            // Every peer already buffered these same authority clips before countdown.
            // Deterministic 50 m brackets are frozen for the entire shared playback.
            Range=Mathf.Max(XRTabletopSpace.DefaultRange,Mathf.Ceil(clips.Values.Select(c=>c.peak).DefaultIfEmpty(0).Max()*1.1f/50)*50);
            SelectedId=flights.FirstOrDefault()?.Id;Render(0,false);
        }
        void BeginRecording()
        {
            ClearFlights();recordedParts=Session.parts.Where(p=>p.attached).ToArray();
            recording=new HeightMatchReplay{origin=Session.launchPosition,tracks=recordedParts.Select((p,i)=>new HeightMatchTrack{id=p==Session.bottle?"root":"part-"+i,definitionId=p.definition.id}).ToArray(),events=new List<FlightEvent>()};
            nextSample=0;Capture(0);flights.Add(new XRTabletopFlight(Session,Board,"solo","A 我的火箭",recording,1,Colors[0]));SelectedId="solo";
        }
        void Capture(float time)
        {
            if(recording==null||recordedParts==null||recording.frames.Count>2000)return;
            if(recording.frames.Count>0&&time<=recording.frames[recording.frames.Count-1].time)return;
            recording.frames.Add(new HeightMatchFrame{time=time,height=Session.LiveHeight,poses=recordedParts.Select(p=>new HeightMatchPose{position=p.transform.position-recording.origin,rotation=p.transform.rotation,visible=p.gameObject.activeInHierarchy&&!p.flightDetached||p.flightDetached&&p.gameObject.activeInHierarchy,liquid=p.definition.kind==PartKind.Bottle?Session.LiquidFractionFor(p):0}).ToArray()});
            recording.duration=time;recording.peak=Session.LivePeak;
        }
        void Render(float time,bool review)
        {
            foreach(var f in flights)f.Render(time,Range,review,f.Id==SelectedId,Session.rig.view,Playing);
            if(detail!=null)detail.Inspect(detailAnchor,time);
            for(int i=0;i<ticks.Count;i++){ticks[i].text=(Range*i/4).ToString("F0")+" m";ticks[i].transform.rotation=Session.rig.view.transform.rotation;}
            rulerTitle.text=Range.ToString("F0")+" m → 60 cm · "+(review?"个人复盘":"本轮固定比例");rulerTitle.transform.rotation=Session.rig.view.transform.rotation;
        }
        void Update()
        {
            if(!ready)return;
            if(Session.rig.desktop&&Mouse.current!=null)
            {
                var ray=Session.rig.view.ScreenPointToRay(Mouse.current.position.ReadValue());bool press=Mouse.current.leftButton.wasPressedThisFrame;
                if(!RayInput(ray,press,out _)&&!Club.UI.RayInput(ray,press,out _)&&press&&Session.CanEdit&&Physics.Raycast(ray,out var hit,8))
                {var p=hit.collider.GetComponentInParent<WorkshopPart>();if(p&&p.attached){if(!Spatial&&!ToolsOpen)ToggleTools();Club.SelectPart(p);}}
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true&&ToolsOpen)ToggleTools();
            }
        }
        void LateUpdate()
        {
            if(!ready||Session.progress==null)return;
            bool friend=Club.Friends.Active;if(Spatial)Console.Document.gameObject.SetActive(friend);var net=Club.Friends.Network;var state=net?.State;
            if(friend!=wasFriend){ClearFlights();recording=null;liveRun=null;epoch=-1;wasFriend=friend;}
            if(friend&&state!=null)
            {
                if(epoch!=state.matchIndex){ClearFlights();liveRun=null;epoch=state.matchIndex;}
                if(state.phase==HeightMatchPhase.Building&&liveRun!=null){ClearFlights();liveRun=null;}
                if(net.Replays.Count>0&&net.Replays.Count==HeightMatchModes.ReplayKeys(state).Count()&&liveRun!=state.runId)
                {BeginReplays(net.Replays,state);liveRun=state.runId;}
                bool result=state.phase==HeightMatchPhase.Results||state.phase==HeightMatchPhase.Complete;
                if(result&&!Reviewing&&flights.Count>0){Reviewing=true;ReviewTime=Duration;Console.Refresh();}
                if(Club.Friends.Watching)Render(state.phase==HeightMatchPhase.Countdown?0:Club.Friends.FlightTime,false);
            }
            else
            {
                if(Session.phase==SessionPhase.Countdown&&previousPhase!=SessionPhase.Countdown){BeginRecording();}
                if(Session.phase==SessionPhase.Build&&previousPhase!=SessionPhase.Build){ClearFlights();recording=null;}
                if(Session.phase==SessionPhase.Flying)
                {
                    float time=Session.CurrentReport?.duration??0;if(time>=nextSample){Capture(time);nextSample=time+.05f;}
                    foreach(var p in recordedParts??Array.Empty<WorkshopPart>())foreach(var r in p.GetComponentsInChildren<Renderer>())Hide(r);
                    Render(time,false);
                }
                if(Session.phase==SessionPhase.Result&&previousPhase!=SessionPhase.Result&&recording!=null)
                {Capture(Session.LastReport?.duration??recording.duration);recording.peak=Session.LastReport?.peak??recording.peak;recording.events=Session.LastReport?.events??recording.events;Reviewing=true;ReviewTime=Duration;}
                if(Session.phase==SessionPhase.Build)foreach(var p in Session.parts.Where(p=>p.attached))foreach(var r in p.GetComponentsInChildren<Renderer>())if(hidden.Remove(r,out bool old))r.forceRenderingOff=old;
            }
            if(Reviewing){if(Playing){ReviewTime=Mathf.Min(Duration,ReviewTime+Time.unscaledDeltaTime);if(ReviewTime>=Duration)Playing=false;}Render(ReviewTime,true);}
            if(friend)
            {
                bool showAssembly=Club.Friends.AssemblySurface||state?.phase==HeightMatchPhase.Lobby;
                foreach(var p in Session.parts.Where(p=>p.attached))foreach(var r in p.GetComponentsInChildren<Renderer>())
                    if(!showAssembly)Hide(r);else if(hidden.Remove(r,out bool old))r.forceRenderingOff=old;
            }
            foreach(var t in ticks)t.transform.rotation=Session.rig.view.transform.rotation;
            previousPhase=Session.phase;refresh+=Time.unscaledDeltaTime;if(refresh>=.12f){refresh=0;Console.Refresh();}
        }
        public async void HostRoom()
        {if(Club.Friends.Active||joining)return;joining=true;try{await Club.Friends.Enter(true,null,"XR 玩家",null,HeightMatchMode.HeightChallenge);LastError=null;}catch(Exception e){LastError=e.Message;}finally{joining=false;}if(Console)Console.Refresh();}
        public void Primary()
        {
            LastError=null;
            if(Club.Friends.Active)
            {
                var f=Club.Friends;var state=f.Network.State;if(state==null)return;
                if(state.phase==HeightMatchPhase.Closed){f.Leave();return;}
                if(state.phase==HeightMatchPhase.Lobby){f.Action(f.Network.IsHost?"start":"confirm");return;}
                if(state.phase==HeightMatchPhase.Results){f.Action("next");return;}
                if(state.phase==HeightMatchPhase.Complete){f.Action("return-room");return;}
                if(f.Editing||state.mode==HeightMatchMode.TeamCoop&&f.AssemblySurface)f.Action("submit");return;
            }
            Club.UI.Refresh();Club.UI.ActivateCommand("primary");
        }
        public void SetFill(float value){if(Club.Friends.Active)Club.Friends.SetFill(value);else Club.SetFill(value);Console.Refresh();}
        public bool Install(string id)
        {var part=Session.shop.catalog.FirstOrDefault(p=>p.id==id);if(!part)return false;bool ok=Club.Install(part,part.kind==PartKind.Fin?3:1);Console.Refresh();return ok;}
        void OnDestroy()
        {
            ClearFlights();foreach(var p in hidden)if(p.Key)p.Key.forceRenderingOff=p.Value;
            foreach(var m in materials)if(m)Destroy(m);if(root)Destroy(root);if(Session&&Session.Tabletop==this)Session.Tabletop=null;
            if(textFont){if(textFont.material)Destroy(textFont.material);foreach(var atlas in textFont.atlasTextures)if(atlas)Destroy(atlas);Destroy(textFont);}
        }
    }
}
