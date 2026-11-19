using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class ClubMaterialStock {public string id;public int count;}
    public enum MaterialReturn { InFlight, Recovered, Damaged, Lost, Consumed }
    [Serializable] public sealed class ClubMaterialItem
    {
        public string id,definitionId,parentId,reason;
        public MaterialReturn state;
        public float impactSpeed,time;
    }
    [Serializable] public sealed class ClubMaterialFlight
    {
        public string flightId;public int operating,purchasedCost;public bool support;
        public string gasId;public float fill,pressure,ambientGasLitres;public int propellant,compression,specialGas;
        public List<ClubMaterialItem> items=new List<ClubMaterialItem>();
        public ClubMaterialFlight Copy()=>JsonUtility.FromJson<ClubMaterialFlight>(JsonUtility.ToJson(this));
    }
    [Serializable] public sealed class ClubMaterialDefinition
    {
        public string id,title;public PartKind kind;public ModuleAbility ability;public int price;public float mass,strength,capacity,impactAbsorption;
        public bool starter,consumable;
        // Impact tolerance is strain-based: energy / dry mass, with stronger
        // materials tolerating more. The actual point velocity includes rotation.
        public float SafeImpactSpeed=>kind switch
        {
            PartKind.Bottle=>8+strength*.04f,PartKind.Nose=>4+strength*.04f,
            PartKind.Fin=>5+strength*.03f,PartKind.Nozzle=>9+strength*.025f,
            PartKind.Weight=>18,PartKind.Tape=>8, _=>7+strength*.035f
        };
    }
    public static class ClubMaterialCatalog
    {
        [Serializable] sealed class Source {public ClubMaterialDefinition[] parts;}
        static Dictionary<string,ClubMaterialDefinition> entries;
        public static IReadOnlyCollection<ClubMaterialDefinition> All
        {get{if(entries==null)entries=JsonUtility.FromJson<Source>(Resources.Load<TextAsset>("HeightParts").text).parts.ToDictionary(p=>p.id);return entries.Values;}}
        public static ClubMaterialDefinition Get(string id){_ = All;return id==null?null:entries.GetValueOrDefault(id);}
        public static int UnitPrice(string id)=>Get(id)?.price??0;
        public static int ResearchQuantity(string id)=>Get(id)?.kind==PartKind.Fin?3:1;
        public static readonly Dictionary<string,int> Starter=new Dictionary<string,int>
        {{"B01",1},{"B02",1},{"N01",1},{"F01",3},{"F02",3},{"P01",1},{"P02",1},{"R01",2}};
        public static readonly Dictionary<string,int> RecoveryStarter=new Dictionary<string,int>
        {{"B02",1},{"N01",1},{"F01",3},{"P01",1},{"U06",1}};
    }
    public sealed partial class ClubMaterialQuote
    {
        public int operating,materials;public readonly List<ClubMaterialStock> missing=new List<ClubMaterialStock>();
        public int Total=>operating+materials+propellant;
        public string Summary=>"运营费 "+operating+" · 推进剂 "+propellant+" · 补料 "+materials+" 金币";
        public string Details=>(missing.Count==0?"现有材料足够。":string.Join("\n",missing.Select(s=>ClubMaterialCatalog.Get(s.id).title+" ×"+s.count+" · "+ClubMaterialCatalog.UnitPrice(s.id)*s.count+" 金币")))+
            (string.IsNullOrEmpty(supplyDetails)?"":"\n"+supplyDetails)+(string.IsNullOrEmpty(consumableDetails)?"":"\n"+consumableDetails+"\n已在库耗材不重复收费；回收后按实际使用情况消耗。");
    }
    public sealed partial class FlightReport
    {
        public ClubMaterialFlight materials;
        public bool inventoryCharged,supportFlight;
        public int approvedMaterialCost;
        public int approvedPropellantCost,approvedConsumableValue;public string approvedPropellantKey;
        public int MaterialConsumedCount=>materials?.items.Count(i=>i.state==MaterialReturn.Consumed)??0;
        public int MaterialLostCount=>materials?.items.Count(i=>i.state==MaterialReturn.Damaged||i.state==MaterialReturn.Lost)??0;
        public int MaterialLossValue=>materials?.items.Where(i=>i.state==MaterialReturn.Damaged||i.state==MaterialReturn.Lost).Sum(i=>ClubMaterialCatalog.UnitPrice(i.definitionId))??0;
        public string BottleImpactStatus
        {
            get
            {
                var root=materials?.items.FirstOrDefault(i=>i.id=="root"&&i.state==MaterialReturn.Damaged);
                return root?.reason=="接地冲击"?"瓶体落地损坏":root?.reason=="入水冲击"?"瓶体入水损坏":null;
            }
        }
        public string MaterialDamageNotice
        {
            get
            {
                if(!string.IsNullOrEmpty(BottleImpactStatus))return BottleImpactStatus+" · 请补充瓶体";
                var damaged=materials?.items.Where(i=>i.state==MaterialReturn.Damaged).Select(i=>i.definitionId).Distinct().ToArray();
                if(damaged==null||damaged.Length==0)return null;
                string names=string.Join("、",damaged.Take(2).Select(id=>ClubMaterialCatalog.Get(id)?.title??id));
                return names+(damaged.Length>2?"等部件":"")+"损坏 · 请补充材料";
            }
        }
        public float RecoveredDryMass=>materials?.items.Where(i=>(i.state==MaterialReturn.Recovered||i.state==MaterialReturn.Consumed)&&ClubMaterialCatalog.Get(i.definitionId)?.ability!=ModuleAbility.Spring).Sum(i=>ClubMaterialCatalog.Get(i.definitionId)?.mass??0)??0;
        public string MaterialSummary=>materials==null?"旧报告未记录材料回收":supportFlight?"支援借用套件 · 不影响个人材料":
            "回收 "+materials.items.Count(i=>i.state==MaterialReturn.Recovered)+" 件 · 消耗 "+MaterialConsumedCount+" 件 · 损失 "+MaterialLostCount+" 件（补购价值 "+MaterialLossValue+" 金币）";
        public string MaterialDetails=>materials==null?"":string.Join("\n",materials.items.GroupBy(i=>(i.definitionId,i.state,i.reason)).Select(g=>
            ClubMaterialCatalog.Get(g.Key.definitionId)?.title+" ×"+g.Count()+" · "+(g.Key.state==MaterialReturn.Recovered?"已回收":g.Key.state==MaterialReturn.Consumed?"已消耗":g.Key.state==MaterialReturn.Damaged?"损坏":g.Key.state==MaterialReturn.Lost?"未找回":"待回收")+
            (string.IsNullOrEmpty(g.Key.reason)?"":" · "+g.Key.reason)));
    }
    public sealed partial class ClubProgress
    {
        public bool SupportActive=>HasPermanentWallet&&data.supportActive;
        public int RecoveryStarterCost=>ClubMaterialCatalog.RecoveryStarter.Sum(p=>Mathf.Max(0,p.Value-StockCount(p.Key))*ClubMaterialCatalog.UnitPrice(p.Key));
        public int SupportTarget=>RecoveryStarterCost+2*ClubEconomyRules.Active.operatingCoins;
        public bool CanStartSupport=>HasPermanentWallet&&!data.supportActive&&data.pendingMaterials==null&&data.coins<SupportTarget;
        public int StockCount(string id)=>data.stock?.FirstOrDefault(s=>s.id==id)?.count??0;
        void ChangeStock(string id,int count)
        {
            if(ClubMaterialCatalog.Get(id)==null)return;
            var item=data.stock.FirstOrDefault(s=>s.id==id);
            if(item==null){item=new ClubMaterialStock{id=id};data.stock.Add(item);}
            item.count=Mathf.Clamp(item.count+count,0,999);
        }
        bool MaterialTransaction(Action action)
        {
            string before=JsonUtility.ToJson(data);action();
            if(Save())return true;RestoreSnapshot(before);return false;
        }
        void InitializeInventory(bool legacy)
        {
            data.stock??=new List<ClubMaterialStock>();data.materialGrants??=new List<string>();
            data.stock=data.stock.Where(s=>s!=null&&ClubMaterialCatalog.Get(s.id)!=null).GroupBy(s=>s.id)
                .Select(g=>new ClubMaterialStock{id=g.Key,count=(int)Math.Clamp(g.Sum(s=>(long)Mathf.Max(0,s.count)),0,999)}).ToList();
            bool changed=false;
            if(data.inventoryVersion<1)
            {
                foreach(var pair in ClubMaterialCatalog.Starter)ChangeStock(pair.Key,Mathf.Max(0,pair.Value-StockCount(pair.Key)));
                foreach(var id in data.owned.Distinct())ChangeStock(id,Mathf.Max(0,ClubMaterialCatalog.ResearchQuantity(id)-StockCount(id)));
                var earned=HeightCareerRules.Active.research.Where(r=>data.heightResearch.Contains(r.id)).Select(r=>r.rewardPart)
                    .Concat(ClubEconomyRules.Active.tools.Where(t=>data.heightResearch.Contains(t.research)).Select(t=>t.part)).Where(id=>!string.IsNullOrEmpty(id)).Distinct();
                foreach(var id in earned){if(!data.owned.Contains(id))data.owned.Add(id);ChangeStock(id,Mathf.Max(0,ClubMaterialCatalog.ResearchQuantity(id)-StockCount(id)));if(!data.materialGrants.Contains(id))data.materialGrants.Add(id);}
                var current=data.blueprint.Select(p=>p.id).Concat(data.buildNodes.Select(n=>n.definitionId));
                if(!string.IsNullOrEmpty(data.tape))current=current.Append(data.tape);
                foreach(var g in current.Where(id=>ClubMaterialCatalog.Get(id)!=null).GroupBy(id=>id))ChangeStock(g.Key,Mathf.Max(0,Mathf.Min(64,g.Count())-StockCount(g.Key)));
                data.inventoryVersion=1;data.inventoryNotice=legacy?"原金币、蓝图和研究已保留；原有材料已转换为有限库存，并补足当前装配数量。耐用品完整回收可复用，一次性材料按使用消耗，损坏与丢失需补购。":"材料按件存放，库存包含装配占用。耐用品完整回收可复用，一次性材料按使用消耗，损坏与丢失需补购。";changed=true;
            }
            if(data.pendingMaterials!=null)
            {
                var pending=data.pendingMaterials;
                if(!data.settled.Contains(pending.flightId))
                {
                    if(!pending.support)foreach(var item in pending.items.Where(ReusableReturn))ChangeStock(item.definitionId,1);
                    data.settled.Add(pending.flightId);
                    data.inventoryNotice="上次试飞未完成结算：已确认回收的材料已入库，其余 "+pending.items.Count(i=>i.state!=MaterialReturn.Recovered)+" 件未找回。运营费不重复收取。";
                }
                data.pendingMaterials=null;changed=true;
            }
            if(data.supportActive){RestoreSupportBlueprint();changed=true;}
            data.economyVersion=3;
            if(changed)Save();
        }
        public bool BuyMaterial(string id,int quantity)
        {
            var definition=ClubMaterialCatalog.Get(id);
            if(!HasPermanentWallet||SupportActive||definition==null||quantity<1||quantity>99||StockCount(id)+quantity>999)return false;
            int cost=definition.price*quantity;if(cost<1||data.coins<cost)return false;
            return MaterialTransaction(()=>{data.coins-=cost;ChangeStock(id,quantity);if(!data.owned.Contains(id))data.owned.Add(id);});
        }
        int GrantResearchStock(string id)
        {
            if(ClubMaterialCatalog.Get(id)==null||data.materialGrants.Contains(id))return 0;
            data.materialGrants.Add(id);if(!data.owned.Contains(id))data.owned.Add(id);
            ChangeStock(id,ClubMaterialCatalog.ResearchQuantity(id));return 0;
        }
        public ClubMaterialQuote QuoteMaterials(ClubMaterialFlight manifest)
        {
            var quote=new ClubMaterialQuote{operating=HasPermanentWallet&&!SupportActive?ClubEconomyRules.Active.operatingCoins:0};
            if(!HasPermanentWallet||SupportActive||manifest==null)return quote;
            quote.PriceSupplies(manifest);
            foreach(var g in manifest.items.GroupBy(i=>i.definitionId))
            {
                int missing=Mathf.Max(0,g.Count()-StockCount(g.Key));if(missing==0)continue;
                quote.missing.Add(new ClubMaterialStock{id=g.Key,count=missing});quote.materials+=ClubMaterialCatalog.UnitPrice(g.Key)*missing;
            }
            return quote;
        }
        public bool BeginMaterialFlight(FlightReport report,out string error)
        {
            NormalizeOptionalRecords();
            error="";if(!HasPermanentWallet)return true;
            if(report?.materials==null||string.IsNullOrEmpty(report.flightId)||data.pendingMaterials!=null||data.settled.Contains(report.flightId))
            {error="材料流水未就绪，请回到装配台重试。";return false;}
            var manifest=report.materials;
            if(manifest.items.Count<2||manifest.items.Count>100||manifest.items.Select(i=>i.id).Distinct().Count()!=manifest.items.Count||manifest.items.Any(i=>ClubMaterialCatalog.Get(i.definitionId)==null))
            {error="材料清单无效。";return false;}
            if(SupportActive&&!HeightWorkshop.SupportDesignMatches(report.design))
            {error="支援任务只能使用固定借用套件与设置。";return false;}
            if(SupportActive&&data.coins>=SupportTarget)
            {error="已具备基础材料资金，请归还支援套件并恢复原蓝图。";return false;}
            var quote=QuoteMaterials(manifest);
            if(!quote.validSupplies){error="动力设置无效，请返回准备。";return false;}
            if(quote.propellant>report.approvedPropellantCost||quote.propellant>0&&quote.propellantKey!=report.approvedPropellantKey||quote.consumableValue>report.approvedConsumableValue)
            {error="推进剂或耗材已变化，请重新确认发射费用。";return false;}
            if(quote.materials>report.approvedMaterialCost){error="补料金额已变化，请重新确认发射费用。";return false;}
            if(data.coins<quote.Total){error="金币不足："+quote.Summary+"。可换用已有材料，或在金币面板领取支援任务。";return false;}
            var pending=manifest.Copy();pending.flightId=report.flightId;pending.operating=quote.operating;pending.purchasedCost=quote.materials;pending.support=SupportActive;
            pending.propellant=quote.propellant;pending.compression=quote.compression;pending.specialGas=quote.specialGas;pending.ambientGasLitres=quote.ambientGasLitres;
            foreach(var item in pending.items){item.state=MaterialReturn.InFlight;item.reason=null;item.time=0;}
            if(!MaterialTransaction(()=>
            {
                data.coins-=quote.Total;
                if(!pending.support)
                {
                    foreach(var item in quote.missing){ChangeStock(item.id,item.count);if(!data.owned.Contains(item.id))data.owned.Add(item.id);}
                    foreach(var item in pending.items)ChangeStock(item.definitionId,-1);
                }
                data.pendingMaterials=pending;
            })){error="存档未能写入，本次没有发射或扣费。";return false;}
            report.materials=pending.Copy();report.inventoryCharged=true;report.supportFlight=pending.support;return true;
        }
        public void RememberMaterialReturns(FlightReport report)
        {
            if(!HasPermanentWallet||!report.inventoryCharged||data.pendingMaterials?.flightId!=report.flightId)return;
            var copy=data.pendingMaterials.Copy();
            foreach(var item in copy.items)
            {
                var update=report.materials.items.FirstOrDefault(i=>i.id==item.id&&i.definitionId==item.definitionId);
                if(update==null)continue;item.state=update.state;item.reason=update.reason;item.time=update.time;item.impactSpeed=update.impactSpeed;
            }
            MaterialTransaction(()=>data.pendingMaterials=copy);
        }
        bool ReturnFlightMaterials(FlightReport report)
        {
            if(!HasPermanentWallet)return true;
            if(!report.inventoryCharged||data.pendingMaterials?.flightId!=report.flightId)return false;
            var pending=data.pendingMaterials;
            if(pending.support!=report.supportFlight||pending.items.Count!=report.materials?.items.Count||
                pending.items.Any(p=>report.materials.items.Count(i=>i.id==p.id&&i.definitionId==p.definitionId)!=1))return false;
            foreach(var item in report.materials.items)
            {
                if(item.state==MaterialReturn.InFlight){item.state=MaterialReturn.Lost;item.reason="未找回";}
                if(item.state==MaterialReturn.Recovered&&!ReusableReturn(item)){item.state=MaterialReturn.Consumed;item.reason="一次性材料已使用";}
                if(!report.supportFlight&&ReusableReturn(item))ChangeStock(item.definitionId,1);
            }
            data.pendingMaterials=null;return true;
        }
        static bool ReusableReturn(ClubMaterialItem item)
        {var d=ClubMaterialCatalog.Get(item.definitionId);return item.state==MaterialReturn.Recovered&&d!=null&&(!d.consumable||d.ability==ModuleAbility.ImpactProtection);}
        public bool BeginSupport(SavedDesign original)
        {
            if(!CanStartSupport||original==null)return false;
            return MaterialTransaction(()=>{data.supportReturnDesign=original.Copy();data.supportActive=true;});
        }
        void RestoreSupportBlueprint()
        {
            var design=data.supportReturnDesign;
            if(design?.saved==true)
            {
                var copy=design.Copy();data.blueprint=copy.pieces;data.buildNodes=copy.nodes;data.tape=copy.tape;data.water=copy.fill;
                data.gasId=copy.gasId;data.liquid=copy.liquid;data.launchAngle=copy.launchAngle;data.preparedPressure=copy.preparedPressure;
                data.launchPower=copy.power;data.nozzleMode=copy.nozzleMode;data.heightDesignName=copy.name;
            }
            else{data.blueprint.Clear();data.buildNodes.Clear();data.tape=null;}
            data.supportActive=false;data.supportReturnDesign=null;
        }
        public SavedDesign EndSupport()
        {
            if(!SupportActive||data.pendingMaterials!=null)return null;
            var original=data.supportReturnDesign?.Copy();return MaterialTransaction(RestoreSupportBlueprint)?original:null;
        }
    }
}
