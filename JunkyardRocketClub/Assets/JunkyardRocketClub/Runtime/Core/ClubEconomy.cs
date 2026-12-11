using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class ClubPurchase {public string id;public int paid;public bool refunded;}
    [Serializable] public sealed class ClubContract
    {
        public string id,kind;public int progress,measurementCoins;
        public SavedDesign baseline;public int physicsVersion;
    }
    [Serializable] public sealed class ClubContractRule
    {
        // Budgets include measurements paid during the qualifying flights.
        public string id,title,conditions,requiredPart;public int coins,repeatCoins,flights=2;
        // Existing commissions retain their original IDs and saved progress.
        // Journey offer thresholds and flight constraints live in the rules.
        public float height,unlockHeight,maxMass=1000,maxTilt=180,maxLandingSpeed=10000;
        public int maxCost=100000,maxBottles=100;
        public bool requiresRecovery,intactReturn;
        public float TargetHeight=>height>0?height:(id=="soft-landing"||id=="heavy-recovery"||id=="quick-return"?10:5);
        public string HeightCondition=>"高度 ≥"+TargetHeight.ToString("0.#")+" m";
        public bool RequiresIntactReturn=>intactReturn||requiresRecovery||id is "recovery" or "soft-landing" or "heavy-recovery" or "quick-return";
        public string RequiredConditions=>"必需 · "+(RequiresIntactReturn?"耐用品无损坏、无丢失 · 不分离 · ":"")+
            "无结构失效 · "+HeightCondition+" · 完整试飞并着陆 "+flights+" 次 · "+conditions;
        public bool MeetsJourney(FlightReport report)=>report!=null&&height>0&&report.peak>=height&&report.launchMass<=maxMass&&
            report.buildCost<=maxCost&&report.maximumAscentTilt<=maxTilt&&report.BottleCount<=maxBottles&&
            (!requiresRecovery||report.SafeRecovery(maxLandingSpeed))&&
            (!intactReturn||report.SeparatedCount==0&&!report.WaterLanding&&report.MaterialLostCount==0&&report.events.Any(e=>e.kind=="GROUND_CONTACT"));
    }
    [Serializable] public sealed class ClubStoreItem
    {
        public string id,title,kind,target,description,requiredResearch;
        public string[] includes=Array.Empty<string>();public int requiredContractKinds;
        public int price,avatarKind;public float r=1,g=1,b=1;
    }
    [Serializable] public sealed class ClubBasicTool {public string research,part;}
    [Serializable] public sealed class ClubEconomyRules
    {
        public int version=3,flightCoins=1,roundCoins=8,winnerBonus=4,maximumCoins=100000,operatingCoins=1,supportCoins=4;
        public ClubContractRule[] contracts=Array.Empty<ClubContractRule>();
        public ClubStoreItem[] shop=Array.Empty<ClubStoreItem>();
        public ClubBasicTool[] tools=Array.Empty<ClubBasicTool>();
        public ClubSupplyRules supplies=new ClubSupplyRules();
        static ClubEconomyRules active;
        public static ClubEconomyRules Active
        {
            get
            {
                if(active!=null)return active;
                var source=Resources.Load<TextAsset>("ClubEconomyRules");
                if(!source)throw new InvalidOperationException("ClubEconomyRules.json is missing");
                var rules=JsonUtility.FromJson<ClubEconomyRules>(source.text);
                if(rules.version!=3||rules.flightCoins<1||rules.flightCoins!=rules.operatingCoins||rules.supportCoins<1||rules.supplies==null||rules.supplies.gasReferenceLitres<=0||rules.supplies.compressionReference<=0||rules.supplies.includedGasSpace<=0||rules.supplies.includedAirPressure<48||rules.supplies.nitrogenCoins<0||rules.supplies.heliumCoins<0||rules.contracts.Length<4||rules.contracts.Any(c=>c.repeatCoins<=c.flights*rules.flightCoins||c.repeatCoins>c.coins||c.flights<1||!float.IsFinite(c.height)||!float.IsFinite(c.unlockHeight)||c.height<0||c.unlockHeight<0||c.height>0&&(c.unlockHeight>=c.height||c.maxMass<=0||c.maxCost<1||c.maxBottles<1))||
                    rules.shop.Any(i=>i.price<0)||rules.shop.Select(i=>i.id).Distinct().Count()!=rules.shop.Length||
                    rules.contracts.Select(i=>i.id).Distinct().Count()!=rules.contracts.Length||
                    rules.shop.Any(i=>i.kind=="preset"&&(i.includes==null||i.includes.Length==0||i.includes.Distinct().Count()!=i.includes.Length||i.includes.Any(id=>rules.Item(id)?.kind!="avatar"))))
                    throw new InvalidOperationException("Invalid club economy rules");
                return active=rules;
            }
        }
        public ClubContractRule Contract(string id)=>Array.Find(contracts,c=>c.id==id);
        public ClubStoreItem Item(string id)=>Array.Find(shop,c=>c.id==id);
    }
    public sealed partial class ClubProgress
    {
        public bool TemporaryEconomy {get;private set;}
        public void IsolateEconomy(){TemporaryEconomy=true;}
        public bool HasPermanentWallet=>HeightEconomy&&!TemporaryEconomy;
        public static bool ValidEconomyFlight(FlightReport report)=>report!=null&&report.missionId=="height-club"&&report.completed&&report.landed&&report.HasFlight&&
            report.design?.saved==true&&report.physicsVersion==FlightReport.CurrentPhysicsVersion&&float.IsFinite(report.peak)&&report.peak>=.5f&&
            float.IsFinite(report.duration)&&report.duration>=.5f;
        void InitializeEconomy(bool legacy)
        {
            data.storeOwned??=new List<string>();data.purchases??=new List<ClubPurchase>();data.contracts??=new List<ClubContract>();data.recentContracts??=new List<string>();
            data.completedContractKinds??=new List<string>();data.completedContractKinds=data.completedContractKinds.Where(id=>ClubEconomyRules.Active.Contract(id)!=null).Distinct().ToList();
            data.contracts.RemoveAll(c=>c==null||ClubEconomyRules.Active.Contract(c.kind)==null);
            foreach(var state in data.contracts)state.measurementCoins=PaidContractMeasurements(state);
            data.purchases.RemoveAll(p=>p==null||string.IsNullOrEmpty(p.id)||p.paid<0);
            if(data.economyVersion<2)
            {
                // Existing freely available character choices remain owned; newly added
                // palettes/themes still have a normal, explicit acquisition path.
                if(legacy)foreach(var item in ClubEconomyRules.Active.shop.Where(i=>i.kind=="preset"||i.kind=="avatar"&&!i.id.StartsWith("palette:")))
                    if(!data.storeOwned.Contains(item.id))data.storeOwned.Add(item.id);
                data.economyVersion=2;
                if(!legacy&&string.IsNullOrEmpty(data.heightFocusGoal))data.heightFocusGoal="contract";
            }
            InitializeInventory(legacy);
            EnsureContracts();
            if(!OwnsTheme(data.sceneTheme))data.sceneTheme="daylight";
        }
        void AddCoins(int amount)=>data.coins=(int)Math.Min(ClubEconomyRules.Active.maximumCoins,(long)data.coins+Math.Max(0,amount));
        int GrantEconomyTool(string id)
        {
            return GrantResearchStock(id);
        }
        public bool OwnsStoreItem(string id)
        {
            var item=ClubEconomyRules.Active.Item(id);
            return data.storeOwned.Contains(id)||item?.kind=="preset"&&item.includes.Length>0&&item.includes.All(data.storeOwned.Contains);
        }
        public int StorePrice(ClubStoreItem item)=>item.kind=="preset"?item.includes.Where(id=>!OwnsStoreItem(id)).Sum(id=>ClubEconomyRules.Active.Item(id).price):item.price;
        public bool StoreAvailable(ClubStoreItem item)=>item!=null&&(string.IsNullOrEmpty(item.requiredResearch)||data.heightResearch.Contains(item.requiredResearch))&&data.completedContractKinds.Count>=item.requiredContractKinds&&
            (item.kind!="preset"||item.includes.All(id=>StoreAvailable(ClubEconomyRules.Active.Item(id))));
        public string StoreRequirement(ClubStoreItem item)
        {
            var requirements=new List<string>();
            if(!string.IsNullOrEmpty(item.requiredResearch)&&!data.heightResearch.Contains(item.requiredResearch))
                requirements.Add("完成「"+HeightExperimentGoals.Research(Array.Find(HeightCareerRules.Active.research,r=>r.id==item.requiredResearch)).title+"」研究");
            if(data.completedContractKinds.Count<item.requiredContractKinds)requirements.Add("完成 "+item.requiredContractKinds+" 类实验委托（"+data.completedContractKinds.Count+" / "+item.requiredContractKinds+"）");
            return string.Join(" · ",requirements);
        }
        public bool BuyStoreItem(string id)
        {
            var item=ClubEconomyRules.Active.Item(id);
            if(!HasPermanentWallet||!StoreAvailable(item))return false;
            if(OwnsStoreItem(id))return true;
            int cost=StorePrice(item);if(data.coins<cost)return false;
            return MaterialTransaction(()=>
            {
                if(item.kind=="preset")foreach(var part in item.includes.Where(p=>!OwnsStoreItem(p)))
                {var component=ClubEconomyRules.Active.Item(part);data.storeOwned.Add(part);data.purchases.Add(new ClubPurchase{id=part,paid=component.price});}
                data.coins-=cost;data.storeOwned.Add(id);if(item.kind!="preset")data.purchases.Add(new ClubPurchase{id=id,paid=cost});
            });
        }
        public bool OwnsTheme(string id)=>id=="daylight"||ClubEconomyRules.Active.shop.Any(i=>i.kind=="scene"&&i.target==id&&OwnsStoreItem(i.id));
        public bool EquipTheme(string id)
        {if(!HasPermanentWallet||!OwnsTheme(id))return false;data.sceneTheme=id;Save();return true;}
        public bool OwnsAvatarPart(XRAvatarParts.Kind kind,string id)
        {
            var product=ClubEconomyRules.Active.shop.FirstOrDefault(i=>i.kind=="avatar"&&i.avatarKind==(int)kind&&i.target==id);
            return product==null||OwnsStoreItem(product.id);
        }
        public bool CanEquipAvatar(XRAvatarRecipe recipe)=>recipe!=null&&OwnsAvatarPart(XRAvatarParts.Kind.Head,recipe.head)&&
            OwnsAvatarPart(XRAvatarParts.Kind.Hair,recipe.hair)&&OwnsAvatarPart(XRAvatarParts.Kind.Beard,recipe.beard)&&
            OwnsAvatarPart(XRAvatarParts.Kind.Outfit,recipe.outfit)&&OwnsAvatarPart(XRAvatarParts.Kind.Gloves,recipe.gloves)&&
            OwnsAvatarPart(XRAvatarParts.Kind.Accessory,recipe.accessory)&&OwnsAvatarPart(XRAvatarParts.Kind.Palette,recipe.palette);
        public ClubStoreItem[] MissingAvatarItems(XRAvatarRecipe recipe)
        {
            if(recipe==null)return Array.Empty<ClubStoreItem>();
            string[] ids={recipe.head,recipe.hair,recipe.beard,recipe.outfit,recipe.gloves,recipe.accessory,recipe.palette};
            return ClubEconomyRules.Active.shop.Where(i=>i.kind=="avatar"&&i.avatarKind>=0&&i.avatarKind<ids.Length&&ids[i.avatarKind]==i.target&&!OwnsStoreItem(i.id)).ToArray();
        }
        public bool BuyAvatarRecipe(XRAvatarRecipe recipe)
        {
            if(!HasPermanentWallet||recipe==null||!recipe.Valid())return false;
            var items=MissingAvatarItems(recipe);int cost=items.Sum(i=>i.price);
            if(items.Any(i=>!StoreAvailable(i))||data.coins<cost)return false;
            return MaterialTransaction(()=>{foreach(var item in items){data.storeOwned.Add(item.id);data.purchases.Add(new ClubPurchase{id=item.id,paid=item.price});}data.coins-=cost;});
        }
        public bool OwnsPreset(string id)
        {var item=ClubEconomyRules.Active.shop.FirstOrDefault(i=>i.kind=="preset"&&i.target==id);return item==null||OwnsStoreItem(item.id);}
        public bool SetWishlist(string id)
        {
            if(!HasPermanentWallet||!string.IsNullOrEmpty(id)&&ClubEconomyRules.Active.Item(id)==null&&!id.StartsWith("material:"))return false;
            data.wishedItem=id;Save();return true;
        }
        public ClubContract SelectedContract=>data.contracts.FirstOrDefault(c=>c.id==data.activeContract);
        public int ContractCoins(ClubContractRule rule)=>ContractBonus(rule);
        public string ContractPayDescription(ClubContractRule rule)=>data.completedContractKinds.Contains(rule.id)?"再次完成 +"+ContractCoins(rule)+" 金币":"首次完成 +"+ContractCoins(rule)+" 金币 · 以后 +"+Math.Max(0,rule.repeatCoins-rule.flights*ClubEconomyRules.Active.flightCoins);
        static bool BasicContract(string kind)=>kind=="repeat"||kind=="budget"||kind=="single";
        bool ContractEligible(ClubContractRule rule)=>data.best>=rule.unlockHeight&&(string.IsNullOrEmpty(rule.requiredPart)||data.owned.Contains(rule.requiredPart));
        public void EnsureContracts()
        {
            if(!HeightEconomy)return;
            int guard=0;
            while(data.contracts.Count<3&&guard++<3)
            {
                var eligible=ClubEconomyRules.Active.contracts.Where(ContractEligible).Where(r=>!data.contracts.Any(c=>c.kind==r.id)).ToArray();
                if(data.contracts.Count>=2&&!data.contracts.Any(c=>BasicContract(c.kind)))eligible=eligible.Where(r=>BasicContract(r.id)).ToArray();
                var choices=eligible.Where(r=>!data.recentContracts.Contains(r.id)).ToArray();if(choices.Length==0)choices=eligible;
                if(choices.Length==0)break;
                int sequence=++data.contractSequence;
                // Keep one relevant journey offer alongside the affordable bridge.
                // Never replace a selected job or an experiment already in progress.
                var journey=data.contracts.Any(c=>ClubEconomyRules.Active.Contract(c.kind)?.height>0)?null:
                    eligible.Where(r=>r.height>0).OrderBy(r=>data.completedContractKinds.Contains(r.id))
                        .ThenBy(r=>data.completedContractKinds.Contains(r.id)?-r.unlockHeight:r.unlockHeight).FirstOrDefault();
                var rule=journey??choices[(sequence-1)%choices.Length];
                data.contracts.Add(new ClubContract{id="contract-"+sequence,kind=rule.id});
            }
            // Old saves may already have three advanced jobs. Add a bridge job
            // rather than deleting a selected or partially completed contract.
            if(!data.contracts.Any(c=>BasicContract(c.kind)))data.contracts.Add(new ClubContract{id="contract-"+(++data.contractSequence),kind="repeat"});
            if(SelectedContract==null)data.activeContract=data.contracts.FirstOrDefault()?.id;
        }
        public bool SelectContract(string id)
        {if(!HasPermanentWallet||!data.contracts.Any(c=>c.id==id))return false;data.activeContract=id;data.heightFocusGoal="contract";Save();return true;}
        public bool RestartContract(string id)
        {
            if(!HasPermanentWallet)return false;var state=data.contracts.FirstOrDefault(c=>c.id==id);if(state==null)return false;
            state.baseline=null;state.progress=0;state.physicsVersion=0;state.measurementCoins=0;Save();return true;
        }
        public bool RefreshContracts()
        {
            if(!HasPermanentWallet||SupportActive||data.pendingMaterials!=null||!data.contracts.Any(c=>c.progress==0))return false;
            return MaterialTransaction(()=>
            {
                foreach(var state in data.contracts.Where(c=>c.progress==0).ToArray())
                {data.contracts.Remove(state);data.recentContracts.Add(state.kind);while(data.recentContracts.Count>2)data.recentContracts.RemoveAt(0);}
                EnsureContracts();
            });
        }
        bool AdvanceContract(ClubContract state,ClubContractRule rule,FlightReport report,RocketPartDefinition[] catalog)
        {
            if(!ValidEconomyFlight(report)||report.DetachedCount>0||!string.IsNullOrEmpty(report.failure))return false;
            bool qualifies=rule.id switch
            {
                "repeat" or "water"=>report.peak>=5,
                "budget"=>report.buildCost<=45&&report.peak>=5,
                "stable"=>report.peak>=5&&report.maximumAscentTilt<=25,
                "single"=>report.peak>=5&&report.BottleCount==1,
                "gas"=>report.peak>=5&&report.waterPoweredDuration>.01f&&report.gasPoweredDuration>.01f,
                "double"=>report.peak>=5&&report.BottleCount>=2&&report.BottleCount<int.MaxValue&&report.SeparatedCount==0,
                "delay"=>report.peak>=5&&Mathf.Max(report.IgnitionThrough("J05"),report.IgnitionThrough("J08"))>=.7f,
                "recovery"=>report.SafeRecovery(6),
                "soft-landing"=>report.peak>=10&&report.SafeRecovery(4),
                "heavy-recovery"=>report.buildCost>=75&&report.RecoveredDryMass>=.16f&&report.peak>=10&&report.SafeRecovery(6),
                "quick-return"=>report.peak>=10&&report.duration<=7&&report.SeparatedCount==0&&!report.WaterLanding&&report.MaterialLostCount==0&&report.events.Any(e=>e.kind=="GROUND_CONTACT"),
                _=>rule.MeetsJourney(report)
            };
            if(!qualifies)return false;
            if(rule.id=="repeat"||rule.id=="water")
            {
                if(state.progress<1||state.baseline?.saved!=true){state.baseline=report.design.Copy();state.physicsVersion=report.physicsVersion;state.progress=1;RecordContractMeasurement(state,report,true);return false;}
                if(state.physicsVersion!=report.physicsVersion){state.baseline=report.design.Copy();state.physicsVersion=report.physicsVersion;state.progress=1;RecordContractMeasurement(state,report,true);return false;}
                var baseline=state.baseline;
                // Match the settings users can actually see and reproduce on the controls.
                // Also normalize older saves that stored continuous slider samples.
                var adjusted=report.design.Copy();
                bool pressureSame=Mathf.RoundToInt(adjusted.preparedPressure)==Mathf.RoundToInt(baseline.preparedPressure);
                int waterChange=Mathf.Abs(Mathf.RoundToInt(adjusted.fill*100)-Mathf.RoundToInt(baseline.fill*100));
                adjusted.fill=baseline.fill;adjusted.preparedPressure=baseline.preparedPressure;
                bool same=pressureSame&&(rule.id=="water"?waterChange>=5:waterChange==0)&&HeightBlueprintLibrary.Same(baseline,adjusted);
                if(!same)return false;
                state.progress=rule.flights;RecordContractMeasurement(state,report,false);return true;
            }
            state.progress++;RecordContractMeasurement(state,report,false);return state.progress>=rule.flights;
        }
        // One receipt, one save: best height, research, refunds, and the selected
        // contract commit together. The UI can only read the report's own receipt.
        public int SettleEconomy(FlightReport report,RocketPartDefinition[] catalog)
        {
            if(!HeightEconomy||report==null||string.IsNullOrEmpty(report.flightId)||data.settled.Contains(report.flightId))return 0;
            string before=JsonUtility.ToJson(data);
            if(!ReturnFlightMaterials(report))return 0;
            var reward=new HeightReward{previousBest=data.best};report.economyReward=reward;LastHeightReward=reward;
            report.researchCompleted??=new List<string>();report.designRewards??=new List<string>();
            if(report.supportFlight)
            {
                if(HasPermanentWallet&&ValidEconomyFlight(report)&&report.peak>=5&&report.DetachedCount==0&&string.IsNullOrEmpty(report.failure)&&HeightWorkshop.SupportDesignMatches(report.design))
                {reward.grant=ClubEconomyRules.Active.supportCoins;AddCoins(reward.Total);}
            }
            else if(ValidEconomyFlight(report))
            {
                RecordWeather(report);
                if(report.launchSpec.weather==null||report.launchSpec.weather.kind==RocketWeatherKind.Clear)data.best=Mathf.Max(data.best,report.peak);
                foreach(var m in HeightCareerRules.Active.milestones)if(data.best>=m.height&&!data.heightMilestones.Contains(m.height))data.heightMilestones.Add(m.height);
                data.goals=HeightCareerRules.Active.milestones.Count(m=>data.best>=m.height);
                if(HasPermanentWallet)
                {
                    reward.grant=MeasurementPay(report);
                    foreach(var research in HeightCareerRules.Active.research.Where(r=>r.Meets(report)&&!data.heightResearch.Contains(r.id)))
                    {
                        data.heightResearch.Add(research.id);report.researchCompleted.Add(research.id);
                        var tools=ClubEconomyRules.Active.tools.Where(t=>t.research==research.id).Select(t=>t.part)
                            .Concat(string.IsNullOrEmpty(research.rewardPart)?Array.Empty<string>():new[]{research.rewardPart}).Distinct();
                        foreach(var id in tools){bool granted=data.materialGrants.Contains(id);reward.refund+=GrantEconomyTool(id);if(!granted)report.designRewards.Add(id);}
                    }
                    var selected=string.IsNullOrEmpty(report.economyContractId)?SelectedContract:data.contracts.FirstOrDefault(c=>c.id==report.economyContractId);
                    var rule=selected==null?null:ClubEconomyRules.Active.Contract(selected.kind);
                    var previousBaseline=selected?.baseline;
                    int previousProgress=selected?.progress??0;
                    bool completed=rule!=null&&AdvanceContract(selected,rule,report,catalog);
                    if(rule!=null)
                    {
                        reward.contractId=selected.id;reward.contractTitle=rule.title;reward.contractProgress=selected.progress;reward.contractRequired=rule.flights;
                        reward.contractMissed=!completed&&selected.progress==previousProgress&&ReferenceEquals(selected.baseline,previousBaseline);
                    }
                    if(completed)
                    {
                        reward.contract=ContractBonus(rule,selected);reward.contractTitle=rule.title;
                        if(!data.completedContractKinds.Contains(rule.id))data.completedContractKinds.Add(rule.id);
                        data.contracts.Remove(selected);data.recentContracts.Add(rule.id);while(data.recentContracts.Count>2)data.recentContracts.RemoveAt(0);
                    }
                    EnsureContracts();RecordClubWork(report);AddCoins(reward.Total);
                }
            }
            data.settled.Add(report.flightId);report.earnedCoins=reward.Total;
            if(Save())return reward.Total;
            RestoreSnapshot(before);report.earnedCoins=0;report.economyReward=new HeightReward();LastHeightReward=report.economyReward;return 0;
        }
        public int RewardFriendRound(Multiplayer.HeightMatchSnapshot state,string memberId)
        {
            if(!HasPermanentWallet||state==null||string.IsNullOrEmpty(state.roomId)||state.round<1||
                state.phase!=Multiplayer.HeightMatchPhase.Results&&state.phase!=Multiplayer.HeightMatchPhase.Complete)return 0;
            var member=state.members.FirstOrDefault(p=>p.id==memberId);
            if(member==null||!member.submitted||member.goldUsed<=0||member.roundScore<50)return 0;
            string receipt="friend-round:"+state.roomId+":"+state.matchIndex+":"+state.round;
            if(data.settled.Contains(receipt))return 0;
            int place=Multiplayer.HeightMatchModes.Place(state,member,false);
            int earned=ClubEconomyRules.Active.roundCoins+(place==1?ClubEconomyRules.Active.winnerBonus:0);
            return MaterialTransaction(()=>{data.settled.Add(receipt);AddCoins(earned);})?earned:0;
        }
    }
}
