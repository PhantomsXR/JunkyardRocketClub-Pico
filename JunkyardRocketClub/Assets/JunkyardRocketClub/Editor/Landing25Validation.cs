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
        [Serializable] sealed class Landing25Case
        {public string name,rootState,failure;public float peak,mass,contactSpeed;public int lostValue,consumed;}
        [Serializable] sealed class Landing25Evidence
        {
            public bool passed;public string error;
            public string method="Current production assembly, PhysX contacts, material return and commission wallet. Personal saves are never modified; ledger checks reuse measured flights.";
            public int startCoins,endCoins,cycleIncome,cycleExpenses,emptyPartsEndCoins;
            public List<string> checks=new();public List<Landing25Case> cases=new();
        }
        static void RunLanding25Ledger()
        {
            SessionState.SetBool("JRC.Landing25",true);GameObject host=null;
            try
            {
                host=new GameObject("Lightweight landing ledger fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                var flights=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.Combine(Folder,"flight-validation.json"))).flights;
                ValidateLanding25(flights,catalog);
            }
            finally{if(host)UnityEngine.Object.DestroyImmediate(host);SessionState.SetBool("JRC.Landing25",false);}
        }
        static void RunLanding25Regression()
        {
            SessionState.SetBool("JRC.Landing25",true);SessionState.SetBool("JRC.TrialIncome",true);
            try{Rules();SuppliesRules();AuditBalance(true);RunCareerLedger();RunTrialLedger();}
            finally{SessionState.SetBool("JRC.Landing25",false);SessionState.SetBool("JRC.TrialIncome",false);}
        }
        static async Task RunLanding25Flights(ClubProgress wallet,RocketPartDefinition[] catalog,Func<SavedDesign,Task<FlightReport>> fly,Action<bool,string> check)
        {
            var reported=JsonUtility.FromJson<SavedDesign>(File.ReadAllText(Path.Combine(Folder,"reported-design.json")));
            var flights=new List<FlightReport>();
            foreach(string device in new[]{"bare","U06","U07","U08","starter-U06"})
            {
                wallet.data.contracts.Clear();wallet.data.contracts.Add(new ClubContract{id="landing25-"+device,kind="career-25"});wallet.data.activeContract="landing25-"+device;wallet.EnsureContracts();
                var design=device=="starter-U06"?HeightWorkshop.SupportDesign(catalog):reported.Copy();design.name="Landing25 "+device;
                if(device!="bare")design.nodes.Add(new BuildNode{instanceId="landing25-device",definitionId=device=="starter-U06"?"U06":device,parentId="root",socket="body"});
                for(int i=0;i<2;i++)flights.Add(await fly(design));
            }
            var burst=reported.Copy();burst.name="Landing25 excessive pressure";burst.preparedPressure=160;flights.Add(await fly(burst));
            ValidateLanding25(flights,catalog);
            check(flights.Count==11,"Eleven current production flights cover repeated bare, streamer, parachute, pad, starter and overpressure cases");
        }
        static void ValidateLanding25(List<FlightReport> flights,RocketPartDefinition[] catalog)
        {
            var evidence=new Landing25Evidence();string temp=Path.Combine(Path.GetTempPath(),"jrc-landing25-"+Guid.NewGuid().ToString("N"));
            void C(bool yes,string message){if(!yes)throw new Exception(message);evidence.checks.Add(message);}
            ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
            FlightReport Copy(FlightReport f)=>JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(f));
            var rule=ClubEconomyRules.Active.Contract("career-25");
            var old=JsonUtility.FromJson<ClubEconomyRules>(File.ReadAllText(Path.Combine(Folder,"baseline/ClubEconomyRules.json"))).Contract("career-25");
            var advance=typeof(ClubProgress).GetMethod("AdvanceContract",BindingFlags.Instance|BindingFlags.NonPublic);
            bool Qualifies(FlightReport f,ClubContractRule r=null)
            {
                var w=Wallet("predicate-"+Guid.NewGuid().ToString("N"));
                return (bool)advance.Invoke(w,new object[]{new ClubContract{kind="career-25",progress=1},r??rule,f,catalog});
            }
            FlightReport Replay(ClubProgress w,FlightReport source)
            {
                var f=Copy(source);f.flightId=Guid.NewGuid().ToString("N");f.inventoryCharged=false;f.supportFlight=false;f.economyContractId=w.SelectedContract?.id;
                f.economyReward=null;f.earnedCoins=0;f.researchCompleted.Clear();f.designRewards.Clear();
                var returns=f.materials.Copy();var q=w.QuoteMaterials(f.materials);f.approvedMaterialCost=q.materials;f.approvedPropellantCost=q.propellant;f.approvedPropellantKey=q.propellantKey;f.approvedConsumableValue=q.consumableValue;
                C(w.BeginMaterialFlight(f,out var error),"Real paid checkout / "+error);
                for(int i=0;i<f.materials.items.Count;i++){f.materials.items[i].state=returns.items[i].state;f.materials.items[i].reason=returns.items[i].reason;}
                w.SettleEconomy(f,catalog);return f;
            }
            try
            {
                Directory.CreateDirectory(temp);
                foreach(var f in flights)evidence.cases.Add(new Landing25Case{name=f.design.name,peak=f.peak,mass=f.launchMass,contactSpeed=f.landingSpeed,failure=f.failure,
                    rootState=f.materials.items.First(i=>i.id=="root").state.ToString(),lostValue=f.MaterialLossValue,consumed=f.MaterialConsumedCount});
                var bare=flights.Where(f=>f.design.name=="Landing25 bare").ToArray();
                var streamer=flights.Where(f=>f.design.name=="Landing25 U06").ToArray();
                var chute=flights.Where(f=>f.design.name=="Landing25 U07").ToArray();
                var pads=flights.Where(f=>f.design.name=="Landing25 U08").ToArray();
                C(bare.Length==2&&bare.All(f=>f.peak>=25&&f.launchMass<=.35f&&f.materials.items.First(i=>i.id=="root").state==MaterialReturn.Damaged),"Reported B01/P01 craft repeats its twenty-five-metre ascent and real bottle impact damage");
                C(bare.All(f=>!Qualifies(f,old)&&Qualifies(f)),"The old mandatory intact-return condition blocked the same ascent; the corrected lightweight goal accepts it");
                C(streamer.Length==2&&streamer.All(f=>f.materials.items.First(i=>i.id=="root").state==MaterialReturn.Recovered&&f.MaterialLostCount==0),"Streamer physically preserves the reported bottle and attachments on both flights");
                C(chute.Length==2&&chute.All(f=>f.materials.items.First(i=>i.id=="root").state==MaterialReturn.Recovered&&f.MaterialLostCount==0),"Parachute physically preserves the reported bottle and attachments on both flights");
                C(streamer.All(f=>f.landingSpeed<bare[0].landingSpeed)&&chute.All(f=>f.landingSpeed<streamer[0].landingSpeed),"Actual recovery devices lower contact speed instead of changing the damage receipt");
                C(streamer.Any(f=>Qualifies(f))||chute.Any(f=>Qualifies(f)),"A low-mass recovery-equipped alternative can also satisfy the height goal");
                C(pads.Length==2&&pads.All(f=>f.MaterialConsumedCount==1&&f.materials.items.First(i=>i.id=="root").state==MaterialReturn.Recovered),"The paid crush pad is consumed to preserve a light bottle; it is not returned for free");
                C(flights.Where(f=>f.design.name=="Landing25 starter-U06").All(f=>Qualifies(f)&&f.MaterialLostCount==0),"Existing B02 starter recovery blueprint remains a valid lightweight option");
                var source=bare[0];var probe=Copy(source);probe.peak=24.99f;C(!Qualifies(probe),"Landing damage relaxation never lowers the twenty-five-metre requirement");
                probe=Copy(source);probe.launchMass=.3501f;C(!Qualifies(probe),"Overweight ascent cannot complete the lightweight goal");
                probe.launchMass=.35f;C(Qualifies(probe),"Exactly three hundred and fifty grams satisfies the mass boundary");
                probe=Copy(source);probe.failure="BOTTLE BURST";C(!Qualifies(probe),"In-flight failure remains disqualifying");
                probe=Copy(source);probe.events.Add(new FlightEvent{kind="PART_DETACHED"});C(!Qualifies(probe),"Structural detachment remains disqualifying");
                C(flights.Last().failure=="BOTTLE BURST"&&!Qualifies(flights.Last()),"Real overpressure still bursts the bottle and cannot advance the commission");
                var w=Wallet("fresh");evidence.startCoins=w.data.coins;
                w.data.contracts.Clear();w.data.contracts.Add(new ClubContract{id="reported-goal",kind="career-25"});w.data.activeContract="reported-goal";w.EnsureContracts();
                var a=Replay(w,bare[0]);C(w.SelectedContract.progress==1&&a.economyReward.contract==0,"First measured damaged landing records one qualifying step without early bonus");
                w.Save();w=new ClubProgress(w.SavePath,true);C(w.SelectedContract.progress==1&&w.SelectedContract.measurementCoins==1,"Progress and its actual measurement credit survive reload");
                var b=Replay(w,bare[1]);evidence.endCoins=w.data.coins;evidence.cycleIncome=a.earnedCoins+b.earnedCoins;evidence.cycleExpenses=evidence.startCoins+evidence.cycleIncome-evidence.endCoins;
                C(evidence.cycleIncome==32&&b.economyReward.contract==30&&w.data.completedContractKinds.Contains("career-25"),"Two genuine lightweight ascents pay the original thirty-two-coin cycle budget");
                C(a.MaterialLossValue>0&&b.MaterialLossValue>0&&w.StockCount("B01")==0&&evidence.cycleExpenses>2,"Broken bottles remain absent from stock and replacement is actually paid before the second flight");
                int cash=w.data.coins;C(w.SettleEconomy(b,catalog)==0&&w.data.coins==cash,"Reopening the result cannot duplicate the commission or measurement reward");
                var empty=Wallet("missing-main-parts");empty.data.stock.RemoveAll(i=>i.id=="B01"||i.id=="P01");
                empty.data.contracts.Clear();empty.data.contracts.Add(new ClubContract{id="missing-parts-goal",kind="career-25"});empty.data.activeContract="missing-parts-goal";empty.EnsureContracts();
                var e1=Replay(empty,bare[0]);var e2=Replay(empty,bare[1]);evidence.emptyPartsEndCoins=empty.data.coins;
                C(empty.data.coins==53&&e1.earnedCoins+e2.earnedCoins==32&&empty.data.completedContractKinds.Contains("career-25"),
                    "Starting with thirty-five coins but no B01 or P01 funds both replacements and completes the real task without a grant or save edit");
                foreach(string id in new[]{"recovery","soft-landing","heavy-recovery","career-80","career-100"})
                {
                    var recovery=ClubEconomyRules.Active.Contract(id);var damaged=Copy(source);damaged.peak=150;
                    C(!(bool)advance.Invoke(Wallet("recovery-"+id),new object[]{new ClubContract{kind=id,progress=1},recovery,damaged,catalog}),"Dedicated recovery work still rejects damaged returns / "+id);
                }
                evidence.passed=true;
            }
            catch(Exception e){evidence.error=e.ToString();throw;}
            finally{File.WriteAllText(Path.Combine(Folder,"landing25-validation.json"),JsonUtility.ToJson(evidence,true));if(Directory.Exists(temp))Directory.Delete(temp,true);}
            Debug.Log("LANDING25 PASS / "+evidence.checks.Count);
        }
    }
}
#endif
