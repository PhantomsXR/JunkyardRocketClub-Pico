using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class ClubSupplyRules
    {
        public int version=2,nitrogenCoins=1,heliumCoins=1;
        public float includedAirPressure=64,includedGasSpace=.35f,compressionReference=16.8f;
        // One reference fill: 0.5 L bottle, 30% water, 48 pressure units.
        public float gasReferenceLitres=.35f*(RocketGasReservoir.Ambient+48*RocketGasReservoir.PressureUnit)/RocketGasReservoir.Ambient;
    }
    public sealed partial class ClubMaterialQuote
    {
        public int propellant,compression,specialGas,consumableValue;
        public float ambientGasLitres;
        public string propellantKey,supplyDetails,consumableDetails;
        public bool validSupplies=true;
        public bool NeedsConfirmation=>materials>0||propellant>0||consumableValue>0;
        internal void PriceSupplies(ClubMaterialFlight manifest)
        {
            if(!RocketGasDefinition.Known(manifest.gasId)||!float.IsFinite(manifest.fill)||manifest.fill<0||manifest.fill>.85f||
                !float.IsFinite(manifest.pressure)||manifest.pressure<0||manifest.pressure>HeightCareerRules.Active.maximumPressure)
            {validSupplies=false;supplyDetails="动力设置无效，请重新准备。";return;}
            var rules=ClubEconomyRules.Active.supplies;string gas=RocketGasDefinition.Normalize(manifest.gasId);
            float capacity=manifest.items.Where(i=>ClubMaterialCatalog.Get(i.definitionId)?.kind==PartKind.Bottle).Sum(i=>ClubMaterialCatalog.Get(i.definitionId).capacity);
            float space=capacity*(1-manifest.fill);
            ambientGasLitres=space*(RocketGasReservoir.Ambient+manifest.pressure*RocketGasReservoir.PressureUnit)/RocketGasReservoir.Ambient;
            int Round(float value)=>Mathf.Max(0,Mathf.CeilToInt(value-.0001f));
            compression=Round(Mathf.Max(0,space*manifest.pressure-rules.includedGasSpace*rules.includedAirPressure)/rules.compressionReference);
            int rate=gas=="helium"?rules.heliumCoins:gas=="nitrogen"?rules.nitrogenCoins:0;
            specialGas=Round(ambientGasLitres/rules.gasReferenceLitres*rate);propellant=compression+specialGas;
            propellantKey=rules.version+":"+gas+":"+manifest.fill.ToString("F4",CultureInfo.InvariantCulture)+":"+
                manifest.pressure.ToString("F2",CultureInfo.InvariantCulture)+":"+capacity.ToString("F4",CultureInfo.InvariantCulture);
            supplyDetails=RocketGasDefinition.Get(gas).title+" · 全瓶充装折合常压 "+ambientGasLitres.ToString("F2")+" L\n特殊气体 "+specialGas+" 金币 · 额外供气 "+compression+" 金币\n水与标准供气额度已含在运营费中（0.5 L 瓶、30% 水、"+rules.includedAirPressure.ToString("F0")+" 格空气）；大装量或高压另计。";
            var consumables=manifest.items.Where(i=>ClubMaterialCatalog.Get(i.definitionId)?.consumable==true).GroupBy(i=>i.definitionId);
            consumableValue=consumables.Sum(g=>ClubMaterialCatalog.UnitPrice(g.Key)*g.Count());
            consumableDetails=string.Join("\n",consumables.Select(g=>ClubMaterialCatalog.Get(g.Key).title+" ×"+g.Count()+" · "+
                (ClubMaterialCatalog.Get(g.Key).ability==ModuleAbility.ImpactProtection?"冲击触发后消耗":"起飞使用后消耗")+"（库存价值 "+ClubMaterialCatalog.UnitPrice(g.Key)*g.Count()+" 金币）"));
        }
    }
    public sealed partial class WorkshopSession
    {
        public int ApprovedPropellantCost {get;private set;}
        public int ApprovedConsumableValue {get;private set;}
        public string ApprovedPropellantKey {get;private set;}
        public void ApproveMaterialQuote(ClubMaterialQuote quote)
        {ApprovedMaterialCost=quote.materials;ApprovedPropellantCost=quote.propellant;ApprovedConsumableValue=quote.consumableValue;ApprovedPropellantKey=quote.propellantKey;}
        void ClearMaterialApproval(){ApprovedMaterialCost=0;ApprovedPropellantCost=0;ApprovedConsumableValue=0;ApprovedPropellantKey=null;}
    }
}
