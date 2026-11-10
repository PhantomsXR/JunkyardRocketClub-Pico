using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        sealed class CenteredSlot
        {
            public float order,radius,angle;public bool placed;
            public Vector3 authored;public bool captured,compacted,inputBlocked;
        }
        readonly Dictionary<Surface,CenteredSlot> centeredSlots=new();
        void AnimateCenteredTiles()
        {
            bool contact=Buttons.Values.Any(b=>b.clickable is XRNearClickable click&&click.PhysicalContactActive);
            CenterHiddenGaps(dock,20,contact,dock.Count);
            if(rowMode=="room-members"||rowMode=="room-teams")CenterHiddenGaps(row,18,contact,memberRowNominalCount);
        }
        void CenterHiddenGaps(List<Surface> group,float spacing,bool contact,int nominalCount)
        {
            foreach(var surface in group)
            {
                if(!centeredSlots.TryGetValue(surface,out var slot))
                {
                    var offset=surface.Offset;float angle=Mathf.Atan2(offset.x,-offset.z)*Mathf.Rad2Deg;
                    centeredSlots[surface]=slot=new CenteredSlot{order=angle,angle=angle,radius=new Vector2(offset.x,offset.z).magnitude};
                }
                if(!slot.captured){slot.authored=surface.Offset;slot.captured=true;}
            }
            var shown=group.Where(s=>s.Visible&&!s.Closing).OrderBy(s=>centeredSlots[s].order).ToArray();
            if(shown.Length==0)return;
            bool presenting=dockEntering||rowChanging||rowEntering||pageSliding;
            bool gap=shown.Length<Mathf.Max(group.Count,nominalCount);
            if(!gap)
            {
                if(contact)return;
                foreach(var surface in shown)
                {
                    var slot=centeredSlots[surface];
                    if(slot.compacted){surface.Offset=slot.authored;slot.angle=Mathf.Atan2(slot.authored.x,-slot.authored.z)*Mathf.Rad2Deg;slot.compacted=false;if(!presenting)Place(surface);}
                    if(slot.inputBlocked&&!presenting){SetInputReady(surface,true);slot.inputBlocked=false;}
                }
                return;
            }
            // The original entrance, exit and paging timelines have exclusive
            // ownership while playing. This helper only fills a hidden slot.
            if(presenting)return;
            for(int i=0;i<shown.Length;i++)
            {
                var surface=shown[i];var slot=centeredSlots[surface];float target=(i-(shown.Length-1)*.5f)*spacing;
                if(!contact)
                {
                    slot.angle=S.progress.data.uiReduceMotion?target:Mathf.Lerp(slot.angle,target,1-Mathf.Exp(-Time.unscaledDeltaTime*22));
                    if(Mathf.Abs(slot.angle-target)<.08f)slot.angle=target;
                }
                bool moving=Mathf.Abs(slot.angle-target)>.08f;
                if(moving&&!contact)
                {
                    if(surface.InputReady){surface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();SetInputReady(surface,false);slot.inputBlocked=true;}
                }
                else if(!moving&&slot.inputBlocked){SetInputReady(surface,true);slot.inputBlocked=false;}
                float a=slot.angle*Mathf.Deg2Rad;surface.Offset=new Vector3(Mathf.Sin(a)*slot.radius,slot.authored.y,-Mathf.Cos(a)*slot.radius);slot.compacted=true;Place(surface);
            }
        }
    }
}
