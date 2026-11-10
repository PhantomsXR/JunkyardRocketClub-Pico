using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        VisualElement sourceButton;
        void SetInputReady(Surface s,bool ready)
        {
            if(s.InputReady==ready)return;s.InputReady=ready;var active=ready&&s.Visible&&!s.Closing;
            s.Document.GetComponent<BoxCollider>().enabled=active;s.Document.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>().enabled=active;
        }
        void BeginWindowIntro(Surface s)
        {contentMotion.Remove(s);PrepareWindowViewFit(s);s.IntroAt=Time.unscaledTime;s.Root.style.opacity=0;SetInputReady(s,false);}
        void Dismiss(Surface s)
        {
            if(s==null||s.Closing)return;if(s.Root.name=="room-voice")closingRoomVoice=s;s.Closing=true;s.CloseAt=Time.unscaledTime;s.ExitAlpha=s.Root.resolvedStyle.opacity;
            s.Visible=false;s.Root.AddToClassList("dismissing");s.Root.SetEnabled(false);s.Document.GetComponent<BoxCollider>().enabled=false;
            s.Document.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>().enabled=false;Forget(s.Root);
        }
        void AnimatePresentation()
        {
            FitPendingWindows();
            bool reduced=S.progress.data.uiReduceMotion;
            for(int i=surfaces.Count-1;i>=0;i--)
            {
                var s=surfaces[i];
                if(s.Closing)
                {
                    float t=reduced?1:Mathf.Clamp01((Time.unscaledTime-s.CloseAt)/.14f);
                    s.Root.style.opacity=s.ExitAlpha*(1-Mathf.SmoothStep(0,1,t));s.Root.style.translate=new Translate(0,-6*t,0);
                    if(t>=1)Remove(s);continue;
                }
                if(s.IntroAt<0)continue;
                if(s.ViewFitPending)continue;
                AnimateContent(s);
                float p=reduced?1:Mathf.Clamp01((Time.unscaledTime-s.IntroAt)/.20f),e=Ease(p);
                s.Root.style.opacity=Mathf.SmoothStep(0,1,p/.7f);s.Root.style.translate=new Translate(0,6*(1-e),0);
                if(p>=1){s.IntroAt=-1;SetInputReady(s,true);}
            }
        }
        static float Ease(float value)
        {
            if(value<=0||value>=1)return value;float lo=0,hi=1,t=value;
            for(int i=0;i<12;i++){float u=1-t,x=3*u*u*t*.4f+3*u*t*t*.2f+t*t*t;if(x<value)lo=t;else hi=t;t=(lo+hi)*.5f;}
            return t*t*(3-2*t);
        }
        void Rule(VisualElement parent,string id)
        {var line=new VisualElement{name=id,pickingMode=PickingMode.Ignore};line.AddToClassList("window-rule");parent.Add(line);Theme(line,XRUIColorRole.WindowRule,1);}
        void FrameWindow(Surface s)
        {s.Transform.rotation=WithoutRoll(s.Transform.rotation);s.Root.EnableInClassList("reduced-motion",S.progress.data.uiReduceMotion);BeginWindowIntro(s);}
        XRToolkitPriceTag TooltipShell(Surface surface,string name,bool rightEyelet=false)
        {
            var shape=new XRToolkitPriceTag{name=name,RightEyelet=rightEyelet,Rounded=true,Fill=TooltipFill,Edge=()=>Colour(XRUIColorRole.WindowRule)};
            surface.Root.Add(shape);Theme(shape,XRUIColorRole.WindowSurface);return shape;
        }
        Color TooltipFill()
        {
            var surface=Colour(XRUIColorRole.WindowSurface);var section=Colour(XRUIColorRole.WindowSection);
            if(S.progress.data.uiHighContrast||S.progress.data.uiReduceTransparency||facade.ActivePalette.solidSurfaces||facade.ActivePalette.opticalSeeThrough)return surface;
            return Color.Lerp(surface,section,.35f);
        }
    }
    // Shared passive tooltip chrome; drawing adds no input targets or colliders.
    public sealed class XRToolkitPriceTag:VisualElement
    {
        public System.Func<Color> Edge,Fill;public bool RightEyelet,Rounded;
        public XRToolkitPriceTag()
        {pickingMode=PickingMode.Ignore;style.position=Position.Absolute;style.left=style.top=style.right=style.bottom=0;generateVisualContent+=Draw;}
        void Draw(MeshGenerationContext c)
        {
            var p=c.painter2D;float w=contentRect.width,h=contentRect.height;
            p.fillColor=Fill!=null?Fill():resolvedStyle.color;p.strokeColor=Edge();p.lineWidth=.85f;
            Vector2 Point(float x,float y)=>new Vector2(RightEyelet?w-x:x,y);
            if(Rounded)
            {
                const float r=18,k=.5522848f;float inset=r*(1-k);
                p.BeginPath();p.MoveTo(new Vector2(r,0));p.LineTo(new Vector2(w-r,0));
                p.BezierCurveTo(new Vector2(w-inset,0),new Vector2(w,inset),new Vector2(w,r));p.LineTo(new Vector2(w,h-r));
                p.BezierCurveTo(new Vector2(w,h-inset),new Vector2(w-inset,h),new Vector2(w-r,h));p.LineTo(new Vector2(r,h));
                p.BezierCurveTo(new Vector2(inset,h),new Vector2(0,h-inset),new Vector2(0,h-r));p.LineTo(new Vector2(0,r));
                p.BezierCurveTo(new Vector2(0,inset),new Vector2(inset,0),new Vector2(r,0));p.ClosePath();p.Fill();p.Stroke();
                p.fillColor=Edge();p.BeginPath();p.Arc(Point(18,h-18),2.5f,0,360);p.Fill();return;
            }
            p.BeginPath();p.MoveTo(Point(0,0));p.LineTo(Point(w,0));p.LineTo(Point(w,h));p.LineTo(Point(22,h));p.LineTo(Point(0,h-22));p.ClosePath();p.Fill();p.Stroke();
            p.BeginPath();p.Arc(Point(18,h-18),5,0,360);p.Stroke();
        }
    }
    [DefaultExecutionOrder(450)]
    public sealed class XRToolkitTagTether:MonoBehaviour
    {
        XRToolkitWorkshopUI ui;XRToolkitWorkshopUI.Surface surface;VisualElement source;
        LineRenderer rope;Material material;Vector3 lastA,lastB;float lastAlpha=-1;readonly Vector3[] points=new Vector3[25];
        public void Setup(XRToolkitWorkshopUI owner,XRToolkitWorkshopUI.Surface tag,VisualElement anchor,Color ink)
        {
            ui=owner;surface=tag;source=anchor;var go=new GameObject("Material tag · soft tether");go.layer=2;go.transform.SetParent(owner.transform,false);
            rope=go.AddComponent<LineRenderer>();rope.useWorldSpace=true;rope.positionCount=points.Length;rope.startWidth=rope.endWidth=.0007f;rope.numCapVertices=4;
            material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.color=ink;rope.sharedMaterial=material;rope.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;LateUpdate();
        }
        public void SetTint(Color color){if(material)material.color=color;}
        public void Retarget(VisualElement anchor){source=anchor;lastA=lastB=new Vector3(float.NaN,0,0);}
        public LineRenderer Line=>rope;
        void LateUpdate()
        {
            if(!rope)return;bool visible=ui.SourceOpacity(source)>.001f&&surface.Visible&&!surface.Closing&&surface.Root.panel!=null&&HeightWorkshopUI.Visible(surface.Root);if(rope.enabled!=visible)rope.enabled=visible;if(!visible)return;
            ui.PositionMaterialTag(surface,source);
            var a=ui.WorldPoint(source)+Vector3.up*.002f;
            var p=surface.Root.LocalToWorld(new Vector2(18,surface.Size.y-18));var local=surface.Root.WorldToLocal(p);
            var b=surface.Transform.TransformPoint(new Vector3((local.x-surface.Size.x*.5f)/500,(surface.Size.y*.5f-local.y)/500,0));
            float alpha=surface.Root.resolvedStyle.opacity;if(!Mathf.Approximately(alpha,lastAlpha)){lastAlpha=alpha;rope.startWidth=rope.endWidth=.0007f*alpha;}
            if(a==lastA&&b==lastB)return;lastA=a;lastB=b;
            for(int i=0;i<points.Length;i++){float t=i/(float)(points.Length-1);points[i]=Vector3.Lerp(a,b,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.009f);}rope.SetPositions(points);
        }
        void OnDestroy(){if(rope)Destroy(rope.gameObject);if(material)Destroy(material);}
    }
}
