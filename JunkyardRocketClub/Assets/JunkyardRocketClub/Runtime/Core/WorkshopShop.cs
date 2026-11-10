using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public sealed class WorkshopShop:MonoBehaviour
    {
        public WorkshopSession session;
        public TMP_Text display,actionLabel;
        public Transform displayStand;
        public RocketPartDefinition[] catalog;
        public int selected,page;public PartKind category=PartKind.Bottle;
        readonly List<WorkshopPartCard> cards=new List<WorkshopPartCard>();
        readonly List<GameObject> samples=new List<GameObject>();
        public WorkshopPartCard inspector;public WorkshopButton categoryButton,pageButton;
        public WorkshopMovablePanel inspectorMotion;float lastInspection;Transform dismissedTarget;
        int shownPage=-1;PartKind shownCategory;float timer,inspectUntil;
        public int DisplayCount=>cards.Count;
        public int ItemsPerPage=>category==PartKind.Bottle?6:4;
        public void Setup(WorkshopSession owner){session=owner;catalog=owner.heightWorkshop?gameObject.AddComponent<HeightPartCatalog>().Load(WorkshopAssets.Parts()):WorkshopAssets.Parts();Array.Sort(catalog,(a,b)=>string.CompareOrdinal(a.id,b.id));if(owner.DedicatedTabletop)return;foreach(var sample in UnityEngine.Object.FindObjectsByType<WorkshopStockSample>(FindObjectsSortMode.None)){var item=sample.gameObject.AddComponent<WorkshopDisplayItem>();item.Setup(this,sample.definition);}}
        public static string CategoryName(PartKind kind)=>kind==PartKind.Bottle?"瓶体":kind==PartKind.Nose?"头锥":kind==PartKind.Fin?"尾翼":kind==PartKind.Nozzle?"喷嘴":kind==PartKind.Weight?"配重":kind==PartKind.Connector?"连接":kind==PartKind.Utility?"功能":"加固";
        public static string PartData(RocketPartDefinition p)
        {
            string mass="质量 "+(p.mass*1000).ToString("F0")+" g";
            if(p.kind==PartKind.Bottle)return mass+"  ·  容量 "+(p.capacity*1000).ToString("F0")+" ml\n耐压 "+p.strength.ToString("F0")+" 格  ·  阻力 "+p.drag.ToString("F2")+"\n瓶高 "+(p.height*100).ToString("F0")+" cm";
            if(p.kind==PartKind.Fin)return mass+"  ·  面积 "+(p.finArea*10000).ToString("F0")+" cm²\n强度 "+p.strength.ToString("F0")+" 格  ·  阻力 +"+p.drag.ToString("F2");
            if(p.kind==PartKind.Nozzle)return mass+"\n出口直径 "+(Mathf.Sqrt(p.nozzleArea/Mathf.PI)*2000).ToString("F1")+" mm\n面积 "+(p.nozzleArea*1000000).ToString("F0")+" mm²";
            if(p.kind==PartKind.Nose)return mass+"\n阻力倍率 ×"+p.drag.ToString("F2");
            if(p.kind==PartKind.Tape)return mass+"\n耐压增加 +"+p.strength.ToString("F0")+" 格"+(p.consumable?"\n一次性 · 起飞使用后消耗":"");
            if(p.ability==ModuleAbility.ImpactProtection)return mass+"\n吸收最多 "+p.impactAbsorption.ToString("F1")+" J 接地冲击\n一次性 · 陆地触发后消耗";
            if(p.ability==ModuleAbility.Recovery)return mass+"\n下降后自动展开 · 充气 "+p.recoveryInflation.ToString("F1")+" s\n减速面积 "+(p.recoveryCdArea*10000).ToString("F0")+" cm²";
            if(p.kind==PartKind.Connector)return mass+"\n承载 "+p.connectionLoad.ToString("F0")+" · 阻力 +"+p.drag.ToString("F2")+(p.ability==ModuleAbility.DelayValve?"\n流量保留 "+(p.flowMultiplier*100).ToString("F0")+"%":"");
            if(p.ability==ModuleAbility.FinExtension)return mass+"\n尾翼后移 "+(p.finExtension*100).ToString("F0")+" cm · 阻力 +"+p.drag.ToString("F2");
            return mass+"\n配平系数 +"+p.finArea.ToString("F2");
        }
        public static string PartHint(RocketPartDefinition p)=>p.id.StartsWith("15")?"竞速头锥阻力低，但更重；比较轻量与高速设计。":p.id.StartsWith("19")?"竞速尾翼低阻且强韧，但更重；比较高压与轻量设计。":p.kind==PartKind.Bottle?"容积越大，液体与气体空间越多；重量也会增加。":p.kind==PartKind.Fin?"尾翼沿瓶身自由摆放。靠近尾部、均匀分布更稳定。":p.kind==PartKind.Nozzle?"宽出口爆发强；窄出口喷射久。":p.kind==PartKind.Nose?"阻力倍率越低，越利于冲高。":p.kind==PartKind.Weight?"配重放在上部改善稳定，代价是增加质量。":"胶带提高耐压，也增加质量。";
        public void ChooseCategory(PartKind value,XRNode? hand=null){category=value;page=0;Refresh();session.feedback.Play("tap",transform.position,hand);}
        public void Next(XRNode? hand=null){int count=Array.FindAll(catalog,p=>p.kind==category).Length;page=(page+1)%Mathf.Max(1,Mathf.CeilToInt((float)count/ItemsPerPage));Refresh();session.feedback.Play("tap",transform.position,hand);}
        public void Previous(XRNode? hand=null){int pages=Mathf.Max(1,Mathf.CeilToInt((float)Array.FindAll(catalog,p=>p.kind==category).Length/ItemsPerPage));page=(page+pages-1)%pages;Refresh();}
        public void CycleCategory(XRNode? hand=null){ChooseCategory((PartKind)(((int)category+1)%6),hand);}
        public void Inspect(RocketPartDefinition part,Transform source=null,bool explicitRequest=false)
        {
            if(session.heightWorkshop)return;
            var actual=source?source.GetComponent<WorkshopPart>():null;
            if(actual&&(actual.attached||actual.workbenchLoose)&&session.inspection&&session.bottle)
            {if(explicitRequest)session.inspection.Activate(actual);return;}
            if(session.inspection&&session.inspection.IsOpen)
            {if(!explicitRequest)return;session.inspection.Close(true);}
            if(explicitRequest||Time.unscaledTime-lastInspection>.35f)dismissedTarget=null;lastInspection=Time.unscaledTime;
            if(source&&source==dismissedTarget)return;
            var held=session.parts.Find(p=>p.IsHeld);if(held&&held.definition!=part)return;
            if(inspector){inspector.liquidDefinition=null;inspector.definition=part;inspector.gameObject.SetActive(true);inspectorMotion?.Track(source);inspector.Refresh();inspectUntil=Time.unscaledTime+6;}
        }
        public void InspectLiquid(RocketLiquidDefinition liquid,Transform source,bool explicitRequest=false)
        {
            if(session.heightWorkshop)return;
            if(session.parts.Exists(p=>p.IsHeld))return;
            if(session.inspection&&session.inspection.IsOpen)
            {if(!explicitRequest)return;session.inspection.Close(true);}
            if(explicitRequest||Time.unscaledTime-lastInspection>.35f)dismissedTarget=null;lastInspection=Time.unscaledTime;if(source==dismissedTarget)return;
            if(inspector){inspector.liquidDefinition=liquid;inspectorMotion?.Track(source);inspector.gameObject.SetActive(true);inspector.Refresh();inspectUntil=Time.unscaledTime+6;}
        }
        public void DismissInspector(){dismissedTarget=inspectorMotion?inspectorMotion.target:null;inspectUntil=0;if(inspector)inspector.gameObject.SetActive(false);}
        public void Take(XRNode? hand=null){TakeDefinition(catalog[selected],hand);}
        public WorkshopPart TakeDefinition(RocketPartDefinition p,XRNode? hand=null)
        {
            if(session.heightWorkshop){if(session.heightWorkshop.XRUI)session.heightWorkshop.XRUI.Controller.Inspect(p);else session.heightWorkshop.UI?.Select(p);session.Notify("已在左侧选中材料 · 确认安装或解锁");return null;}
            if(WorkshopLooseLayout.UsesPointer(session))return InstallDefinition(p);
            if(!session.CanEdit){session.Notify("火箭返回工作台后可拿取零件。");return null;}
            selected=Array.IndexOf(catalog,p);var save=session.progress;
            if(!save.Owns(p)&&!session.IsLoan(p))
            {
                if(!save.Buy(p)){session.Notify(save.data.goals<p.unlockGoal?"达到参数牌上的高度后解锁。":"金币不足，完成高度挑战获取金币。");session.feedback.Play("fail",transform.position,hand);return null;}
                session.feedback.Play("record",transform.position,hand);
            }
            // One action supplies one piece. Free parts remain reusable; multiple fins/weights are independent.
            var loose=session.parts.Find(part=>part.definition==p&&!part.attached&&!part.IsHeld);
            if(loose)loose.ReturnHome();
            else
            {
                int n=session.parts.FindAll(part=>!part.attached).Count;
                var location=new Vector3(-1.1f+(n%3)*.19f,p.kind==PartKind.Bottle?1.02f+p.height*.5f:1.12f,p.kind==PartKind.Bottle?.12f:.30f-(n/3%2)*.22f);
                loose=WorkshopPart.Spawn(p,session,location);
            }
            Inspect(p,loose.transform);Refresh();session.Notify(ClubText.Part(p)+"已放入工作台左侧取料盘。");session.feedback.Play("snap",session.buildPosition,hand);return loose;
        }
        public WorkshopPart InstallDefinition(RocketPartDefinition d)
        {
            if(!d||!session.CanEdit)return null;
            if(d.kind!=PartKind.Bottle&&!session.bottle){session.Notify("先装入瓶体，再添加配件");return null;}
            if(d.kind==PartKind.Bottle&&session.bottle||
                (d.kind==PartKind.Nose||d.kind==PartKind.Nozzle)&&session.parts.Any(p=>CorePart(p)&&p.definition.kind==d.kind))
            {session.Notify("该接口已有部件，请在组件浮签中更换");return null;}
            if(d.kind==PartKind.Tape&&session.reinforced){session.Notify("瓶体已经加固");return null;}
            if((d.kind==PartKind.Fin||d.kind==PartKind.Weight)&&session.parts.Count(p=>CorePart(p)&&p.definition.kind==d.kind)>=WorkshopSession.MaxAccessoryCount)
            {session.Notify("已达到该类部件的装配上限");return null;}
            if(!session.progress.Owns(d)&&!session.IsLoan(d)&&!session.progress.Buy(d))
            {session.Notify(session.progress.data.goals<d.unlockGoal?"部件尚未解锁":"金币不足");return null;}
            var part=session.parts.FirstOrDefault(p=>!p.attached&&!p.IsHeld&&p.definition==d)??WorkshopPart.Spawn(d,session,new Vector3(-1.13f,1.2f,-.18f));
            if(!session.TryInstall(part,true)){WorkshopLooseLayout.Park(part);return null;}
            Refresh();return part;
        }
        bool CorePart(WorkshopPart part)=>part.attached&&(!session.heightWorkshop||!session.heightWorkshop.Build.OwnsPart(part));
        public void Refresh()
        {
            if(session.DedicatedTabletop||!displayStand||catalog==null)return;
            if(shownPage!=page||shownCategory!=category)
            {
                foreach(var go in samples)Destroy(go);samples.Clear();foreach(var card in cards)Destroy(card.gameObject);cards.Clear();
                var group=Array.FindAll(catalog,p=>p.kind==category);int count=ItemsPerPage,start=page*count;
                for(int i=0;i<count&&start+i<group.Length;i++)
                {
                    var p=group[start+i];float spacing=count==6?.304f:.46f;float x=-(count-1)*spacing*.5f+i*spacing;
                    var sample=WorkshopArt.PartVisual(p,displayStand);sample.name="Display "+p.id;sample.transform.localPosition=new Vector3(x,.18f,0);if(p.kind==PartKind.Bottle){sample.transform.localRotation=Quaternion.Euler(180,0,0);foreach(var label in sample.GetComponentsInChildren<TMP_Text>())label.transform.localRotation=Quaternion.Euler(180,0,0);}var bounds=WorkshopArt.VisualBounds(sample);sample.transform.position+=Vector3.up*(displayStand.position.y+.018f-bounds.min.y);samples.Add(sample);
                    var item=sample.AddComponent<WorkshopDisplayItem>();item.Setup(this,p);
                    var card=Instantiate(WorkshopAssets.Active.shopCardPrefab,displayStand).GetComponent<WorkshopPartCard>();
                    card.transform.localPosition=new Vector3(x,-.115f,-.14f);card.Setup(this,p);cards.Add(card);
                }
                shownPage=page;shownCategory=category;
            }
            foreach(var card in cards){if(session.heightWorkshop)card.gameObject.SetActive(false);else card.Refresh();}inspector?.Refresh();
            if(session.heightWorkshop&&display)display.gameObject.SetActive(false);
            if(categoryButton){ClubLocaleView.Set(categoryButton.label,CategoryName(category)+" ›");categoryButton.SetAvailable(session.CanEdit);}
            if(pageButton){pageButton.gameObject.SetActive(Array.FindAll(catalog,p=>p.kind==category).Length>ItemsPerPage);pageButton.SetAvailable(session.CanEdit);}
            if(display)ClubLocaleView.Set(display,CategoryName(category)+"  ·  "+(page+1)+" / "+Mathf.Max(1,Mathf.CeilToInt((float)Array.FindAll(catalog,p=>p.kind==category).Length/ItemsPerPage))+"  /  取料架");
        }
        void Update(){timer+=Time.deltaTime;if(timer>.2f){timer=0;var held=session.parts.Find(p=>p.IsHeld);if(held)Inspect(held.definition,held.transform);Refresh();if(inspector&&inspectorMotion&&!inspectorMotion.Pinned&&!inspectorMotion.Dragging&&Time.unscaledTime>inspectUntil&&!session.parts.Exists(p=>p.IsHeld||p.grab.isHovered))inspector.gameObject.SetActive(false);}}
    }
}
