using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class HeightBuildGraph
    {
        bool Present(BuildNode n)=>!visuals.TryGetValue(n.instanceId,out var p)||!p.flightDetached;
        public float FinExtension(string parent)=>nodes.Where(n=>n.parentId==parent&&Definition(n).ability==ModuleAbility.FinExtension&&Present(n)).Sum(n=>Definition(n).finExtension);
        public Vector3 FinMountOffset(WorkshopPart part)
        {
            if(!part.attached||part.flightDetached||part.definition.kind!=PartKind.Fin)return Vector3.zero;
            var id=PartId(part);var node=nodes.FirstOrDefault(n=>n.instanceId==id);
            return Vector3.down*FinExtension(node?.parentId??"root");
        }
        public Vector3 NodeMountPosition(BuildNode node)=>Position(node)+(Definition(node).kind==PartKind.Fin?Vector3.down*FinExtension(node.parentId):Vector3.zero);
        float FinAnchor(string parent,RocketPartDefinition bottle)
        {
            if(parent=="root")
            {
                var core=S.parts.FirstOrDefault(p=>p.attached&&!OwnsPart(p)&&p.definition.kind==PartKind.Fin);
                if(core)return core.assemblyPosition.y;
            }
            var fin=nodes.FirstOrDefault(n=>n.parentId==parent&&Definition(n).kind==PartKind.Fin);
            return fin==null?-bottle.height*.3f:SocketOffset(bottle,Definition(fin),"body",fin.radialAngle).y+fin.offset.y;
        }
        void ApplyFairings(ref RocketSpec spec)
        {
            // A sleeve smooths only its parent bottle, not fins or every other module.
            foreach(var n in nodes.Where(n=>Definition(n).ability==ModuleAbility.Fairing&&Present(n)))
            {
                var parent=n.parentId=="root"?null:nodes.FirstOrDefault(p=>p.instanceId==n.parentId);
                var bottle=parent==null?S.bottle.definition:Definition(parent);float reduction=bottle.drag*(1-Definition(n).dragMultiplier);
                if(parent==null){var nose=S.parts.FirstOrDefault(p=>p.attached&&!p.flightDetached&&!OwnsPart(p)&&p.definition.kind==PartKind.Nose);spec.baseDrag=Mathf.Max(.02f,spec.baseDrag-reduction*(nose?nose.definition.drag:1));}
                // Upper bottle corrections are applied in FlightPart, so detachment removes them.
            }
        }
    }
}
