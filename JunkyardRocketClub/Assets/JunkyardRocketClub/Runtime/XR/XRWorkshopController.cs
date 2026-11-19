using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    internal enum XRFinPlacementIssue { None, Alignment, Height, Overlap, Distance }

    // XR state and game commands. No mobile view, UXML, pointer coordinates or widgets.
    public sealed class XRWorkshopController:MonoBehaviour
    {
        public struct Socket {public string key,label;public Vector3 position;}
        public XRTabletopWorkshop Table {get;private set;}
        public XRWorkshopUI View {get;private set;}
        public RocketPartDefinition Selected {get;private set;}
        public PartKind Category {get;private set;}=PartKind.Bottle;
        int symmetry=3;
        readonly XRFinOverlap finOverlap=new();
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
        void OnDestroy()=>finOverlap.Dispose();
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
                View.Confirm("购买材料 "+definition.title,"花费 "+price+" 金币，购买一件材料；完整回收后可继续使用。",()=>{
                    if(!Session.progress.Buy(definition))return;
                    if(View.Toolkit)View.Toolkit.ConfirmMaterialPurchase(definition);
                    else Session.Notify("已购买 "+definition.title);
                    View.RefreshOwnership();Inspect(definition);
                });return;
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
            string restoredBottlePort=null;
            if(Session.bottle&&loose&&loose.DetachedNode!=null)
            {
                var next=Club.Build.Capture();next.AddRange(BuildNode.CopyAll(loose.DetachedNodes));
                if(HeightBuildGraph.Validate(next,Session.bottle.definition,Session.shop.catalog,out _))
                {
                    // The original mount and the empty connector slot are the same physical target.
                    if(Selected.kind==PartKind.Bottle)restoredBottlePort=loose.DetachedNode.parentId+"/"+loose.DetachedNode.socket;
                    yield return new Socket{key="restore-node",label="放回原接口",position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(TargetLocalPose("restore-node").position))};
                }
            }
            if(Session.bottle&&loose&&loose.HasCoreMount)
            {
                bool occupied=Session.parts.Any(p=>p&&p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==Selected.kind);
                if(!occupied||Selected.kind==PartKind.Fin)yield return new Socket{key="core-return",label="放回原安装位置",position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(TargetLocalPose("core-return").position))};
            }
            if(Selected.kind==PartKind.Fin)
            {
                if(!Session.bottle)yield break;
                if((!loose||!loose.HasCoreMount)&&CanAppendFins("root"))yield return FinSocket("root","主瓶");
                var graph=Club.Build;
                foreach(var bottle in graph.Nodes.Where(n=>graph.Definition(n).kind==PartKind.Bottle))
                    if(loose?.DetachedNode?.parentId!=bottle.instanceId&&CanAppendFins(bottle.instanceId))
                        yield return FinSocket(bottle.instanceId+"/body",graph.Definition(bottle).title);
                yield break;
            }
            var candidates=!Session.bottle?(Selected.kind==PartKind.Bottle?new List<(string key,string label)>{("root","安装主瓶")}:new List<(string key,string label)>()):Club.Build.Targets(Selected);
            foreach(var target in candidates)
            {
                if(target.key==restoredBottlePort)continue;
                // A detached secondary bottle can be moved between mounts without replacing the main bottle.
                if(target.key=="root"&&Session.bottle&&Selected.kind==PartKind.Bottle&&loose&&loose.DetachedNode!=null)continue;
                if(target.key=="root"&&loose&&loose.ReturnToMaterialArea&&loose.HasCoreMount)continue;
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
        Socket FinSocket(string key,string bottleName)=>new Socket{
            key=key,label=bottleName+" / 侧面",position=Table.Assembly.Map(Session.bottle.transform.TransformPoint(LocalPosition(key)))
        };
        IEnumerable<WorkshopPart> CoreFins()=>Session.parts.Where(p=>p&&p.attached&&p.definition.kind==PartKind.Fin&&!Club.Build.OwnsPart(p));
        bool CanAppendFins(string parent)
        {
            var graph=Club.Build;
            int existing=graph.FinsOn(parent).Count();
            if(parent=="root")existing+=CoreFins().Count();
            return existing+Quantity<=HeightBuildGraph.MaxFinsPerBottle&&
                (parent=="root"||graph.Nodes.Count+Quantity<=HeightBuildGraph.MaxNodes);
        }
        IEnumerable<float> InstalledFinAngles(string parent)
        {
            foreach(var node in Club.Build.FinsOn(parent))yield return node.radialAngle;
            if(parent=="root")foreach(var fin in CoreFins())yield return FinAngle(fin.assemblyPosition);
        }
        float[] FinAppendAngles(string key)
        {
            var occupied=InstalledFinAngles(FinParent(key)).ToList();
            if(occupied.Count==0)return Enumerable.Range(0,Quantity).Select(i=>i*360f/Quantity).ToArray();

            var angles=new float[Quantity];
            for(int i=0;i<angles.Length;i++)
            {
                occupied.Sort();
                float largest=0,midpoint=0;
                for(int j=0;j<occupied.Count;j++)
                {
                    float next=j+1==occupied.Count?occupied[0]+360:occupied[j+1];
                    float gap=next-occupied[j];
                    if(gap<=largest)continue;
                    largest=gap;
                    midpoint=occupied[j]+gap*.5f;
                }
                angles[i]=Mathf.Repeat(midpoint,360);
                occupied.Add(angles[i]);
            }
            return angles;
        }
        bool IsFinAppend(string key)=>Selected.kind==PartKind.Fin&&key!="core-return"&&key!="restore-node"&&!key.StartsWith("replace:");
        List<Pose> FinAppendPoses(string key)
        {
            var node=TargetNode(key);
            var result=new List<Pose>(Quantity);
            foreach(float angle in FinAppendAngles(key))
            {
                var rotation=Quaternion.Euler(0,-angle,0);
                if(node==null)
                {
                    float height=-Session.bottle.definition.height*.25f-Club.Build.FinExtension("root");
                    result.Add(new Pose(rotation*new Vector3(.067f,height,0),rotation));
                }
                else
                {
                    node.radialAngle=angle;
                    result.Add(new Pose(Club.Build.NodeMountPosition(node),rotation));
                }
            }
            return result;
        }
        Pose CoreReturnPose(BlueprintPart mount)
        {var p=mount.position;var held=Table.Spatial.Held;if(held.CoreBottleHeight>.001f)p.y*=Session.bottle.definition.height/held.CoreBottleHeight;if(Selected.kind==PartKind.Fin)p.y-=Club.Build.FinExtension("root");return new Pose(p,mount.rotation);}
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
        Pose BaseTargetLocalPose(string key)
        {
            var node=TargetNode(key);if(node!=null)return new Pose(Club.Build.NodeMountPosition(node),HeightBuildGraph.SocketRotation(node,Selected));
            if(key=="core-return")return CoreReturnPose(Table.Spatial.Held.CoreMounts[0]);
            if(Selected.kind==PartKind.Bottle)return new Pose(Vector3.zero,Quaternion.identity);
            return Session.DesktopMountPose(Selected,0,Quantity);
        }
        public Pose TargetLocalPose(string key)=>TargetLocalPose(key,out _);
        Pose TargetLocalPose(string key,out XRFinPlacementIssue issue)
        {
            issue=XRFinPlacementIssue.None;
            if(Selected.kind!=PartKind.Fin)return BaseTargetLocalPose(key);
            var poses=BasePreviewPoses(key);
            var adjustment=AdjustFins(key,poses);
            issue=adjustment.issue;
            return AdjustedFinPose(poses[0],adjustment.center,adjustment.turn,adjustment.rise);
        }
        string FinParent(string key)
        {
            if(key=="root"||key=="core-return")return "root";
            if(key=="restore-node")return Table.Spatial.Held.DetachedNode.parentId;
            return key.Substring(0,key.LastIndexOf('/'));
        }
        static float WrapFinAngle(float angle)
        {
            float wrapped=Mathf.Repeat(angle,360);
            return wrapped<360?wrapped:0;
        }
        static float FinAngle(Vector3 relative)=>WrapFinAngle(Mathf.Atan2(relative.z,relative.x)*Mathf.Rad2Deg);
        (Vector3 center,float turn,float rise,XRFinPlacementIssue issue) AdjustFins(string key,IReadOnlyList<Pose> poses)
        {
            var held=Table.Spatial.Held;
            if(!held||!Session.bottle||key.StartsWith("replace:")||
                (!held.Grab.isSelected&&!held.FinReleasePosition.HasValue))return (Vector3.zero,0,0,XRFinPlacementIssue.None);

            string parent=FinParent(key);
            var graph=Club.Build;
            var parentNode=parent=="root"?null:graph.Nodes.First(n=>n.instanceId==parent);
            var center=parentNode==null?Vector3.zero:graph.Position(parentNode);
            var parentBottle=parentNode==null?Session.bottle.definition:graph.Definition(parentNode);
            float rise=FinSlide(key,poses[0].position,parentBottle,out bool withinHeight);
            var bottle=Session.bottle.transform;
            var origin=Table.Assembly.Map(bottle.TransformPoint(center));
            var hand=Quaternion.Inverse(Table.Assembly.Rotation*bottle.rotation)*((held.FinReleasePosition??held.transform.position)-origin);
            if(new Vector2(hand.x,hand.z).sqrMagnitude<.000025f)return (center,0,rise,XRFinPlacementIssue.Alignment);

            float turn=Mathf.DeltaAngle(FinAngle(poses[0].position-center),FinAngle(hand));
            if(!withinHeight)return (center,turn,rise,XRFinPlacementIssue.Height);

            bool graphMount=key!="root"&&key!="core-return";
            var previewFit=XRPartGeometry.FinFitOffset(parentBottle,graphMount);
            foreach(var installed in Session.parts)
            {
                if(!installed||!installed.attached)continue;
                var part=installed.definition;
                bool fin=part.kind==PartKind.Fin;
                if(!fin&&(part.kind!=PartKind.Nozzle||!graph.OwnsPart(installed)))continue;
                var host=XRPartGeometry.ParentBottle(installed,Session);
                var fit=fin?XRPartGeometry.FinFitOffset(host,graph.OwnsPart(installed)):Vector3.zero;
                var mount=new Pose(installed.MountPosition+installed.assemblyRotation*fit,installed.assemblyRotation);
                foreach(var basis in poses)
                {
                    var preview=AdjustedFinPose(basis,center,turn,rise);
                    preview.position+=preview.rotation*previewFit;
                    bool overlaps=fin?finOverlap.Intersects(Selected,preview,part,mount):
                        finOverlap.IntersectsNozzle(Selected,preview,part,host,mount);
                    if(overlaps)return (center,turn,rise,XRFinPlacementIssue.Overlap);
                }
            }
            return (center,turn,rise,XRFinPlacementIssue.None);
        }
        static Pose AdjustedFinPose(Pose pose,Vector3 center,float turn,float rise)
        {
            var rotation=Quaternion.Euler(0,-turn,0);
            return new Pose(center+rotation*(pose.position-center)+Vector3.up*rise,rotation*pose.rotation);
        }
        float FinSlide(string key,Vector3 basePosition,RocketPartDefinition parentBottle,out bool withinRange)
        {
            var held=Table.Spatial.Held;
            var bottle=Session.bottle.transform;
            var anchor=Table.Assembly.Map(bottle.TransformPoint(basePosition));
            var axis=Table.Assembly.Map(bottle.TransformPoint(basePosition+Vector3.up))-anchor;
            float requested=Vector3.Dot((held.FinReleasePosition??held.transform.position)-anchor,axis)/axis.sqrMagnitude;
            float min,max;
            if(key=="root"||key=="core-return")
            {
                var range=HeightWorkshop.FinHeightRange(Session.bottle.definition.height);
                float extension=Club.Build.FinExtension("root");
                min=range.min-extension-basePosition.y;
                max=range.max-extension-basePosition.y;
                if(key=="core-return")
                    foreach(var mount in held.CoreMounts)
                    {
                        float y=CoreReturnPose(mount).position.y;
                        min=Mathf.Max(min,range.min-extension-y);
                        max=Mathf.Min(max,range.max-extension-y);
                    }
            }
            else
            {
                var range=HeightBuildGraph.FinOffsetHeightRange(parentBottle);
                min=range.min;
                max=range.max;
                if(key=="restore-node")
                    foreach(var fin in held.DetachedNodes)
                    {
                        min=Mathf.Max(min,range.min-fin.offset.y);
                        max=Mathf.Min(max,range.max-fin.offset.y);
                    }
            }

            // Keep the preview at the nearest legal row while rejecting a release beyond it.
            withinRange=requested>=min-.0001f&&requested<=max+.0001f;
            return Mathf.Clamp(requested,min,max);
        }
        Vector3 LocalPosition(string key)=>TargetLocalPose(key).position;
        public List<Pose> PreviewPoses(string key)
        {
            var poses=BasePreviewPoses(key);
            if(Selected.kind!=PartKind.Fin||poses.Count==0)return poses;
            var adjustment=AdjustFins(key,poses);
            for(int i=0;i<poses.Count;i++)
                poses[i]=AdjustedFinPose(poses[i],adjustment.center,adjustment.turn,adjustment.rise);
            return poses;
        }
        internal List<Pose> BasePreviewPoses(string key)
        {
            if(IsFinAppend(key))return FinAppendPoses(key);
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
        public bool TryTargetPose(string key,out Pose pose)=>TryTargetPose(key,out pose,out _);
        internal bool TryTargetPose(string key,out Pose pose,out XRFinPlacementIssue issue)
        {
            issue=XRFinPlacementIssue.None;pose=default;if(!Assembling||!Selected||!Club.CanAssemble||PopoverOpen)return false;
            var held=Table.Spatial.Held;var graph=Club.Build;
            if(key=="restore-node"){if(!Session.bottle||held?.DetachedNode==null||held.DetachedNode.parentId!="root"&&!graph.Nodes.Any(n=>n.instanceId==held.DetachedNode.parentId))return false;}
            else if(key=="core-return"){if(!Session.bottle||!held||!held.HasCoreMount||held.CoreMounts.Count==0)return false;}
            else if(key.StartsWith("replace:",StringComparison.Ordinal)){if(!Session.bottle||!graph.Nodes.Any(n=>n.instanceId==key.Substring(8)&&graph.Definition(n).kind==Selected.kind))return false;}
            else if(key!="root"){int slash=key.LastIndexOf('/');if(!Session.bottle||slash<0||!graph.Nodes.Any(n=>n.instanceId==key.Substring(0,slash)))return false;}
            else if(!Session.bottle&&Selected.kind!=PartKind.Bottle)return false;
            var local=TargetLocalPose(key,out issue);var position=Session.bottle?Session.bottle.transform.TransformPoint(local.position):Session.buildPosition;
            pose=new Pose(Table.Assembly.Map(position),Table.Assembly.Rotation*local.rotation);return true;
        }
        public bool SetTarget(string key){if(!Targets().Any(s=>s.key==key))return false;Target=key;return true;}
        public bool InstallAt(string key)
        {
            if(!SetTarget(key))return false;
            var loose=Table.Spatial.Held;
            var adjustment=Selected.kind==PartKind.Fin?AdjustFins(key,BasePreviewPoses(key)):(center:Vector3.zero,turn:0f,rise:0f,issue:XRFinPlacementIssue.None);
            if(adjustment.issue!=XRFinPlacementIssue.None)return false;
            if(key=="restore-node")
            {
                var nodes=loose.DetachedNodes;
                if(adjustment.turn!=0||adjustment.rise!=0)
                {
                    nodes=BuildNode.CopyAll(nodes);
                    var rotation=Quaternion.Euler(0,-adjustment.turn,0);
                    foreach(var node in nodes)
                    {
                        node.radialAngle=WrapFinAngle(node.radialAngle+adjustment.turn);
                        node.offset=rotation*node.offset+Vector3.up*adjustment.rise;
                    }
                }
                bool restored=Club.Build.RestoreDetachedNodes(nodes);if(restored)CancelSelection();return restored;
            }
            if(key=="core-return"&&loose&&loose.HasCoreMount)
            {
                if(Selected.kind==PartKind.Fin)
                {
                    float extension=Club.Build.FinExtension("root");
                    var fins=loose.CoreMounts.Select(mount=>{
                        var pose=AdjustedFinPose(CoreReturnPose(mount),adjustment.center,adjustment.turn,adjustment.rise);
                        pose.position.y+=extension;
                        return new BlueprintPart{id=mount.id,finGroup=mount.finGroup,position=pose.position,rotation=pose.rotation,freePose=true};
                    }).ToList();
                    bool installed=Session.AppendCoreFins(fins);if(installed)CancelSelection();return installed;
                }
                var design=Session.CaptureDesign();
                foreach(var mount in loose.CoreMounts)
                {
                    var pose=CoreReturnPose(mount);
                    int slot=0;while(design.pieces.Any(p=>p.slot==slot))slot++;
                    design.pieces.Add(new BlueprintPart{id=mount.id,position=pose.position,rotation=pose.rotation,slot=slot,freePose=true});
                }
                bool restored=Session.RestoreDesign(design);if(restored)CancelSelection();return restored;
            }
            if(IsFinAppend(key))
            {
                bool installed;
                if(key=="root")
                {
                    string group=Guid.NewGuid().ToString("N");
                    float extension=Club.Build.FinExtension("root");
                    var fins=PreviewPoses(key).Select(p=>new BlueprintPart{
                        id=Selected.id,finGroup=group,freePose=true,position=p.position+Vector3.up*extension,rotation=p.rotation
                    }).ToList();
                    installed=Session.AppendCoreFins(fins);
                }
                else
                {
                    var angles=FinAppendAngles(key).Select(angle=>WrapFinAngle(angle+adjustment.turn)).ToArray();
                    installed=Club.Build.AppendFins(FinParent(key),Selected,angles,adjustment.rise);
                }
                if(installed)CancelSelection();
                return installed;
            }
            var outgoing=new List<RocketPartDefinition>();
            if(key.StartsWith("replace:"))
            {var node=Club.Build.Nodes.First(n=>n.instanceId==key.Substring(8));outgoing.AddRange(Club.Build.EditGroup(node).Where(n=>Club.Build.Definition(n)!=Selected).Select(Club.Build.Definition));}
            else if(key=="root")
            {
                var core=Session.parts.Where(p=>p&&p.attached&&!Club.Build.OwnsPart(p)&&p.definition.kind==Selected.kind).ToArray();
                if(core.Any(p=>p.definition!=Selected)||Selected.kind==PartKind.Weight&&core.Length>0&&core.Length!=Quantity)outgoing.AddRange(core.Select(p=>p.definition));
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
            var removed=part==Session.bottle?Session.parts.Where(p=>p&&p.attached).ToList():id!=null?graph.RemovalNodes(id).Select(n=>graph.PartFor(n.instanceId)).Where(p=>p).ToList():
                part.definition.kind==PartKind.Fin?CoreFins().Where(p=>p.SameFinGroup(part)).ToList():
                Session.parts.Where(p=>p&&p.attached&&!graph.OwnsPart(p)&&(grouped?p.definition.kind==part.definition.kind:p==part)).ToList();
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
                if(p.definition.kind==PartKind.Fin)return (node?.parentId??"core")+":fin:"+p.definition.id+":"+p.finGroup;
                return XRPartGeometry.Grouped(p.definition)?(node?.parentId??"core")+":"+p.definition.kind:nodeId??"root:"+p.definition.id;
            }).Select(g=>g.ToList()).ToList();
            if(!Table.Spatial.Materials.ReserveDetached(groups,out var tokens))return false;
            if(part==Session.bottle&&Session.reinforced&&Session.tape)
            {
                if(!Table.Spatial.Materials.ReserveDetached(new[]{Session.tape},out var tape)){foreach(var token in tokens)Table.Spatial.Materials.Consume(token);return false;}
                tokens.AddRange(tape);
            }
            var settings=Session.progress.data;
            using var feedback=Session.feedback.BeginSpatialDetach(Table.Assembly.Map(part.transform.position),Table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.SocketAvailable,settings.uiHighContrast,settings.uiReduceTransparency),part.definition,hand,settings.uiReduceMotion);
            bool done=true;
            if(part==Session.bottle)Session.ClearAssembly();else if(id!=null)done=graph.Remove(id);
            else{Session.BeginHeightAssemblyBatch();try{foreach(var actual in removed)Session.Detach(actual,true);}finally{Session.EndHeightAssemblyBatch();}
                if(part.definition.kind==PartKind.Fin)graph.RefreshFinExtension("root");}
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
        {if(!Editing||!Club.CanAssemble)return;var node=Club.Build.PartId(Editing);if(node!=null)Club.Build.MoveNode(node,delta);else if(Editing.definition.kind==PartKind.Fin)Club.MoveCoreFinGroup(Editing,delta.y);else Club.MoveCore(Editing.definition.kind,delta.y);}
        public void RotateSelected(float degrees){if(Editing&&Club.CanAssemble)Club.RotateCore(Editing.definition.kind,degrees,Editing);}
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
