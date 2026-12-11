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
        public XRFirstRunTutorial Tutorial {get;private set;}
        Transform tabletopBoard;
        public Transform Board {get=>FreeRoom&&FreeRoom.Active?FreeRoom.LaunchAnchor:tabletopBoard;private set=>tabletopBoard=value;}
        public XRFreeRoomMode FreeRoom {get;private set;}
        public XRTabletopRelocation Relocation {get;private set;}
        public Vector3 LaunchDisplayPoint=>FreeRoom&&FreeRoom.Active?FreeRoom.LaunchPoint:Diorama.LaunchPad.position;
        public XRTabletopConsole Console {get;private set;}
        public XRSoloWorkspace Workspace {get;private set;}
        public XRSpatialWorkbench Spatial {get;private set;}
        public XRTabletopDiorama Diorama {get;private set;}
        public XRAssemblyPresentation Assembly {get;private set;}
        public XRTabletopEffects Effects {get;private set;}
        public XRAssemblySceneLayout Layout {get;private set;}
        public float Range {get;private set;}=XRTabletopSpace.DefaultRange;
        public bool Reviewing {get;private set;}
        public bool Playing {get;private set;}
        public bool DetailVisible=>detailed&&detail!=null;
        public float ReviewTime {get;private set;}
        public string SelectedId {get;private set;}
        public IReadOnlyList<XRTabletopFlight> Flights=>flights;
        public float Duration=>flights.Select(a=>a.Clip.duration).DefaultIfEmpty(0).Max();
        public bool ToolsOpen {get;private set;}
        readonly List<XRTabletopFlight> flights=new List<XRTabletopFlight>();
        readonly List<TMP_Text> ticks=new List<TMP_Text>();
        readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();
        readonly HashSet<Renderer> room=new HashSet<Renderer>();readonly Dictionary<GameObject,bool> roomStates=new Dictionary<GameObject,bool>();
        readonly List<Material> materials=new List<Material>();
        HeightMatchReplay recording;WorkshopPart[] recordedParts;string liveRun;int epoch=-1;bool wasFriend,ready;
        float nextSample,refresh;SessionPhase previousPhase;TMP_Text rulerTitle;GameObject root;bool detailed,joining;
        TMP_FontAsset textFont;
        public TMP_FontAsset RuntimeFont=>textFont;
        Transform detailAnchor,heightGuides;XRTabletopFlight detail;HeightWorkshop Club=>Session.heightWorkshop;
        public string LastError {get;private set;}
        public Vector3 PresentationPoint(Vector3 simulationPoint)=>flights.Count>0?flights[0].SimulationPoint(simulationPoint):Assembly&&Assembly.Active?Assembly.Map(simulationPoint):LaunchDisplayPoint;
        public void PresentBurst(Vector3 simulationPoint,WorkshopPart[] affected)
        {
            if(affected==null||affected.Length==0)return;
            var flight=flights.Find(f=>f.Id=="solo");bool emitted=false;
            if(flight!=null&&recordedParts!=null)
            {
                for(int i=0;i<recordedParts.Length;i++)if(System.Array.IndexOf(affected,recordedParts[i])>=0)
                {if(recordedParts[i]==Session.bottle){flight.PresentBurst(i,true);return;}flight.PresentBurst(i,false);emitted=true;}
            }
            if(!emitted)Effects.Emit("BURST",PresentationPoint(simulationPoint));
        }
        public GameObject AvatarPrefab {get;private set;}
        public XRTabletopWeather Weather {get;private set;}
        public XRTabletopSceneTransition SceneTransition {get;private set;}
        static readonly Color[] Colors={new Color(.20f,.47f,.94f),new Color(.91f,.45f,.22f),new Color(.64f,.38f,.85f),new Color(.22f,.71f,.55f)};
        public void Setup(WorkshopBoot boot,bool deferKeyboard=false)
        {
            Session=boot.session;Session.Tabletop=this;Session.feedback.UseXRPresentationAudio(Resources.Load<XRPresentationAudioBank>(XRPresentationAudioBank.Resource));Layout=boot.xrAssemblyLayout;if(Layout)Layout.BeginSession();Application.targetFrameRate=72;
#if UNITY_EDITOR
            Application.runInBackground=true;
#endif
            AvatarPrefab=boot.tabletopAvatarPrefab;
            if(!Session.rig.NativeOrigin)Session.rig.transform.position=new Vector3(0,0,-.35f);
            if(!Session.rig.NativeOrigin&&(Session.rig.desktop||Session.rig.touch))
            {Session.rig.view.transform.SetPositionAndRotation(new Vector3(1.0f,1.85f,-1.0f),Quaternion.LookRotation(new Vector3(-1.0f,-.50f,1.65f)));Session.rig.view.fieldOfView=54;}
            Club.GetComponent<HeightWorkshopInput>().enabled=false;
            Club.FlightCamera.ReturnToBench(true);if(Club.Tutorial)Club.Tutorial.enabled=false;
            if(RenderSettings.sun){RenderSettings.sun.shadowNormalBias=.005f;RenderSettings.sun.shadowBias=.003f;}
            foreach(var r in Session.GetComponentsInChildren<Renderer>(true))if(!r.GetComponentInParent<WorkshopPart>())Hide(r);
            Club.flow.dashboard.gameObject.SetActive(false);Club.flow.primary.gameObject.SetActive(false);
            var look=GetComponent<WorkshopLookDevelopment>();if(look)look.enabled=false;
            textFont=ClubLocaleFonts.TMP?ClubLocaleFonts.TMP:WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");
            if(Layout)Layout.ApplyLighting();BuildTable();if(boot.SceneEntrance&&boot.SceneEntrance.Placed&&Layout)Layout.Place(boot.SceneEntrance.Placement);Effects=gameObject.AddComponent<XRTabletopEffects>();Effects.Setup(this);Assembly=gameObject.AddComponent<XRAssemblyPresentation>();Assembly.Setup(this);Workspace=gameObject.AddComponent<XRSoloWorkspace>();Workspace.Setup(this,boot.tabletopKeyboardPrefab,deferKeyboard);Spatial=gameObject.AddComponent<XRSpatialWorkbench>();Spatial.Setup(this);var atmosphere=Layout?Layout.GetComponent<XRParkAtmosphere>():null;if(atmosphere)atmosphere.Bind(this);ready=true;
            var arena=Layout.GetComponent<XRSharedArenaLayout>();if(arena)arena.Bind(this);
            var meadow=Layout.GetComponent<XRMeadowField>();if(meadow)meadow.Bind(this);
            gameObject.AddComponent<XRTabletopPresence>().Setup(this);
            Tutorial=gameObject.AddComponent<XRFirstRunTutorial>();Tutorial.Setup(this);
            FreeRoom=gameObject.AddComponent<XRFreeRoomMode>();FreeRoom.Setup(this);Layout.freeRoom=FreeRoom;
            SceneTransition=gameObject.AddComponent<XRTabletopSceneTransition>();SceneTransition.Setup(this);
            Weather=gameObject.AddComponent<XRTabletopWeather>();Weather.Setup(this);
            Relocation=gameObject.AddComponent<XRTabletopRelocation>();Relocation.Setup(this);
            gameObject.AddComponent<JrcWorkshopObservation>().Setup(this);
            if(!Layout.lighting){var reflection=new GameObject("Assembly PBR reflection");reflection.transform.SetParent(transform,false);reflection.transform.position=new Vector3(0,1.35f,.4f);var probe=reflection.AddComponent<WorkshopEnvironmentReflection>();probe.resolution=64;probe.size=new Vector3(4,3,4);probe.intensity=.65f;probe.startDelaySeconds=1.2f;}
        }
        public void Reveal(Transform source){foreach(var r in source.GetComponentsInChildren<Renderer>(true))if(hidden.Remove(r,out bool old))r.forceRenderingOff=old;}
        void Hide(Renderer r){if(!r||room.Contains(r))return;if(!hidden.ContainsKey(r))hidden.Add(r,r.forceRenderingOff);r.forceRenderingOff=true;}
        Material Mat(Color c){var m=WorkshopArt.Material(c);materials.Add(m);return m;}
        void BuildTable()
        {
            if(Layout)
            {
                root=Layout.gameObject;Diorama=Layout.diorama;
            }
            else
            {
                root=new GameObject("XR tabletop · presentation only");root.transform.SetParent(transform,false);
                Layout=root.AddComponent<XRAssemblySceneLayout>();Layout.playSpaceAnchor=new GameObject("Tabletop play space · content only").transform;Layout.playSpaceAnchor.SetParent(root.transform,false);Layout.playSpaceAnchor.position=new Vector3(0,1.052f,.35f);
                Layout.materialAnchor=new GameObject("Material pickup anchor").transform;Layout.materialAnchor.SetParent(Layout.playSpaceAnchor,false);Layout.materialAnchor.localPosition=new Vector3(-.40f,0,-.08f);
                Layout.assemblyAnchor=new GameObject("Assembly anchor").transform;Layout.assemblyAnchor.SetParent(Layout.playSpaceAnchor,false);Layout.assemblyAnchor.localPosition=new Vector3(-.04f,.029f,-.05f);
                var fixture=XRAssemblyArt.Model("Fixture",Layout.playSpaceAnchor,new Vector3(-.04f,-.005f,-.05f));if(fixture)fixture.transform.localScale=Vector3.one*.58f;
                Diorama=gameObject.AddComponent<XRTabletopDiorama>();Diorama.Setup(root.transform);Diorama.Root.SetParent(Layout.playSpaceAnchor,true);Layout.diorama=Diorama;
            }
            Board=new GameObject("Fixed launch display coordinates").transform;Board.SetParent(Layout&&Layout.playSpaceAnchor?Layout.playSpaceAnchor:root.transform,false);Board.position=Diorama.LaunchPad.position;var sharedArena=Layout.GetComponent<XRSharedArenaLayout>();if(sharedArena)Board=sharedArena.BoardFor(0);
            detailAnchor=new GameObject("Read-only inspection anchor").transform;detailAnchor.SetParent(Layout&&Layout.playSpaceAnchor?Layout.playSpaceAnchor:root.transform,false);detailAnchor.localPosition=new Vector3(.40f,.348f,-.27f);

        }
        public static TMP_Text Text(Transform parent,string value,float metres,Vector2 size,Color color)
        {
            var go=new GameObject("Tabletop label");go.transform.SetParent(parent,false);var t=go.AddComponent<TextMeshPro>();
            var table=parent.GetComponentInParent<XRTabletopWorkshop>();
            t.font=table&&table.textFont?table.textFont:ClubLocaleFonts.TMP??WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese")??TMP_Settings.defaultFontAsset;
            t.fontSize=1;t.text="100 m";t.color=color;t.alignment=TextAlignmentOptions.Center;t.ForceMeshUpdate();
            float glyphHeight=t.GetRenderedValues().y;t.fontSize=glyphHeight>.00001f?metres/glyphHeight:metres*40;t.text=value;
            t.rectTransform.sizeDelta=size;t.textWrappingMode=TextWrappingModes.NoWrap;return t;
        }
        void Start()
        {
            previousPhase=Session.phase;
            if(Layout)Layout.ApplyBackdrop(Session.rig.view);
            foreach(var r in Session.GetComponentsInChildren<Renderer>(true))
                if(!r.GetComponent<UnityEngine.UIElements.UIDocument>()&&!r.GetComponent<XRPicoAssemblyRingVisual>()&&!r.transform.IsChildOf(root.transform)&&!r.GetComponentInParent<WorkshopPart>()&&!(Spatial&&Spatial.Owns(r.transform))&&!(Workspace?.Tablet&&r.transform.IsChildOf(Workspace.Tablet)))Hide(r);
            Session.rig.view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing=false;
            Render(0,false);
            if(Spatial&&Console)Console.Document.gameObject.SetActive(false);
        }
        public void ToggleTools(){ToolsOpen=!ToolsOpen;if(!ToolsOpen){Workspace?.UI.ClosePopover();Workspace?.CloseKeyboard();}}
        public void OpenWorkspace(string command=null){ToolsOpen=true;if(!string.IsNullOrEmpty(command))Workspace.UI.OpenUtility(command);}
        public void ShowRoomBrowser(){ToolsOpen=true;Workspace.UI.OpenUtility("friends-open");}
        public bool RayInput(Ray ray,bool press,out float distance){distance=0;return Console!=null&&Console.RayInput(ray,press,out distance);}
        public bool TryScreenAnchor(string id,out Vector3 point)
        {point=default;var a=flights.FirstOrDefault(f=>f.Id==id);if(a==null)return false;point=Session.rig.view.WorldToScreenPoint(a.MarkerPosition);return point.z>0;}
        public void SelectFlight(string id){if(!flights.Any(a=>a.Id==id))return;SelectedId=id;RefreshDetail();Console?.Refresh();}
        public void Seek(float seconds)
        {if(!Reviewing)return;Playing=false;ReviewTime=Mathf.Clamp(seconds,0,Duration);RefreshDetail();Render(ReviewTime,true);Console?.Refresh();}
        public void TogglePlayback(){if(!Reviewing)return;if(ReviewTime>=Duration)ReviewTime=0;Playing=!Playing;Console?.Refresh();}
        public void ToggleDetail(){if(!Reviewing)return;detailed=!detailed;RefreshDetail();Console?.Refresh();}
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
        {if(!Reviewing)return;Range=flights.Select(a=>a.FitRange()).DefaultIfEmpty(XRTabletopSpace.DefaultRange).Max();Render(ReviewTime,true);Console?.Refresh();}
        void ClearFlights()
        {detail?.Dispose();detail=null;foreach(var a in flights)a.Dispose();flights.Clear();Reviewing=Playing=detailed=false;ReviewTime=0;SelectedId=null;Range=XRTabletopSpace.DefaultRange;if(heightGuides)heightGuides.gameObject.SetActive(false);if(rulerTitle)rulerTitle.gameObject.SetActive(false);}
        public void BeginReplays(IReadOnlyDictionary<string,HeightMatchReplay> clips,HeightMatchSnapshot state=null)
        {
            ClearFlights();int slot=0;
            foreach(var item in clips.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                string name=state?.members.FirstOrDefault(p=>HeightMatchModes.ReplayKey(state,p)==item.Key)?.name??"我的火箭";
                var arena=Layout.GetComponent<XRSharedArenaLayout>();int actualSeat=state?.members.FirstOrDefault(p=>HeightMatchModes.ReplayKey(state,p)==item.Key)?.seat??1;int padSeat=arena?Mathf.Max(0,arena.SlotForSeat(actualSeat)):slot;var origin=arena?arena.BoardFor(padSeat):Board;
                bool arrive=state?.phase is HeightMatchPhase.Buffering or HeightMatchPhase.Countdown;
                flights.Add(new XRTabletopFlight(Session,origin,item.Key,((char)('A'+slot))+" "+name,item.Value,arena?-1:slot,arena?XRSharedArenaLayout.SeatColors[Mathf.Clamp(actualSeat-1,0,3)]:Colors[slot%Colors.Length],arrive));slot++;
            }
            // Every peer already buffered these same authority clips before countdown.
            // Deterministic 50 m brackets are frozen for the entire shared playback.
            Range=Mathf.Max(XRTabletopSpace.DefaultRange,Mathf.Ceil(clips.Values.Select(c=>c.peak).DefaultIfEmpty(0).Max()*1.1f/50)*50);
            SelectedId=flights.FirstOrDefault()?.Id;Render(0,false);
        }
        void BeginRecording()
        {
            ClearFlights();recordedParts=Session.parts.Where(p=>p.attached).ToArray();
            recording=new HeightMatchReplay{weather=Session.ActiveWeather?.Copy(),weatherHash=Session.ActiveWeather?.Hash,origin=Session.launchPosition,rootTape=Session.reinforced?Session.tape?.id:"",tracks=recordedParts.Select((p,i)=>HeightMatchTrack.Capture(Session,p,p==Session.bottle?"root":"part-"+i)).ToArray(),events=new List<FlightEvent>()};
            nextSample=0;Capture(0);flights.Add(new XRTabletopFlight(Session,Board,"solo","我的火箭",recording,-1,Colors[0]));SelectedId="solo";
        }
        void Capture(float time)
        {
            if(recording==null||recordedParts==null||recording.frames.Count>2000)return;
            if(recording.frames.Count>0&&time<=recording.frames[recording.frames.Count-1].time)return;
            recording.frames.Add(new HeightMatchFrame{time=time,height=Session.LiveHeight,waterThrust=Session.LiveThrust?Session.WaterThrust:0,gasThrust=Session.LiveThrust?Session.GasThrust:0,poses=recordedParts.Select(p=>new HeightMatchPose{position=p.transform.position-recording.origin,rotation=p.transform.rotation,visible=p.gameObject.activeInHierarchy&&p.Visual.gameObject.activeInHierarchy,detached=p.flightDetached,liquid=p.definition.kind==PartKind.Bottle?Session.LiquidFractionFor(p):0}).ToArray()});
            recording.duration=time;recording.peak=Session.LivePeak;recording.events=Session.CurrentReport?.events??recording.events;
        }
        void Render(float time,bool review)
        {
            foreach(var f in flights)f.Render(time,Range,review,f.Id==SelectedId,Session.rig.view,Playing);
            if(detail!=null)detail.Inspect(detailAnchor,time);
        }

        void Update()
        {
            if(!ready)return;
            if(Session.rig.desktop&&Mouse.current!=null)
            {
                var ray=Session.rig.view.ScreenPointToRay(Mouse.current.position.ReadValue());bool press=Mouse.current.leftButton.wasPressedThisFrame;
                if(!RayInput(ray,press,out _)&&!(Club.UI&&Club.UI.RayInput(ray,press,out _))&&press&&Session.CanEdit&&Physics.Raycast(ray,out var hit,8))
                {var p=hit.collider.GetComponentInParent<WorkshopPart>();if(p&&p.attached){if(!Spatial&&!ToolsOpen)ToggleTools();Club.SelectPart(p);}}
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true&&ToolsOpen)ToggleTools();
            }
        }
        void LateUpdate()
        {
            if(!ready||Session.progress==null)return;
            bool friend=Club.Friends.Active;if(Spatial&&Console)Console.Document.gameObject.SetActive(friend);var net=Club.Friends.Network;var state=net?.State;
            if(friend!=wasFriend){ClearFlights();recording=null;liveRun=null;epoch=-1;wasFriend=friend;}
            if(friend&&state!=null)
            {
                if(epoch!=state.matchIndex){ClearFlights();liveRun=null;epoch=state.matchIndex;}
                if(state.phase==HeightMatchPhase.Building&&liveRun!=null){ClearFlights();liveRun=null;}
                if(net.Replays.Count>0&&net.Replays.Count==HeightMatchModes.ReplayKeys(state).Count()&&liveRun!=state.runId)
                {BeginReplays(net.Replays,state);liveRun=state.runId;}
                bool result=state.phase==HeightMatchPhase.Results||state.phase==HeightMatchPhase.Complete;
                if(result&&!Reviewing&&flights.Count>0){Reviewing=true;ReviewTime=Duration;Console?.Refresh();}
                if(Club.Friends.Watching)Render(state.phase==HeightMatchPhase.Countdown?0:Club.Friends.FlightTime,false);
            }
            else
            {
                if(Session.phase==SessionPhase.Countdown&&previousPhase!=SessionPhase.Countdown){BeginRecording();}
                if(Session.phase==SessionPhase.Build&&previousPhase!=SessionPhase.Build){ClearFlights();recording=null;}
                if(Session.phase==SessionPhase.Countdown)
                {
                    foreach(var p in recordedParts??Array.Empty<WorkshopPart>())foreach(var r in p.GetComponentsInChildren<Renderer>())Hide(r);
                    Render(0,false);
                }
                if(Session.phase==SessionPhase.Flying)
                {
                    float time=Session.CurrentReport?.duration??0;if(time>=nextSample){Capture(time);nextSample=time+(time<.5f?1f/72:.05f);}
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
                // Friend views also use the tabletop presentation. Never reveal the
                // full-size simulation model in front of the MR room/menu panels.
                foreach(var p in Session.parts.Where(p=>p.attached))foreach(var r in p.GetComponentsInChildren<Renderer>())Hide(r);
            }
            foreach(var t in ticks)t.transform.rotation=Layout.playSpaceAnchor.rotation*Quaternion.Euler(90,0,0);
            previousPhase=Session.phase;
            if(Layout&&!(XRDisplayPolicy.PicoDevice&&Relocation&&Relocation.Active))Layout.ApplyBackdrop(Session.rig.view);
            refresh+=Time.unscaledDeltaTime;if(refresh>=.12f){refresh=0;Console?.Refresh();}
        }
        public async void HostRoom()
        {if(Club.Friends.Active||joining)return;joining=true;try{await Club.Friends.Enter(true,null,"XR 玩家",null,HeightMatchMode.HeightChallenge);LastError=null;}catch(Exception e){LastError=e.Message;}finally{joining=false;}if(Console)Console?.Refresh();}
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
            Workspace.Controller.Primary();
        }
        public void SetFill(float value){if(Club.Friends.Active)Club.Friends.SetFill(value);else Club.SetFill(value);Console?.Refresh();}
        public bool Install(string id)
        {var part=Session.shop.catalog.FirstOrDefault(p=>p.id==id);if(!part)return false;bool ok=Club.Install(part,part.kind==PartKind.Fin?3:1);Console?.Refresh();return ok;}
        void OnDestroy()
        {
            ClearFlights();foreach(var p in hidden)if(p.Key)p.Key.forceRenderingOff=p.Value;
            foreach(var pair in roomStates)if(pair.Key)pair.Key.SetActive(pair.Value);
            foreach(var m in materials)if(m)Destroy(m);if(root)Destroy(root);if(Session&&Session.Tabletop==this)Session.Tabletop=null;
            // The localization font/atlas is shared and must survive scene restarts.
        }
    }
}
