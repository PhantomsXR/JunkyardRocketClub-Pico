using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public enum AssemblyInspectionMode { Part, Replace, Move, Rotate, Loose, SelectPart }
    [DefaultExecutionOrder(80)]
    public sealed class WorkshopAssemblyInspection:MonoBehaviour
    {
        public WorkshopSession session {get;private set;}
        public bool IsOpen {get;private set;}
        public WorkshopPart Selected {get;private set;}
        public AssemblyInspectionMode Mode {get;private set;}
        public WorkshopAssemblyPanel Panel {get;private set;}
        public WorkshopAssemblyGizmo Gizmo {get;private set;}
        WorkshopAssemblyOutline outline;
        public RocketPartDefinition Candidate {get;private set;}
        public bool Pending=>Mode==AssemblyInspectionMode.Replace||session.EditingAssemblyPose||HasPointerCapture||session.EditingLoosePose;
        public bool IsAdjusting=>Mode==AssemblyInspectionMode.Move||Mode==AssemblyInspectionMode.Rotate;
        public bool Precise {get;set;}
        public int AdjustmentUndoCount {get;private set;}
        public float Expansion=>expansion;
        float lateralOffset=.20f;
        public Vector3 RootOffset=>(Vector3.up*.38f+Vector3.right*lateralOffset)*Smooth(expansion);
        public Bounds PresentationBounds
        {
            get{var b=WorkshopArt.VisualBounds(session.bottle.Visual.gameObject);foreach(var p in session.parts)if(p.attached||p==Selected)b.Encapsulate(WorkshopArt.VisualBounds(p.Visual.gameObject));return b;}
        }
        public bool Snap {get;set;}
        public int Axes {get;set;}
        public bool RootPivot {get;set;}
        public bool LooseRotation {get;private set;}
        public bool Rotating=>Mode==AssemblyInspectionMode.Rotate||Mode==AssemblyInspectionMode.Loose&&LooseRotation;
        public string Readout {get;set;}
        float expansion;GameObject candidateVisual;WorkshopPart preparingGrab;
        readonly Dictionary<WorkshopPart,LineRenderer> guides=new Dictionary<WorkshopPart,LineRenderer>();
        readonly Dictionary<Collider,bool> triggerStates=new Dictionary<Collider,bool>();
        readonly Dictionary<WorkshopPart,Pose> removedPoses=new Dictionary<WorkshopPart,Pose>();
        readonly Dictionary<WorkshopPart,Vector3> layoutOffsets=new Dictionary<WorkshopPart,Vector3>();int layoutFrame=-1;
        readonly Dictionary<WorkshopPart,Vector3> displayOffsets=new Dictionary<WorkshopPart,Vector3>();
        readonly Dictionary<WorkshopPart,int> offsetFrames=new Dictionary<WorkshopPart,int>();Vector3 layoutRight;
        readonly List<Coroutine> placements=new List<Coroutine>();
        WorkshopPart stagedLoose;
        int pointerOwner=int.MinValue;bool panelPress;Vector2 pointerStart,pointerLast;bool pointerMoved;
        public bool HasPointerCapture=>pointerOwner!=int.MinValue;
        // The visible card surface stops click-through; only a pressed visible control activates.
        public bool BlocksRay(Ray ray)=>IsOpen&&Panel&&Panel.TryRayPoint(ray,out _);
        public bool PointerDown(Ray ray,int id)
        {
            if(!IsOpen||HasPointerCapture)return false;
            if(Panel&&Panel.Press(ray,out var point))
            {pointerOwner=id;panelPress=true;pointerStart=pointerLast=point;pointerMoved=false;return true;}
            if(Gizmo.BeginDrag(ray)){pointerOwner=id;panelPress=false;return true;}return false;
        }
        public void PointerMove(Ray ray,int id)
        {
            if(id!=pointerOwner)return;
            if(!panelPress){Gizmo.Drag(ray);return;}
            if(Panel.CapturedPoint(ray,out var point)&&Vector2.Distance(pointerStart,point)>14)pointerMoved=true;
            if(pointerMoved)Panel.DragPointer(ray,pointerLast,out pointerLast);
        }
        public void PointerUp(Ray ray,int id)
        {
            if(id!=pointerOwner)return;bool wasPanel=panelPress;pointerOwner=int.MinValue;panelPress=false;
            if(wasPanel)Panel.Release(ray,pointerMoved);else Gizmo.EndDrag();
        }
        public void CancelPointer(int id=int.MinValue)
        {if(id!=int.MinValue&&id!=pointerOwner)return;Gizmo?.CancelDrag();Panel?.CancelPress();pointerOwner=int.MinValue;panelPress=false;if(IsOpen&&Selected)RefreshPanel();}
        static float Smooth(float t)=>t*t*(3-2*t);
        public void Setup(WorkshopSession owner)
        {
            session=owner;owner.inspection=this;Mode=AssemblyInspectionMode.Part;
            if(WorkshopAssets.Active.assemblyInspectorPrefab)
            {Panel=Instantiate(WorkshopAssets.Active.assemblyInspectorPrefab,transform).GetComponent<WorkshopAssemblyPanel>();Panel.Setup(this);Panel.gameObject.SetActive(false);}
            Gizmo=new GameObject("Assembly transform tools").AddComponent<WorkshopAssemblyGizmo>();Gizmo.transform.SetParent(transform,false);Gizmo.Setup(this);
            outline=gameObject.AddComponent<WorkshopAssemblyOutline>();
        }
        public bool Activate(WorkshopPart part)
        {
            if(!session.CanEdit||!part||(!part.attached&&!part.workbenchLoose))return false;
            if(!IsOpen){if(!Open())return false;return !part.attached?Select(part):true;}
            return Select(part);
        }
        public bool Open()
        {
            if(IsOpen||!session.CanEdit||!session.bottle||session.parts.Any(p=>p.IsHeld))return false;
            IsOpen=true;Mode=AssemblyInspectionMode.Part;Selected=null;Precise=false;
            lateralOffset=.20f+Mathf.Max(0,session.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)-6)*.03f;
            layoutRight=Vector3.ProjectOnPlane(session.rig.view.transform.right,Vector3.up).normalized;
            session.shop.DismissInspector();session.shop.inspectorMotion?.SetPinned(false);
            foreach(var part in session.parts.Where(p=>p.attached))
            {
                var c=part.GetComponent<Collider>();if(c&&!triggerStates.ContainsKey(c)){triggerStates[c]=c.isTrigger;c.isTrigger=true;}
            }
            var phone=session.GetComponent<WorkshopMobileController>();if(phone)phone.EnterAssemblyInspection();
            session.feedback.Play("tap",session.bottle.transform.position);return true;
        }
        public bool Select(WorkshopPart part)
        {
            if(!IsOpen||!part||part.session!=session||(!part.attached&&!part.workbenchLoose))return false;
            if(Pending&&part!=Selected){session.Notify("先完成或取消当前部件操作");return false;}
            if(Pending)return true;
            if(stagedLoose&&stagedLoose!=part&&!stagedLoose.attached&&!stagedLoose.IsHeld)WorkshopLooseLayout.Park(stagedLoose);
            Selected=part;StageLoose(part);Mode=AssemblyInspectionMode.Part;Precise=false;Readout=null;RefreshPanel();session.feedback.Play("tap",part.transform.position);return true;
        }
        void StageLoose(WorkshopPart part)
        {
            if(!WorkshopLooseLayout.UsesPointer(session)||part.attached||!part.pointerParked)return;
            stagedLoose=part;part.pointerParked=false;
            var to=session.buildPosition+Vector3.up*.38f+Vector3.right*(lateralOffset-.32f)+Vector3.back*.06f;
            placements.Add(StartCoroutine(StageMove(part,to)));
        }
        IEnumerator StageMove(WorkshopPart part,Vector3 to)
        {
            var from=part.transform.position;
            for(float t=0;t<1;t+=Time.unscaledDeltaTime/.18f){if(!part||part.attached||part!=Selected||Mode==AssemblyInspectionMode.Loose||part.IsHeld)yield break;part.transform.position=Vector3.Lerp(from,to,Smooth(t));part.body.position=part.transform.position;yield return null;}
            if(part&&!part.attached&&part==Selected){part.transform.position=to;part.body.position=to;}
        }
        public bool CanRestoreSelected=>Selected&&!Selected.attached&&removedPoses.ContainsKey(Selected);
        public void ShowPartList(){if(!IsOpen||Pending)return;ClearCandidate();Mode=AssemblyInspectionMode.SelectPart;RefreshPanel();}
        public void InstallSelected()
        {
            if(!Selected||Selected.attached||!session.CanEdit||Pending)return;
            if(session.TryInstall(Selected,true)){Mode=AssemblyInspectionMode.Part;RefreshPanel();}
        }
        public void AddSamePart()
        {
            if(!Selected||!Selected.attached||Pending||!session.CanEdit)return;
            var d=Selected.definition;if(d.kind!=PartKind.Fin&&d.kind!=PartKind.Weight)return;
            var added=session.shop.InstallDefinition(d);if(added){Selected=added;Mode=AssemblyInspectionMode.Part;RefreshPanel();}
        }
        public void Close(bool immediate=false,bool settleLoose=true)
        {
            if(!session)return;
            CancelPointer();session.EndAssemblyPose(true);session.EndLoosePose(true);ClearCandidate();
            bool wasOpen=IsOpen;IsOpen=false;Selected=null;preparingGrab=null;Mode=AssemblyInspectionMode.Part;
            if(Panel)Panel.gameObject.SetActive(false);
            if(immediate)
            {
                expansion=0;RestoreTriggers();
                if(session.bottle&&session.phase==SessionPhase.Build&&!session.IsTransferring)
                {session.bottle.transform.position=session.buildPosition;session.bottle.body.position=session.buildPosition;}
                foreach(var p in session.parts)if(p.attached)p.SyncAssemblyPose();
            }
            if(wasOpen&&settleLoose)foreach(var p in session.parts.Where(p=>p.workbenchLoose&&!p.attached&&!p.IsHeld&&p.body.isKinematic).ToArray())PlaceLooseOnBench(p);
        }
        public bool PrepareLaunch()
        {
            if(Pending){session.Notify("先完成或取消部件操作，再试射");return false;}
            if(session.parts.Any(p=>p.IsHeld)){session.Notify("先放下手中的部件，再试射");return false;}
            Close(true);return true;
        }
        public Vector3 OffsetFor(WorkshopPart part)
        {
            if(expansion<=0||part==session.bottle||!part.attached||part==preparingGrab||part.IsHeld){displayOffsets.Remove(part);offsetFrames.Remove(part);return Vector3.zero;}
            if(part==Selected&&IsAdjusting)return DisplayOffset(part,Vector3.zero);
            if(layoutFrame!=Time.frameCount)
            {
                layoutFrame=Time.frameCount;layoutOffsets.Clear();
                foreach(var group in session.parts.Where(p=>p.attached&&p!=session.bottle).GroupBy(p=>p.definition.kind))
                {
                    var peers=group.OrderBy(p=>p.slot).ToArray();
                    for(int i=0;i<peers.Length;i++)
                    {
                        var p=peers[i];var k=p.definition.kind;Vector3 offset;
                        if(k==PartKind.Nose)offset=Vector3.up*.20f;
                        else if(k==PartKind.Nozzle)offset=Vector3.down*.10f;
                        else
                        {
                            // Open banks face the inspection direction: no hidden rear ring of parts.
                            int row=i/2;float bank=i%2==0?-1:1;
                            var right=layoutRight;
                            var destination=session.bottle.transform.InverseTransformDirection(right)*bank*(.29f+(row/3)*.18f)+Vector3.up*((row%3-1)*.22f);
                            if(k==PartKind.Weight)destination+=new Vector3(0,.22f,.035f);offset=destination-p.assemblyPosition;
                        }
                        layoutOffsets[p]=offset;
                    }
                }
            }
            return DisplayOffset(part,layoutOffsets.TryGetValue(part,out var result)?result*Smooth(expansion):Vector3.zero);
        }
        Vector3 DisplayOffset(WorkshopPart part,Vector3 target)
        {
            displayOffsets.TryGetValue(part,out var current);
            if(!offsetFrames.TryGetValue(part,out int frame)||frame!=Time.frameCount)
            {current=Vector3.Lerp(current,target,1-Mathf.Exp(-28*Time.unscaledDeltaTime));if(Vector3.Distance(current,target)<.0001f)current=target;displayOffsets[part]=current;offsetFrames[part]=Time.frameCount;}
            return current;
        }
        public void PrepareGrab(WorkshopPart part)
        {
            if(!IsOpen)return;
            Gizmo.CancelDrag();session.EndAssemblyPose(true);session.EndLoosePose(true);ClearCandidate();Selected=part;Mode=AssemblyInspectionMode.Part;preparingGrab=part;
            part.SyncAssemblyPose();RefreshPanel();
        }
        public void BeginReplace()
        {
            if(!IsOpen||!Selected||!Selected.attached||Pending)return;
            Mode=AssemblyInspectionMode.Replace;Candidate=Selected.definition;RefreshPanel();
        }
        public void PreviewReplacement(RocketPartDefinition definition)
        {
            if(Mode!=AssemblyInspectionMode.Replace||!Selected||definition.kind!=Selected.definition.kind)return;
            ClearCandidate();Candidate=definition;
            if(definition!=Selected.definition)
            {candidateVisual=WorkshopArt.PartVisual(definition,Selected.transform);candidateVisual.name="Candidate preview · not installed";Selected.Visual.gameObject.SetActive(false);}
            WorkshopSpatialUI.InvalidateGeometry();
            RefreshPanel(false);
        }
        public bool ConfirmReplacement()
        {
            if(Mode!=AssemblyInspectionMode.Replace||!Candidate)return false;
            var d=Candidate;ClearCandidate();
            if(!session.ReplaceAssemblyPart(Selected,d)){Candidate=d;session.Notify("尚未解锁或金币不足，原部件已保留");RefreshPanel();return false;}
            Mode=AssemblyInspectionMode.Part;RefreshPanel();return true;
        }
        void ClearCandidate()
        {
            if(candidateVisual){candidateVisual.SetActive(false);Destroy(candidateVisual);candidateVisual=null;}
            if(Selected&&Selected.Visual)Selected.Visual.gameObject.SetActive(true);Candidate=null;WorkshopSpatialUI.InvalidateGeometry();
        }
        public bool BeginAdjust(bool rotate=false)
        {
            if(!Selected||!Selected.attached||Selected==session.bottle||Pending)return false;
            Mode=rotate?AssemblyInspectionMode.Rotate:AssemblyInspectionMode.Move;Precise=false;AdjustmentUndoCount=0;Readout=null;RefreshPanel();return true;
        }
        public bool EnsurePoseTransaction()
        {
            if(!Selected)return false;
            return Selected.attached?session.EditingAssemblyPose||session.BeginAssemblyPose(Selected):session.EditingLoosePose||session.BeginLoosePose(Selected);
        }
        public void FinishManipulation(bool changed)
        {
            if(Selected&&Selected.attached)
            {
                bool valid=session.ValidAssemblyPose(Selected);
                if(!changed||!valid){session.EndAssemblyPose(true);if(changed&&!valid){Readout="未贴合有效连接 · 已恢复";session.feedback.Play("fail",Selected.transform.position);}}
                else {session.EndAssemblyPose(false);AdjustmentUndoCount++;Readout="已保存 · 可撤销";}
            }
            else {session.EndLoosePose(!changed);if(changed)stagedLoose=null;}
            RefreshPanel();
        }
        public void UndoAdjustment()
        {
            if(session.EditingAssemblyPose){session.EndAssemblyPose(true);Readout="已取消数值输入";RefreshPanel();return;}
            if(AdjustmentUndoCount<=0||!session.CanUndo)return;
            var part=Selected;int count=AdjustmentUndoCount;bool rotate=Rotating,precise=Precise;
            var offsets=new Dictionary<WorkshopPart,Vector3>(displayOffsets);
            session.UndoDesign();Open();Select(part);BeginAdjust(rotate);Precise=precise;AdjustmentUndoCount=count-1;expansion=1;
            foreach(var pair in offsets)displayOffsets[pair.Key]=pair.Value;offsetFrames.Clear();
            session.bottle.transform.position=session.buildPosition+RootOffset;session.bottle.body.position=session.bottle.transform.position;
            Readout="已撤销上一次调整";RefreshPanel();
        }
        public void SetTransformMode(bool rotate)
        {if(!IsAdjusting&&Mode!=AssemblyInspectionMode.Loose)return;Gizmo.CancelDrag();if(Mode==AssemblyInspectionMode.Loose)LooseRotation=rotate;else Mode=rotate?AssemblyInspectionMode.Rotate:AssemblyInspectionMode.Move;Readout=null;RefreshPanel();}
        public bool Complete()
        {
            Gizmo.EndDrag();
            if(Mode==AssemblyInspectionMode.Replace)return ConfirmReplacement();
            if(Mode==AssemblyInspectionMode.Loose)
            {
                if(!session.EditingLoosePose)session.BeginLoosePose(Selected);
                bool nearBottle=session.bottle&&Vector3.Distance(Selected.transform.position,session.bottle.transform.position)<session.bottle.definition.height*.5f+.07f;
                bool installed=nearBottle&&session.TryInstall(Selected);session.EndLoosePose(false);if(!installed)PlaceLooseOnBench(Selected);
                Mode=AssemblyInspectionMode.Part;RefreshPanel();return true;
            }
            if(!session.EndAssemblyPose(false)){RefreshPanel(false);return false;}
            Mode=AssemblyInspectionMode.Part;Readout=null;RefreshPanel();return true;
        }
        public void CancelOperation()
        {
            Gizmo.CancelDrag();session.EndAssemblyPose(true);session.EndLoosePose(true);ClearCandidate();Mode=AssemblyInspectionMode.Part;Readout=null;RefreshPanel();
        }
        public bool RemoveSelected()
        {
            if(!Selected||Selected==session.bottle||!Selected.attached||Pending||!session.CanEdit)return false;
            var part=Selected;removedPoses[part]=new Pose(part.assemblyPosition,part.assemblyRotation);session.Detach(part);
            part.body.isKinematic=true;part.body.useGravity=false;WorkshopLooseLayout.Park(part);StageLoose(part);Mode=AssemblyInspectionMode.Part;RefreshPanel();return true;
        }
        public bool RestoreSelected()
        {
            if(!Selected||Selected.attached||!removedPoses.TryGetValue(Selected,out var pose)||!session.CanEdit)return false;
            bool okay=session.ReinstallInspectionPart(Selected,pose);if(okay){Mode=AssemblyInspectionMode.Part;RefreshPanel();}return okay;
        }
        public void TakeLoose()
        {if(!Selected||Selected.attached||Pending||!session.BeginLoosePose(Selected))return;Selected.pointerParked=false;Selected.body.isKinematic=true;Selected.body.useGravity=false;LooseRotation=false;Mode=AssemblyInspectionMode.Loose;Precise=false;RefreshPanel();}
        public void StoreSelected()
        {
            if(!Selected||Selected.attached||Pending||!session.CanEdit)return;
            session.BeginDesignEdit();
            var p=Selected;Selected=null;if(Panel)Panel.gameObject.SetActive(false);placements.Add(StartCoroutine(Store(p)));
        }
        IEnumerator Store(WorkshopPart part)
        {
            var from=part.transform.position;part.body.isKinematic=true;part.body.useGravity=false;
            for(float t=0;t<1;t+=Time.deltaTime/.38f){if(!part)yield break;part.transform.position=Vector3.Lerp(from,part.home,Smooth(t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*.1f;part.body.position=part.transform.position;yield return null;}
            if(part)part.ReturnHome();
        }
        public void PlaceLooseOnBench(WorkshopPart part)
        {if(part&&!part.attached&&!part.IsHeld){if(part.pointerParked)return;if(part==stagedLoose&&WorkshopLooseLayout.UsesPointer(session))WorkshopLooseLayout.Park(part);else placements.Add(StartCoroutine(Settle(part)));}}
        IEnumerator Settle(WorkshopPart part)
        {
            part.FitLooseCollider();
            var from=part.transform.position;var c=part.GetComponent<Collider>();bool trigger=c&&c.isTrigger;if(c)c.isTrigger=true;
            var bounds=WorkshopArt.VisualBounds(part.Visual.gameObject);float bottom=part.transform.position.y-bounds.min.y;
            var to=new Vector3(Mathf.Clamp(from.x,-.55f,.55f),1.02f+Mathf.Max(.025f,bottom),Mathf.Clamp(from.z,-.12f,.40f));
            for(float t=0;t<1;t+=Time.deltaTime/.28f){if(!part)yield break;part.transform.position=Vector3.Lerp(from,to,Smooth(t));part.body.position=part.transform.position;yield return null;}
            if(!part)yield break;part.transform.position=to;part.body.position=to;if(c)c.isTrigger=triggerStates.TryGetValue(c,out var original)?original:trigger;
            triggerStates.Remove(c);part.body.isKinematic=false;part.body.useGravity=true;part.body.detectCollisions=true;session.feedback.Play("tap",to);
        }
        public void RefreshPanel(bool rebuild=true)
        {if(Panel&&IsOpen&&Selected){Panel.gameObject.SetActive(true);Panel.Refresh(rebuild);}}
        void Update()
        {
            if(!session||session.progress==null)return;
            if(IsOpen&&UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true&&!session.rig.touch)
            {if(Pending)CancelOperation();else Close();}
            if(IsOpen&&(!session.CanEdit||!session.bottle)){Close(true);return;}
            expansion=Mathf.MoveTowards(expansion,IsOpen?1:0,Time.unscaledDeltaTime/.32f);
            if(expansion==0)RestoreTriggers();
            if(preparingGrab&&!preparingGrab.IsHeld){preparingGrab=null;RefreshPanel();}
            if(Selected&&!Selected.attached&&!Selected.workbenchLoose){Selected=null;if(Panel)Panel.gameObject.SetActive(false);}
        }
        void RestoreTriggers()
        {foreach(var pair in triggerStates)if(pair.Key)pair.Key.isTrigger=pair.Value;triggerStates.Clear();}
        void LateUpdate()
        {
            if(!session)return;
            if(outline)outline.Show(IsOpen?Selected:null);
            foreach(var p in session.parts)if(p.attached)p.SyncAssemblyPose();
            foreach(var pair in guides)if(pair.Value)pair.Value.enabled=false;
            if(expansion<=.02f||!session.bottle)return;
            foreach(var p in session.parts.Where(p=>p.attached&&p!=session.bottle&&p!=preparingGrab&&!p.IsHeld))
            {
                var collider=p.GetComponent<Collider>();if(collider&&!triggerStates.ContainsKey(collider)){triggerStates[collider]=collider.isTrigger;collider.isTrigger=true;}
                if(!guides.TryGetValue(p,out var line)||!line)
                {line=WorkshopArt.Line("Assembly guide",transform,new[]{Vector3.zero,Vector3.zero},new Color(.73f,.80f,.67f),.0014f);line.useWorldSpace=true;guides[p]=line;}
                line.enabled=p!=Selected||Mode!=AssemblyInspectionMode.Move&&Mode!=AssemblyInspectionMode.Rotate;
                line.SetPosition(0,session.bottle.transform.TransformPoint(p.assemblyPosition));line.SetPosition(1,p.transform.position);
            }
            if(Panel&&Panel.gameObject.activeSelf)Panel.RefreshPose();
        }
        void OnDestroy()
        {RestoreTriggers();foreach(var pair in guides)if(pair.Value&&pair.Value.sharedMaterial)Destroy(pair.Value.sharedMaterial);}
        void OnApplicationFocus(bool focus){if(!focus)CancelPointer();}
        void OnApplicationPause(bool paused){if(paused)CancelPointer();}
        public void StopPresentationMoves(){StopAllCoroutines();placements.Clear();}
    }
}
