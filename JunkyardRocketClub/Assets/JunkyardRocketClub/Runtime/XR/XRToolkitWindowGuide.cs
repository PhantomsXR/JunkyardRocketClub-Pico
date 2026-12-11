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
        readonly XRCenteredWindowGuide centeredGuide=new();
        public Surface WindowGuide=>windowGuide;
        void TickWindowGuide()
        {
            var target=FocusWindow;var head=S.rig.view;
            if(target==null||target.Passive||!target.Visible||target.Closing||target.ViewFitPending||!head)
            {guideTarget=null;guideVisible=false;if(windowGuide!=null)Show(windowGuide,false);return;}
            bool centered=XRDisplayPolicy.PicoDevice;
            var rotation=WithoutRoll(head.transform.rotation);
            if(guideTarget!=target)
            {
                guideTarget=target;guideVisible=false;guideDirection=Vector2.zero;nextGuideSample=0;centeredGuide.Reset();
            }
            float now=Time.unscaledTime;
            if(now>=nextGuideSample)
            {
                nextGuideSample=now+.05f;
                bool sampled=XRUIFieldOfView.TryRead(head,guideViews,out _);
                if(centered)
                {
                    guideVisible=centeredGuide.UpdateVisibility(sampled?guideViews:null,target.Transform.position,now);
                }
                else
                {
                    var point=Vector3.zero;
                    guideVisible=sampled&&XRUIFieldOfView.TryWindowGuide(guideViews,new Pose(head.transform.position,rotation),
                        target.Transform.position,out point,out guideDirection);
                    if(guideVisible)guideLocalPoint=Quaternion.Inverse(rotation)*(point-head.transform.position);
                }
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
            if(centered)
            {
                // Keep one pose in tracking space. The tracked camera already gets its late pose update.
                if(windowGuide.Transform.parent!=head.transform)
                {
                    windowGuide.Transform.SetParent(head.transform,false);
                    windowGuide.Transform.SetLocalPositionAndRotation(XRCenteredWindowGuide.LocalPosition,Quaternion.identity);
                }
                var localTarget=head.transform.InverseTransformPoint(target.Transform.position);
                guideDirection=centeredGuide.UpdateAim(localTarget,Time.unscaledDeltaTime);
            }
            else windowGuide.Transform.SetPositionAndRotation(head.transform.position+rotation*guideLocalPoint,rotation);
            windowGuide.Transform.localScale=Vector3.one*(.024f*500/44);
            windowGuideGlyph.Direction=guideDirection;windowGuideGlyph.Halo=Colour(XRUIColorRole.WindowSurface);windowGuideGlyph.MarkDirtyRepaint();
            bool behind=centered?centeredGuide.Behind:Vector3.Dot(target.Transform.position-head.transform.position,rotation*Vector3.forward)<=0;
            int horizontalBand=centered?centeredGuide.Horizontal:XRCenteredWindowGuide.DirectionBand(guideDirection.x,0);
            int verticalBand=centered?centeredGuide.Vertical:XRCenteredWindowGuide.DirectionBand(guideDirection.y,0);
            string horizontal=horizontalBand>0?"右":horizontalBand<0?"左":"";
            string vertical=verticalBand>0?"下":verticalBand<0?"上":"";
            string caption=behind?"向"+(guideDirection.x>=0?"右":"左")+"转身":"向"+horizontal+vertical+"看窗口";
            if(windowGuideCaption.text!=ClubLocale.Translate(caption))ClubLocaleView.Set(windowGuideCaption,caption);
            windowGuide.Root.style.opacity=S.progress.data.uiReduceMotion?1:.85f+.15f*Mathf.Sin(Time.unscaledTime*4);
            Show(windowGuide,true);
        }

    }

    public sealed class XRCenteredWindowGuide
    {
        public static readonly Vector3 LocalPosition=Vector3.forward*.65f;
        bool visible,hasDirection;
        float candidateSince,lastProjection;
        Vector2 direction;
        int turnSide;
        public bool Behind {get;private set;}
        public int Horizontal {get;private set;}
        public int Vertical {get;private set;}

        public void Reset()
        {
            visible=hasDirection=Behind=false;
            candidateSince=lastProjection=float.NegativeInfinity;
            Horizontal=Vertical=turnSide=0;
        }

        public bool UpdateVisibility(IReadOnlyList<XRUIFieldOfView.View> views,Vector3 target,float now)
        {
            if(!XRUIFieldOfView.TryTargetVisible(views,target,visible?.72f:XRUIFieldOfView.SafeViewport,out bool inside))
            {
                candidateSince=float.NegativeInfinity;
                if(now-lastProjection>.25f)visible=false;
                return visible;
            }
            lastProjection=now;
            bool shouldShow=!inside;
            if(shouldShow==visible)candidateSince=float.NegativeInfinity;
            else if(float.IsNegativeInfinity(candidateSince))candidateSince=now;
            else if(now-candidateSince>=.12f)
            {
                visible=shouldShow;
                candidateSince=float.NegativeInfinity;
                if(!visible)hasDirection=false;
            }
            return visible;
        }

        public Vector2 UpdateAim(Vector3 localTarget,float deltaTime)
        {
            var target=localTarget.normalized;
            Behind=target.z<(Behind?.05f:-.05f);
            if(turnSide==0||Mathf.Abs(target.x)>.12f)turnSide=target.x<0?-1:1;
            var aim=Behind?new Vector2(turnSide,0):new Vector2(target.x,-target.y).normalized;
            if(aim==Vector2.zero)aim=hasDirection?direction:Vector2.up;
            float angle=Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg;
            if(hasDirection)
            {
                float previous=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
                angle=Mathf.LerpAngle(previous,angle,1-Mathf.Exp(-deltaTime*22));
            }
            hasDirection=true;
            direction=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
            Horizontal=DirectionBand(direction.x,Horizontal);
            Vertical=DirectionBand(direction.y,Vertical);
            return direction;
        }

        internal static int DirectionBand(float value,int previous)
            =>value>(previous==1?.26f:.35f)?1:value<(previous==-1?-.26f:-.35f)?-1:0;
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
