using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly List<XRUIFieldOfView.View> guideViews=new();
        Surface windowGuide;XRWindowGuideGlyph windowGuideGlyph;Label windowGuideCaption;
        Surface guideTarget;float nextGuideSample;bool guideVisible;Vector3 guideLocalPoint;Vector2 guideDirection;
        public Surface WindowGuide=>windowGuide;
        void TickWindowGuide()
        {
            var target=FocusWindow;var head=S.rig.view;
            if(target==null||target.Passive||!target.Visible||target.Closing||target.ViewFitPending||!head)
            {guideTarget=null;if(windowGuide!=null)Show(windowGuide,false);return;}
            var rotation=WithoutRoll(head.transform.rotation);
            if(guideTarget!=target||Time.unscaledTime>=nextGuideSample)
            {
                guideTarget=target;nextGuideSample=Time.unscaledTime+.05f;var point=Vector3.zero;
                guideVisible=XRUIFieldOfView.TryRead(head,guideViews,out _)&&XRUIFieldOfView.TryWindowGuide(guideViews,new Pose(head.transform.position,rotation),target.Transform.position,out point,out guideDirection);
                guideLocalPoint=Quaternion.Inverse(rotation)*(point-head.transform.position);
            }
            if(!guideVisible){if(windowGuide!=null)Show(windowGuide,false);return;}
            if(windowGuide==null)
            {
                windowGuide=NewSurface("window-direction-guide",new Vector2(144,112));windowGuide.Passive=true;
                windowGuideGlyph=new XRWindowGuideGlyph();windowGuide.Root.Add(windowGuideGlyph);Absolute(windowGuideGlyph,new Vector2(50,34),new Vector2(44,44));Theme(windowGuideGlyph,XRUIColorRole.WindowIcon);
                windowGuideCaption=Text(windowGuide.Root,"window-direction-caption","",20);Absolute(windowGuideCaption,new Vector2(0,80),new Vector2(144,32));windowGuideCaption.style.marginTop=windowGuideCaption.style.marginBottom=0;windowGuideCaption.style.unityTextAlign=TextAnchor.MiddleCenter;windowGuideCaption.style.whiteSpace=WhiteSpace.NoWrap;
                SetInputReady(windowGuide,false);
            }
            // One short requested caption, with no button or input target.
            windowGuide.Transform.SetPositionAndRotation(head.transform.position+rotation*guideLocalPoint,rotation);windowGuide.Transform.localScale=Vector3.one*(.024f*500/44);
            windowGuideGlyph.Direction=guideDirection;windowGuideGlyph.Halo=Colour(XRUIColorRole.WindowSurface);windowGuideGlyph.MarkDirtyRepaint();
            bool behind=Vector3.Dot(target.Transform.position-head.transform.position,rotation*Vector3.forward)<=0;
            string horizontal=guideDirection.x>.35f?"右":guideDirection.x<-.35f?"左":"";
            string vertical=guideDirection.y>.35f?"下":guideDirection.y<-.35f?"上":"";
            string caption=behind?"向"+(guideDirection.x>=0?"右":"左")+"转身":"向"+horizontal+vertical+"看窗口";
            if(windowGuideCaption.text!=ClubLocale.Translate(caption))ClubLocaleView.Set(windowGuideCaption,caption);
            windowGuide.Root.style.opacity=S.progress.data.uiReduceMotion?1:.85f+.15f*Mathf.Sin(Time.unscaledTime*4);
            Show(windowGuide,true);
        }
    }
    sealed class XRWindowGuideGlyph:VisualElement
    {
        public Vector2 Direction;public Color Halo;
        public XRWindowGuideGlyph()
        {pickingMode=PickingMode.Ignore;style.width=style.height=44;generateVisualContent+=Draw;}
        void Draw(MeshGenerationContext context)
        {
            var d=Direction.normalized;var side=new Vector2(-d.y,d.x);var c=new Vector2(22,22);var tip=c+d*12;
            var p=context.painter2D;p.lineCap=LineCap.Round;p.lineJoin=LineJoin.Round;
            void Arrow(Color ink,float width)
            {
                p.strokeColor=ink;p.lineWidth=width;p.BeginPath();p.MoveTo(c-d*10);p.LineTo(tip);p.Stroke();
                p.BeginPath();p.MoveTo(tip-d*9+side*8);p.LineTo(tip);p.LineTo(tip-d*9-side*8);p.Stroke();
            }
            Arrow(Halo,7);Arrow(resolvedStyle.color,3);
        }
    }
}
