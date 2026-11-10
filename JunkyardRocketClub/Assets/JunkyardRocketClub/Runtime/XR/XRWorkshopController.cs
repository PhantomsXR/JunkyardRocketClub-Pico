using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // XR state and game commands. No mobile view, UXML, pointer coordinates or widgets.
    public sealed class XRWorkshopController:MonoBehaviour
    {
        public struct Socket {public string key,label;public Vector3 position;}
        public XRTabletopWorkshop Table {get;private set;}
        public XRWorkshopUI View {get;private set;}
        public RocketPartDefinition Selected {get;private set;}
        public PartKind Category {get;private set;}=PartKind.Bottle;
        int symmetry=3;
        public int QuantityPreference=>symmetry;
        public int Quantity=>Selected&&(Selected.kind==PartKind.Fin||Selected.kind==PartKind.Weight)?symmetry:1;
        public string Target {get;private set;}
        public WorkshopPart Editing {get;private set;}
        public bool MaterialPopover=>View&&View.MaterialPopover;
        public bool PopoverOpen=>View&&View.PopoverOpen;
        public bool InputBlocked=>PopoverOpen&&!View.MaterialPopover||(View&&View.Toolkit&&View.Toolkit.AvatarEditing)||(Table.FreeRoom&&Table.FreeRoom.Placing);
        public bool CollectionOpen=>View&&View.ArchiveOpen;
        public bool Assembling {get;private set;}
        public HeightWorkshop Club=>Table.Session.heightWorkshop;
        public WorkshopSession Session=>Table.Session;
        public void Setup(XRTabletopWorkshop table,XRWorkshopUI view){Table=table;View=view;}
        public void ChooseCategory(PartKind kind){if(Table.Spatial?.Held)return;Category=kind;CancelSelection();View?.ResetMaterialPage();View?.ShowMaterials();}
        public void Inspect(RocketPartDefinition definition,RectTransform anchor=null)
        {if(!Club.CanAssemble||!definition||Table.Spatial?.Held)return;View.EnsureMaterialsVisible();if(Selected==definition&&View.MaterialPopover)return;bool changed=Category!=definition.kind;Selected=definition;Category=definition.kind;Editing=null;Assembling=false;if(changed)View.ShowMaterials();View.ShowMaterialWhenReady(definition,anchor);}
        public void SetQuantity(int value){symmetry=Mathf.Clamp(value,1,4);}
        public void ChooseMaterial()
        {
            if(!Selected||!Club.CanAssemble)return;var definition=Selected;
            if(!Session.progress.Owns(definition))
            {
                if(!Session.progress.HasPartAccess(definition)){View.ShowInformation("材料解锁",Session.progress.PartAccessText(definition));return;}
                int price=Session.progress.UnlockPrice(definition);
                if(Session.progress.data.coins<price){View.ShowInformation("金币不足","还差 "+(price-Session.progress.data.coins)+" 金币。可预装蓝图，超出库存的数量需确认补购。");return;}
                View.Confirm("购买材料 "+definition.title,"花费 "+price+" 金币，购买一件材料；完整回收后可继续使用。",()=>{if(Session.progress.Buy(definition)){Session.Notify("已解锁 "+definition.title);View.RefreshOwnership();Inspect(definition);}});return;
            }
            if(Table.Spatial.Materials.Dispense(definition))View.ClosePopover();
        }
        public void BeginAssembly(RocketPartDefinition definition,int quantity,bool navigateCatalog=true)
        {bool changed=navigateCatalog&&Category!=definition.kind;Selected=definition;if(navigateCatalog)Category=definition.kind;if(definition.kind==PartKind.Fin||definition.kind==PartKind.Weight)symmetry=Mathf.Clamp(quantity,1,4);Editing=null;Assembling=true;Target=null;View.ClosePopover();if(changed)View.ShowMaterials();}
        public void CancelSelection(){Selected=null;Editing=null;Assembling=false;Target=null;View?.ClosePopover();}
        public void SelectInstance(WorkshopPart part)
        {if(!Club.CanAssemble||!part||!part.attached||Table.Spatial?.Held)return;Selected=part.definition;Editing=part;Assembling=false;if(View.QuickDetachMode){Detach();return;}View.ShowInstalled(part);}
        public IEnumerable<Socket> Targets()
        {
            if(!Assembling||!Selected||!Club.CanAssemble||PopoverOpen||!Session.progress.Owns(Selected))yield break;
            var loose=Table.Spatial.Held;
            if(Session.bottle&&loose&&loose.DetachedNode!=null)
            {
                var next=Club.Build.Capture();next.AddRange(BuildNode.CopyAll(loose.DetachedNodes));
                if(HeightBuildGraph.Validate(next,Session.bottle.definition,Session.shop.catalog,out _))yield return new Socket{key="restore-node",label="放回原接口",position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(TargetLocalPose("restore-node").position))};
            }
            if(Session.bottle&&loose&&loose.HasCoreMount)
            {
                var position=CoreReturnPosition(loose);bool occupied=Session.parts.Any(p=>p&&p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==Selected.kind);
                if(!occupied)yield return new Socket{key="core-return",label="放回原安装位置",position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(position))};
            }
            var candidates=!Session.bottle?(Selected.kind==PartKind.Bottle?new List<(string key,string label)>{("root","安装主瓶")}:new List<(string key,string label)>()):Club.Build.Targets(Selected);
            foreach(var target in candidates)
            {
                if(target.key=="root"&&loose&&loose.ReturnToMaterialArea&&(loose.HasCoreMount||Selected.kind==PartKind.Fin&&Session.parts.Any(p=>p&&p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin)))continue;
                if(target.key=="root"&&Selected.kind==PartKind.Nose&&Club.Build.Nodes.Any(n=>n.parentId=="root"&&n.socket=="top"))continue;
                if(target.key=="root"&&Selected.kind==PartKind.Connector&&Session.parts.Any(p=>p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==PartKind.Nose)&&Selected.ability!=ModuleAbility.Parallel)continue;
                if(target.key=="root"&&(Selected.kind==PartKind.Connector||Selected.kind==PartKind.Utility))
                {var trial=Club.Build.Capture();trial.Add(new BuildNode{instanceId=Guid.NewGuid().ToString("N"),definitionId=Selected.id,parentId="root",socket=Selected.ability==ModuleAbility.Parallel||Selected.kind==PartKind.Utility?"body":"top"});if(!HeightBuildGraph.Validate(trial,Session.bottle.definition,Session.shop.catalog,out _))continue;}
                var position=Session.bottle?Session.bottle.transform.TransformPoint(LocalPosition(target.key)):Session.buildPosition;
                yield return new Socket{key=target.key,label=target.label,position=Table.Assembly.Map(position)};
            }
            if(!Session.bottle)yield break;
            foreach(var node in Club.Build.Nodes.Where(n=>Club.Build.Definition(n).kind==Selected.kind))
            {var copy=Club.Build.Capture();foreach(var member in Club.Build.EditGroup(node))copy.First(n=>n.instanceId==member.instanceId).definitionId=Selected.id;if(HeightBuildGraph.Validate(copy,Session.bottle.definition,Session.shop.catalog,out _))yield return new Socket{key="replace:"+node.instanceId,label="更换 "+Club.Build.Definition(node).title,position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(Club.Build.NodeMountPosition(node)))};}
        }
        Pose CoreReturnPose(BlueprintPart mount)
        {var p=mount.position;var held=Table.Spatial.Held;if(held.CoreBottleHeight>.001f)p.y*=Session.bottle.definition.height/held.CoreBottleHeight;if(Selected.kind==PartKind.Fin)p.y-=Club.Build.FinExtension("root");return new Pose(p,mount.rotation);}
        Vector3 CoreReturnPosition(XRSpatialPartToken token)=>CoreReturnPose(token.CoreMounts[0]).position;
        public BuildNode TargetNode(string key)
        {
            var held=Table.Spatial.Held;
            if(key=="restore-node")return held?.DetachedNode;
            if(key.StartsWith("replace:")){var original=Club.Build.Nodes.First(n=>n.instanceId==key.Substring(8)).Copy();original.definitionId=Selected.id;return original;}
            if(key=="core-return"||key=="root"&&Selected.kind!=PartKind.Connector&&Selected.kind!=PartKind.Utility)return null;
            string parent="root",socket=Selected.ability==ModuleAbility.Parallel||Selected.kind==PartKind.Utility?"body":"top";
            if(key!="root"){int slash=key.LastIndexOf('/');parent=key.Substring(0,slash);socket=key.Substring(slash+1);}
            return new BuildNode{definitionId=Selected.id,parentId=parent,socket=socket};
        }
        public Pose TargetLocalPose(string key)
        {
            var node=TargetNode(key);if(node!=null)return new Pose(Club.Build.NodeMountPosition(node),HeightBuildGraph.SocketRotation(node,Selected));
            if(key=="core-return")return CoreReturnPose(Table.Spatial.Held.CoreMounts[0]);
            if(Selected.kind==PartKind.Bottle)return new Pose(Vector3.zero,Quaternion.identity);
            var pose=Session.DesktopMountPose(Selected,0,Quantity);if(Selected.kind==PartKind.Fin)pose.position+=Vector3.down*Club.Build.FinExtension("root");return pose;
        }
        Vector3 LocalPosition(string key)=>TargetLocalPose(key).position;
        public System.Collections.Generic.List<Pose> PreviewPoses(string key)
        {
            var held=Table.Spatial.Held;
            if(key=="restore-node")return held.DetachedNodes.Select(n=>new Pose(Club.Build.NodeMountPosition(n),HeightBuildGraph.SocketRotation(n,Club.Build.Definition(n)))).ToList();
            if(key=="core-return")return held.CoreMounts.Select(CoreReturnPose).ToList();
            var node=TargetNode(key);
            if(key.StartsWith("replace:"))return Club.Build.EditGroup(Club.Build.Nodes.First(n=>n.instanceId==key.Substring(8))).OrderByDescending(n=>n.instanceId==key.Substring(8)).Select(n=>{var copy=n.Copy();copy.definitionId=Selected.id;return new Pose(Club.Build.NodeMountPosition(copy),HeightBuildGraph.SocketRotation(copy,Selected));}).ToList();
            int quantity=XRPartGeometry.Grouped(Selected)&&(node==null||Selected.kind==PartKind.Fin)?Quantity:1;var result=new System.Collections.Generic.List<Pose>();
            for(int i=0;i<quantity;i++)
            {
                if(node!=null){var copy=node.Copy();copy.radialAngle=i*360f/quantity;result.Add(new Pose(Club.Build.NodeMountPosition(copy),HeightBuildGraph.SocketRotation(copy,Selected)));}
                else{var pose=Session.DesktopMountPose(Selected,i,quantity);if(Selected.kind==PartKind.Fin)pose.position+=Vector3.down*Club.Build.FinExtension("root");result.Add(pose);}
            }
            return result;
        }
        public Quaternion TargetRotation(string key)=>Table.Assembly.Rotation*TargetLocalPose(key).rotation;
        public bool TryTargetPose(string key,out Pose pose)
        {
            pose=default;if(!Assembling||!Selected||!Club.CanAssemble||PopoverOpen)return false;
            var held=Table.Spatial.Held;var graph=Club.Build;
            if(key=="restore-node"){if(!Session.bottle||held?.DetachedNode==null||held.DetachedNode.parentId!="root"&&!graph.Nodes.Any(n=>n.instanceId==held.DetachedNode.parentId))return false;}
            else if(key=="core-return"){if(!Session.bottle||!held||!held.HasCoreMount||held.CoreMounts.Count==0)return false;}
            else if(key.StartsWith("replace:",StringComparison.Ordinal)){if(!Session.bottle||!graph.Nodes.Any(n=>n.instanceId==key.Substring(8)&&graph.Definition(n).kind==Selected.kind))return false;}
            else if(key!="root"){int slash=key.LastIndexOf('/');if(!Session.bottle||slash<0||!graph.Nodes.Any(n=>n.instanceId==key.Substring(0,slash)))return false;}
            else if(!Session.bottle&&Selected.kind!=PartKind.Bottle)return false;
            var local=TargetLocalPose(key);var position=Session.bottle?Session.bottle.transform.TransformPoint(local.position):Session.buildPosition;
            pose=new Pose(Table.Assembly.Map(position),Table.Assembly.Rotation*local.rotation);return true;
        }
        public bool SetTarget(string key){if(!Targets().Any(s=>s.key==key))return false;Target=key;return true;}
        public bool InstallAt(string key)
        {
            if(!SetTarget(key))return false;
            var loose=Table.Spatial.Held;
            if(key=="restore-node"){bool restored=loose&&Club.Build.RestoreDetachedNodes(loose.DetachedNodes);if(restored)CancelSelection();return restored;}
            if(key=="core-return"&&loose&&loose.HasCoreMount)
            {
                var design=Session.CaptureDesign();
                foreach(var mount in loose.CoreMounts)
                {
                    var pose=CoreReturnPose(mount);if(Selected.kind==PartKind.Fin)pose.position.y+=Club.Build.FinExtension("root");
                    int slot=0;while(design.pieces.Any(p=>p.slot==slot))slot++;
                    design.pieces.Add(new BlueprintPart{id=mount.id,position=pose.position,rotation=pose.rotation,slot=slot,freePose=true});
                }
                bool restored=Session.RestoreDesign(design);if(restored)CancelSelection();return restored;
            }
            var outgoing=new List<RocketPartDefinition>();
            if(key.StartsWith("replace:"))
            {var node=Club.Build.Nodes.First(n=>n.instanceId==key.Substring(8));outgoing.AddRange(Club.Build.EditGroup(node).Where(n=>Club.Build.Definition(n)!=Selected).Select(Club.Build.Definition));}
            else if(key=="root")
            {
                var core=Session.parts.Where(p=>p&&p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==Selected.kind).ToArray();
                if(core.Any(p=>p.definition!=Selected)||(Selected.kind==PartKind.Fin||Selected.kind==PartKind.Weight)&&core.Length>0&&core.Length!=Quantity)outgoing.AddRange(core.Select(p=>p.definition));
                if(Selected.kind==PartKind.Tape&&Session.reinforced&&Session.tape&&Session.tape!=Selected)outgoing.Add(Session.tape);
            }
            var materials=Table.Spatial.Materials;Rect incomingPlace=default;
            bool released=loose&&outgoing.Count>0&&materials.ReleaseInstallationPlace(loose,out incomingPlace);
            var returned=new List<XRSpatialPartToken>();if(outgoing.Count>0&&!materials.ReserveDetached(outgoing,out returned)){if(released)materials.RestoreInstallationPlace(loose,incomingPlace);return false;}
            bool ok=key.StartsWith("replace:")?Club.Build.ReplaceNode(key.Substring(8),Selected):key=="root"&&Selected.kind!=PartKind.Connector&&Selected.kind!=PartKind.Utility?Club.Install(Selected,Quantity):Club.Build.Add(Selected,key,Quantity);
            if(ok)CancelSelection();else{foreach(var token in returned)materials.Consume(token);if(released)materials.RestoreInstallationPlace(loose,incomingPlace);}return ok;
        }
        System.Collections.Generic.List<WorkshopPart> DetachmentParts(WorkshopPart part)
        {
            var graph=Club.Build;string id=graph.PartId(part);bool grouped=XRPartGeometry.Grouped(part.definition);
            var removed=part==Session.bottle?Session.parts.Where(p=>p&&p.attached).ToList():id!=null?graph.RemovalNodes(id).Select(n=>graph.PartFor(n.instanceId)).Where(p=>p).ToList():Session.parts.Where(p=>p&&p.attached&&!graph.OwnsPart(p)&&(grouped?p.definition.kind==part.definition.kind:p==part)).ToList();
            removed.Remove(part);removed.Insert(0,part);return removed;
        }
        public int DetachmentCount(WorkshopPart part)
            =>!part||!part.attached?0:DetachmentParts(part).Count+(part==Session.bottle&&Session.reinforced&&Session.tape?1:0);
        public bool TryDetachToMaterials(WorkshopPart part,out XRSpatialPartToken primary,UnityEngine.XR.XRNode? hand=null)
        {
            primary=null;if(!part||!part.attached||!Club.CanAssemble||Table.Spatial.Held)return false;
            var graph=Club.Build;string id=graph.PartId(part);var removed=DetachmentParts(part);
            var groups=removed.GroupBy(p=>
            {
                string nodeId=graph.PartId(p);var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==nodeId);
                return XRPartGeometry.Grouped(p.definition)?(node?.parentId??"core")+":"+p.definition.kind:nodeId??"root:"+p.definition.id;
            }).Select(g=>g.ToList()).ToList();
            if(!Table.Spatial.Materials.ReserveDetached(groups,out var tokens))return false;
            if(part==Session.bottle&&Session.reinforced&&Session.tape)
            {
                if(!Table.Spatial.Materials.ReserveDetached(new[]{Session.tape},out var tape)){foreach(var token in tokens)Table.Spatial.Materials.Consume(token);return false;}
                tokens.AddRange(tape);
            }
            var settings=Session.progress.data;
            using var feedback=Session.feedback.BeginSpatialAssembly(Table.Assembly.Map(part.transform.position),Table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.SocketAvailable,settings.uiHighContrast,settings.uiReduceTransparency),null,hand,settings.uiReduceMotion);
            bool done=true;
            if(part==Session.bottle)Session.ClearAssembly();else if(id!=null)done=graph.Remove(id);
            else{Session.BeginHeightAssemblyBatch();try{foreach(var actual in removed)Session.Detach(actual,true);}finally{Session.EndHeightAssemblyBatch();}}
            if(!done){foreach(var token in tokens)Table.Spatial.Materials.Consume(token);return false;}
            feedback.Commit();primary=tokens[0];CancelSelection();Session.SaveBlueprint();Session.Notify("部件已拆下 · 松手后悬浮待取");return true;
        }
        public bool TryDetachReinforcement()
        {
            if(!Club.CanAssemble||!Session.reinforced||!Session.tape)return false;
            if(!Table.Spatial.Materials.ReserveDetached(new[]{Session.tape},out var tokens))return false;
            if(!Club.RemoveCore(PartKind.Tape)){foreach(var token in tokens)Table.Spatial.Materials.Consume(token);return false;}
            View.ClosePopover();Session.Notify("加固带已取下");return true;
        }
        public void Detach()
        {
            if(!Editing||!Club.CanAssemble)return;TryDetachToMaterials(Editing,out _);
        }
        public void MoveSelected(Vector3 delta)
        {if(!Editing||!Club.CanAssemble)return;var node=Club.Build.PartId(Editing);if(node!=null)Club.Build.MoveNode(node,delta);else Club.MoveCore(Editing.definition.kind,delta.y);}
        public void RotateSelected(float degrees){if(Editing&&Club.CanAssemble)Club.RotateCore(Editing.definition.kind,degrees);}
        public void Primary()
        {
            if(Table.Tutorial&&Table.Tutorial.Active&&!Table.Tutorial.AllowsPrimary)return;
            if(InputBlocked||Table.Spatial?.Held||Table.Spatial?.PreparationHeld==true||View.PowerDragging)return;if(View.ReopenResult())return;View.DismissHoverPreview();
            if(Club.Friends.Active){Table.Primary();return;}
            if(Club.CanAddPower&&Club.CanMount&&Club.PressureRisk.StartsWith("危险")){View.Confirm("准备好看它翻车了吗？","当前压力超过结构极限，可能爆裂。爆裂或损坏会损失材料；已回收的部件可以继续使用。",()=>Club.Advance(),"知道风险，继续");return;}
            Club.Advance();
        }
    }
}
