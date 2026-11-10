using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // Card = stable information/focus surface; the separate 3D token is what the player takes.
    public sealed class XRMaterialCard:MonoBehaviour
    {
        public XRSpatialPartToken Token {get;private set;}
        public XRSimpleInteractable Select {get;private set;}
        public string Readout=>nameText.text+"\n"+metrics.text+"\n"+status.text;
        XRHologramPalette palette;TMP_Text nameText,metrics,status;Renderer frame,back;Material bright,quiet,amber,dark,dim;bool hovered;
        public void Setup(XRHologramPalette owner,XRSpatialPartToken token)
        {
            palette=owner;Token=token;BuildVisual(token.Definition);
            var hit=gameObject.AddComponent<BoxCollider>();hit.center=new Vector3(0,.025f,-.004f);hit.size=new Vector3(.119f,.079f,.018f);
            Select=gameObject.AddComponent<XRSimpleInteractable>();
            XRHologramPalette.AddPoke(Select,PokeAxis.Z);
            Select.selectEntered.AddListener(_=>{if(palette.CanFocus(transform))palette.SelectCard(this);});
            Select.hoverEntered.AddListener(_=>{hovered=true;Refresh();});Select.hoverExited.AddListener(_=>{hovered=false;Refresh();});Refresh();
        }
        public void SetupPreview(RocketPartDefinition definition)
        {BuildVisual(definition);status.text=definition.starter?"基础材料":"材料预览";}
        void BuildVisual(RocketPartDefinition definition)
        {
            var art=gameObject.AddComponent<XRAssemblyArt>();
            bright=art.Finish(new Color(.11f,.95f,1),true);quiet=art.Finish(new Color(.08f,.66f,.69f),true);amber=art.Finish(new Color(1,.67f,.20f),true);
            dark=art.Finish(new Color(.018f,.065f,.063f),true);dim=art.Finish(new Color(.015f,.035f,.037f),true);
            var glass=new Material(Resources.Load<Shader>("Projection"));glass.SetColor("_BaseColor",new Color(.025f,.32f,.35f,.065f));glass.SetFloat("_RimStrength",0);glass.SetFloat("_Bands",0);ownedGlass=glass;
            art.Panel("Quiet holographic optical field",transform,new Vector3(0,.085f,.004f),new Vector3(.116f,.188f,.001f),.014f,glass);
            var points=new Vector3[36];int k=0;
            for(int corner=0;corner<4;corner++)for(int i=0;i<=8;i++)
            {float a=(corner*90+i*90f/8)*Mathf.Deg2Rad;float x=(corner==0||corner==3?1:-1)*(.119f*.5f-.014f)+Mathf.Cos(a)*.014f;float y=(corner<2?1:-1)*(.190f*.5f-.014f)+Mathf.Sin(a)*.014f;points[k++]=new Vector3(x,.085f+y,.002f);}
            var glow=new Material(Resources.Load<Shader>("Projection"));glow.SetColor("_BaseColor",new Color(.05f,.76f,.81f,.15f));glow.SetFloat("_RimStrength",0);glow.SetFloat("_Bands",0);ownedHalo=glow;
            Outline("Soft optical halo",points,.0045f,glow);
            frame=Outline("Crisp cyan perimeter",points,.00115f,quiet);
            art.Panel("Information edge",transform,new Vector3(0,.025f,-.001f),new Vector3(.114f,.084f,.006f),.010f,quiet);
            back=art.Panel("Stable information substrate",transform,new Vector3(0,.025f,-.004f),new Vector3(.110f,.080f,.005f),.009f,dark).GetComponent<Renderer>();
            nameText=XRAssemblyArt.Label(transform,definition.title,new Vector3(0,.049f,-.009f),new Vector2(.105f,.026f),.014f,new Color(.94f,1,.96f));
            metrics=XRAssemblyArt.Label(transform,Parameters(definition),new Vector3(0,.025f,-.009f),new Vector2(.106f,.024f),.0115f,new Color(.74f,.90f,.86f));
            art.Panel("Ownership pill",transform,new Vector3(0,.000f,-.008f),new Vector3(.093f,.019f,.002f),.008f,dim);
            status=XRAssemblyArt.Label(transform,"",new Vector3(0,.000f,-.010f),new Vector2(.092f,.019f),.0105f,new Color(.65f,1,.89f));
            XRAssemblyArt.Label(transform,definition.id,new Vector3(.037f,.164f,-.003f),new Vector2(.035f,.015f),.0075f,new Color(.45f,.85f,.83f));
        }
        Material ownedGlass,ownedHalo;
        Renderer Outline(string title,Vector3[] points,float width,Material material)
        {var line=new GameObject(title).AddComponent<LineRenderer>();line.transform.SetParent(transform,false);line.useWorldSpace=false;line.loop=true;line.positionCount=points.Length;line.SetPositions(points);line.startWidth=line.endWidth=width;line.sharedMaterial=material;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return line;}
        void OnDestroy(){if(!Application.isPlaying)return;if(ownedGlass)Destroy(ownedGlass);if(ownedHalo)Destroy(ownedHalo);}
        public void Refresh()
        {
            var s=palette.Session;var p=Token.Definition;bool owned=s.progress.Owns(p),selected=palette.Selected==p,holding=palette.HasHeld;
            frame.sharedMaterial=holding?quiet:!owned&&selected?amber:selected||hovered?bright:quiet;back.sharedMaterial=holding?dim:dark;
            status.text=s.progress.HasPermanentWallet?"库存 "+s.progress.StockCount(p.id)+" · "+s.progress.UnlockPrice(p)+" 币 / 件":owned?"本局可用":s.progress.PartAccessText(p);
            status.color=owned?new Color(.63f,.96f,.85f):new Color(1,.75f,.36f);
            Select.enabled=!holding&&!palette.ConfirmingUnlock;
        }
        public static string Parameters(RocketPartDefinition p)
        {
            switch(p.kind)
            {
                case PartKind.Bottle:return (p.capacity*1000).ToString("F0")+" ml · 耐压 "+p.strength.ToString("F0");
                case PartKind.Fin:return (p.mass*1000).ToString("F0")+" g · "+(p.finArea*10000).ToString("F0")+" cm²";
                case PartKind.Nozzle:return "Ø "+(Mathf.Sqrt(p.nozzleArea/Mathf.PI)*2000).ToString("F1")+" mm · "+(p.nozzleArea*1000000).ToString("F0")+" mm²";
                case PartKind.Nose:return (p.mass*1000).ToString("F0")+" g · 阻力 ×"+p.drag.ToString("F2");
                case PartKind.Tape:return (p.mass*1000).ToString("F0")+" g · 耐压 +"+p.strength.ToString("F0");
                case PartKind.Weight:return (p.mass*1000).ToString("F0")+" g · 配平 +"+p.finArea.ToString("F1");
                default:return (p.mass*1000).ToString("F0")+" g · "+(p.kind==PartKind.Connector?"连接模块":"功能模块");
            }
        }
    }
}
