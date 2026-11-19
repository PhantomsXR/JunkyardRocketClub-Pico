#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static partial class MaterialEconomyValidation
    {
        [Serializable] sealed class Result {public bool passed;public string error;public List<string> checks=new List<string>();}
        static string Request=>Path.GetFullPath("Library/MaterialEconomyRequest.json");
        static string Folder=>Path.GetFullPath(SessionState.GetBool("JRC.Landing25",false)?"../Design/Landing25Audit20261117":SessionState.GetBool("JRC.TrialIncome",false)?"../Design/TrialIncome20261111":SessionState.GetBool("JRC.CareerAudit",false)?"../Design/CareerAudit20261110":"../Design/SuppliesV1");
        static MaterialEconomyValidation(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=PlayState;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(Request))return;
            string command=File.ReadAllText(Request).Trim();File.Delete(Request);
            if(command=="landing25-ledger")RunLanding25Ledger();else if(command=="landing25-regression")RunLanding25Regression();else if(command=="landing25"){SessionState.SetBool("JRC.Landing25",true);StartFlights();}else if(command=="trial-ledger")RunTrialLedger();else if(command=="trial-regression")RunTrialRegression();else if(command=="trial-flight"){SessionState.SetBool("JRC.TrialIncome",true);StartFlights();}else if(command=="career-regression")RunCareerRegression();else if(command=="career-ledger")RunCareerLedger();else if(command=="career-probe"||command=="career-refine"||command=="career"){SessionState.SetBool("JRC.CareerAudit",true);SessionState.SetBool("JRC.CareerAudit.Probe",command!="career");SessionState.SetBool("JRC.CareerAudit.Refine",command=="career-refine");StartFlights();}else if(command=="supply-rules")SuppliesRules();else if(command=="rules")Rules();else if(command=="flight")StartFlights();else if(command=="pad-stress"){SessionState.SetBool("JRC.Supplies.PadStress",true);StartFlights();}else if(command=="balance-before"||command=="balance")AuditBalance(command=="balance");
        }
        [MenuItem("Junkyard Rocket Club/Validation/Materials V3 inventory rules (no build)")]
        public static void Rules()
        {
            var result=new Result();GameObject host=null;string temp=Path.Combine(Path.GetTempPath(),"jrc-stock-"+Guid.NewGuid().ToString("N"));
            void Check(bool yes,string message){if(!yes)throw new Exception(message);result.checks.Add(message);}
            try
            {
                Directory.CreateDirectory(temp);host=new GameObject("Material rules fixture");var catalog=host.AddComponent<HeightPartCatalog>().Load(Array.Empty<RocketPartDefinition>());
                ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(temp,"height-"+name+".json"),true);
                RocketPartDefinition D(string id)=>catalog.First(d=>d.id==id);
                FlightReport Flight()
                {
                    var design=HeightWorkshop.SupportDesign(catalog);
                    var report=new FlightReport{flightId=Guid.NewGuid().ToString("N"),missionId="height-club",design=design,physicsVersion=FlightReport.CurrentPhysicsVersion,
                        landed=true,peak=10,duration=2,launchMass=.2f,maximumAscentTilt=10,buildCost=34,liquidId="water",waterPoweredDuration=.3f,gasPoweredDuration=.2f,
                        launchSpec=new RocketSpec{pressure=48,fill=.3f,gasId="air",units=new[]{new PropulsionUnitSpec{id="root"}}},
                        samples=new List<FlightSample>{new FlightSample(),new FlightSample{time=1,height=10}},
                        events=new List<FlightEvent>{new FlightEvent{kind="GROUND_CONTACT",time=1},new FlightEvent{kind="LANDED",time=2}},materials=new ClubMaterialFlight()};
                    int index=0;foreach(var p in design.pieces)report.materials.items.Add(new ClubMaterialItem{id=p.id=="B02"?"root":"fixture-"+(index++),definitionId=p.id,parentId=p.id=="B02"?null:"root"});
                    return report;
                }
                void Start(ClubProgress wallet,FlightReport f)
                {f.approvedMaterialCost=wallet.QuoteMaterials(f.materials).materials;Check(wallet.BeginMaterialFlight(f,out var error),"Begin paid flight "+error);}
                void Recover(FlightReport f){foreach(var i in f.materials.items)i.state=MaterialReturn.Recovered;f.completed=true;}
                void Board(ClubProgress wallet,string kind)
                {wallet.data.contracts.Clear();wallet.data.contracts.Add(new ClubContract{id="fixture-"+kind,kind=kind});wallet.data.activeContract="fixture-"+kind;wallet.EnsureContracts();}
                Check(catalog.Length==47&&catalog.Select(d=>d.id).Distinct().Count()==47,"Forty-five existing materials plus two consumables keep distinct stable IDs");
                Check(ClubMaterialCatalog.All.All(d=>d.price>0&&D(d.id).price==d.price),"Catalog and inventory share positive physical unit prices");
                Check(ClubEconomyRules.Active.flightCoins==ClubEconomyRules.Active.operatingCoins&&ClubEconomyRules.Active.operatingCoins==1,"Valid measured flights can recover at most their one paid operating coin");
                Check(D("B09").capacity==D("B04").capacity&&D("B09").mass>D("B04").mass&&D("B09").strength>D("B04").strength,"Thick bottle trades extra mass for strength at equal volume");
                Check(D("B10").mass<D("B02").mass&&D("B10").strength<D("B02").strength,"Ultralight bottle sacrifices pressure tolerance");
                Check(D("F07").finArea>D("F01").finArea&&D("F07").drag>D("F01").drag,"Foam fins trade greater stabilizing area for greater drag");
                Check(D("J06").mass<D("J03").mass&&D("J06").connectionLoad<D("J03").connectionLoad,"Light parallel mount has a lower actual load limit");
                Check(D("J07").connectionLoad>D("J01").connectionLoad&&D("J07").mass>D("J01").mass,"Heavy serial joint has a real load advantage and mass cost");
                Check(D("J08").flowMultiplier>D("J05").flowMultiplier&&D("J08").mass>D("J05").mass,"High-flow valve trades extra mass for less flow loss");
                Check(D("R03").mass<D("R01").mass&&D("R03").strength<D("R01").strength,"Light tape provides less reinforcement");
                Check(D("U05").finExtension>D("U03").finExtension&&D("U05").drag>D("U03").drag,"Long fin extension increases both lever and drag");
                var dual=new List<BuildNode>{new BuildNode{instanceId="recovery-a",definitionId="U06",socket="body"},new BuildNode{instanceId="recovery-b",definitionId="U07",socket="body"}};
                Check(!HeightBuildGraph.Validate(dual,D("B02"),catalog,out _),"Streamer and parachute cannot stack on one rocket");
                var fresh=Wallet("fresh");Board(fresh,"repeat");
                Check(fresh.data.coins==35&&fresh.StockCount("B02")==1&&fresh.StockCount("F01")==3,"New career has 35 coins and explicit finite starter stock");
                var first=Flight();int balance=fresh.data.coins;var quote=fresh.QuoteMaterials(first.materials);
                Check(quote.materials==0&&quote.Total==1&&balance==fresh.data.coins,"Quoting or cancelling an affordable flight does not spend cash or material");
                Start(fresh,first);Check(fresh.data.coins==34&&fresh.StockCount("B02")==0&&fresh.StockCount("F01")==0,"Takeoff charges one operating coin and checks out each physical instance");
                Check(!fresh.BeginMaterialFlight(first,out _)&&fresh.data.coins==34,"A duplicate launch cannot charge twice");
                Recover(first);Check(fresh.SettleEconomy(first,catalog)==1&&fresh.data.coins==35&&fresh.StockCount("B02")==1&&fresh.StockCount("F01")==3,"Complete measured recovery returns stock and offsets exactly the operating fee");
                Check(fresh.SelectedContract.progress==1,"A qualifying paid flight advances the selected commission");
                balance=fresh.data.coins;int stock=fresh.StockCount("B02");Check(fresh.SettleEconomy(first,catalog)==0&&fresh.data.coins==balance&&fresh.StockCount("B02")==stock,"Repeated settlement duplicates neither gold nor material returns");
                var second=Flight();Start(fresh,second);Recover(second);second.CaptureClubComparison(first,catalog);
                Check(fresh.SettleEconomy(second,catalog)==23&&fresh.data.coins==57&&fresh.Owns(D("J01")),"Two recovered repeats earn 24 total including measurement pay, net 22 after operating costs");
                Check(first.economyReward.contract==0&&second.economyReward.contract==22,"Each archived report keeps its own income receipt");
                var purchase=Wallet("purchase");Check(purchase.Buy(D("B02"))&&purchase.StockCount("B02")==2&&purchase.data.coins==30,"Buying a known starter material purchases another physical copy");
                Check(purchase.Buy(D("B02"))&&purchase.StockCount("B02")==3&&purchase.data.coins==25,"A later purchase buys another item instead of returning a permanent-license no-op");
                Check(!purchase.BuyMaterial("B02",-1)&&!purchase.BuyMaterial("B02",100)&&!purchase.BuyMaterial("unknown",1),"Invalid quantities and material IDs cannot change stock");
                var crash=Wallet("crash");var failed=Flight();Start(crash,failed);Recover(failed);failed.materials.items.First(i=>i.id=="root").state=MaterialReturn.Damaged;
                failed.peak=0;failed.landed=false;failed.failure="BOTTLE BURST";
                Check(crash.SettleEconomy(failed,catalog)==0&&crash.StockCount("B02")==0&&crash.StockCount("F01")==3&&crash.data.coins==34,"Bottle explosion loses its real bottle while recovered attachments return");
                var replacement=Flight();var bill=crash.QuoteMaterials(replacement.materials);
                Check(bill.materials==5&&bill.Total==6,"Repair quote charges only the missing bottle plus one operating coin");
                Check(!crash.BeginMaterialFlight(replacement,out _)&&crash.data.coins==34,"Unapproved replacement purchases cannot launch silently");
                Start(crash,replacement);Recover(replacement);crash.SettleEconomy(replacement,catalog);Check(crash.data.coins==29,"Replacing a lost bottle costs its unit price once, without rebuilding the whole rocket");
                var forgery=Wallet("forged");var forged=Flight();Start(forgery,forged);Recover(forged);forged.materials.items[0].definitionId="B09";
                Check(forgery.SettleEconomy(forged,catalog)==0&&forgery.StockCount("B09")==0&&forgery.data.pendingMaterials!=null,"A changed manifest cannot mint expensive replacement stock");
                var interrupted=Wallet("interrupted");var inAir=Flight();Start(interrupted,inAir);
                inAir.materials.items.First(i=>i.id=="root").state=MaterialReturn.Recovered;interrupted.RememberMaterialReturns(inAir);
                interrupted=new ClubProgress(interrupted.SavePath,true);
                Check(interrupted.data.coins==34&&interrupted.StockCount("B02")==1&&interrupted.StockCount("F01")==0&&interrupted.data.pendingMaterials==null,"Reload preserves confirmed recoveries and forfeits unconfirmed airborne pieces without a second fee");
                interrupted=new ClubProgress(interrupted.SavePath,true);Check(interrupted.StockCount("B02")==1,"Repeated load cannot claim the same recovery twice");
                var old=Wallet("old");old.data.coins=123;old.data.inventoryVersion=0;old.data.stock.Clear();old.data.owned.Add("F05");old.data.blueprint=HeightWorkshop.SupportDesign(catalog).pieces;old.Save();
                old=new ClubProgress(old.SavePath,true);Check(old.data.coins==123&&old.StockCount("F05")==3&&old.StockCount("F01")==3,"Legacy migration preserves cash and provisions finite owned/assembled material quantities");
                old.data.stock.First(i=>i.id=="F05").count=0;old.Save();old=new ClubProgress(old.SavePath,true);Check(old.StockCount("F05")==0,"Migration never replenishes spent legacy stock on later loads");
                string oldest=Path.Combine(temp,"height-oldest.json");var raw=new ClubSave{coins=123,heightRulesVersion=2};raw.owned.Add("16");raw.blueprint.Add(new BlueprintPart{id="01"});
                for(int i=0;i<4;i++)raw.blueprint.Add(new BlueprintPart{id="16",slot=i});File.WriteAllText(oldest,JsonUtility.ToJson(raw));
                var mapped=new ClubProgress(oldest,true);Check(mapped.data.coins==123&&mapped.StockCount("F03")==4&&mapped.data.owned.Contains("F03"),"Old numeric catalog IDs migrate before owned and assembled stock quantities are provisioned");
                var gift=Wallet("gift");Check(gift.Buy(D("N02")),"Research material may also be purchased at its unit price");int beforeGift=gift.StockCount("N02");
                var measured=Flight();Start(gift,measured);Recover(measured);gift.SettleEconomy(measured,catalog);
                Check(gift.StockCount("N02")==beforeGift+1&&measured.economyReward.refund==0,"Research grants one physical reward without inventing a historical license refund");
                int gifted=gift.StockCount("N02");measured=Flight();Start(gift,measured);Recover(measured);gift.SettleEconomy(measured,catalog);
                Check(gift.StockCount("N02")==gifted,"Repeat measurements do not regenerate research stock");
                var loan=Wallet("loan");loan.data.coins=0;var original=HeightWorkshop.SupportDesign(catalog);original.name="Original";
                Check(loan.BeginSupport(original)&&loan.SupportActive,"An insolvent player can accept a fixed sponsored support kit");
                var malformed=Flight();malformed.design.pieces[0].id="B09";Check(!loan.BeginMaterialFlight(malformed,out _),"Support work rejects advanced or modified craft");
                var ownStock=JsonUtility.ToJson(loan.data.stock);int initialStock=loan.StockCount("B02");
                int supportCount=0;while(loan.data.coins<loan.SupportTarget){supportCount++;var supported=Flight();Start(loan,supported);Recover(supported);Check(loan.SettleEconomy(supported,catalog)==4&&loan.data.coins==4*supportCount,"Qualifying support flight "+supportCount+" pays only four sponsored coins");}
                Check(loan.StockCount("B02")==initialStock&&loan.data.heightResearch.Count==0&&loan.data.completedContractKinds.Count==0,"Borrowed flights change neither owned stock nor ordinary research and commissions");
                Check(!loan.BeginMaterialFlight(Flight(),out _)&&loan.EndSupport()!=null&&!loan.CanStartSupport,"Support ends only when missing recovery material and two launch fees are funded");
                var tempWallet=Wallet("temp");tempWallet.IsolateEconomy();balance=tempWallet.data.coins;
                Check(!tempWallet.BuyMaterial("B09",1)&&!tempWallet.BuyStoreItem("palette:gold"),"Temporary competitive budgets cannot purchase personal stock or cosmetics");
                measured=Flight();Check(tempWallet.BeginMaterialFlight(measured,out _)&&tempWallet.data.coins==balance&&!measured.inventoryCharged,"A temporary match flight bypasses the personal checkout ledger");
                measured.completed=true;Check(tempWallet.SettleEconomy(measured,catalog)==0&&tempWallet.data.coins==balance,"A competitive flight mints no career commission income");
                var blockedPath=Path.Combine(temp,"blocked");Directory.CreateDirectory(blockedPath);var unwritable=new ClubProgress(blockedPath,true);balance=unwritable.data.coins;
                Check(!unwritable.BuyMaterial("B09",1)&&unwritable.StockCount("B09")==0&&unwritable.data.coins==balance,"A failed atomic save rolls back a material purchase rather than charging an unsaved wallet");
                var recovery=Flight();recovery.completed=true;recovery.landingSpeed=3;recovery.events.Add(new FlightEvent{kind="RECOVERY_DEPLOYED",partId="chute"});Recover(recovery);
                Check(recovery.SafeRecovery(4),"A low-speed intact descent with actual deployment can satisfy recovery criteria");
                recovery.materials.items[0].state=MaterialReturn.Damaged;Check(!recovery.SafeRecovery(4),"Equipping and deploying a parachute is insufficient if a material is actually damaged");
                result.passed=true;
            }
            catch(Exception e){result.error=e.ToString();Debug.LogException(e);}
            finally{if(host)UnityEngine.Object.DestroyImmediate(host);Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"inventory-validation.json"),JsonUtility.ToJson(result,true));}
            Debug.Log("MATERIAL_INVENTORY_V3 "+(result.passed?"PASS":"FAIL")+" / "+result.checks.Count);
        }
    }
}
#endif
