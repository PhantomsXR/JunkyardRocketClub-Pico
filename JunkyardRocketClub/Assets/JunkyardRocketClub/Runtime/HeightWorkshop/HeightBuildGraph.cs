using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    [Serializable] public sealed class BuildNode
    {
        public string instanceId,definitionId,parentId="root",socket,finGroup;
        public Vector3 offset;public float radialAngle,delay=.8f,separation=2.4f;public bool autoSeparate=true;
        public BuildNode Copy()=>new BuildNode{instanceId=instanceId,definitionId=definitionId,parentId=parentId,socket=socket,finGroup=finGroup,offset=offset,radialAngle=radialAngle,delay=delay,separation=separation,autoSeparate=autoSeparate};
        public static List<BuildNode> CopyAll(IEnumerable<BuildNode> nodes)=>nodes?.Where(n=>n!=null).Select(n=>n.Copy()).ToList()??new List<BuildNode>();
    }
    [Serializable] public sealed class PropulsionUnitSpec
    {
        public string id,detachId;public float capacity,nozzleArea,strength,connectionLoad=10000,startDelay,separationTime=-1,detachedDryMass,detachedDrag;
        public bool feedsRoot;
        public Vector3 position,liquidCenter;public float height;public string[] detachNodeIds;
    }
    public sealed partial class HeightBuildGraph:MonoBehaviour
    {
        public const int MaxNodes=32,MaxBodies=5,MaxDepth=8;
        internal const int MaxFinsPerBottle=4;
        internal const float MaxNodeOffset=.04f;
        internal static (float min,float max) FinOffsetHeightRange(RocketPartDefinition bottle)
        {
            var range=HeightWorkshop.FinHeightRange(bottle.height);
            float anchor=bottle.height*.25f;
            // Keep legacy offsets valid on even the shortest bottles.
            return (Mathf.Min(-MaxNodeOffset,range.min+anchor),Mathf.Max(MaxNodeOffset,range.max+anchor));
        }
        HeightWorkshop owner;WorkshopSession S=>owner.session;
        readonly List<BuildNode> nodes=new List<BuildNode>();
        readonly Dictionary<string,WorkshopPart> visuals=new Dictionary<string,WorkshopPart>();
        public IReadOnlyList<BuildNode> Nodes=>nodes;
        public int BodyCount=>1+nodes.Count(n=>Definition(n)?.kind==PartKind.Bottle);
        public int Cost=>nodes.Sum(n=>Definition(n)?.buildCost??0);
        public void Setup(HeightWorkshop club){owner=club;}
        public RocketPartDefinition Definition(BuildNode n)=>S.shop.catalog.FirstOrDefault(d=>d.id==n.definitionId);
        public float BottleStrength(BuildNode n)=>Definition(n).strength+nodes.Where(c=>c.parentId==n.instanceId&&Definition(c).kind==PartKind.Tape).Sum(c=>Definition(c).strength);
        public bool OwnsPart(WorkshopPart p)=>visuals.Values.Contains(p);
        public List<BuildNode> Capture()=>BuildNode.CopyAll(nodes);
        public string PartId(WorkshopPart p)=>visuals.FirstOrDefault(x=>x.Value==p).Key;
        public WorkshopPart PartFor(string id)=>visuals.GetValueOrDefault(id);
        public static bool Compatible(RocketPartDefinition parent,RocketPartDefinition child,string socket)
        {
            if(!parent||!child)return false;
            if(parent.kind==PartKind.Bottle)
            {
                if(socket=="top")return child.kind==PartKind.Nose||child.kind==PartKind.Connector&&child.ability!=ModuleAbility.Parallel;
                if(socket=="bottom")return child.kind==PartKind.Nozzle;
                if(socket=="body")return child.kind==PartKind.Tape||child.kind==PartKind.Utility||child.kind==PartKind.Weight||child.kind==PartKind.Fin||child.kind==PartKind.Connector&&child.ability==ModuleAbility.Parallel;
            }
            return parent.kind==PartKind.Connector&&child.kind==PartKind.Bottle&&
                (parent.ability==ModuleAbility.Parallel?(socket=="left"||socket=="right"):socket=="upper");
        }
        public static bool Validate(IReadOnlyList<BuildNode> items,RocketPartDefinition root,RocketPartDefinition[] catalog,out string error)
        {
            error="";if(items==null||items.Count==0)return true;
            return ValidateInternal(items,root,catalog,out error);
        }
        static bool ValidateInternal(IReadOnlyList<BuildNode> items,RocketPartDefinition root,RocketPartDefinition[] catalog,out string error)
        {
            error="";if(!root||items.Count>MaxNodes){error="结构超过部件数限制或缺少主瓶";return false;}
            var map=new Dictionary<string,BuildNode>();var occupied=new HashSet<string>();
            var finMounts=new HashSet<(string parent,string definition,float angle,Vector3 offset)>();int bodies=1;
            foreach(var n in items)
            {
                if(n==null||string.IsNullOrEmpty(n.instanceId)||n.instanceId.Length<4||n.instanceId.Length>64||n.instanceId=="root"||!map.TryAdd(n.instanceId,n)){error="结构实例 ID 缺失或重复";return false;}
                var d=Array.Find(catalog,p=>p.id==n.definitionId);
                if(!d||!float.IsFinite(n.offset.sqrMagnitude)||!float.IsFinite(n.radialAngle)||n.radialAngle<0||n.radialAngle>=360||!float.IsFinite(n.delay)||!float.IsFinite(n.separation)||n.delay<0||n.delay>3||(d.ability==ModuleAbility.Separation&&n.separation<n.delay+.2f)||n.separation>8){error="零件缺失、位置或自动时序超出范围";return false;}
                if(d.kind==PartKind.Bottle)bodies++;
            }
            if(bodies>MaxBodies){error="最多使用五个瓶体";return false;}
            foreach(var n in items)
            {
                var d=Array.Find(catalog,p=>p.id==n.definitionId);
                var parent=n.parentId=="root"?root:map.TryGetValue(n.parentId??"",out var p)?Array.Find(catalog,x=>x.id==p.definitionId):null;
                if(!Compatible(parent,d,n.socket)){error="接口不兼容或缺少父节点："+d.title;return false;}
                if(d.kind==PartKind.Fin)
                {
                    var range=FinOffsetHeightRange(parent);
                    var lateral=new Vector2(n.offset.x,n.offset.z);
                    if(lateral.magnitude>MaxNodeOffset+.00001f||n.offset.y<range.min-.00001f||n.offset.y>range.max+.00001f)
                    {error="尾翼位置超出范围";return false;}
                    if(!finMounts.Add((n.parentId,n.definitionId,n.radialAngle,n.offset)))
                    {error="接口已被占用："+parent.title;return false;}
                }
                else
                {
                    if(n.offset.magnitude>MaxNodeOffset){error="零件位置超出范围";return false;}
                    string key=n.parentId+"/"+n.socket+(n.socket=="body"?"/"+n.definitionId:"");
                    if(!occupied.Add(key)){error="接口已被占用："+parent.title;return false;}
                }
                if((d.ability==ModuleAbility.FinExtension||d.ability==ModuleAbility.Fairing)&&items.Count(x=>x.parentId==n.parentId&&Array.Find(catalog,p=>p.id==x.definitionId).ability==d.ability)>1){error="同一瓶体只需一个"+d.title;return false;}
                if(d.ability==ModuleAbility.Recovery&&(n.parentId!="root"||items.Count(x=>Array.Find(catalog,p=>p.id==x.definitionId).ability==ModuleAbility.Recovery)>1))
                {error="主瓶最多安装一个回收器，彩带与降落伞不能叠装";return false;}
                if(d.ability==ModuleAbility.ImpactProtection&&(n.parentId!="root"||items.Count(x=>Array.Find(catalog,p=>p.id==x.definitionId).ability==ModuleAbility.ImpactProtection)>1))
                {error="主瓶最多安装一件缓冲垫";return false;}
                if(d.kind==PartKind.Tape&&d.consumable&&items.Count(x=>x.parentId==n.parentId&&Array.Find(catalog,p=>p.id==x.definitionId).kind==PartKind.Tape)>1)
                {error="同一瓶体只能使用一种加固带";return false;}
                if(d.kind==PartKind.Fin&&items.Count(x=>x.parentId==n.parentId&&Array.Find(catalog,p=>p.id==x.definitionId).kind==PartKind.Fin)>MaxFinsPerBottle){error="每个瓶体最多四片尾翼";return false;}
                var seen=new HashSet<string>{n.instanceId};string cursor=n.parentId;int depth=0;
                while(cursor!="root")
                {if(!map.TryGetValue(cursor??"",out var next)||!seen.Add(cursor)||++depth>MaxDepth){error="结构断开、循环或过深";return false;}cursor=next.parentId;}
            }
            return true;
        }
        bool IsReservoir(BuildNode n)=>Definition(n).kind==PartKind.Bottle&&!Ancestors(n).Any(a=>Definition(a).ability==ModuleAbility.Parallel||Definition(a).ability==ModuleAbility.Separation||Definition(a).ability==ModuleAbility.DelayValve);
        public bool Preflight(out string error)
        {
            if(!Validate(nodes,S.bottle?S.bottle.definition:null,S.shop.catalog,out error))return false;
            if(nodes.Any(n=>n.parentId=="root"&&n.socket=="top")&&S.parts.Any(p=>p.attached&&!OwnsPart(p)&&p.definition.kind==PartKind.Nose)){error="主瓶顶部已有头锥，请先拆下或移到上层瓶体";return false;}
            foreach(var n in nodes.Where(n=>Definition(n).kind==PartKind.Bottle))
                if(!IsReservoir(n)&&!nodes.Any(c=>c.parentId==n.instanceId&&Definition(c).kind==PartKind.Nozzle))
                {error=Definition(n).title+"缺少喷嘴，不能形成有效推进接口";return false;}
            if(nodes.Any(n=>Definition(n).kind==PartKind.Nozzle&&nodes.Any(p=>p.instanceId==n.parentId&&IsReservoir(p)))){error="串联储压瓶共用主喷口，请拆下额外喷嘴";return false;}
            return true;
        }
        public List<(string key,string label)> Targets(RocketPartDefinition child)
        {
            var result=new List<(string,string)>{("root","主瓶 / 更换或安装")};
            foreach(var parent in nodes)
            {
                var d=Definition(parent);if(child.kind==PartKind.Nozzle&&IsReservoir(parent))continue;foreach(string socket in new[]{"top","bottom","body","upper","left","right"})
                    if(Compatible(d,child,socket)&&(!nodes.Any(n=>n.parentId==parent.instanceId&&n.socket==socket)||socket=="body"))
                    {
                        if(child.kind==PartKind.Fin&&nodes.Any(n=>n.parentId==parent.instanceId&&Definition(n).kind==PartKind.Fin))continue;
                        var trial=Capture();trial.Add(new BuildNode{instanceId=Guid.NewGuid().ToString("N"),definitionId=child.id,parentId=parent.instanceId,socket=socket});
                        if(Validate(trial,S.bottle.definition,S.shop.catalog,out _))result.Add((parent.instanceId+"/"+socket,d.title+" · "+parent.instanceId.Substring(0,4)+" / "+SocketName(socket)));
                    }
            }
            return result;
        }
        static string SocketName(string socket)=>socket=="upper"?"上接口":socket=="left"?"左侧":socket=="right"?"右侧":socket=="top"?"顶部":socket=="bottom"?"喷口":"侧面";
        public bool Add(RocketPartDefinition d,string target,int count=1)
        {
            if(!owner.CanAssemble||!S.bottle||!S.progress.Owns(d))return false;
            string parent="root",socket=d.ability==ModuleAbility.Parallel||d.kind==PartKind.Utility?"body":"top";
            if(target!="root"){int split=target.LastIndexOf('/');if(split<1)return false;parent=target.Substring(0,split);socket=target.Substring(split+1);}
            var parentNode=nodes.FirstOrDefault(n=>n.instanceId==parent);
            if(d.kind==PartKind.Nozzle&&parentNode!=null&&IsReservoir(parentNode)){S.Notify("串联储压瓶共用主瓶喷口；独立喷嘴用于并联、分离或延时瓶体");return false;}
            if(parent=="root"&&socket=="top"&&S.parts.Any(p=>p.attached&&!OwnsPart(p)&&p.definition.kind==PartKind.Nose)){S.Notify("先拆下主瓶头锥，腾出顶部连接接口");return false;}
            var next=Capture();int number=d.kind==PartKind.Fin?Mathf.Clamp(count,1,4):1;
            if(d.kind==PartKind.Fin&&nodes.Any(n=>n.parentId==parent&&Definition(n).kind==PartKind.Fin)){S.Notify("该瓶已有尾翼组，请选中已装尾翼进行更换或拆卸");return false;}
            for(int i=0;i<number;i++)next.Add(new BuildNode{instanceId=Guid.NewGuid().ToString("N"),definitionId=d.id,parentId=parent,socket=socket,autoSeparate=d.ability!=ModuleAbility.DelayValve,radialAngle=i*360f/number});
            if(!Validate(next,S.bottle.definition,S.shop.catalog,out var error)){S.Notify(error);return false;}
            if(owner.Friends&&!owner.Friends.CheckNodes(next))return false;
            S.BeginDesignEdit();Restore(next);S.feedback.AssemblyAudio(d,S.buildPosition);S.SaveBlueprint();S.Notify("已连接 "+d.title+" · 父子结构已更新");return true;
        }
        public bool ReplaceNode(string id,RocketPartDefinition definition)
        {
            if(!owner.CanAssemble||!definition||!S.progress.Owns(definition))return false;
            var next=Capture();var node=next.FirstOrDefault(n=>n.instanceId==id);if(node==null)return false;
            if(Definition(node).kind!=definition.kind)return false;
            foreach(var member in EditGroup(node))next.First(n=>n.instanceId==member.instanceId).definitionId=definition.id;
            if(!Validate(next,S.bottle.definition,S.shop.catalog,out var error)){S.Notify(error);return false;}
            if(owner.Friends&&!owner.Friends.CheckNodes(next))return false;
            S.BeginDesignEdit();Restore(next);S.feedback.AssemblyAudio(definition,S.buildPosition);S.SaveBlueprint();return true;
        }
        public bool Remove(string id)
        {
            var selected=nodes.FirstOrDefault(n=>n.instanceId==id);
            if(!owner.CanAssemble||selected==null)return false;
            S.BeginDesignEdit();var removed=RemovalNodes(id).Select(n=>n.instanceId).ToHashSet();
            if(Definition(selected).kind==PartKind.Fin)
            {
                foreach(string key in removed)
                {
                    if(visuals.Remove(key,out var part)&&part)
                    {
                        part.body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                        part.ReturnHome();
                    }
                }
                nodes.RemoveAll(n=>removed.Contains(n.instanceId));
                RefreshFinExtension(selected.parentId);
            }
            else Restore(Capture().Where(n=>!removed.Contains(n.instanceId)));
            S.feedback.Play("unsnap",S.buildPosition);S.SaveBlueprint();S.Notify("已拆下子结构 · 所有材料可再次使用");return true;
        }
        public bool RestoreDetachedNode(BuildNode node)=>node!=null&&RestoreDetachedNodes(new[]{node});
        public bool RestoreDetachedNodes(IEnumerable<BuildNode> restored)
        {
            var copy=BuildNode.CopyAll(restored);if(!owner.CanAssemble||copy.Count==0||copy.Any(node=>nodes.Any(n=>n.instanceId==node.instanceId)))return false;
            if(copy.All(n=>Definition(n)?.kind==PartKind.Fin))return AppendFinNodes(copy,null);
            var next=Capture();next.AddRange(copy);if(!Validate(next,S.bottle.definition,S.shop.catalog,out var error)){S.Notify(error);return false;}
            if(owner.Friends&&!owner.Friends.CheckNodes(next))return false;
            S.BeginDesignEdit();Restore(next);S.SaveBlueprint();S.feedback.Play("snap",S.buildPosition);return true;
        }
        internal IEnumerable<BuildNode> FinsOn(string parentId)=>nodes.Where(n=>n.parentId==parentId&&Definition(n).kind==PartKind.Fin);
        internal bool AppendFins(string parentId,RocketPartDefinition definition,IReadOnlyList<float> angles,float offset)
        {
            if(!definition||definition.kind!=PartKind.Fin||angles.Count==0||!S.progress.Owns(definition)||
                (owner.Rankings&&!owner.Rankings.Allows(definition))||(owner.Friends&&!owner.Friends.Allows(definition)))return false;
            string group=Guid.NewGuid().ToString("N");
            return AppendFinNodes(angles.Select(angle=>new BuildNode{
                instanceId=Guid.NewGuid().ToString("N"),definitionId=definition.id,parentId=parentId,socket="body",
                radialAngle=angle,offset=Vector3.up*offset,finGroup=group
            }).ToList(),definition);
        }
        bool AppendFinNodes(List<BuildNode> additions,RocketPartDefinition newMaterial)
        {
            if(!owner.CanAssemble||!S.bottle)return false;
            var next=Capture();
            next.AddRange(additions);
            if(!Validate(next,S.bottle.definition,S.shop.catalog,out var error)){S.Notify(error);return false;}
            if(owner.Friends&&!owner.Friends.CheckNodes(next))return false;

            S.BeginDesignEdit();
            nodes.AddRange(additions);
            foreach(var node in additions)AttachNode(node);
            foreach(string parent in additions.Select(n=>n.parentId).Distinct())RefreshFinExtension(parent);
            S.SaveBlueprint();
            if(newMaterial)
            {
                S.feedback.AssemblyAudio(newMaterial,S.buildPosition);
                S.Notify("已连接 "+newMaterial.title+" · 父子结构已更新");
            }
            else S.feedback.Play("snap",S.buildPosition);
            return true;
        }
        public bool RemoveSingleSubtree(string id)
        {
            if(!owner.CanAssemble||!nodes.Any(n=>n.instanceId==id))return false;
            var removed=Descendants(id).Select(n=>n.instanceId).ToHashSet();var next=Capture().Where(n=>!removed.Contains(n.instanceId)).ToList();
            S.BeginDesignEdit();Restore(next);S.feedback.Play("unsnap",S.buildPosition);S.SaveBlueprint();return true;
        }
        public bool MoveNode(string id,Vector3 delta)
        {
            if(!owner.CanAssemble||!float.IsFinite(delta.sqrMagnitude))return false;var node=nodes.FirstOrDefault(n=>n.instanceId==id);if(node==null)return false;
            var next=MovedOffset(node,delta);if(next==node.offset)return false;
            var shift=next-node.offset;
            var edits=EditGroup(node).ToDictionary(n=>n.instanceId,n=>MovedOffset(n,shift));
            var design=Capture();
            foreach(var member in design)if(edits.TryGetValue(member.instanceId,out var offset))member.offset=offset;
            if(!Validate(design,S.bottle.definition,S.shop.catalog,out _))return false;
            S.BeginDesignEdit();Restore(design);S.SaveBlueprint();return true;
        }
        Vector3 MovedOffset(BuildNode node,Vector3 delta)
        {
            var next=node.offset+delta;
            if(Definition(node).kind!=PartKind.Fin||node.offset.magnitude<=MaxNodeOffset)
                return Vector3.ClampMagnitude(next,MaxNodeOffset);
            var parent=node.parentId=="root"?S.bottle.definition:Definition(nodes.First(n=>n.instanceId==node.parentId));
            var range=FinOffsetHeightRange(parent);
            var lateral=Vector2.ClampMagnitude(new Vector2(next.x,next.z),MaxNodeOffset);
            return new Vector3(lateral.x,Mathf.Clamp(next.y,range.min,range.max),lateral.y);
        }
        public bool SetTiming(string id,float delay,float separation,bool autoSeparate)
        {
            if(!owner.CanAssemble)return false;var n=nodes.FirstOrDefault(x=>x.instanceId==id);
            if(n==null||(Definition(n).ability!=ModuleAbility.Separation&&Definition(n).ability!=ModuleAbility.DelayValve)||!float.IsFinite(delay)||!float.IsFinite(separation)||delay<0||delay>3||(Definition(n).ability==ModuleAbility.Separation&&separation<delay+.2f)||separation>8)return false;
            S.BeginDesignEdit();n.delay=delay;n.separation=separation;n.autoSeparate=Definition(n).ability==ModuleAbility.Separation&&autoSeparate;S.SaveBlueprint();return true;
        }
        public IEnumerable<BuildNode> Descendants(string id)=>nodes.Where(n=>n.instanceId==id||Ancestors(n).Any(p=>p.instanceId==id));
        public IEnumerable<BuildNode> EditGroup(BuildNode node)=>Definition(node).kind==PartKind.Fin
            ?FinsOn(node.parentId).Where(n=>n.definitionId==node.definitionId&&(n.finGroup??"")==(node.finGroup??""))
            :new[]{node};
        public IEnumerable<BuildNode> RemovalNodes(string id)=>EditGroup(nodes.First(n=>n.instanceId==id)).SelectMany(n=>Descendants(n.instanceId)).Distinct();
        IEnumerable<BuildNode> Ancestors(BuildNode node)
        {int guard=0;while(node.parentId!="root"&&guard++<MaxDepth){node=nodes.FirstOrDefault(n=>n.instanceId==node.parentId);if(node==null)yield break;yield return node;}}
        public Vector3 Position(BuildNode node)
        {
            Vector3 parentPosition=Vector3.zero;var parent=node.parentId=="root"?null:nodes.FirstOrDefault(n=>n.instanceId==node.parentId);
            var definition=Definition(node);var parentDefinition=parent==null?S.bottle.definition:Definition(parent);
            if(parent!=null)parentPosition=Position(parent);
            var offset=SocketOffset(parentDefinition,definition,node.socket,node.radialAngle);
            if(definition.ability==ModuleAbility.FinExtension)offset=Vector3.up*FinAnchor(node.parentId,parentDefinition);
            return parentPosition+offset+node.offset;
        }
        public static Vector3 SocketOffset(RocketPartDefinition parent,RocketPartDefinition child,string socket,float angle=0)
        {
            if(socket=="left")return Vector3.left*.21f;if(socket=="right")return Vector3.right*.21f;
            // Collars overlap the bottle ends by 3 mm; no artificial gap between serial sections.
            if(socket=="upper")return Vector3.up*(parent.height*.5f+child.height*.5f-.003f);
            if(socket=="top")return Vector3.up*(parent.height*.5f+(child.kind==PartKind.Connector?child.height*.5f-.003f:0));
            if(socket=="bottom")return Vector3.down*(parent.height*.5f+.03f);
            if(child.kind==PartKind.Fin){float a=angle*Mathf.Deg2Rad,r=WorkshopPolishedArt.BottleRadius(parent)+.004f;return new Vector3(Mathf.Cos(a)*r,-parent.height*.25f,Mathf.Sin(a)*r);}
            if(child.ability==ModuleAbility.Fairing)return Vector3.zero;
            if(child.kind==PartKind.Weight)return new Vector3(0,parent.height*.15f,-WorkshopPolishedArt.BottleRadius(parent)-.015f);
            if(child.ability==ModuleAbility.Spring)return Vector3.down*(parent.height*.5f+.07f);
            if(child.ability==ModuleAbility.ImpactProtection)return Vector3.down*(parent.height*.5f+.095f);
            if(child.ability==ModuleAbility.Balloon)return Vector3.up*(parent.height*.5f+.18f);
            return Vector3.down*.04f;
        }
        public static Quaternion SocketRotation(BuildNode n,RocketPartDefinition d)=>d.kind==PartKind.Fin?Quaternion.Euler(0,-n.radialAngle,0):Quaternion.identity;
        public void Clear()
        {foreach(var p in visuals.Values)if(p){p.body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;p.attached=false;p.ReturnHome();}visuals.Clear();nodes.Clear();}
        public bool Restore(IEnumerable<BuildNode> source)
        {
            var copy=BuildNode.CopyAll(source);
            if(copy.Count>0&&(!S.bottle||!Validate(copy,S.bottle.definition,S.shop.catalog,out _)))return false;
            SpreadLegacyFinAngles(copy,S.shop.catalog);
            Clear();nodes.AddRange(copy);if(!S.bottle)return true;
            foreach(var n in nodes)AttachNode(n);
            return true;
        }
        void AttachNode(BuildNode node)
        {
            var definition=Definition(node);
            var part=S.parts.FirstOrDefault(p=>!p.attached&&!p.IsHeld&&p.definition==definition)??WorkshopPart.Spawn(definition,S,S.buildPosition);
            var parent=nodes.FirstOrDefault(n=>n.instanceId==node.parentId);
            var position=Position(node);
            part.FitBottleAttachment(parent==null?S.bottle.definition:Definition(parent),position-(parent==null?Vector3.zero:Position(parent)));
            visuals.Add(node.instanceId,part);
            part.ResetPresentation();
            part.attached=true;
            part.finGroup=node.finGroup;
            part.flightDetached=false;
            part.pointerParked=false;
            part.body.detectCollisions=true;
            part.transform.SetParent(S.bottle.transform,false);
            part.assemblyPosition=position;
            part.assemblyRotation=SocketRotation(node,definition);
            part.transform.SetLocalPositionAndRotation(part.MountPosition,part.assemblyRotation);
            part.body.isKinematic=true;
            part.body.useGravity=false;
            part.body.position=part.transform.position;
            part.body.rotation=part.transform.rotation;
        }
        internal void RefreshFinExtension(string parent)
        {
            foreach(var node in nodes.Where(n=>n.parentId==parent&&Definition(n).ability==ModuleAbility.FinExtension))
                if(visuals.TryGetValue(node.instanceId,out var part)&&part)
                {
                    part.assemblyPosition=Position(node);
                    part.SyncAssemblyPose();
                }
        }
        public static void SpreadLegacyFinAngles(List<BuildNode> items,RocketPartDefinition[] catalog)
        {
            // Older graphs could contain different fin types at the same zero-angle body socket.
            // Preserve those designs and distribute the existing fins instead of rejecting the save.
            foreach(var group in items.Where(n=>Array.Find(catalog,d=>d.id==n.definitionId)?.kind==PartKind.Fin).GroupBy(n=>n.parentId))
            {
                var fins=group.ToArray();
                if(fins.Length>1&&fins.All(n=>n.radialAngle==0&&string.IsNullOrEmpty(n.finGroup)&&n.offset.y==fins[0].offset.y))
                    for(int i=0;i<fins.Length;i++)fins[i].radialAngle=i*360f/fins.Length;
            }
        }
        FlightPartMass FlightPart(BuildNode n)
        {
            var d=Definition(n);float drag=d.drag,multiplier=1;
            bool axial=!Ancestors(n).Any(a=>Definition(a).ability==ModuleAbility.Parallel);
            if(d.kind==PartKind.Bottle&&axial)drag=d.drag*.25f+Mathf.Max(0,d.drag-S.bottle.definition.drag)*.75f;
            if(d.kind==PartKind.Bottle)drag*=nodes.Where(c=>c.parentId==n.instanceId&&Definition(c).ability==ModuleAbility.Fairing&&Present(c)).Select(c=>Definition(c).dragMultiplier).DefaultIfEmpty(1).First();
            if(d.kind==PartKind.Nose)
            {if(axial){drag=0;multiplier=d.drag;}else{var parent=nodes.FirstOrDefault(p=>p.instanceId==n.parentId);drag=parent!=null?-Definition(parent).drag*Mathf.Max(0,1-d.drag):0;}}
            return new FlightPartMass{id=n.instanceId,mass=d.mass,drag=drag,noseMultiplier=multiplier,position=NodeMountPosition(n),ability=d.ability,thrust=d.auxiliaryThrust,duration=d.auxiliaryDuration};
        }
        public void Augment(ref RocketSpec spec)
        {
            if(!S.bottle)return;spec.baseDrag=spec.drag;var units=new List<PropulsionUnitSpec>();
            units.Add(new PropulsionUnitSpec{id="root",capacity=S.bottle.definition.capacity,nozzleArea=spec.nozzleArea,strength=spec.strength,height=S.bottle.definition.height,position=Vector3.down*(S.bottle.definition.height*.5f+.03f)});
            foreach(var n in nodes)
            {
                var d=Definition(n);var p=visuals.GetValueOrDefault(n.instanceId);if(p&&p.flightDetached)continue;
                var pos=NodeMountPosition(n);
                if(d.ability==ModuleAbility.Spring){spec.launchImpulse+=d.impulse;continue;}
                spec.dryMass+=d.mass;spec.dryMoment+=pos*d.mass;
                if(d.ability==ModuleAbility.Recovery)spec.recovery=new RecoveryDeviceSpec{partId=n.instanceId,definitionId=d.id,cdArea=d.recoveryCdArea,inflationSeconds=d.recoveryInflation};
                spec.drag+=d.kind==PartKind.Nose?0:d.drag;
                if(d.kind==PartKind.Bottle)
                {
                    spec.capacityLitres+=d.capacity;
                    if(IsReservoir(n))
                    {
                        var joints=Ancestors(n).Where(x=>Definition(x).kind==PartKind.Connector).OrderBy(x=>Definition(x).connectionLoad).ToArray();var weakest=joints.FirstOrDefault();
                        string detach=weakest?.instanceId??n.instanceId;var subtree=Descendants(detach).ToArray();
                        units.Add(new PropulsionUnitSpec{id=n.instanceId,feedsRoot=true,capacity=d.capacity,strength=BottleStrength(n),liquidCenter=pos,height=d.height,connectionLoad=(weakest!=null?Definition(weakest).connectionLoad:10000)+(S.reinforced&&S.tape?S.tape.strength*.3f:0),detachId=detach,detachNodeIds=subtree.Select(x=>x.instanceId).ToArray(),detachedDryMass=subtree.Sum(x=>Definition(x).mass),detachedDrag=subtree.Sum(x=>Definition(x).drag)});
                        continue;
                    }
                    var nozzle=nodes.FirstOrDefault(x=>x.parentId==n.instanceId&&Definition(x).kind==PartKind.Nozzle);
                    var ancestors=Ancestors(n).ToArray();var valve=ancestors.FirstOrDefault(x=>Definition(x).ability==ModuleAbility.DelayValve);var release=ancestors.FirstOrDefault(x=>Definition(x).ability==ModuleAbility.Separation);
                    float limit=ancestors.Where(x=>Definition(x).kind==PartKind.Connector).Select(x=>Definition(x).connectionLoad).DefaultIfEmpty(10000).Min()+(S.reinforced&&S.tape?S.tape.strength*.3f:0);
                    var unit=new PropulsionUnitSpec{id=n.instanceId,capacity=d.capacity,nozzleArea=nozzle!=null?Definition(nozzle).nozzleArea*(Definition(nozzle).id=="P04"?new[]{.6f,1f,1.5f}[S.nozzleMode]:1):0,strength=BottleStrength(n),connectionLoad=limit,position=pos-Vector3.up*(d.height*.5f+.03f)};
                    unit.liquidCenter=pos;unit.height=d.height;
                    unit.startDelay=ancestors.Where(x=>Definition(x).ability==ModuleAbility.DelayValve).Sum(x=>x.delay);
                    foreach(var gate in ancestors.Where(x=>Definition(x).ability==ModuleAbility.DelayValve))unit.nozzleArea*=Definition(gate).flowMultiplier;
                    if(release!=null||valve!=null)
                    {
                        var anchor=release??valve;var subtree=Descendants(anchor.instanceId).ToArray();unit.startDelay+=release?.delay??0;unit.separationTime=release!=null&&release.autoSeparate?release.separation:-1;unit.detachId=anchor.instanceId;
                        unit.detachNodeIds=subtree.Select(x=>x.instanceId).ToArray();unit.detachedDryMass=subtree.Sum(x=>Definition(x).mass);unit.detachedDrag=subtree.Sum(x=>Definition(x).drag);
                    }
                    else {unit.detachNodeIds=Descendants(n.instanceId).Select(x=>x.instanceId).ToArray();unit.detachId=n.instanceId;unit.detachedDryMass=Descendants(n.instanceId).Sum(x=>Definition(x).mass);unit.detachedDrag=Descendants(n.instanceId).Sum(x=>Definition(x).drag);}
                    units.Add(unit);
                }
                if(d.ability==ModuleAbility.Balloon){spec.auxiliaryThrust+=d.auxiliaryThrust;spec.auxiliaryDuration=Mathf.Max(spec.auxiliaryDuration,d.auxiliaryDuration);}
                if(d.kind==PartKind.Nose){var parent=nodes.FirstOrDefault(x=>x.instanceId==n.parentId);spec.drag-=Mathf.Max(0,1-d.drag)*(parent!=null?Definition(parent).drag:0);}
            }
            ApplyFairings(ref spec);
            spec.units=units.ToArray();
            spec.flightParts=nodes.Where(n=>Definition(n).ability!=ModuleAbility.Spring&&(!visuals.TryGetValue(n.instanceId,out var part)||!part.flightDetached)).Select(FlightPart).ToArray();
            spec.drag=RocketFlight.StructuralDrag(spec.baseDrag,spec.flightParts);
        }
        public Bounds LocalBounds()
        {
            var bounds=new Bounds(Vector3.zero,new Vector3(.18f,S.bottle?S.bottle.definition.height+.06f:.3f,.18f));
            foreach(var p in S.parts.Where(p=>p.attached&&!p.flightDetached&&p!=S.bottle))
            {
                var box=p.GetComponent<BoxCollider>();if(!box)continue;
                for(int i=0;i<8;i++)
                {
                    var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    bounds.Encapsulate(p.MountPosition+p.assemblyRotation*corner);
                }
            }
            return bounds;
        }
        public void BeginFlight()
        {
            foreach(var n in nodes.Where(n=>Definition(n).ability==ModuleAbility.Spring))if(visuals.TryGetValue(n.instanceId,out var p))
            {p.flightDetached=true;p.transform.SetParent(S.transform,true);p.body.position=p.transform.position;S.MaterialContact(new[]{p},0,p.transform.position,false,0);}
        }
        public WorkshopPart[] DetachVisuals(string id)
        {
            var result=new List<WorkshopPart>();
            foreach(var n in Descendants(id))if(visuals.TryGetValue(n.instanceId,out var p)&&!p.flightDetached){p.flightDetached=true;result.Add(p);}
            return result.ToArray();
        }
        public void ResetFlight(){Restore(Capture());}
        void LateUpdate()
        {
            if(!S.bottle)return;
            foreach(var n in nodes)if(visuals.TryGetValue(n.instanceId,out var p)&&p.attached&&!p.flightDetached)
            {
                if(Definition(n).ability==ModuleAbility.Spring&&S.phase!=SessionPhase.Build&&S.phase!=SessionPhase.Mounted&&S.phase!=SessionPhase.Countdown)continue;
                p.transform.SetParent(S.bottle.transform,false);p.assemblyPosition=Position(n);p.transform.SetLocalPositionAndRotation(p.MountPosition,p.assemblyRotation);p.body.position=p.transform.position;p.body.rotation=p.transform.rotation;
            }
        }
    }
}
