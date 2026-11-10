using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace JunkyardRocketClub
{
    // Passive world label: its anchor is frozen at apogee; only its facing changes.
    public sealed class XRApogeeLabel:MonoBehaviour
    {
        static readonly List<XRApogeeLabel> active=new();
        XRTabletopWorkshop table;Camera view;TMP_Text text;Mesh panel;MeshRenderer fill;LineRenderer tether;
        Material material;MaterialPropertyBlock plateTint;Color seat;bool record;float elapsed=3,width=.07f,height=.026f;
        public const float HoldSeconds=2;
        public Vector3 PeakPosition {get;private set;}
        public bool Showing=>elapsed<HoldSeconds;
        public string Value=>text?text.text:"";
        public float Alpha {get;private set;}
        public void Setup(XRTabletopWorkshop owner,Camera camera,Color seatColor)
        {
            table=owner;view=camera;seat=seatColor;gameObject.layer=2;active.Add(this);plateTint=new MaterialPropertyBlock();
            material=new Material(Shader.Find("JRC/XR/Flight Accent"));
            text=XRTabletopWorkshop.Text(transform,"",.009f,new Vector2(.14f,.025f),Color.white);text.gameObject.layer=2;text.raycastTarget=false;
            var plate=new GameObject("Height capsule · passive");plate.layer=2;plate.transform.SetParent(transform,false);plate.transform.localPosition=Vector3.forward*.0006f;
            plate.AddComponent<MeshFilter>();fill=plate.AddComponent<MeshRenderer>();fill.sharedMaterial=material;fill.shadowCastingMode=ShadowCastingMode.Off;fill.receiveShadows=false;
            var line=new GameObject("Peak anchor");line.layer=2;line.transform.SetParent(transform,false);tether=line.AddComponent<LineRenderer>();tether.sharedMaterial=material;tether.positionCount=2;tether.startWidth=tether.endWidth=.00045f;tether.shadowCastingMode=ShadowCastingMode.Off;tether.receiveShadows=false;
            Hide();
        }
        public void Show(Vector3 peak,float metres,bool isRecord)
        {
            if(!float.IsFinite(metres)||metres<0)return;
            PeakPosition=peak;record=isRecord;elapsed=0;text.text=metres.ToString("F1")+" m";
            float distance=view?Vector3.Distance(view.transform.position,peak):.7f;
            // Keep a readable angular size without changing any window or the rocket.
            float scale=Mathf.Clamp(distance/.7f,.85f,1.5f);text.transform.localScale=Vector3.one*scale;
            text.ForceMeshUpdate();width=Mathf.Max(.045f*scale,text.GetPreferredValues(text.text).x*scale+.014f*scale);height=.019f*scale;
            BuildPlate();var right=view?view.transform.right:Vector3.right;var up=Vector3.up;
            Vector3 at=peak+right*(width*.5f+.014f)+up*.015f;
            // Resolve simultaneous labels once, then keep the chosen world positions.
            // No head-following or four labels stacked over the same highest point.
            for(int attempt=0;attempt<8;attempt++)
            {
                bool overlap=false;
                foreach(var other in active)if(other!=this&&other&&other.Showing&&Overlaps(at,other)){overlap=true;break;}
                if(!overlap)break;at+=up*(height+.007f);
            }
            transform.position=at;SetVisible(true);RefreshVisual();
        }
        bool Overlaps(Vector3 at,XRApogeeLabel other)
        {
            if(!view)return Vector3.Distance(at,other.transform.position)<width;
            var a=view.WorldToScreenPoint(at);var b=view.WorldToScreenPoint(other.transform.position);if(a.z<=0||b.z<=0)return false;
            float aw=(view.WorldToScreenPoint(at+view.transform.right*width*.5f)-a).magnitude;
            float bw=(view.WorldToScreenPoint(other.transform.position+view.transform.right*other.width*.5f)-b).magnitude;
            float ah=(view.WorldToScreenPoint(at+view.transform.up*height*.5f)-a).magnitude;
            float bh=(view.WorldToScreenPoint(other.transform.position+view.transform.up*other.height*.5f)-b).magnitude;
            return Mathf.Abs(a.x-b.x)<aw+bw+6&&Mathf.Abs(a.y-b.y)<ah+bh+4;
        }
        void BuildPlate()
        {
            if(panel)Destroy(panel);panel=new Mesh{name="Apogee capsule"};const int count=32;
            var vertices=new Vector3[count+1];var colors=new Color[count+1];var triangles=new int[count*3];
            float r=height*.5f,straight=width*.5f-r;
            colors[0]=Color.white;
            for(int i=0;i<count;i++)
            {
                float angle=i/(float)count*Mathf.PI*2;vertices[i+1]=new Vector3(Mathf.Cos(angle)*r+(Mathf.Cos(angle)>=0?straight:-straight),Mathf.Sin(angle)*r,0);colors[i+1]=Color.white;
                triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%count+1;
            }
            panel.vertices=vertices;panel.colors=colors;panel.triangles=triangles;panel.RecalculateBounds();fill.GetComponent<MeshFilter>().sharedMesh=panel;
        }
        void SetVisible(bool visible){if(text)text.enabled=visible;if(fill)fill.enabled=visible;if(tether)tether.enabled=visible;}
        public void Hide(){elapsed=HoldSeconds;Alpha=0;SetVisible(false);}
        void RefreshVisual()
        {
            if(!Showing)return;
            Alpha=Mathf.Min(Mathf.Clamp01(elapsed/.10f),Mathf.Clamp01((HoldSeconds-elapsed)/.25f));
            var profile=table.Session.progress.data;var palette=table.Workspace.UI.ActivePalette;
            Color Resolve(XRUIColorRole role)=>palette.Resolve(role,profile.uiHighContrast,profile.uiReduceTransparency);
            var ink=Resolve(record?XRUIColorRole.SocketReady:XRUIColorRole.WindowText);ink.a*=Alpha;text.color=ink;
            var backing=Resolve(XRUIColorRole.WindowSurface);backing.a=Mathf.Max(backing.a,.90f)*Alpha;plateTint.SetColor("_Color",backing);fill.SetPropertyBlock(plateTint);
            var edge=record?Resolve(XRUIColorRole.SocketReady):Color.Lerp(Resolve(XRUIColorRole.WindowIcon),seat,.4f);
            if(view){var forward=transform.position-view.transform.position;if(forward.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(forward,Vector3.up);}
            edge.a=.7f*Alpha;tether.startColor=tether.endColor=edge;tether.SetPosition(0,PeakPosition);tether.SetPosition(1,transform.position-transform.right*width*.45f);
        }
        void LateUpdate()
        {
            if(!Showing)return;if(!table.Session.IsPaused)elapsed+=Time.unscaledDeltaTime;
            if(!Showing){Hide();return;}RefreshVisual();
        }
        void OnDestroy(){active.Remove(this);if(material)Destroy(material);if(panel)Destroy(panel);}
    }
}
