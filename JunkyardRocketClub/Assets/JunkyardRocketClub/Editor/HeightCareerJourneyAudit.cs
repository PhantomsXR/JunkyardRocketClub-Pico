#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class MaterialEconomyValidation
    {
        [Serializable] sealed class JourneyStep
        {public float target,peak;public string recipe,commission;public int before,after,income,expenses,warmupFlights;}
        [Serializable] sealed class JourneyRun
        {public string route;public int flights,warmupFlights,failedFlights,coins,income,expenses;public List<JourneyStep> steps=new();}
        [Serializable] sealed class JourneyEvidence
        {
            public bool passed;public string error;
            public string method="Current production PhysX reports replayed through production offers, inventory and settlement. Journey wallets begin with 35 coins and starter stock, without injected funds. Ledger replays are not new physics flights or player telemetry.";
            public List<string> checks=new();public List<JourneyRun> journeys=new();public List<JourneyRun> recurring=new();
        }
        static void RunCareerLedger()
        {
            GameObject host=null;SessionState.SetBool("JRC.CareerAudit",true);
            try
            {
                host=new GameObject("Career ledger fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                string input=SessionState.GetBool("JRC.TrialIncome",false)?Path.GetFullPath("../Design/CareerAudit20261110/probe-expanded.json"):Path.Combine(Folder,"probe-expanded.json");
                var measured=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(input)).flights;
                ValidateCareerJourney(measured,catalog,(yes,message)=>{if(!yes)throw new Exception(message);Debug.Log(message);});
            }
            finally{if(host)UnityEngine.Object.DestroyImmediate(host);SessionState.SetBool("JRC.CareerAudit",false);}
        }
        static void RunCareerRegression()
        {
            SessionState.SetBool("JRC.CareerAudit",true);
            try{Rules();SuppliesRules();AuditBalance(true);}
            finally{SessionState.SetBool("JRC.CareerAudit",false);}
        }
        // Shares the production assembly, local PhysX scene and checkout harness.
        // Test wallets are isolated; no player save or authored scene is modified.
        static async Task RunCareerAudit(WorkshopSession s,ClubProgress fixture,RocketPartDefinition[] catalog,
            Func<SavedDesign,Task<FlightReport>> fly,Action<bool,string> check)
        {
            SavedDesign Recipe(string bottle,string fin,float pressure,string recovery="U07",string tape="",float fill=.3f,string nozzle="P01",string nose="N02")
            {
                var d=HeightWorkshop.SupportDesign(catalog);d.name=$"Career / {bottle} / {fin} / {pressure} / {recovery} / {tape}";
                d.preparedPressure=pressure;d.fill=fill;d.tape=tape;
                d.pieces.First(p=>p.id=="B02").id=bottle;d.pieces.First(p=>p.id=="P01").id=nozzle;d.pieces.First(p=>p.id=="N01").id=nose;
                foreach(var p in d.pieces.Where(p=>p.id=="F01"))
                {p.id=fin;p.position=new Vector3(p.position.x,-catalog.First(b=>b.id==bottle).height*.25f,p.position.z);}
                if(!string.IsNullOrEmpty(recovery))d.nodes.Add(new BuildNode{instanceId="career-recovery",definitionId=recovery,parentId="root",socket="body"});
                return d;
            }
            var reports=new List<FlightReport>();
            async Task Test(SavedDesign d){reports.Add(await fly(d));}
            if(!SessionState.GetBool("JRC.CareerAudit.Refine",false))
            {
            await Test(Recipe("B02","F01",48,"U06",nose:"N01"));
            await Test(Recipe("B10","F03",48,"U06",nose:"N01"));
            foreach(string b in new[]{"B03","B04","B05","B06","B07","B09"})
            {
                var bottle=catalog.First(p=>p.id==b);
                float p=Mathf.Floor(bottle.strength/8)*8;
                await Test(Recipe(b,b=="B05"||b=="B06"||b=="B09"?"F04":"F05",p));
                await Test(Recipe(b,b=="B05"||b=="B06"||b=="B09"?"F04":"F05",p,"U06"));
            }
            await Test(Recipe("B04","F05",128,"U07","R02"));
            await Test(Recipe("B05","F04",152,"U07","R02"));
            await Test(Recipe("B06","F04",176,"U07","R02"));
            await Test(Recipe("B03","F05",104,"U06","R04"));
            await Test(Recipe("B07","F05",96,"U06","R04"));
            await Test(Recipe("B03","F05",80));
            await Test(Recipe("B04","F05",120,"U07","R01"));
            await Test(Recipe("B05","F04",120));
            await Test(Recipe("B06","F04",112));
            await Test(Recipe("B07","F05",88,"U07","R03"));
            var connected=Recipe("B04","F04",72,nozzle:"P03");
            connected.name="Career / serial recovery";connected.pieces.RemoveAll(p=>p.id=="N02");
            connected.nodes.Add(new BuildNode{instanceId="career-joint",definitionId="J07",parentId="root",socket="top"});
            connected.nodes.Add(new BuildNode{instanceId="career-upper",definitionId="B06",parentId="career-joint",socket="upper"});
            await Test(connected);
            }
            await Test(Recipe("B05","F05",120));
            await Test(Recipe("B05","F04",128,nozzle:"P02"));
            await Test(Recipe("B05","F04",120,fill:.4f));
            await Test(Recipe("B09","F05",128));
            await Test(Recipe("B04","F04",136,"U07","R02"));
            var aft=Recipe("B05","F04",120);aft.name+=" / aft fins";
            foreach(var part in aft.pieces.Where(p=>p.id=="F04"))part.position=new Vector3(part.position.x,-catalog.First(b=>b.id=="B05").height*.38f,part.position.z);
            await Test(aft);
            SessionState.SetBool("JRC.CareerAudit.Refine",false);
            if(SessionState.GetBool("JRC.CareerAudit.Probe",false))return;
            ValidateCareerJourney(reports,catalog,check);
        }

        static void ValidateCareerJourney(List<FlightReport> measured,RocketPartDefinition[] catalog,Action<bool,string> check)
        {
            var evidence=new JourneyEvidence();string temp=Path.Combine(Path.GetTempPath(),"jrc-career-"+Guid.NewGuid().ToString("N"));
            void C(bool yes,string message){if(!yes)throw new Exception(message);evidence.checks.Add(message);}
            var advance=typeof(ClubProgress).GetMethod("AdvanceContract",BindingFlags.NonPublic|BindingFlags.Instance);
            ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
            bool Qualifies(ClubContractRule rule,FlightReport f)=>(bool)advance.Invoke(Wallet("predicate-"+Guid.NewGuid().ToString("N")),new object[]{new ClubContract{kind=rule.id,progress=rule.flights-1},rule,f,catalog});
            FlightReport Copy(FlightReport f)=>JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(f));
            bool Intact(FlightReport f)=>ClubProgress.ValidEconomyFlight(f)&&string.IsNullOrEmpty(f.failure)&&f.DetachedCount==0&&f.MaterialLostCount==0&&!f.WaterLanding;
            FlightReport Find(string bottle,float pressure,string tape="",string recovery="U07")=>measured.First(f=>Intact(f)&&f.design.pieces.Any(p=>p.id==bottle)&&
                Mathf.Abs(f.design.preparedPressure-pressure)<.01f&&(f.design.tape??"")==tape&&f.design.nodes.Any(n=>n.definitionId==recovery));
            FlightReport Replay(ClubProgress w,FlightReport source,bool loss=false)
            {
                var f=Copy(source);f.flightId=Guid.NewGuid().ToString("N");f.inventoryCharged=false;f.supportFlight=false;f.economyContractId=w.SelectedContract?.id;
                f.economyReward=null;f.earnedCoins=0;f.researchCompleted.Clear();f.designRewards.Clear();
                var returns=f.materials.Copy();var quote=w.QuoteMaterials(f.materials);
                f.approvedMaterialCost=quote.materials;f.approvedPropellantCost=quote.propellant;f.approvedPropellantKey=quote.propellantKey;f.approvedConsumableValue=quote.consumableValue;
                C(w.BeginMaterialFlight(f,out var error),"Journey paid checkout / "+source.design.name+" / "+error);
                for(int i=0;i<f.materials.items.Count;i++){f.materials.items[i].state=loss?MaterialReturn.Lost:returns.items[i].state;f.materials.items[i].reason=returns.items[i].reason;}
                if(loss)f.failure="Controlled journey total loss";
                w.SettleEconomy(f,catalog);int coins=w.data.coins;int stock=w.data.stock.Sum(i=>i.count);
                C(w.SettleEconomy(f,catalog)==0&&w.data.coins==coins&&w.data.stock.Sum(i=>i.count)==stock,"Duplicate journey receipt changes neither cash nor stock");
                C(w.data.coins>=0&&w.data.pendingMaterials==null,"Journey checkout and returns finish without debt or stranded inventory");return f;
            }
            void Choose(ClubProgress w,string kind)
            {
                for(int i=0;i<20&&!w.data.contracts.Any(c=>c.kind==kind);i++)C(w.RefreshContracts(),"Refresh unstarted real board without spending coins");
                var state=w.data.contracts.FirstOrDefault(c=>c.kind==kind);
                C(state!=null&&w.SelectContract(state.id),"Real board offers and selects "+kind);
                C(HeightExperimentGoals.Current(w).height==ClubEconomyRules.Active.Contract(kind).TargetHeight,"Displayed target equals actual commission height / "+kind);
            }
            try
            {
                Directory.CreateDirectory(temp);
                C(measured.All(f=>f.physicsVersion==FlightReport.CurrentPhysicsVersion),"All measured routes use current production physics");
                foreach(float h in new[]{10f,25,50,65,80,100})
                    C(measured.Where(f=>Intact(f)&&f.peak>=h).Select(f=>f.design.pieces.First(p=>ClubMaterialCatalog.Get(p.id)?.kind==PartKind.Bottle).id).Distinct().Count()>=2,
                        "At least two bottle choices physically reach "+h+" m with intact materials");
                C(measured.Any(f=>f.design.name=="Career / serial recovery"&&Intact(f)&&f.peak>=50),"Serial multi-bottle recovery is a viable alternative at fifty metres");
                var stages=HeightCareerRules.Active.stages;
                C(stages.Select(s=>s.height).SequenceEqual(new[]{0f,10,25,50,65,80,100})&&stages.Select(s=>s.id).Distinct().Count()==stages.Length,"Career stages cover each transition to one hundred metres");
                var basic=Find("B02",48,recovery:"U06");
                foreach(var rule in ClubEconomyRules.Active.contracts.Where(r=>r.height>0))
                {
                    var source=measured.Where(f=>Qualifies(rule,f)).OrderBy(f=>f.materials.propellant).FirstOrDefault();
                    C(source!=null,"Current real flight can complete "+rule.id);
                    var w=Wallet("unlock-"+rule.id);w.data.contracts.Clear();w.data.best=rule.unlockHeight-.01f;w.EnsureContracts();
                    C(!w.data.contracts.Any(c=>c.kind==rule.id),"Journey offer stays locked below prior milestone / "+rule.id);
                    w.data.best=rule.unlockHeight;foreach(var r in ClubEconomyRules.Active.contracts.Where(r=>r.height>0&&r.height<rule.height))w.data.completedContractKinds.Add(r.id);
                    w.data.contracts.Clear();w.EnsureContracts();
                    C(w.data.contracts.Any(c=>c.kind==rule.id)&&w.data.contracts.Any(c=>c.kind=="repeat"||c.kind=="single"||c.kind=="budget"),"Exact unlock threshold offers the next challenge and an affordable fallback / "+rule.id);
                    var f=Copy(source);f.peak=rule.height-.01f;C(!Qualifies(rule,f),"Sub-target ascent cannot earn the higher tier / "+rule.id);
                    f.peak=rule.height;C(Qualifies(rule,f),"Exact target ascent qualifies / "+rule.id);
                    f=Copy(source);f.materials.items[0].state=MaterialReturn.Damaged;
                    C(Qualifies(rule,f)==!rule.intactReturn,"Landing damage follows the commission's declared return requirement / "+rule.id);
                    f=Copy(source);f.failure="BOTTLE BURST";C(!Qualifies(rule,f),"Flight failure cannot complete journey work / "+rule.id);
                    f=Copy(source);f.completed=false;C(!Qualifies(rule,f),"Unfinished flight cannot complete journey work / "+rule.id);
                    if(rule.maxMass<1000){f=Copy(source);f.launchMass=rule.maxMass+.001f;C(!Qualifies(rule,f),"Overweight flight fails lightweight work");}
                    if(rule.maxBottles<100){f=Copy(source);f.launchSpec.units=new[]{new PropulsionUnitSpec{id="root"},new PropulsionUnitSpec{id="second"}};C(!Qualifies(rule,f),"Multi-bottle craft cannot claim single-bottle work");}
                    if(rule.maxTilt<180){f=Copy(source);f.maximumAscentTilt=rule.maxTilt+.1f;C(!Qualifies(rule,f),"Excess tilt fails stable work");}
                    if(rule.requiresRecovery){f=Copy(source);f.landingSpeed=rule.maxLandingSpeed+.01f;C(!Qualifies(rule,f),"Excess contact speed fails recovery work / "+rule.id);}
                }
                var routes=new[]{new[]{basic,basic,Find("B03",80),Find("B04",136,"R02"),Find("B04",136,"R02"),Find("B05",120)},
                    new[]{Find("B10",48,recovery:"U06"),basic,Find("B07",88,"R03"),Find("B09",144),Find("B09",144),Find("B06",112)}};
                string[] kinds={"repeat","career-25","career-50","career-65","career-80","career-100"};
                float[] targets={10,25,50,65,80,100};
                for(int path=0;path<3;path++)
                {
                    var route=routes[path==0?0:1];
                    var w=Wallet("route-"+path);var run=new JourneyRun{route=path==0?"Compact and standard volume":path==1?"Light bottle and thick-wall / larger volume":"Two total losses during progression"};evidence.journeys.Add(run);
                    C(w.data.coins==35&&w.StockCount("B02")==1,"Journey starts with the real starter funds and finite stock");
                    for(int i=0;i<kinds.Length;i++)
                    {
                        var source=route[i];int warmups=0;
                        if(path==2&&(i==2||i==5))
                        {
                            Choose(w,kinds[i]);int before=w.data.coins;var failed=Replay(w,source,true);
                            run.flights++;run.failedFlights++;run.expenses+=before-w.data.coins;
                            C(failed.earnedCoins==0&&w.SelectedContract.progress==0,"A total personal loss consumes cash and materials without advancing the paid journey goal");
                        }
                        int Reserve()=>w.QuoteMaterials(source.materials).Total+ClubEconomyRules.Active.operatingCoins+source.materials.propellant+
                            source.materials.items.Where(m=>m.state==MaterialReturn.Consumed).Sum(m=>ClubMaterialCatalog.UnitPrice(m.definitionId));
                        while(w.data.coins<Reserve()+2&&warmups<20)
                        {
                            var state=w.data.contracts.First(c=>c.kind=="repeat"||c.kind=="single"||c.kind=="budget");w.SelectContract(state.id);
                            int before=w.data.coins;var a=Replay(w,basic);var b=Replay(w,basic);warmups+=2;
                            run.income+=a.earnedCoins+b.earnedCoins;run.expenses+=before+a.earnedCoins+b.earnedCoins-w.data.coins;
                        }
                        run.warmupFlights+=warmups;run.flights+=warmups;Choose(w,kinds[i]);
                        var step=new JourneyStep{target=targets[i],recipe=source.design.name,commission=kinds[i],before=w.data.coins,warmupFlights=warmups};run.steps.Add(step);
                        var first=Replay(w,source);run.flights++;C(first.economyReward.contract==0&&w.SelectedContract.progress==1,"First eligible flight records progress without premature payout");
                        w.Save();w=new ClubProgress(w.SavePath,true);
                        C(w.SelectedContract?.kind==kinds[i]&&w.SelectedContract.progress==1,"Partial commission and selected goal survive reload / "+kinds[i]);
                        var second=Replay(w,source);run.flights++;step.income=first.earnedCoins+second.earnedCoins;step.after=w.data.coins;step.expenses=step.before+step.income-step.after;step.peak=second.peak;
                        C(second.peak>=targets[i]&&first.earnedCoins+second.earnedCoins==ClubEconomyRules.Active.Contract(kinds[i]).coins,"Two measured flights pay exactly the first-completion tier / "+kinds[i]);
                        run.income+=step.income;run.expenses+=step.expenses;
                    }
                    run.coins=w.data.coins;C(w.data.best>=100&&w.data.coins>=2&&run.flights<=32,"Fresh continuous route reaches one hundred metres without injected cash or debt");
                    var progress=w.data.contracts.First();progress.progress=1;var prior=JsonUtility.ToJson(progress);string id=progress.id;
                    w.RefreshContracts();C(JsonUtility.ToJson(w.data.contracts.First(c=>c.id==id))==prior,"Board refresh preserves a partially completed existing job");
                    if(path==2){C(run.failedFlights==2&&run.warmupFlights>0,"Failed experiments can be funded by affordable work on the real board");continue;}
                    // Known hundred-metre designs remain worth flying after all collections are owned.
                    // Track actual ongoing supply outlay and net income rather than claiming infinite sinks.
                    var late=Wallet("recurring-"+path);late.data.coins=200;late.data.best=100;late.data.owned=catalog.Select(p=>p.id).ToList();
                    late.data.storeOwned=ClubEconomyRules.Active.shop.Select(p=>p.id).ToList();late.data.heightResearch=HeightCareerRules.Active.research.Select(r=>r.id).ToList();
                    late.data.completedContractKinds=ClubEconomyRules.Active.contracts.Select(r=>r.id).ToList();late.data.contracts.Clear();late.EnsureContracts();
                    var ongoing=new JourneyRun{route=run.route};evidence.recurring.Add(ongoing);
                    for(int j=0;j<100;j++)
                    {
                        Choose(late,"career-100");int before=late.data.coins;var a=Replay(late,routes[path][5]);var b=Replay(late,routes[path][5]);
                        ongoing.income+=a.earnedCoins+b.earnedCoins;ongoing.expenses+=before+a.earnedCoins+b.earnedCoins-late.data.coins;ongoing.flights+=2;
                        C(a.earnedCoins+b.earnedCoins==ClubEconomyRules.Active.Contract("career-100").repeatCoins,"Post-collection work pays recurring tier exactly once");
                    }
                    ongoing.coins=late.data.coins;C(ongoing.expenses>=ongoing.flights*5&&ongoing.coins>200&&ongoing.coins<3000,"Hundred-metre repeat play has substantial ongoing supply costs and bounded two-hundred-flight accumulation");
                }
                var broke=Wallet("zero-cash");broke.data.coins=0;broke.data.stock.Clear();
                var support=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.GetFullPath("../Design/SuppliesV1/flight-validation.json"))).flights.First(f=>HeightWorkshop.SupportDesignMatches(f.design));
                C(broke.BeginSupport(HeightWorkshop.SupportDesign(catalog)),"An empty wallet and inventory can start fixed sponsored work");
                for(int j=0;j<3;j++)Replay(broke,support,true);
                C(broke.data.coins==0&&broke.data.stock.Sum(x=>x.count)==0,"Three failed support flights create no income, debt or personal stock");
                int count=0;while(broke.data.coins<broke.SupportTarget&&count++<10)Replay(broke,support);
                C(count==5&&broke.data.coins==20&&broke.EndSupport()!=null,"Five successful fixed support flights restore enough cash for a recovery kit and two flights");
                Choose(broke,"repeat");Replay(broke,basic);Replay(broke,basic);
                C(broke.data.coins==26&&broke.StockCount("U06")>0,"Zero-stock recovery finishes a real ordinary commission with a reusable craft and 26 coins");
                evidence.passed=true;
            }
            catch(Exception e){evidence.error=e.ToString();throw;}
            finally
            {
                File.WriteAllText(Path.Combine(Folder,"journey-validation.json"),JsonUtility.ToJson(evidence,true));
                if(Directory.Exists(temp))Directory.Delete(temp,true);
            }
            check(evidence.passed,"Continuous career, build alternatives, insolvency recovery and late recurring cashflows pass");
        }
    }
}
#endif
