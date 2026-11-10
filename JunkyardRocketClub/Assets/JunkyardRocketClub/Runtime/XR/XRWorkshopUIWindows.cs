using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        readonly Dictionary<Graphic,XRUIColorRole> windowGraphics=new Dictionary<Graphic,XRUIColorRole>();
        bool IsWindow(Transform item)=>item&&(ResultCanvas&&item.IsChildOf(ResultCanvas.transform)||Popover&&item.IsChildOf(Popover.transform));
        XRUIColorRole WindowTextRole(XRUIColorRole role)=>role==XRUIColorRole.Text||role==XRUIColorRole.ActionText?XRUIColorRole.WindowText:role==XRUIColorRole.SecondaryText?XRUIColorRole.WindowMuted:role;
        static int WindowFontSize(int size)=>size>=32?Mathf.RoundToInt(size*.89f):size>=23?21:size>=20?18:Mathf.Max(12,size-1);
        Graphic WindowGraphic(Transform parent,string name,Vector2 at,Vector2 size,XRUIColorRole role)
        {var image=Rect(parent,name,at,size).gameObject.AddComponent<Image>();image.raycastTarget=false;windowGraphics[image]=role;image.color=ColorFor(role);return image;}
        void WindowRule(Transform parent,string name,float y,float width=536)
        {WindowGraphic(parent,name,new Vector2(0,y),new Vector2(width,.75f),XRUIColorRole.WindowRule);}
        void TrackWindowGraphic(Graphic graphic,XRUIColorRole role){windowGraphics[graphic]=role;graphic.color=ColorFor(role);}
        void ApplyWindowGraphics()
        {
            var dead=new List<Graphic>();foreach(var pair in windowGraphics)if(pair.Key)pair.Key.color=ColorFor(pair.Value);else dead.Add(pair.Key);
            foreach(var graphic in dead)windowGraphics.Remove(graphic);
        }
    }
}
