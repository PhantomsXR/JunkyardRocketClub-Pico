using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // A visual-only coach: it needs a view, never a tracked hand or gameplay UI.
    public sealed class XRStartupGuide:MonoBehaviour
    {
        public enum Phase { Preparing,Waiting,Adjusting,Holding,Loading,Hidden }
        public Phase State {get;private set;}=Phase.Preparing;
        public string Caption=>caption?caption.text:string.Empty;
        public bool Visible=>gameObject.activeInHierarchy&&opacity>0;
        public bool FitInside {get;private set;}
        public Vector2 FrameSize=>new(.46f,.22f);
        Camera view;TMP_Text title,caption;Transform demonstration,hand;
        LineRenderer spinner,searchSweep;Material ink,accent,rule;Color inkColour,accentColour,ruleColour;
        public bool Scanning {get;private set;}
        readonly List<XRUIFieldOfView.View> views=new();
        float opacity=1,fadeStarted=-1;const float FadeDuration=.22f;
        public void Setup(Camera camera)
        {
            view=camera;
            var library=Resources.Load<XRUIColorPaletteLibrary>(XRUIColorPaletteLibrary.ResourcePath);
            var palette=XRDisplayPolicy.Palette(library?library.Active:null);
            inkColour=palette?palette.Resolve(XRUIColorRole.Text,false,false):Color.white;
            accentColour=palette?palette.Resolve(XRUIColorRole.Progress,false,false):new Color(.78f,.93f,1);
            ruleColour=palette?palette.Resolve(XRUIColorRole.Icon,false,false):Color.white;
            inkColour.a=accentColour.a=1;ruleColour.a=.8f;
            ink=NewMaterial(inkColour);accent=NewMaterial(accentColour);rule=NewMaterial(ruleColour);
            title=Label("破烂火箭社",.024f,new Vector2(.42f,.04f));title.transform.localPosition=new Vector3(.019f,.075f,0);
            caption=Label("手掌平放桌面，保持 3 秒",.024f,new Vector2(.46f,.04f));caption.transform.localPosition=new Vector3(0,-.082f,0);
            title.raycastTarget=caption.raycastTarget=false;
            var logo=new GameObject("Rocket mark").transform;logo.SetParent(transform,false);logo.localPosition=new Vector3(-(title.GetRenderedValues().x+.012f)*.5f,.075f,0);
            Stroke("Rocket",logo,new[]{new Vector3(-.006f,-.009f),new Vector3(-.006f,.002f),new Vector3(0,.013f),new Vector3(.006f,.002f),new Vector3(.006f,-.009f),new Vector3(-.006f,-.009f)},accent,.0015f);
            demonstration=new GameObject("Palm-down demonstration").transform;demonstration.SetParent(transform,false);
            Stroke("Table",demonstration,new[]{new Vector3(-.11f,-.034f),new Vector3(.11f,-.034f),new Vector3(.13f,-.048f),new Vector3(-.09f,-.048f),new Vector3(-.11f,-.034f)},rule,.0017f);
            searchSweep=Stroke("Plane search sweep",demonstration,new[]{new Vector3(-.10f,-.034f),new Vector3(-.08f,-.048f)},accent,.0025f);searchSweep.enabled=false;
            hand=new GameObject("Animated palm").transform;hand.SetParent(demonstration,false);
            Stroke("Flat hand",hand,new[]{new Vector3(-.09f,.006f),new Vector3(-.055f,.006f),new Vector3(-.034f,.020f),new Vector3(.015f,.023f),new Vector3(.077f,.018f),new Vector3(.087f,.013f),new Vector3(.083f,.006f),new Vector3(.026f,.005f),new Vector3(.051f,-.003f),new Vector3(.052f,-.009f),new Vector3(.043f,-.013f),new Vector3(-.003f,-.009f),new Vector3(-.039f,-.007f),new Vector3(-.057f,-.012f),new Vector3(-.09f,-.012f)},ink,.0021f);
            spinner=Stroke("Preparation activity",transform,new Vector3[24],accent,.002f);
            Position();Present(Phase.Preparing);
        }
        TMP_Text Label(string text,float height,Vector2 size)
        {
            var label=XRTabletopWorkshop.Text(transform,text,height,size,inkColour);label.ForceMeshUpdate();
            // Measure the actual CJK glyphs, not the Latin calibration string.
            float rendered=label.GetRenderedValues().y;if(rendered>.00001f)label.fontSize*=height/rendered;label.ForceMeshUpdate();
            return label;
        }
        static Material NewMaterial(Color colour)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.color=colour;
            material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=(int)RenderQueue.Transparent;return material;
        }
        static LineRenderer Stroke(string name,Transform parent,Vector3[] points,Material material,float width)
        {
            var line=WorkshopArt.Line(name,parent,points,Color.white,width);var generated=line.sharedMaterial;line.sharedMaterial=material;Destroy(generated);
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;return line;
        }
        public void Present(Phase phase,string message=null)
        {
            if(fadeStarted>=0||State==Phase.Hidden)return;State=phase;
            bool loading=phase is Phase.Preparing or Phase.Loading;
            demonstration.gameObject.SetActive(!loading);spinner.enabled=loading;
            caption.text=message??(phase==Phase.Adjusting?"掌心向下，保持水平":phase==Phase.Preparing?"正在准备…":"手掌平放桌面，保持 3 秒");
        }
        public void Dismiss(){if(fadeStarted<0)fadeStarted=Time.unscaledTime;}
        public void SetScanning(bool scanning)
        {Scanning=scanning;if(hand)hand.gameObject.SetActive(!scanning);if(searchSweep)searchSweep.enabled=scanning;}
        void LateUpdate()
        {
            Position();
            if(fadeStarted>=0)
            {
                opacity=1-Mathf.SmoothStep(0,1,(Time.unscaledTime-fadeStarted)/FadeDuration);
                ApplyOpacity();if(opacity<=0){State=Phase.Hidden;gameObject.SetActive(false);return;}
            }
            if(demonstration.gameObject.activeSelf&&Scanning)
            {
                float x=Mathf.Lerp(-.10f,.10f,Mathf.SmoothStep(0,1,Mathf.PingPong(Time.unscaledTime*.65f,1)));
                searchSweep.SetPosition(0,new Vector3(x,-.034f,0));searchSweep.SetPosition(1,new Vector3(x+.02f,-.048f,0));
            }
            if(demonstration.gameObject.activeSelf&&!Scanning)
            {
                float t=Mathf.Repeat(Time.unscaledTime,3.2f);float rest=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.9f));
                hand.localPosition=new Vector3(0,Mathf.Lerp(.020f,-.020f,rest),0);hand.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-12,0,rest));
                // Fade only the illustrative hand during its return, never the instruction.
                float alpha=t<2.6f?1:Mathf.Clamp01((3.2f-t)/.6f);var colour=inkColour;colour.a*=opacity*alpha;ink.color=colour;
            }
            if(spinner.enabled)for(int i=0;i<spinner.positionCount;i++){float angle=(Time.unscaledTime*160+i*260f/(spinner.positionCount-1))*Mathf.Deg2Rad;spinner.SetPosition(i,new Vector3(Mathf.Cos(angle)*.019f,Mathf.Sin(angle)*.019f-.006f,0));}
        }
        void ApplyOpacity()
        {
            title.alpha=caption.alpha=opacity;var a=inkColour;a.a*=opacity;ink.color=a;var b=accentColour;b.a*=opacity;accent.color=b;var c=ruleColour;c.a*=opacity;rule.color=c;
        }
        void Position()
        {
            if(!view)return;
            // The short startup coach stays in view; it is not a gameplay window.
            // Keep world roll zero and never write to the tracked camera or origin.
            var rotation=Quaternion.Euler(view.transform.eulerAngles.x,view.transform.eulerAngles.y,0);
            var center=view.transform.position+rotation*new Vector3(0,-.018f,.9f);
            transform.SetPositionAndRotation(center,rotation);
            float scale=.6f;FitInside=false;
            if(XRUIFieldOfView.TryRead(view,views,out _))
            {
                var fit=XRUIFieldOfView.FitWindow(views,center,rotation*Vector3.right,rotation*Vector3.up,FrameSize,FrameSize,.25f);
                scale=fit.scale;FitInside=fit.inside;
            }
            transform.localScale=Vector3.one*scale;
        }
        void OnDestroy(){if(ink)Destroy(ink);if(accent)Destroy(accent);if(rule)Destroy(rule);}
    }
}
