using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using System;
using System.Linq;

namespace JunkyardRocketClub
{
    public sealed class XRAssemblyStageControls:MonoBehaviour
    {
        public XRSimpleInteractable CompleteButton {get;private set;}
        public XRSimpleInteractable InstallButton=>install;
        public Transform Root {get;private set;}
        XRSpatialWorkbench bench;XRAssemblyArt art;TMP_Text readiness,primary,installText;Transform quantity;XRSimpleInteractable install;Renderer primarySurface;Material teal,ink,brass;int symmetry=3;
        WorkshopSession S=>bench.Table.Session;
        public void Setup(XRSpatialWorkbench owner)
        {
            bench=owner;Root=new GameObject("Assembly stage · contextual physical controls").transform;Root.SetParent(owner.Root,false);
            art=Root.gameObject.AddComponent<XRAssemblyArt>();teal=art.Finish(new Color(.035f,.24f,.22f));ink=art.Finish(new Color(.035f,.07f,.075f));brass=art.Finish(new Color(.55f,.37f,.13f));
            CompleteButton=Button(Root,"完成装配",new Vector3(.37f,1.085f,-.12f),new Vector2(.22f,.075f),()=>{if(S.heightWorkshop.PrimaryAvailable&&!bench.Held)bench.Table.Primary();},out primary);
            primarySurface=CompleteButton.transform.Find("Raised enamel button face").GetComponent<Renderer>();
            var tab=new GameObject("Assembly readiness tab").transform;tab.SetParent(Root,false);tab.localPosition=new Vector3(.45f,1.21f,.08f);tab.localRotation=Quaternion.Euler(25,0,0);
            art.Panel("Readiness backing",tab,Vector3.zero,new Vector3(.22f,.10f,.008f),.013f,ink);readiness=XRAssemblyArt.Label(tab,"",new Vector3(0,0,-.006f),new Vector2(.21f,.09f),.013f,new Color(.88f,.95f,.84f));
            install=Button(Root,"安装到接口",new Vector3(.44f,1.18f,.10f),new Vector2(.20f,.065f),()=>{if(!bench.Held&&bench.LockedTarget!=null){S.heightWorkshop.UI.ActivateXRTarget(bench.LockedTarget);bench.ClearTarget();}},out installText);
            quantity=new GameObject("Detented symmetry selector").transform;quantity.SetParent(Root,false);quantity.localPosition=new Vector3(.13f,1.085f,-.105f);
            for(int i=1;i<=4;i++){int n=i;Button(quantity,i.ToString(),new Vector3((i-2.5f)*.059f,0,0),new Vector2(.043f,.043f),()=>{if(!bench.Held){symmetry=n;S.heightWorkshop.UI.XRSetQuantity(n);}},out _);}
            Button(Root,"撤销",new Vector3(.055f,1.075f,-.195f),new Vector2(.10f,.043f),()=>S.UndoDesign(),out _);
            Button(Root,"重做",new Vector3(.185f,1.075f,-.195f),new Vector2(.10f,.043f),()=>S.RedoDesign(),out _);
        }
        XRSimpleInteractable Button(Transform parent,string label,Vector3 at,Vector2 size,Action action,out TMP_Text text)
        {
            var go=art.Panel(label,parent,at,new Vector3(size.x,size.y,.012f),.011f,teal);
            art.Panel("Brushed brass button bezel",go.transform,new Vector3(0,0,.004f),new Vector3(size.x+.008f,size.y+.008f,.013f),.014f,brass);
            art.Panel("Raised enamel button face",go.transform,new Vector3(0,0,-.005f),new Vector3(size.x-.004f,size.y-.004f,.006f),.009f,teal);go.transform.localRotation=Quaternion.Euler(65,0,0);
            var hit=go.AddComponent<BoxCollider>();hit.size=new Vector3(size.x,size.y,.024f);var button=go.AddComponent<XRSimpleInteractable>();XRHologramPalette.AddPoke(button,PokeAxis.Z);
            button.selectEntered.AddListener(_=>{if(bench.Held||bench.Palette.ConfirmingUnlock)return;S.feedback.Play("tap",go.transform.position);action();});
            text=XRAssemblyArt.Label(go.transform,label,new Vector3(0,0,-.009f),size,.013f,Color.white);return button;
        }
        void Update()
        {
            if(!bench)return;bool active=S.heightWorkshop.CanAssemble;Root.gameObject.SetActive(active);if(!active)return;
            bool available=S.heightWorkshop.PrimaryAvailable&&!bench.Held&&!bench.Palette.ConfirmingUnlock;
            CompleteButton.enabled=available;primarySurface.sharedMaterial=available?teal:ink;primary.text="完成装配\n进入动力准备";
            readiness.text=(S.bottle?"✓ 主瓶已安装":"○ 先安装瓶体")+"\n"+(S.HasCustomNozzle?"✓ 喷嘴已安装":"○ 需要有效喷嘴");
            bool placing=!bench.Held&&bench.LockedTarget!=null&&S.heightWorkshop.UI.XRTargets().Any(t=>t.key==bench.LockedTarget)&&!bench.Palette.ConfirmingUnlock;
            install.gameObject.SetActive(placing);readiness.transform.parent.gameObject.SetActive(!placing);
            var selected=S.heightWorkshop.UI.Selected;bool show=selected&&(selected.kind==PartKind.Fin||selected.kind==PartKind.Weight);
            quantity.gameObject.SetActive(show&&!bench.Palette.ConfirmingUnlock);
            for(int i=0;i<quantity.childCount;i++){var r=quantity.GetChild(i).GetComponent<Renderer>();if(r)r.sharedMaterial=i+1==symmetry?brass:teal;var face=quantity.GetChild(i).Find("Raised enamel button face");if(face)face.GetComponent<Renderer>().sharedMaterial=i+1==symmetry?brass:teal;}
        }
    }
}
