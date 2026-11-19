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
        [Serializable] sealed class TrialRun
        {public string name;public int flights,start,finish,income,expenses,completedContracts;}
        [Serializable] sealed class TrialBudget
        {public string id;public int firstTotal,repeatTotal,firstBonus,repeatBonus;}
        [Serializable] sealed class TrialEvidence
        {
            public bool passed;public string error;
            public string method="Production wallet replays of measured PhysX reports; no-task cases keep a real water-comparison commission unfinished. These are ledger replays, not new physical flights or player telemetry.";
            public List<string> checks=new();public List<TrialRun> runs=new();public List<TrialBudget> budgets=new();
        }
        static List<FlightReport> TrialMeasured()=>JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.GetFullPath("../Design/CareerAudit20261110/flight-validation.json"))).flights
            .Concat(JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.GetFullPath("../Design/SuppliesV1/flight-validation.json"))).flights).ToList();

        static void RunTrialLedger()
        {
            SessionState.SetBool("JRC.TrialIncome",true);GameObject host=null;
            try
            {
                host=new GameObject("Trial income ledger fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                var reports=TrialMeasured();string current=Path.Combine(Folder,"flight-validation.json");
                if(File.Exists(current))reports=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(current)).flights.Concat(reports).ToList();
                ValidateTrialIncome(reports,catalog);
            }
            finally{if(host)UnityEngine.Object.DestroyImmediate(host);SessionState.SetBool("JRC.TrialIncome",false);}
        }
        static void RunTrialRegression()
        {
            SessionState.SetBool("JRC.TrialIncome",true);
            try{Rules();SuppliesRules();AuditBalance(true);RunCareerLedger();}
            finally{SessionState.SetBool("JRC.TrialIncome",false);}
        }
        static async Task RunTrialFlights(ClubProgress wallet,RocketPartDefinition[] catalog,Func<SavedDesign,Task<FlightReport>> fly,Action<bool,string> check)
        {
            wallet.data.contracts.Clear();wallet.data.contracts.Add(new ClubContract{id="trial-water",kind="water"});wallet.data.activeContract="trial-water";
            SavedDesign Design(float pressure=48,string utility="U06")
            {
                var d=HeightWorkshop.SupportDesign(catalog);d.name="Measured trial "+pressure+" "+utility;d.preparedPressure=pressure;
                if(utility!=null)d.nodes.Add(new BuildNode{instanceId="trial-device",definitionId=utility,parentId="root",socket="body"});return d;
            }
            var measured=new List<FlightReport>();
            foreach(float pressure in new[]{12f,16f,24f,48f})measured.Add(await fly(Design(pressure)));
            measured.Add(await fly(Design()));measured.Add(await fly(Design(utility:null)));
            var gas=Design();gas.gasId="helium";measured.Add(await fly(gas));
            var wrap=Design(80);wrap.tape="R04";measured.Add(await fly(wrap));
            measured.Add(await fly(Design(48,"U08")));measured.Add(await fly(Design(160)));
            check(measured.Any(f=>f.peak>=.5f&&f.peak<5&&string.IsNullOrEmpty(f.failure)&&f.MaterialLostCount==0),"Actual low-altitude debugging produces a valid measured flight below five metres");
            foreach(var f in measured)
                check(f.economyReward.grant==(ClubProgress.ValidEconomyFlight(f)&&f.DetachedCount==0&&string.IsNullOrEmpty(f.failure)?1:0),"Actual fee compensation follows measurement quality / "+f.design.name);
            check(measured.All(f=>f.economyReward.contract==0),"Ten varied real trials do not complete the selected water-comparison commission");
            ValidateTrialIncome(measured.Concat(TrialMeasured()).ToList(),catalog);
        }

        static void ValidateTrialIncome(List<FlightReport> measured,RocketPartDefinition[] catalog)
        {
            var evidence=new TrialEvidence();string temp=Path.Combine(Path.GetTempPath(),"jrc-trial-"+Guid.NewGuid().ToString("N"));
            void C(bool yes,string message){if(!yes)throw new Exception(message);evidence.checks.Add(message);}
            ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
            FlightReport Copy(FlightReport f)=>JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(f));
            var advance=typeof(ClubProgress).GetMethod("AdvanceContract",BindingFlags.Instance|BindingFlags.NonPublic);
            bool CanStep(ClubContractRule rule,FlightReport f)
            {
                var state=new ClubContract{kind=rule.id};advance.Invoke(Wallet("predicate-"+Guid.NewGuid().ToString("N")),new object[]{state,rule,Copy(f),catalog});return state.progress>0;
            }
            void Board(ClubProgress w,string kind)
            {w.data.contracts.Clear();w.data.contracts.Add(new ClubContract{id="trial-"+Guid.NewGuid().ToString("N"),kind=kind});w.data.activeContract=w.data.contracts[0].id;w.EnsureContracts();}
            void NoTask(ClubProgress w)
            {
                for(int i=0;i<30&&!w.data.contracts.Any(c=>c.kind=="water");i++)C(w.RefreshContracts(),"Real board freely refreshes only unstarted work");
                C(w.SelectContract(w.data.contracts.First(c=>c.kind=="water").id),"Select a real liquid-comparison job that fixed-setting trials cannot complete");
                w.data.heightFocusGoal="height";
            }
            FlightReport Checkout(ClubProgress w,FlightReport source)
            {
                var f=Copy(source);f.flightId=Guid.NewGuid().ToString("N");f.inventoryCharged=false;f.supportFlight=false;f.economyContractId=w.SelectedContract?.id;
                f.economyReward=null;f.earnedCoins=0;f.researchCompleted.Clear();f.designRewards.Clear();
                var returns=f.materials.Copy();var quote=w.QuoteMaterials(f.materials);
                f.approvedMaterialCost=quote.materials;f.approvedPropellantCost=quote.propellant;f.approvedPropellantKey=quote.propellantKey;f.approvedConsumableValue=quote.consumableValue;
                C(w.BeginMaterialFlight(f,out var error),"Paid trial checkout / "+error);
                for(int i=0;i<f.materials.items.Count;i++){f.materials.items[i].state=returns.items[i].state;f.materials.items[i].reason=returns.items[i].reason;}
                return f;
            }
            FlightReport Replay(ClubProgress w,FlightReport source)
            {
                var f=Checkout(w,source);w.SettleEconomy(f,catalog);int coins=w.data.coins,stock=w.data.stock.Sum(s=>s.count);
                C(w.SettleEconomy(f,catalog)==0&&w.data.coins==coins&&w.data.stock.Sum(s=>s.count)==stock,"Repeated result cannot duplicate measurement pay or material returns");return f;
            }
            bool Good(FlightReport f)=>ClubProgress.ValidEconomyFlight(f)&&f.DetachedCount==0&&string.IsNullOrEmpty(f.failure);
            try
            {
                Directory.CreateDirectory(temp);
                var safe=measured.First(f=>Good(f)&&f.MaterialLostCount==0&&f.materials.propellant==0&&f.MaterialConsumedCount==0&&
                    f.design.pieces.Any(p=>p.id=="B02")&&f.design.nodes.Any(n=>n.definitionId=="U06")&&Mathf.Abs(f.design.preparedPressure-48)<.01f&&Mathf.Abs(f.design.fill-.3f)<.01f);
                var low=measured.FirstOrDefault(f=>Good(f)&&f.MaterialLostCount==0&&f.peak<5);
                foreach(var source in low==null?new[]{safe}:new[]{safe,low})
                {
                    var w=Wallet("free-"+source.peak);NoTask(w);var run=new TrialRun{name=source.peak<5?"Low altitude, no completed tasks":"Starter recovery, no completed tasks",start=w.data.coins};evidence.runs.Add(run);
                    for(int i=0;i<1000;i++)
                    {
                        int before=w.data.coins;var f=Replay(w,source);run.flights++;run.income+=f.earnedCoins;run.expenses+=before+f.earnedCoins-w.data.coins;
                        C(f.economyReward.grant==1&&f.economyReward.contract==0&&w.data.coins>=1,"An ordinary valid trial offsets only its fee and needs no completed task");
                        if(i%100==99){w.Save();w=new ClubProgress(w.SavePath,true);}
                    }
                    run.finish=w.data.coins;run.completedContracts=w.data.completedContractKinds.Count;
                    C(run.finish==30&&run.income==1000&&run.completedContracts==0,"One thousand trials retain thirty coins after the initial five-coin recovery purchase, with zero completed jobs");
                }
                var reserve=Wallet("one-coin");C(reserve.BuyMaterial("U06",1),"Minimum-reserve fixture actually purchases the recovery device");reserve.data.coins=1;NoTask(reserve);
                for(int i=0;i<100;i++)Replay(reserve,safe);
                C(reserve.data.coins==1&&reserve.data.completedContractKinds.Count==0,"A one-coin reserve sustains one hundred fully recovered standard-air trials without tasks");
                var advanced=measured.Where(f=>Good(f)&&(f.materials.propellant>0||f.MaterialConsumedCount>0||f.MaterialLostCount>0))
                    .GroupBy(f=>f.design.gasId+"/"+f.design.tape+"/"+(f.MaterialLostCount>0)+"/"+(f.MaterialConsumedCount>0)).Select(g=>g.First()).Take(10).ToArray();
                foreach(var source in advanced)
                {
                    var w=Wallet("cost-"+Guid.NewGuid().ToString("N"));w.data.coins=1000;NoTask(w);
                    var run=new TrialRun{name=source.design.name,start=w.data.coins};evidence.runs.Add(run);
                    // Warmup buys the reusable craft; the next two trials prove recurring costs.
                    Replay(w,source);int prior=w.data.coins;run.start=prior;
                    for(int i=0;i<2;i++)
                    {
                        int before=w.data.coins,stockBefore=w.data.stock.Sum(m=>m.count*ClubMaterialCatalog.UnitPrice(m.id));
                        var f=Replay(w,source);run.flights++;run.income+=f.earnedCoins;run.expenses+=before+f.earnedCoins-w.data.coins;
                        int cost=source.materials.propellant+source.MaterialLossValue+source.materials.items.Where(m=>m.state==MaterialReturn.Consumed).Sum(m=>ClubMaterialCatalog.UnitPrice(m.definitionId));
                        int depleted=before-w.data.coins+stockBefore-w.data.stock.Sum(m=>m.count*ClubMaterialCatalog.UnitPrice(m.id));
                        C(f.economyReward.grant==1&&f.economyReward.contract==0&&depleted==cost&&cost>0,
                            "Recurring cash plus finite-stock cost remains / "+source.design.name+" expected="+cost+" actual="+depleted);
                    }
                    run.finish=w.data.coins;C(run.finish<prior,"Unfunded specialist experiments still draw down cash");
                }
                foreach(var rule in ClubEconomyRules.Active.contracts)
                {
                    var w=Wallet("budget-"+rule.id);w.data.coins=10000;Board(w,rule.id);
                    var source=rule.id=="repeat"||rule.id=="water"?safe:measured.FirstOrDefault(f=>CanStep(rule,f));
                    C(source!=null,"A measured production trajectory covers commission budget / "+rule.id);
                    var other=rule.id=="water"?measured.First(f=>Good(f)&&f.design.gasId=="air"&&Mathf.Abs(f.design.fill-.15f)<.001f&&f.design.nodes.Any(n=>n.definitionId=="U06")):source;
                    int preview=w.ContractCoins(rule);var a=Replay(w,source);w.Save();w=new ClubProgress(w.SavePath,true);
                    C(w.SelectedContract.measurementCoins==1&&w.ContractCoins(rule)==preview,"Actual measured-progress credit and displayed bonus survive reload / "+rule.id);
                    var b=Replay(w,other);var budget=new TrialBudget{id=rule.id,firstTotal=a.earnedCoins+b.earnedCoins,firstBonus=b.economyReward.contract};evidence.budgets.Add(budget);
                    C(budget.firstTotal==rule.coins&&budget.firstBonus==rule.coins-2&&preview==budget.firstBonus,"First-cycle measurement plus bonus equals the unchanged original budget / "+rule.id);
                    Board(w,rule.id);a=Replay(w,source);b=Replay(w,other);budget.repeatTotal=a.earnedCoins+b.earnedCoins;budget.repeatBonus=b.economyReward.contract;
                    C(budget.repeatTotal==rule.repeatCoins&&budget.repeatBonus==rule.repeatCoins-2,"Repeat-cycle income does not increase for mature players / "+rule.id);
                }
                var legacy=Wallet("legacy");Board(legacy,"repeat");legacy.SelectedContract.progress=1;legacy.SelectedContract.baseline=safe.design.Copy();legacy.SelectedContract.physicsVersion=FlightReport.CurrentPhysicsVersion;
                legacy.Save();legacy=new ClubProgress(legacy.SavePath,true);
                C(legacy.SelectedContract.measurementCoins==0&&legacy.ContractCoins(ClubEconomyRules.Active.Contract("repeat"))==23,"A legacy half-finished job never deducts an unpaid past measurement");
                var legacyFinish=Replay(legacy,safe);C(legacyFinish.earnedCoins==24&&legacyFinish.economyReward.contract==23,"Legacy partial completion retains its full remaining old reward");
                var restart=Wallet("restart");Board(restart,"repeat");Replay(restart,safe);C(restart.SelectedContract.measurementCoins==1,"New baseline records one actual paid measurement");
                C(restart.RestartContract(restart.SelectedContract.id)&&restart.SelectedContract.measurementCoins==0,"Restart clears abandoned credit as well as baseline progress");
                var r1=Replay(restart,safe);var r2=Replay(restart,safe);C(r1.earnedCoins+r2.earnedCoins==24,"Restart cannot increase the completed-cycle budget");
                var switched=Wallet("switched");Board(switched,"repeat");string repeatId=switched.SelectedContract.id;
                switched.data.contracts.RemoveAll(c=>c.kind=="budget");switched.data.contracts.Add(new ClubContract{id="other-budget",kind="budget"});
                var captured=Checkout(switched,safe);switched.SelectContract("other-budget");switched.SettleEconomy(captured,catalog);
                C(switched.data.contracts.First(c=>c.id==repeatId).measurementCoins==1&&switched.SelectedContract.measurementCoins==0,
                    "Changing selection after takeoff credits the commission frozen on the flight receipt");
                switched.SelectContract(repeatId);var finish=Replay(switched,safe);
                C(captured.earnedCoins+finish.earnedCoins==24,"Switching selected jobs cannot increase or redirect the measurement budget");
                var zero=Wallet("invalid");NoTask(zero);
                foreach(string mode in new[]{"sub-measurement","unfinished","failure","detached","obsolete"})
                {
                    var f=Checkout(zero,safe);
                    if(mode=="sub-measurement")f.peak=.49f;if(mode=="unfinished")f.completed=false;if(mode=="failure")f.failure="BOTTLE BURST";
                    if(mode=="detached")f.events.Add(new FlightEvent{kind="CONNECTION_FAILED"});if(mode=="obsolete")f.physicsVersion--;
                    C(zero.SettleEconomy(f,catalog)==0&&f.economyReward.grant==0,"Invalid or structurally failed flight earns no base fee / "+mode);
                }
                var atomic=Wallet("atomic");NoTask(atomic);var pending=Checkout(atomic,safe);string snapshot=JsonUtility.ToJson(atomic.data);
                Directory.CreateDirectory(atomic.SavePath+".tmp");
                C(atomic.SettleEconomy(pending,catalog)==0&&JsonUtility.ToJson(atomic.data)==snapshot&&pending.economyReward.Total==0&&atomic.LastHeightReward.Total==0,"Failed save atomically rolls back measurement, stock, progress and visible reward");
                Directory.Delete(atomic.SavePath+".tmp");C(atomic.SettleEconomy(pending,catalog)==1,"A failed write can retry and commit exactly one measurement fee");
                atomic=new ClubProgress(atomic.SavePath,true);C(atomic.SettleEconomy(pending,catalog)==0,"Reloading cannot repay an already settled measurement");
                var competitive=Wallet("competitive");competitive.IsolateEconomy();var isolated=Checkout(competitive,safe);int bank=competitive.data.coins;
                C(competitive.SettleEconomy(isolated,catalog)==0&&competitive.data.coins==bank,"Temporary match budgets never mint personal measurement income");
                evidence.passed=true;
            }
            catch(Exception e){evidence.error=e.ToString();throw;}
            finally
            {
                Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"income-validation.json"),JsonUtility.ToJson(evidence,true));
                if(Directory.Exists(temp))Directory.Delete(temp,true);
            }
            Debug.Log("TRIAL_INCOME PASS / "+evidence.checks.Count);
        }
    }
}
#endif
