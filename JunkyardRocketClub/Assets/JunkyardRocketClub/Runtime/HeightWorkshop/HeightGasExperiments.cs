using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        void SetupGasExperiments()
        {ActionButton(root.Q("pressure-group"),"气体：空气 · 高级实验",GasExperiments,"gas-experiments","gas-experiments");DecorateAction("gas-experiments","Bottle");}
        void GasExperiments()
        {
            var body=OpenModal("选择气体");root.Q("modal-dialog").AddToClassList("gas-dialog");
            string original=RocketGasDefinition.Normalize(S.gasId),pending=original;var spec=S.Evaluate();
            Label(body,"按当前设置比较：储气 "+(spec.capacityLitres*(1-S.fill)*1000).ToString("F0")+" ml · 气压 "+owner.PreparedPressure.ToString("F0")+" 格","gas-context");
            var grid=new VisualElement();grid.AddToClassList("gas-grid");body.Add(grid);
            var hint=Label(body,"保持瓶体、液量和喷口相同，比较下一次试飞。","gas-hint");Button apply=null;
            void Choose(string id)
            {
                pending=id;foreach(var child in grid.Children())child.EnableInClassList("selected",child.name=="gas-"+id);
                foreach(var gas in RocketGasDefinition.All)Text("gas-state-"+gas.id,gas.id==id?(id==original?"✓ 使用中":"✓ 待确认"):gas.id==original?"当前使用":"点选比较");
                if(apply!=null)ClubLocaleView.Set(apply,pending==original?"保持当前气体":"使用"+RocketGasDefinition.Get(pending).title);
                ClubLocaleView.Set(hint,pending==original?"保持瓶体、液量和喷口相同，比较下一次试飞。":"确认后先卸压，再重新充气；其余设计保持。");
            }
            foreach(var definition in RocketGasDefinition.All)
            {
                var gas=definition;var card=ActionButton(grid,"",()=>Choose(gas.id),"gas-"+gas.id,"gas-card");card.SetEnabled(owner.CanAddPower&&(!S.progress.SupportActive||gas.id=="air"));
                Label(card,gas.id=="air"?"AIR":gas.id=="nitrogen"?"N2":"He","gas-symbol").pickingMode=PickingMode.Ignore;
                Label(card,gas.title,"gas-name").pickingMode=PickingMode.Ignore;
                Label(card,gas.id=="air"?"标准基线":gas.id=="nitrogen"?"接近空气":"更轻，排气更快","gas-role").pickingMode=PickingMode.Ignore;
                Label(card,(RocketGasReservoir.StoredGasMass(spec.capacityLitres,S.fill,owner.PreparedPressure,gas.id)*1000).ToString("F2")+" g","gas-mass").pickingMode=PickingMode.Ignore;
                Label(card,"瓶内气体 · 整箭约 "+((spec.dryMass+spec.capacityLitres*S.fill*spec.liquidDensity+RocketGasReservoir.StoredGasMass(spec.capacityLitres,S.fill,owner.PreparedPressure,gas.id))*1000).ToString("F0")+" g","gas-caption").pickingMode=PickingMode.Ignore;
                Label(card,gas.id=="air"?"先建立一份飞行基准。":gas.id=="nitrogen"?"质量差异小，适合精细对照。":"高度是否更好，要用试飞验证。","gas-note").pickingMode=PickingMode.Ignore;
                var manifest=S.CaptureMaterialManifest();manifest.gasId=gas.id;var quote=S.progress.QuoteMaterials(manifest);
                Label(card,"当前充装：推进剂 "+quote.propellant+" 金币 · 起飞时支付","gas-caption","gas-price-"+gas.id).pickingMode=PickingMode.Ignore;
                Label(card,"","gas-state","gas-state-"+gas.id).pickingMode=PickingMode.Ignore;
            }
            ModalAction("返回",CloseModal,"modal-close");apply=ModalAction("保持当前气体",()=>
            {
                if(!owner.CanAddPower)return;
                if(pending==original){CloseModal();return;}
                if(!owner.SelectGas(pending))return;CloseModal();RefreshPreparation();Toast("已切换"+RocketGasDefinition.Get(pending).title+" · 重新充气后试飞");
            },"gas-apply",true);apply.SetEnabled(owner.CanAddPower);Choose(original);
        }
    }
}
