using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub
{
    // The dedicated XR UI owns every command. Spatial objects are real tools,
    // material pickups and temporary assembly interface cues only.
    public sealed class XRSpatialWorkbench:MonoBehaviour
    {
        public XRTabletopWorkshop Table {get;private set;}
        public Transform Root {get;private set;}
        public XRSpatialPartToken Held {get;private set;}
        public XRDesktopMaterials Materials {get;private set;}
        public XRHologramPalette Palette=>null;
        public XRAssemblyStageControls AssemblyControls=>null;
        public IReadOnlyList<XRSpatialPartToken> Tokens=>Materials.Tokens;
        public string LockedTarget {get;private set;}
        public bool SocketReady {get;private set;}
        internal XRFinPlacementIssue FinPlacementIssue {get;private set;}
        internal XRFinPlacementIssue FinPreviewIssue {get;private set;}
        internal XRUIColorRole FinPreviewRole=>FinPreviewIssue switch
        {
            XRFinPlacementIssue.Overlap=>XRUIColorRole.PressureDanger,
            XRFinPlacementIssue.None=>SocketReady?XRUIColorRole.SocketReady:XRUIColorRole.WindowMuted,
            _=>XRUIColorRole.SocketCandidate
        };
        internal string FinPlacementHint=>FinPreviewIssue switch
        {
            XRFinPlacementIssue.Overlap=>"尾翼重叠",
            XRFinPlacementIssue.Height=>"超出安装高度",
            _=>null
        };
        internal string BottlePlacementHint
        {
            get
            {
                if(!Held||Held.Definition.kind!=PartKind.Bottle||LockedTarget==null||!sockets.TryGetValue(LockedTarget,out var port)||
                    Vector3.Distance(Held.transform.position,port.transform.position)>=XRAssemblySocketCue.PreviewDistance)return null;
                if(port.Key=="root"&&S.bottle)return SocketReady?"主瓶 · 更换":"主瓶 · 未对齐";
                var label=port.BottlePortLabel;
                if(label==null)return null;
                return label+" · "+(!SocketReady?"未对齐":port.Key.StartsWith("replace:",StringComparison.Ordinal)?"更换":"可安装");
            }
        }
        public string PlacementHint=>!Held?null:Materials.IsOverRecycle(Held)?"松手回收 · "+Held.Definition.title:sockets.Count==0?"暂无兼容接口 · 请先安装主瓶或连接件":BottlePlacementHint??FinPlacementHint??(SocketReady?"已对齐 · 松手即可安装":"移向亮色接口 · 靠近后松手安装");
        public IReadOnlyCollection<XRAssemblySocket> Sockets=>sockets.Values;
        // Compatibility for older isolated checks; these controls are no longer instantiated.
        public XRSpatialControl LaunchHandle=>null;
        public XRSpatialControl Timeline=>null;
        public XRSpatialControl FillControl=>null;
        public XRSimpleInteractable SafetyCover=>null;
        public XRSimpleInteractable ReleaseValve=>null;
        public XRSimpleInteractable ReplayToggle=>null;
        public XRSimpleInteractable ReplayDetail=>null;
        public XRSimpleInteractable ReplayFit=>null;
        public bool IgnitionArmed=>false;
        public XRPressureSlider PressureSlider {get;private set;}
        public bool PreparationHeld=>(PressureSlider&&PressureSlider.Grab&&PressureSlider.Grab.isSelected)||tools.Any(t=>t.grab&&t.grab.isSelected);
        sealed class Tool {public XRGrabInteractable grab;public Transform parent;public Vector3 localPosition;public Quaternion localRotation;public Rigidbody body;public bool returning;}
        readonly List<Tool> tools=new List<Tool>();
        readonly List<Transform> sources=new List<Transform>();
        readonly Dictionary<string,XRAssemblySocket> sockets=new Dictionary<string,XRAssemblySocket>();
        readonly List<Material> owned=new List<Material>();
        float next;int poseFrame=-1;
        HeightWorkshop Club=>Table.Session.heightWorkshop;
        XRWorkshopController UI=>Table.Workspace.Controller;
        WorkshopSession S=>Table.Session;
        public bool Owns(Transform t)=>Root&&t.IsChildOf(Root)||sources.Any(s=>s&&t.IsChildOf(s))||tools.Any(s=>s.grab&&t.IsChildOf(s.grab.transform))||(PressureSlider&&PressureSlider.Grab&&t.IsChildOf(PressureSlider.Grab.transform));
        public void Setup(XRTabletopWorkshop table)
        {
            Table=table;Root=new GameObject("XR workshop · real materials and tools").transform;Root.SetParent(transform,false);
            var pickup=table.Layout?table.Layout.materialAnchor:new GameObject("Material pickup anchor").transform;
            Materials=gameObject.AddComponent<XRDesktopMaterials>();Materials.Setup(this,pickup);
            FollowAnchor();
            // Materials float beside the hand; invisible tray supports must not block assembly.
            S.pump.gameObject.SetActive(false);
            // Water and pressure are adjusted by the native near-touch arcs beside the assembly ring.
            foreach(var can in S.GetComponentsInChildren<WorkshopLiquidContainer>(true))
            {can.gameObject.SetActive(false);}
            foreach(var source in sources.Where(s=>!s.GetComponent<XRPressureSlider>()))foreach(var grab in source.GetComponentsInChildren<XRGrabInteractable>(true))
            {var body=grab.GetComponent<Rigidbody>();var tool=new Tool{grab=grab,parent=grab.transform.parent,localPosition=grab.transform.localPosition,localRotation=grab.transform.localRotation,body=body};tools.Add(tool);if(body)body.isKinematic=true;grab.selectExited.AddListener(_=>tool.returning=true);}
            RefreshTools();
        }
        void FollowAnchor()
        {
            var anchor=Table.Layout?Table.Layout.playSpaceAnchor:null;
            if(anchor)Root.SetPositionAndRotation(anchor.position,anchor.rotation);
        }
        void RefreshTools()
        {
            bool usable=Club.CanAddPower&&!UI.PopoverOpen;
            foreach(var source in sources)if(source&&!source.gameObject.activeSelf)source.gameObject.SetActive(true);
            foreach(var tool in tools)if(tool.grab)
            {
                if(tool.grab.enabled!=usable)tool.grab.enabled=usable;

            }
        }
        void LateUpdate()
        {
            if(!Table)return;
            // Tools remain visible in their dock, but cannot be accidentally moved
            // or fall out of the scene while another game stage is active.
            foreach(var tool in tools)if(tool.grab&&!tool.grab.isSelected&&(tool.returning||!Club.CanAddPower))
            {
                if(tool.body){if(!tool.body.isKinematic){tool.body.linearVelocity=Vector3.zero;tool.body.angularVelocity=Vector3.zero;}tool.body.isKinematic=true;}
                if(tool.grab.transform.parent!=tool.parent)tool.grab.transform.SetParent(tool.parent,false);tool.grab.transform.SetLocalPositionAndRotation(tool.localPosition,tool.localRotation);tool.returning=false;
            }
        }
        public void ChooseCategory(PartKind kind)=>UI.ChooseCategory(kind);
        public void ClearTarget(){LockedTarget=null;SocketReady=false;FinPlacementIssue=FinPreviewIssue=XRFinPlacementIssue.None;}
        public void Describe(XRSpatialPartToken token){}
        public void PickMaterial(XRSpatialPartToken token)
        {if(!Club.CanAssemble||UI.InputBlocked&&!UI.MaterialPopover||UI.CollectionOpen||Held&&Held!=token)return;Held=token;ClearTarget();UI.BeginAssembly(token.Definition,token.AssemblyQuantity,false);SyncSockets();RefreshCandidate();}
        public void ReleaseMaterial(XRSpatialPartToken token)
        {if(Held!=token)return;Held=null;ClearTarget();if(!UI.PopoverOpen&&UI.Assembling&&UI.Selected==token.Definition)UI.CancelSelection();}
        public bool CanPlace(XRSpatialPartToken token,string key)
        {
            if(!token||token.Bench!=this||Held!=token||UI.Selected!=token.Definition||!Club.CanAssemble)return false;
            RefreshCandidate();return LockedTarget==key&&sockets.ContainsKey(key);
        }
        void RefreshCandidate()
        {
            if(!Held||!Club.CanAssemble||UI.InputBlocked){ClearTarget();return;}
            bool fin=Held.Definition.kind==PartKind.Fin;
            var grip=fin?(Held.FinReleasePosition??Held.transform.position):Held.transform.position;
            float Distance(string target,XRAssemblySocket socket,out XRFinPlacementIssue issue)
            {
                if(!UI.TryTargetPose(target,out var pose,out issue))return float.PositiveInfinity;
                return Vector3.Distance(fin?pose.position:socket.transform.position,grip);
            }
            float closest=float.PositiveInfinity;string key=null;var placementIssue=XRFinPlacementIssue.None;
            foreach(var pair in sockets)
            {
                float distance=Distance(pair.Key,pair.Value,out var candidateIssue);
                if(distance<closest){closest=distance;key=pair.Key;placementIssue=candidateIssue;}
            }
            // A small hysteresis prevents flicker between adjacent compatible ports,
            // but hovering one port never locks out a deliberately closer port.
            if(LockedTarget!=null&&sockets.TryGetValue(LockedTarget,out var previous))
            {
                float prior=Distance(LockedTarget,previous,out var priorIssue);
                if(prior<closest+.008f&&(prior<=XRAssemblySocket.SnapDistance||closest>XRAssemblySocket.SnapDistance))
                {key=LockedTarget;closest=prior;placementIssue=priorIssue;}
            }
            // Keep the closest bottle even when its pose is blocked. Only
            // diagnose an attempt that's close enough to snap.
            bool near=key!=null&&closest<=XRAssemblySocket.SnapDistance;
            LockedTarget=key;FinPlacementIssue=near?placementIssue:XRFinPlacementIssue.None;
            SocketReady=near&&placementIssue==XRFinPlacementIssue.None;
            // Keep the range warning visible on the clamped preview after the hand leaves the capture radius.
            FinPreviewIssue=FinPlacementIssue;
            if(fin&&!near&&closest<XRAssemblySocketCue.PreviewDistance)
                FinPreviewIssue=placementIssue==XRFinPlacementIssue.Height?placementIssue:XRFinPlacementIssue.Distance;
        }
        public bool TryReleaseSocket(XRSpatialPartToken token,out XRAssemblySocket socket)
        {
            socket=null;
            if(Held!=token)return false;
            RefreshCandidate();
            if(!SocketReady||!sockets.TryGetValue(LockedTarget,out var candidate)||!CanPlace(token,candidate.Key)||!SocketReady)return false;
            socket=candidate;
            if(token.Definition.kind==PartKind.Fin&&UI.TryTargetPose(socket.Key,out var pose))
                socket.transform.SetPositionAndRotation(pose.position,pose.rotation);
            return true;
        }
        public void PreviewSocket(string key){RefreshCandidate();if(LockedTarget==key)UI.SetTarget(key);}
        public void CommitSocket(XRAssemblySocket socket,XRSpatialPartToken token)
        {
            if(!token||!token.ReleasedTo(socket)||!CanPlace(token,socket.Key))return;
            var settings=S.progress.data;var cue=socket.GetComponent<XRAssemblySocketCue>();var point=cue?cue.FeedbackPoint:socket.transform.position;
            using var feedback=S.feedback.BeginSpatialAssembly(point,Table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.SocketReady,settings.uiHighContrast,settings.uiReduceTransparency),token.Definition,token.FeedbackHand,settings.uiReduceMotion);
            bool installed=UI.InstallAt(socket.Key);
            if(installed)token.Complete();socket.interactionManager.SelectExit((IXRSelectInteractor)socket,(IXRSelectInteractable)token.Grab);
            if(installed){Held=null;feedback.Commit();}else{token.ReturnHome();ReleaseMaterial(token);S.Notify(S.Notice??"当前放置未通过校验，材料已回到身前");}
        }
        public void PullLaunch(){if(!UI.PopoverOpen&&!Held&&!PreparationHeld&&Club.PrimaryAvailable)Table.Primary();}
        void SyncSockets()
        {
            poseFrame=-1;
            var valid=UI.Targets().ToList();foreach(var key in sockets.Keys.Where(k=>!valid.Any(v=>v.key==k)).ToArray()){sockets[key].gameObject.SetActive(false);Destroy(sockets[key].gameObject);sockets.Remove(key);}
            foreach(var target in valid)
            {
                if(!sockets.TryGetValue(target.key,out var socket))
                {
                    var go=new GameObject("Assembly snap interface · "+target.key);go.SetActive(false);go.layer=2;go.transform.SetParent(Root,false);
                    var trigger=go.AddComponent<SphereCollider>();trigger.isTrigger=true;trigger.radius=.09f;socket=go.AddComponent<XRAssemblySocket>();socket.Setup(this,target.key);
                    go.AddComponent<XRAssemblySocketCue>().Setup(socket);
                    sockets.Add(target.key,socket);go.SetActive(true);
                }
                socket.SetBottleTarget(Held&&Held.Definition.kind==PartKind.Bottle&&target.key!="root"?UI.TargetNode(target.key):null);
                socket.transform.position=target.position;
                socket.transform.rotation=UI.TargetRotation(target.key);
            }
        }
        // Cues call this once after the assembly's LateUpdate. Expensive graph
        // validation/registration stays throttled; moving poses do not.
        public void RefreshSocketPoses()
        {
            if(poseFrame==Time.frameCount)return;poseFrame=Time.frameCount;FollowAnchor();
            foreach(var pair in sockets)if(UI.TryTargetPose(pair.Key,out var pose))pair.Value.transform.SetPositionAndRotation(pose.position,pose.rotation);
            RefreshCandidate();
        }
        void Update()
        {if(!Table||S.progress==null)return;FollowAnchor();RefreshTools();RefreshCandidate();if(Time.unscaledTime<next)return;next=Time.unscaledTime+.1f;Materials.Refresh();SyncSockets();if(Table.Console)Table.Console.Document.gameObject.SetActive(false);}
        void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);if(Root)Destroy(Root.gameObject);}
    }
}
