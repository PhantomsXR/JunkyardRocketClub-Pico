using System;
using System.Linq;
namespace JunkyardRocketClub
{
    public sealed partial class FlightReport
    {
        public bool HasPart(string id)=>design!=null&&((design.pieces?.Any(p=>p.id==id)??false)||(design.nodes?.Any(n=>n.definitionId==id)??false));
        public int FinsOnMount(string id)
        {
            if(design?.nodes==null)return 0;int best=0;
            foreach(var mount in design.nodes.Where(n=>n.definitionId==id))
            {
                int count=design.nodes.Count(n=>n.parentId==mount.parentId&&n.definitionId.StartsWith("F",StringComparison.Ordinal));
                if(mount.parentId=="root")count+=design.pieces?.Count(p=>p.id.StartsWith("F",StringComparison.Ordinal))??0;
                best=Math.Max(best,count);
            }
            return best;
        }
        public float IgnitionThrough(string id)
        {
            if(design?.nodes==null)return 0;float latest=0;
            foreach(var e in events.Where(e=>e.kind=="STAGE_STARTED"))
            {
                var node=design.nodes.FirstOrDefault(n=>n.instanceId==e.partId);int depth=0;
                while(node!=null&&depth++<HeightBuildGraph.MaxDepth)
                {
                    if(node.definitionId==id){latest=Math.Max(latest,e.time);break;}
                    node=design.nodes.FirstOrDefault(n=>n.instanceId==node.parentId);
                }
            }
            return latest;
        }
    }
}
