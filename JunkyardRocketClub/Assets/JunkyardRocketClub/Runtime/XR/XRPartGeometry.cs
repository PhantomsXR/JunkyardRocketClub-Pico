using System.Linq;
using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Normalise visual connection faces without changing catalogue dimensions or simulation poses.
    public static class XRPartGeometry
    {
        public static bool Grouped(RocketPartDefinition definition)=>definition.kind==PartKind.Fin||definition.kind==PartKind.Weight;
        public static Pose PickupPose(int index,int quantity)
        {
            float angle=index*360f/Mathf.Max(1,quantity);var rotation=Quaternion.Euler(0,-angle,0);
            return new Pose(rotation*Vector3.right*.067f-Vector3.right*.067f,rotation);
        }
        public static GameObject CreatePickup(RocketPartDefinition definition,Transform parent,int quantity)
        {
            var root=new GameObject("Pickup group · "+definition.id);root.transform.SetParent(parent,false);
            for(int i=0;i<quantity;i++)
            {
                var member=new GameObject("Member "+(i+1));member.transform.SetParent(root.transform,false);var pose=Grouped(definition)?PickupPose(i,quantity):new Pose(Vector3.zero,Quaternion.identity);
                member.transform.SetLocalPositionAndRotation(pose.position,pose.rotation);Create(definition,member.transform);
            }
            return root;
        }
        public static GameObject Create(RocketPartDefinition definition,Transform parent)
        {
            var visual=WorkshopArt.PartVisual(definition,parent);var bounds=BoundsIn(visual,parent);
            if(definition.kind==PartKind.Nose)visual.transform.localPosition+=Vector3.up*(-.001f-bounds.min.y);
            else if(definition.kind==PartKind.Nozzle)visual.transform.localPosition+=Vector3.up*(.031f-bounds.max.y);
            else if(definition.kind==PartKind.Fin)visual.transform.localPosition+=Vector3.left*bounds.min.x;
            return visual;
        }
        public static RocketPartDefinition ParentBottle(WorkshopPart part,WorkshopSession session)
        {
            var graph=session.heightWorkshop.Build;var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==graph.PartId(part));
            var parent=node!=null&&node.parentId!="root"?graph.Nodes.FirstOrDefault(n=>n.instanceId==node.parentId):null;
            return parent!=null?graph.Definition(parent):session.bottle.definition;
        }
        public static GameObject CreateMounted(RocketPartDefinition definition,RocketPartDefinition bottle,Transform parent,Vector3 mountOffset=default)
        {
            if(definition.kind==PartKind.Tape)return WorkshopPolishedArt.Reinforcement(bottle,parent,mountOffset.y);
            if(definition.ability is ModuleAbility.FinExtension or ModuleAbility.Fairing or ModuleAbility.Parallel)
                return HeightModuleArt.Create(definition,parent,bottle,mountOffset);
            var visual=Create(definition,parent);
            if(definition.kind==PartKind.Nozzle&&bottle&&bottle.kind==PartKind.Bottle)
                WorkshopPolishedArt.FitNozzleInlet(visual.transform,definition,bottle);
            if(definition.kind==PartKind.Bottle&&bottle&&bottle.kind==PartKind.Connector&&bottle.ability!=ModuleAbility.Parallel)
                WorkshopPolishedArt.FitSerialBottleFoot(visual.transform,definition,bottle);
            return visual;
        }
        public static GameObject CreateRecorded(RocketPartDefinition definition,Multiplayer.HeightMatchTrack track,RocketPartDefinition[] catalog,Transform parent)
        {
            var bottle=catalog.FirstOrDefault(d=>d.id==track.parentDefinitionId);
            if(!bottle)return Create(definition,parent); // Compatible with older clips without attachment context.
            var visual=CreateMounted(definition,bottle,parent,Vector3.up*track.mountHeight);
            if(definition.kind==PartKind.Fin)visual.transform.localPosition+=Vector3.right*(WorkshopPolishedArt.BottleRadius(bottle)-track.mountRadius-.001f);
            return visual;
        }
        public static GameObject CreateMounted(WorkshopPart part,WorkshopSession session,Transform parent)
        {
            var host=ParentBottle(part,session);
            var mount=MountOffset(part,session);
            var visual=CreateMounted(part.definition,host,parent,mount);
            FitMountedFin(visual,part,session);
            if(part.definition.kind==PartKind.Fin&&part.assemblyPosition==part.MountPosition)
                WorkshopFinFinish.FitSeat(visual.transform,host,new Pose(mount,part.assemblyRotation));
            return visual;
        }
        public static float MountHeight(WorkshopPart part,WorkshopSession session)=>MountOffset(part,session).y;
        internal static Vector3 MountOffset(WorkshopPart part,WorkshopSession session)
        {
            var graph=session.heightWorkshop.Build;var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==graph.PartId(part));
            var parent=node!=null&&node.parentId!="root"?graph.Nodes.FirstOrDefault(n=>n.instanceId==node.parentId):null;
            return part.assemblyPosition-(parent!=null?graph.Position(parent):Vector3.zero);
        }
        public static RocketPartDefinition SocketParent(WorkshopSession session,string key)
        {
            var graph=session.heightWorkshop.Build;string parent="root";
            if(key=="restore-node")parent=session.Tabletop.Spatial.Held?.DetachedNode?.parentId??"root";
            if(key.StartsWith("replace:")){var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==key.Substring(8));if(node!=null)parent=node.parentId;}
            else if(key!="root"&&key!="restore-node"){int slash=key.LastIndexOf('/');if(slash>=0)parent=key.Substring(0,slash);}
            var selected=graph.Nodes.FirstOrDefault(n=>n.instanceId==parent);return selected!=null?graph.Definition(selected):session.bottle?.definition;
        }
        public static GameObject CreateSocketPreview(RocketPartDefinition definition,WorkshopSession session,string key,Transform parent)
        {
            var bottle=SocketParent(session,key);if(!bottle)return Create(definition,parent);
            var controller=session.Tabletop.Workspace.Controller;var poses=controller.PreviewPoses(key);var first=controller.TargetLocalPose(key);var inverse=Quaternion.Inverse(first.rotation);
            var root=new GameObject("Mounted group preview · "+definition.id);root.transform.SetParent(parent,false);
            var node=controller.TargetNode(key);
            var parentPosition=node!=null&&node.parentId!="root"?session.heightWorkshop.Build.Position(session.heightWorkshop.Build.Nodes.First(n=>n.instanceId==node.parentId)):Vector3.zero;
            foreach(var pose in poses)
            {
                var member=new GameObject("Preview member");member.transform.SetParent(root.transform,false);member.transform.SetLocalPositionAndRotation(inverse*(pose.position-first.position),inverse*pose.rotation);
                var visual=CreateMounted(definition,bottle,member.transform,pose.position-parentPosition);
                if(definition.kind==PartKind.Fin)visual.transform.localPosition+=FinFitOffset(bottle,node!=null);
            }
            return root;
        }

        public static Bounds BoundsIn(GameObject visual,Transform frame)
        {
            var result=new Bounds();bool found=false;
            foreach(var mesh in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                var recovery=mesh.GetComponentInParent<HeightRecoveryVisual>();
                if(recovery&&recovery.Expanded&&mesh.transform.IsChildOf(recovery.Expanded))continue;
                if(mesh.TryGetComponent<WorkshopOwnedMesh>(out var owned)&&owned.AssemblyTrim)continue;
                if(!mesh.sharedMesh||mesh.GetComponent<TMP_Text>()||mesh.GetComponentInParent<TMP_Text>())continue;
                var bounds=mesh.sharedMesh.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    var point=frame.InverseTransformPoint(mesh.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z))));
                    if(found)result.Encapsulate(point);else{result=new Bounds(point,Vector3.zero);found=true;}
                }
            }
            foreach(var line in visual.GetComponentsInChildren<LineRenderer>(true))
            {
                var recovery=line.GetComponentInParent<HeightRecoveryVisual>();if(recovery&&recovery.Expanded&&line.transform.IsChildOf(recovery.Expanded))continue;
                float radius=Mathf.Max(line.startWidth,line.endWidth)*.5f;
                for(int i=0;i<line.positionCount;i++)
                {
                    var p=line.GetPosition(i);
                    for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                    {var v=p+new Vector3(x,y,z)*radius;var point=frame.InverseTransformPoint(line.useWorldSpace?v:line.transform.TransformPoint(v));if(found)result.Encapsulate(point);else{result=new Bounds(point,Vector3.zero);found=true;}}
                }
            }
            return result;
        }
        public static Bounds VisibleBounds(Transform source)
        {
            var bounds=new Bounds(source.position,Vector3.zero);bool found=false;
            foreach(var renderer in source.GetComponentsInChildren<Renderer>())
            {
                if(!renderer.enabled||renderer.GetComponentInParent<WorkshopBottleLiquid>()||renderer.GetComponentInParent<TMP_Text>()||renderer.name=="Selected silhouette"||renderer is not MeshRenderer&&renderer is not SkinnedMeshRenderer&&renderer is not LineRenderer)continue;
                if(found)bounds.Encapsulate(renderer.bounds);else{bounds=renderer.bounds;found=true;}
            }
            return found?bounds:new Bounds(source.position,Vector3.one*.06f);
        }
        public static void FitMountedFin(GameObject visual,WorkshopPart part,WorkshopSession session)
        {
            if(part.definition.kind!=PartKind.Fin||!session.bottle)return;
            var graph=session.heightWorkshop.Build;var node=graph.Nodes.FirstOrDefault(n=>n.instanceId==graph.PartId(part));
            var parent=session.bottle.definition;
            if(node!=null&&node.parentId!="root")
            {var ancestor=graph.Nodes.FirstOrDefault(n=>n.instanceId==node.parentId);if(ancestor!=null)parent=session.shop.catalog.First(d=>d.id==ancestor.definitionId);}
            visual.transform.localPosition+=FinFitOffset(parent,node!=null);
        }
        internal static Vector3 FinFitOffset(RocketPartDefinition bottle,bool graphMount)
        {
            float radius=WorkshopPolishedArt.BottleRadius(bottle);
            return Vector3.right*(radius-(graphMount?radius+.004f:.067f)-.001f);
        }
    }
}
