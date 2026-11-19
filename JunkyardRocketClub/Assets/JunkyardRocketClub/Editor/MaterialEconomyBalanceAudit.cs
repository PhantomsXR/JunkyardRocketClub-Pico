#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class MaterialEconomyValidation
    {
        [Serializable] sealed class BalanceRun
        {
            public string strategy;public int flights,coins,income,expenses,stalls,warmupFlights,fallbackFlights,firstAffordableCollectionFlight,oldPayoutIncome,coinsWithOldPayouts;
            public int propellantSpent,consumablesUsed,startCoins,boardRefreshes;public bool allCollectionsOwned;
            public List<string> contracts=new();
        }
        [Serializable] sealed class SolvencyRun
        {public string name;public int supportFlights,exitCoins,kitAndTwoLaunches,afterTwoFlights;public bool sustainable;}
        [Serializable] sealed class BalanceEvidence
        {
            public bool passed;public string error;
            public string method="Production wallet and commission board replay measured PhysX reports. These are ledger replays, not new physics flights or player telemetry.";
            public List<string> checks=new();public List<BalanceRun> runs=new();public List<SolvencyRun> solvency=new();
        }
        static void AuditBalance(bool final)
        {
            var evidence=new BalanceEvidence();GameObject host=null;
            string temp=Path.Combine(Path.GetTempPath(),"jrc-balance-"+Guid.NewGuid().ToString("N"));
            string folder=Path.GetFullPath("../Design/SuppliesV1");
            void Check(bool condition,string message){if(!condition)throw new Exception(message);evidence.checks.Add(message);}
            try
            {
                Directory.CreateDirectory(temp);host=new GameObject("Economy balance fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                var measured=JsonUtility.FromJson<FlightEvidence>(File.ReadAllText(Path.Combine(folder,"flight-validation.json"))).flights;
                ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
                int Reward(ClubProgress w,ClubContractRule r)=>(int)(typeof(ClubProgress).GetMethod("ContractCoins")?.Invoke(w,new object[]{r})??r.coins);
                int Target(ClubProgress w)=>(int)(typeof(ClubProgress).GetProperty("SupportTarget")?.GetValue(w)??12);
                FlightReport Replay(ClubProgress w,FlightReport source,FlightReport previous=null,bool totalLoss=false)
                {
                    var f=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(source));f.flightId=Guid.NewGuid().ToString("N");f.inventoryCharged=false;f.supportFlight=false;
                    f.economyContractId=w.SelectedContract?.id;f.economyReward=null;f.earnedCoins=0;f.researchCompleted.Clear();f.designRewards.Clear();
                    var returns=f.materials.Copy();var bill=w.QuoteMaterials(f.materials);f.approvedMaterialCost=bill.materials;f.approvedPropellantCost=bill.propellant;f.approvedPropellantKey=bill.propellantKey;f.approvedConsumableValue=bill.consumableValue;
                    Check(w.BeginMaterialFlight(f,out var error),"Ledger checkout "+source.design.name+" / "+error);
                    for(int i=0;i<f.materials.items.Count;i++)
                    {f.materials.items[i].state=totalLoss?MaterialReturn.Lost:returns.items[i].state;f.materials.items[i].reason=returns.items[i].reason;}
                    if(totalLoss){f.failure="Controlled worst case: all pieces lost";f.completed=true;}
                    f.CaptureClubComparison(previous,catalog);w.SettleEconomy(f,catalog);return f;
                }
                foreach(bool empty in new[]{false,true})foreach(int failures in new[]{0,2,8})
                {
                    var w=Wallet("solvency-"+empty+failures);w.data.coins=0;if(empty)w.data.stock.Clear();
                    Check(w.BeginSupport(HeightWorkshop.SupportDesign(catalog)),"Zero cash can start fixed support work");
                    var run=new SolvencyRun{name=(empty?"empty inventory":"starter inventory")+" / "+failures+" failed support attempts"};
                    int stock=w.data.stock.Sum(s=>s.count);
                    for(int i=0;i<failures;i++)Replay(w,measured.First(f=>HeightWorkshop.SupportDesignMatches(f.design)),totalLoss:true);
                    Check(w.data.coins==0&&w.data.stock.Sum(s=>s.count)==stock,"Failed sponsored work creates no debt, owned losses, research or ordinary reward");
                    while(w.data.coins<Target(w)&&run.supportFlights<20){Replay(w,measured.First(f=>HeightWorkshop.SupportDesignMatches(f.design)));run.supportFlights++;}
                    run.exitCoins=w.data.coins;w.EndSupport();
                    run.kitAndTwoLaunches=w.QuoteMaterials(measured[2].materials).materials+2*ClubEconomyRules.Active.operatingCoins;
                    run.sustainable=w.data.coins>=run.kitAndTwoLaunches;
                    if(run.sustainable)
                    {
                        var basic=w.data.contracts.First(c=>c.kind=="repeat"||c.kind=="single"||c.kind=="budget");w.SelectContract(basic.id);
                        var a=Replay(w,measured[2]);Replay(w,measured[2],a);run.afterTwoFlights=w.data.coins;
                        run.sustainable=w.data.coins>=ClubEconomyRules.Active.operatingCoins;
                    }
                    evidence.solvency.Add(run);if(final)Check(run.sustainable,"Support exits with enough cash to buy a recovery kit and complete a two-flight commission");
                }
                var extra=new[]{measured.First(f=>f.design.nodes.Any(n=>n.definitionId=="U08")&&f.MaterialLostCount==0&&f.peak>10),
                    measured.First(f=>f.design.tape=="R04"&&f.design.gasId=="air"&&f.design.preparedPressure>=100&&f.MaterialLostCount==0),
                    measured.First(f=>f.design.tape=="R04"&&f.design.gasId=="helium"&&f.SafeRecovery(6)),
                    measured.First(f=>f.design.gasId=="helium"&&Mathf.Abs(f.design.fill-.15f)<.001f&&f.MaterialLostCount==0)};
                var profiles=new[]{measured[0],measured[2],measured[3],measured[6]}.Concat(extra).Concat(extra).ToArray();
                for(int index=0;index<profiles.Length;index++)
                {
                    var w=Wallet("portfolio-"+index);var source=profiles[index];bool collected=index>=8;
                    if(collected){w.data.coins=200;w.data.owned=catalog.Select(d=>d.id).ToList();w.data.storeOwned=ClubEconomyRules.Active.shop.Select(i=>i.id).ToList();w.data.heightResearch=HeightCareerRules.Active.research.Select(r=>r.id).ToList();w.data.completedContractKinds=ClubEconomyRules.Active.contracts.Select(r=>r.id).ToList();}
                    var run=new BalanceRun{strategy=source.design.name,allCollectionsOwned=collected,startCoins=w.data.coins};evidence.runs.Add(run);
                    FlightReport previous=null;
                    var advance=typeof(ClubProgress).GetMethod("AdvanceContract",BindingFlags.Instance|BindingFlags.NonPublic);
                    int collection=ClubEconomyRules.Active.shop.Where(i=>i.kind=="avatar"||i.kind=="scene").Sum(i=>i.price);
                    for(int i=1;i<=200;i++)
                    {
                        var chosen=w.QuoteMaterials(source.materials).Total>w.data.coins-2?measured[2]:source;
                        if(chosen!=source)run.warmupFlights++;
                        if(index>=4&&chosen==source)
                        {
                            string preferred=source.duration<=7&&source.MaterialLostCount==0?"quick-return":source.RecoveredDryMass>=.16f?"heavy-recovery":"soft-landing";
                            for(int spin=0;spin<8&&!w.data.contracts.Any(c=>c.kind==preferred)&&w.data.contracts.All(c=>c.progress==0);spin++)
                            {if(!w.RefreshContracts())break;run.boardRefreshes++;}
                        }
                        ClubContract Candidate()=>w.data.contracts.Where(c=>
                        {
                            var copy=JsonUtility.FromJson<ClubContract>(JsonUtility.ToJson(c));int before=copy.progress;
                            bool done=(bool)advance.Invoke(w,new object[]{copy,ClubEconomyRules.Active.Contract(c.kind),chosen,catalog});return done||copy.progress>before;
                        }).OrderByDescending(c=>c.progress).ThenByDescending(c=>Reward(w,ClubEconomyRules.Active.Contract(c.kind))).FirstOrDefault();
                        var candidate=Candidate();
                        if(candidate==null&&chosen!=measured[2]){chosen=measured[2];candidate=Candidate();run.fallbackFlights++;}
                        if(candidate==null){run.stalls++;break;}
                        w.SelectContract(candidate.id);int beforeCoins=w.data.coins;
                        if(w.QuoteMaterials(chosen.materials).Total>beforeCoins){run.stalls++;break;}
                        var f=Replay(w,chosen,previous);previous=f;run.propellantSpent+=f.materials.propellant;run.consumablesUsed+=f.MaterialConsumedCount;run.income+=f.earnedCoins;run.expenses+=beforeCoins+f.earnedCoins-w.data.coins;run.flights=i;
                        if(f.economyReward.contract>0){run.contracts.Add(candidate.kind+":"+f.economyReward.contract);run.oldPayoutIncome+=ClubEconomyRules.Active.Contract(candidate.kind).coins;}
                        if(run.firstAffordableCollectionFlight==0&&w.data.coins>=collection)run.firstAffordableCollectionFlight=i;
                    }
                    run.coins=w.data.coins;run.coinsWithOldPayouts=run.startCoins+run.oldPayoutIncome-run.expenses;
                    if(final)Check(run.stalls==0&&run.flights==200,"A basic attainable commission remains on the real board throughout 200 flights / "+run.strategy);
                }
                var bankrupt=Wallet("personal-worst-loss");int lostFlights=0;
                while(bankrupt.QuoteMaterials(measured[0].materials).Total<=bankrupt.data.coins&&lostFlights<10){Replay(bankrupt,measured[0],totalLoss:true);lostFlights++;}
                Check(lostFlights>=3&&bankrupt.data.coins>=0&&bankrupt.CanStartSupport,"Three consecutive total personal losses cannot create debt or block the support route");
                if(final)
                {
                    var advanced=Wallet("legacy-board");advanced.data.contracts=new List<ClubContract>{new(){id="old-water",kind="water",progress=1},new(){id="old-double",kind="double",progress=1},new(){id="old-delay",kind="delay",progress=1}};
                    advanced.data.activeContract="old-double";advanced.EnsureContracts();
                    Check(advanced.data.contracts.Count(c=>c.progress==1)==3&&advanced.SelectedContract.id=="old-double"&&advanced.data.contracts.Any(c=>c.kind=="repeat"||c.kind=="budget"||c.kind=="single"),"Legacy advanced-only boards gain a basic option without discarding progress or selection");
                    var refresh=Wallet("refresh");var inProgress=refresh.SelectedContract;inProgress.progress=1;inProgress.baseline=measured[2].design.Copy();inProgress.physicsVersion=FlightReport.CurrentPhysicsVersion;
                    int money=refresh.data.coins;refresh.data.completedContractKinds.Add("quick-return");
                    Check(refresh.RefreshContracts()&&refresh.SelectedContract==inProgress&&inProgress.progress==1&&refresh.data.coins==money&&refresh.data.completedContractKinds.Contains("quick-return"),"Refreshing unstarted jobs preserves active progress, wallet, and first-completion history");
                    foreach(var rule in ClubEconomyRules.Active.contracts)
                    {
                        var w=Wallet("reward-"+rule.id);Check(w.ContractCoins(rule)==rule.coins-rule.flights*ClubEconomyRules.Active.flightCoins,"First completion bonus reserves measurement pay within the original total budget / "+rule.id);
                        w.data.completedContractKinds.Add(rule.id);w.Save();w=new ClubProgress(w.SavePath,true);
                        Check(w.ContractCoins(rule)==rule.repeatCoins-rule.flights*ClubEconomyRules.Active.flightCoins&&HeightExperimentGoals.Current(w).coins==w.ContractCoins(ClubEconomyRules.Active.Contract(w.SelectedContract.kind)),"Repeat payout and displayed goal survive reload / "+rule.id);
                    }
                    var repeatWallet=Wallet("repeat-settlement");FlightReport prev=null;int[] receipts=new int[4];
                    for(int i=0;i<4;i++)
                    {
                        if(i%2==0){repeatWallet.data.contracts.Clear();repeatWallet.data.contracts.Add(new ClubContract{id="repeat-test-"+i,kind="repeat"});repeatWallet.data.activeContract="repeat-test-"+i;repeatWallet.EnsureContracts();}
                        prev=Replay(repeatWallet,measured[2],prev);receipts[i]=prev.earnedCoins;
                    }
                    Check(receipts.SequenceEqual(new[]{1,23,1,11}),"Actual settlement splits the same 24 and 12 total budgets across measured flights and completion");
                    var friend=Wallet("friend");var state=new Multiplayer.HeightMatchSnapshot{roomId="audit-room",phase=Multiplayer.HeightMatchPhase.Results,round=1};
                    state.members.Add(new Multiplayer.HeightMatchMember{id="me",submitted=true,goldUsed=34,roundScore=0});
                    Check(friend.RewardFriendRound(state,"me")==0,"Submitting a zero-height friend result creates no career coins");
                    state.members[0].roundScore=49;Check(friend.RewardFriendRound(state,"me")==0,"A sub-five-metre friend result creates no career coins");
                    state.members[0].roundScore=50;Check(friend.RewardFriendRound(state,"me")==12&&friend.RewardFriendRound(state,"me")==0,"A five-metre winning friend result pays 8 plus 4 only once");
                    string blocked=Path.Combine(temp,"blocked");Directory.CreateDirectory(blocked);var unwritable=new ClubProgress(blocked,true);unwritable.data.coins=1000;int before=unwritable.data.coins;
                    Check(!unwritable.BuyStoreItem("palette:gold")&&unwritable.data.coins==before&&!unwritable.OwnsStoreItem("palette:gold"),"Failed cosmetic save rolls back the purchase and wallet");
                    state.round++;Check(unwritable.RewardFriendRound(state,"me")==0&&unwritable.data.coins==before,"Failed friend reward save rolls back its receipt and coins");
                }
                evidence.passed=true;
            }
            catch(Exception e){evidence.error=e.ToString();Debug.LogException(e);}
            finally
            {
                if(host)UnityEngine.Object.DestroyImmediate(host);Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(Folder,final?"balance-after.json":"balance-before.json"),JsonUtility.ToJson(evidence,true));
                if(Directory.Exists(temp))Directory.Delete(temp,true);
            }
            Debug.Log("ECONOMY_BALANCE_AUDIT "+(evidence.passed?"PASS":"FAIL"));
        }
    }
}
#endif
