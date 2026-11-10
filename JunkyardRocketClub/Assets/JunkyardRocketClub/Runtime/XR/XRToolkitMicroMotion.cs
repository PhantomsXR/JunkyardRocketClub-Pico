using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        // Drawing and glyph translation never move a control's picking geometry.
        sealed class ControlMotion
        {
            public Button button;public Surface surface;public VisualElement glyph;public bool held,searchedGlyph;public int pointer=-1;
            public float press,clickAt=-10,pulse;public Color ink;
            public void Draw(MeshGenerationContext context)
            {
                if(pulse<=.001f)return;
                var rect=new Rect(0,0,button.layout.width,button.layout.height);if(rect.width<2||rect.height<2)return;
                float inset=1.5f+1.5f*pulse,x=rect.xMin+inset,y=rect.yMin+inset,w=rect.width-inset*2,h=rect.height-inset*2;
                float r=Mathf.Clamp(button.resolvedStyle.borderTopLeftRadius-inset,0,Mathf.Min(w,h)*.5f),k=.5522848f;
                var p=context.painter2D;var c=ink;c.a*=pulse*.30f;p.strokeColor=c;p.lineWidth=1;
                p.BeginPath();p.MoveTo(new Vector2(x+r,y));p.LineTo(new Vector2(x+w-r,y));
                p.BezierCurveTo(new Vector2(x+w-r+r*k,y),new Vector2(x+w,y+r-r*k),new Vector2(x+w,y+r));p.LineTo(new Vector2(x+w,y+h-r));
                p.BezierCurveTo(new Vector2(x+w,y+h-r+r*k),new Vector2(x+w-r+r*k,y+h),new Vector2(x+w-r,y+h));p.LineTo(new Vector2(x+r,y+h));
                p.BezierCurveTo(new Vector2(x+r-r*k,y+h),new Vector2(x,y+h-r+r*k),new Vector2(x,y+h-r));p.LineTo(new Vector2(x,y+r));
                p.BezierCurveTo(new Vector2(x,y+r-r*k),new Vector2(x+r-r*k,y),new Vector2(x+r,y));p.ClosePath();p.Stroke();
            }
        }
        readonly List<ControlMotion> controlMotion=new();
        readonly Dictionary<Surface,List<(VisualElement element,float delay)>> contentMotion=new();
        Label countingHeight,recordInk;float countingPeak,countingAt=-1;string countingFinal;
        public bool ResultCounting=>countingHeight?.panel!=null&&countingAt!=-2&&!S.progress.data.uiReduceMotion;
        void InstallControlMotion(VisualElement element)
        {
            if(element is not Button button||controlMotion.Any(m=>m.button==button))return;
            var motion=new ControlMotion{button=button,surface=surfaces.First(s=>s.Root.Contains(button))};controlMotion.Add(motion);button.generateVisualContent+=motion.Draw;
            button.RegisterCallback<PointerDownEvent>(e=>{if(!button.enabledInHierarchy||XRToolkitScrollGesture.IsScrolling(e.pointerId))return;motion.pointer=e.pointerId;motion.held=true;},TrickleDown.TrickleDown);
            void Release(){motion.held=false;motion.pointer=-1;}
            button.RegisterCallback<PointerUpEvent>(_=>Release(),TrickleDown.TrickleDown);
            button.RegisterCallback<PointerCancelEvent>(_=>Release());button.RegisterCallback<PointerCaptureOutEvent>(_=>Release());button.RegisterCallback<PointerLeaveEvent>(_=>Release());button.RegisterCallback<DetachFromPanelEvent>(_=>Release());
            button.clicked+=()=>motion.clickAt=Time.unscaledTime;
        }
        void ForgetMicroMotion(VisualElement root)
        {
            controlMotion.RemoveAll(m=>m.button==root||root.Contains(m.button));
            foreach(var pair in contentMotion)pair.Value.RemoveAll(p=>p.element==root||root.Contains(p.element));
            if(countingHeight!=null&&(countingHeight==root||root.Contains(countingHeight))){countingHeight=recordInk=null;countingAt=-1;}
        }
        void AnimateContent(Surface surface)
        {
            if(surface==Popup&&MaterialPopover||surface.Passive||!(surface.Root.ClassListContains("window")||surface==mobileSurface))return;
            if(!contentMotion.TryGetValue(surface,out var groups))
            {
                groups=new();contentMotion[surface]=groups;
                void Add(VisualElement e,float delay){if(e!=null&&!groups.Any(g=>g.element==e))groups.Add((e,delay));}
                Add(surface.Root.Q(className:"heading")??surface.Root.Q(className:"result-heading")??surface.Root.Q("modal-title"),0);
                Add(surface.Root.Q(className:"result-metrics"),.035f);
                Add(surface.Root.Q("modal-body")??surface.Root.Q(className:"body")??surface.Root.Q(className:"archive-scroll"),.035f);
            }
            float elapsed=Time.unscaledTime-surface.IntroAt;
            foreach(var g in groups)g.element.style.opacity=S.progress.data.uiReduceMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-g.delay)/.12f));
        }
        void BeginResultCounting(Label height,Label record,float peak,string final)
        {
            countingHeight=height;recordInk=record;countingPeak=peak;countingFinal=final;countingAt=-1;
            if(!S.progress.data.uiReduceMotion){height.text=0f.ToString("F1")+" m";if(record!=null)record.style.opacity=.65f;}
        }
        void TickMicroMotion()
        {
            bool reduced=S.progress.data.uiReduceMotion;
            foreach(var surface in surfaces)if(surface.Root.ClassListContains("reduced-motion")!=reduced)surface.Root.EnableInClassList("reduced-motion",reduced);
            foreach(var m in controlMotion)
            {
                bool usable=m.button.panel!=null&&m.button.enabledInHierarchy&&m.surface.Visible&&m.surface.InputReady&&!m.surface.Closing&&Visible(m.button);
                if(!usable||m.pointer>=0&&XRToolkitScrollGesture.IsScrolling(m.pointer))m.held=false;
                float press=reduced?0:Mathf.MoveTowards(m.press,m.held?1:0,Time.unscaledDeltaTime/(m.held?.06f:.11f));
                float pulse=usable&&!reduced?Mathf.Clamp01(1-(Time.unscaledTime-m.clickAt)/.18f):0;
                if(!m.searchedGlyph){m.glyph=m.button.Children().FirstOrDefault(e=>e is HeightIcon);m.searchedGlyph=true;}
                if(m.glyph!=null&&!Mathf.Approximately(press,m.press))m.glyph.style.translate=new Translate(0,press*1.5f,0);
                if(!Mathf.Approximately(pulse,m.pulse)){m.pulse=pulse;m.ink=Colour(XRUIColorRole.WindowIcon);m.button.MarkDirtyRepaint();}
                m.press=press;
            }
            if(countingHeight?.panel==null||!ResultWindowOpen)return;
            if(reduced){countingHeight.text=countingFinal;if(recordInk!=null)recordInk.style.opacity=1;countingAt=-2;return;}
            if(countingAt==-2)return;
            if(!Result.InputReady||Result.IntroAt>=0||Result.ViewFitPending)return;
            if(countingAt<0)countingAt=Time.unscaledTime;
            float t=Mathf.Clamp01((Time.unscaledTime-countingAt)/.38f),e=1-Mathf.Pow(1-t,3);
            countingHeight.text=t>=1?countingFinal:Mathf.Lerp(0,countingPeak,e).ToString("F1")+" m";
            if(recordInk!=null)recordInk.style.opacity=Mathf.Lerp(.65f,1,Mathf.SmoothStep(0,1,t));
            if(t>=1)countingAt=-2;
        }
    }
}
