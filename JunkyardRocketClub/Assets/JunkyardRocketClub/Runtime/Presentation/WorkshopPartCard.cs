using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(170)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class WorkshopPartCard:MonoBehaviour
    {
        public WorkshopShop shop;public RocketPartDefinition definition;public bool inspection;public RocketLiquidDefinition liquidDefinition;
        Label title,data,hint,kind,price;Button take,close,pin;VisualElement comparison;VisualElement[] bars;Label[] barLabels;
        public string DataText=>data?.text;
        WorkshopMobileController Phone=>shop&&shop.session.rig.touch?shop.session.GetComponent<WorkshopMobileController>():null;
        LineRenderer tether;
        readonly WorkshopSpatialUI spatial=new WorkshopSpatialUI();
        VisualElement interceptedRoot;
        public void Setup(WorkshopShop owner,RocketPartDefinition part,bool inspect=false)
        {shop=owner;definition=part;inspection=inspect;Bind();Refresh();}
        void OnEnable(){if(shop&&definition){Bind();Refresh();}}
        void Bind()
        {
            var root=GetComponent<UIDocument>().rootVisualElement;
            WorkshopControlSkin.Apply(root,shop.session.rig.touch);
            if(root!=interceptedRoot)
            {
                interceptedRoot=root;
                root.RegisterCallback<PointerDownEvent>(e=>{if(shop.session.rig.touch)e.StopImmediatePropagation();},TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(e=>{if(shop.session.rig.touch)e.StopImmediatePropagation();},TrickleDown.TrickleDown);
            }
            root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
            price=root.Q<Label>("price");title=root.Q<Label>("name");data=root.Q<Label>("data");hint=root.Q<Label>("hint");kind=root.Q<Label>("kind");var next=root.Q<Button>("take");
            if(take!=next){take=next;take.clicked+=Take;}
            root.Q(className:"card").EnableInClassList("inspection",inspection);
            root.Q(className:"card").EnableInClassList("ticket",!inspection);
            root.Q(className:"card").EnableInClassList("material-docket",inspection&&shop.session.rig.touch);
            if(inspection&&shop.session.rig.touch)GetComponent<UIDocument>().worldSpaceSize=new Vector2(440,400);
            var nextClose=root.Q<Button>("close");if(close!=nextClose){close=nextClose;close.clicked+=()=>{if(Phone)Phone.CloseMaterialInfo();else shop.DismissInspector();};}
            var nextPin=root.Q<Button>("pin");if(pin!=nextPin){pin=nextPin;pin.clicked+=()=>{if(shop.inspectorMotion)shop.inspectorMotion.SetPinned(!shop.inspectorMotion.Pinned);Refresh();};}
            comparison=root.Q("comparison");comparison.Clear();bars=new VisualElement[3];barLabels=new Label[3];
            for(int i=0;i<3;i++){var row=new VisualElement();row.AddToClassList("compare-row");barLabels[i]=new Label();barLabels[i].AddToClassList("compare-label");row.Add(barLabels[i]);var track=new VisualElement();track.AddToClassList("compare-track");bars[i]=new VisualElement();bars[i].AddToClassList("compare-value");track.Add(bars[i]);row.Add(track);comparison.Add(row);}

        }
        WorkshopPart Actual=>shop.inspectorMotion&&shop.inspectorMotion.target?shop.inspectorMotion.target.GetComponent<WorkshopPart>():null;
        void Take()
        {
            if(!take.enabledInHierarchy)return;
            if(Phone&&Actual)
            {
                var part=Actual;if(!part.attached&&shop.session.TryInstall(part,true))Phone.InstalledFromMaterial(part);
            }
            else if(Phone)Phone.TakeInspected();
            else if(liquidDefinition)shop.session.SelectLiquid(liquidDefinition);else
            {
                var supplied=shop.TakeDefinition(definition);
                if(supplied&&WorkshopLooseLayout.UsesPointer(shop.session))
                {shop.DismissInspector();if(supplied.definition.kind!=PartKind.Bottle){if(!shop.session.inspection.IsOpen)shop.session.inspection.Open();shop.session.inspection.Select(supplied);}}
            }
        }
        // World PanelSettings are authored at 500 pixels/metre with a centred pivot.
        // Intersect the actual scene plane; the result never depends on screen resolution.
        public bool TryRayPoint(Ray ray,out Vector2 point)
        {
            point=default;if(!gameObject.activeInHierarchy)return false;
            var plane=new Plane(transform.forward,transform.position);if(!plane.Raycast(ray,out float t)||t<0)return false;
            var local=transform.InverseTransformPoint(ray.GetPoint(t));var size=GetComponent<UIDocument>().worldSpaceSize;
            point=new Vector2(local.x*500+size.x*.5f,-local.y*500+size.y*.5f);
            return new Rect(Vector2.zero,size).Contains(point)&&Vector3.Dot(ray.direction,transform.forward)>.05f&&
                spatial.Visible(shop.session.rig.view,ray,t,transform)&&GetComponent<UIDocument>().rootVisualElement.resolvedStyle.visibility==Visibility.Visible;
        }
        Rect RelativeBounds(VisualElement element)
        {
            var root=GetComponent<UIDocument>().rootVisualElement;
            return WorkshopSpatialUI.ElementBounds(root,element);
        }
        public Vector3 ActionWorldPoint(string action)
        {
            var root=GetComponent<UIDocument>().rootVisualElement;var e=root.Q<Button>(action);var p=RelativeBounds(e).center;var size=GetComponent<UIDocument>().worldSpaceSize;
            return transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));
        }
        public bool ActivateAt(Vector2 point)
        {
            if(!inspection)return false;
            var root=GetComponent<UIDocument>().rootVisualElement;
            if(WorkshopSpatialUI.ElementContains(root,close,point)){if(Phone)Phone.CloseMaterialInfo();else shop.DismissInspector();return true;}
            if(WorkshopSpatialUI.ElementContains(root,take,point)){Take();return true;}
            return false;
        }
        void LateUpdate()
        {
            if(!inspection||!shop||!shop.session.rig.touch||(!shop.inspectorMotion||!shop.inspectorMotion.target))return;
            if(!tether)
            {
                var go=new GameObject("Material docket string");go.transform.SetParent(transform,false);tether=go.AddComponent<LineRenderer>();
                tether.sharedMaterial=WorkshopArt.InkMat;tether.startWidth=tether.endWidth=.0025f;tether.positionCount=12;tether.useWorldSpace=true;
                WorkshopArt.Shape("Docket brass clip",PrimitiveType.Cube,transform,new Vector3(0,.385f,-.006f),new Vector3(.085f,.025f,.012f),WorkshopArt.OrangeMat);
            }
            tether.enabled=shop.inspectorMotion.LayoutClear;
            var clip=transform.Find("Docket brass clip");if(clip)clip.gameObject.SetActive(tether.enabled);
            var start=shop.inspectorMotion.target.position+Vector3.up*.13f;var end=transform.TransformPoint(new Vector3(0,.385f,-.015f));
            for(int i=0;i<12;i++){float t=i/11f;tether.SetPosition(i,Vector3.Lerp(start,end,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.20f)-transform.forward*(Mathf.Sin(t*Mathf.PI)*.04f));}
        }
        public void Refresh()
        {
            if(title==null)return;
            if(liquidDefinition)
            {
                ClubLocaleView.Set(title,liquidDefinition.title);ClubLocaleView.Set(kind,"液体补给");
                ClubLocaleView.Set(data,"密度系数 "+liquidDefinition.density.ToString("F2")+"\n喷射效率 "+Mathf.RoundToInt(liquidDefinition.flowEfficiency*100)+"%\n气泡气压 +"+liquidDefinition.carbonation.ToString("F0")+" 格");
                ClubLocaleView.Set(hint,liquidDefinition.description);ClubLocaleView.Set(price,"俱乐部补给 · 免费");take.style.display=DisplayStyle.Flex;ClubLocaleView.Set(take,shop.session.rig.touch?(shop.session.bottle?"选用并注入 30%":"请先安装瓶体"):"选择此液体");take.SetEnabled(shop.session.CanEdit&&(!shop.session.rig.touch||shop.session.bottle));
                if(pin!=null){pin.style.display=shop.session.rig.touch?DisplayStyle.None:DisplayStyle.Flex;ClubLocaleView.Set(pin,shop.inspectorMotion?.Pinned==true?"跟随物件":"固定面板");}return;
            }
            if(!definition)return;
            ClubLocaleView.Set(title,ClubText.Part(definition));ClubLocaleView.Set(data,inspection?WorkshopShop.PartData(definition):WorkshopShop.PartData(definition).Split('\n')[0]);ClubLocaleView.Set(kind,inspection?"正在查看 · "+WorkshopShop.CategoryName(definition.kind):WorkshopShop.CategoryName(definition.kind));
            var progress=shop.session.progress;if(progress==null)return;
            bool loan=shop.session.IsLoan(definition),locked=!loan&&progress.data.goals<definition.unlockGoal,owned=progress.Owns(definition)||loan;
            ClubLocaleView.Set(hint,inspection?WorkshopShop.PartHint(definition):locked?"达到 "+ClubProgress.Targets[Mathf.Clamp(definition.unlockGoal-1,0,7)]+" 米解锁":owned?"已拥有 · 永久免费取用":definition.price+" 金币 · 持有 "+progress.data.coins);
            if(!inspection&&owned)ClubLocaleView.Set(hint,"费用 "+definition.buildCost+" · "+(loan?"免费借用":"免费取用"));
            if(price!=null)ClubLocaleView.Set(price,"材料 "+definition.buildCost+" · "+(loan?"借用免费":locked?"尚未解锁":owned?"取用免费":"购价 "+definition.price+" 金币"));
            if(pin!=null){pin.style.display=inspection&&!shop.session.rig.touch?DisplayStyle.Flex:DisplayStyle.None;ClubLocaleView.Set(pin,shop.inspectorMotion?.Pinned==true?"跟随物件":"固定面板");}
            take.style.display=inspection?DisplayStyle.Flex:DisplayStyle.None;
            ClubLocaleView.Set(take,loan?"借用一件":locked?"尚未解锁":owned?"拿取一件":progress.data.coins<definition.price?"金币不足": "购买并拿取");
            take.SetEnabled(shop.session.CanEdit&&!locked&&(owned||progress.data.coins>=definition.price));
            if(inspection&&shop.session.rig.touch&&Actual)
            {
                bool ready=Actual.definition.kind==PartKind.Bottle||shop.session.bottle;
                ClubLocaleView.Set(take,Actual.attached?"此件已安装":ready?(Phone.NeedsWorkbenchView?"带到工作台安装":"安装此件"):"先安装瓶体");
                take.SetEnabled(shop.session.CanEdit&&!Actual.attached&&ready);
            }
            else if(inspection&&WorkshopLooseLayout.UsesPointer(shop.session))
            {
                bool ready=definition.kind==PartKind.Bottle||shop.session.bottle;
                ClubLocaleView.Set(take,!ready?"先安装瓶体":locked?"尚未解锁":owned?(Phone&&Phone.NeedsWorkbenchView?"带到工作台装配":"装入火箭"):(Phone&&Phone.NeedsWorkbenchView?"购买并带到工作台":"购买并装入"));
                take.SetEnabled(ready&&shop.session.CanEdit&&!locked&&(owned||progress.data.coins>=definition.price));
            }
            if(inspection)
            {
                var group=shop.catalog.Where(p=>p.kind==definition.kind).ToArray();
                System.Func<RocketPartDefinition,float>[] values={p=>p.kind==PartKind.Fin?p.finArea:p.kind==PartKind.Bottle||p.kind==PartKind.Tape?p.strength:p.kind==PartKind.Nozzle?p.nozzleArea:p.kind==PartKind.Nose?1/Mathf.Max(.01f,p.drag):p.finArea,p=>p.drag,p=>p.mass};
                string first=definition.kind==PartKind.Fin?"尾翼面积":definition.kind==PartKind.Bottle||definition.kind==PartKind.Tape?"耐压强度":definition.kind==PartKind.Nozzle?"出口面积":definition.kind==PartKind.Nose?"流线效率":"配平系数";
                string[] names={first,"空气阻力","重量"};for(int i=0;i<3;i++){barLabels[i].text=names[i];float min=group.Min(values[i]),max=group.Max(values[i]);bars[i].style.width=Length.Percent((Mathf.Approximately(min,max)?.5f:Mathf.InverseLerp(min,max,values[i](definition)))*80+20);}
            }

        }
    }
}
