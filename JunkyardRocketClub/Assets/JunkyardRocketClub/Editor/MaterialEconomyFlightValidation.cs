#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JunkyardRocketClub.Editor
{
    public static partial class MaterialEconomyValidation
    {
        const string FlightKey="JRC.MaterialsV3.Flights";
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        [Serializable] sealed class FlightEvidence {public bool passed;public string error;public List<string> checks=new();public List<FlightReport> flights=new();}
        [MenuItem("Junkyard Rocket Club/Validation/Materials V3 actual physics (no build)")]
        static void StartFlights()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before physics validation");
            var scene=EditorSceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Current scene has unsaved edits");
            SessionState.SetString(FlightKey+".restore",scene.path);SessionState.SetBool(FlightKey,true);
            SessionState.SetBool(FlightKey+".preview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey));EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,false);
            EditorSceneManager.OpenScene(HeightWorkshopEditor.Scene);EditorApplication.isPlaying=true;
        }
        static void PlayState(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(FlightKey,false))
            {SessionState.SetBool(FlightKey,false);EditorApplication.delayCall+=RunFlights;}
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                string path=SessionState.GetString(FlightKey+".restore","");if(string.IsNullOrEmpty(path))return;
                SessionState.SetString(FlightKey+".restore","");EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool(FlightKey+".preview",false));
                if(EditorSceneManager.GetActiveScene().path!=path)EditorSceneManager.OpenScene(path);
            }
        }
        static async void RunFlights()
        {
            bool padStress=SessionState.GetBool("JRC.Supplies.PadStress",false);SessionState.SetBool("JRC.Supplies.PadStress",false);
            var result=new FlightEvidence();WorkshopSession s=null;ClubProgress original=null;Scene home=default,isolated=default;
            GameObject panel=null;Transform panelParent=null;bool oldEnabled=true;float oldStep=Time.fixedDeltaTime;var errors=new List<string>();
            Application.LogCallback log=(m,stack,t)=>{if(t==LogType.Exception||t==LogType.Error)errors.Add(m);};Application.logMessageReceived+=log;
            void Save(){Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,padStress?"pad-stress.json":"flight-validation.json"),JsonUtility.ToJson(result,true));}
            void Check(bool yes,string message){if(!yes)throw new Exception(message);result.checks.Add(message);Save();}
            async Task Frames(int count=4){for(int i=0;i<count;i++)await Task.Yield();}
            try
            {
                for(int i=0;i<150;i++){s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();if(s?.heightWorkshop?.UI&&s.progress!=null)break;await Task.Delay(100);}
                Check(s?.heightWorkshop?.UI!=null,"Production workshop initializes for real PhysX flight checks");
                original=s.progress;oldEnabled=s.enabled;var club=s.heightWorkshop;var catalog=s.shop.catalog;
                var wallet=new ClubProgress(Path.Combine(Path.GetTempPath(),"material-flight-"+Guid.NewGuid().ToString("N"),"height-career.json"),true);
                wallet.data.coins=10000;wallet.data.owned=catalog.Select(d=>d.id).ToList();wallet.data.stock=catalog.Select(d=>new ClubMaterialStock{id=d.id,count=100}).ToList();
                wallet.data.tutorialSkipped=true;wallet.data.waterRocketHelpIntroduced=true;s.progress=wallet;s.bestHeight=0;s.ReloadFlightReports();
                wallet.data.contracts.Clear();wallet.data.contracts.Add(new ClubContract{id="fixture-repeat",kind="repeat"});wallet.data.activeContract="fixture-repeat";wallet.EnsureContracts();
                Time.fixedDeltaTime=HeightCareerRules.Active.fixedStep;
                home=s.gameObject.scene;panel=club.UI.Document.gameObject;panelParent=panel.transform.parent;panel.transform.SetParent(null,true);
                isolated=SceneManager.CreateScene("Material physics "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                foreach(var root in home.GetRootGameObjects())if(root!=panel)SceneManager.MoveGameObjectToScene(root,isolated);
                SceneManager.SetActiveScene(isolated);s.enabled=false;
                SavedDesign Design(string bottle="B02",string fins="F01",float pressure=48,string utility=null)
                {
                    var d=HeightWorkshop.SupportDesign(catalog);d.name=bottle+" / "+fins+" / "+(utility??"bare");d.preparedPressure=pressure;
                    d.pieces.First(p=>p.id=="B02").id=bottle;
                    foreach(var p in d.pieces.Where(p=>p.id=="F01")){p.id=fins;var b=catalog.First(definition=>definition.id==bottle);p.position=new Vector3(p.position.x,-b.height*.25f,p.position.z);}
                    if(utility!=null)d.nodes.Add(new BuildNode{instanceId="recovery-device",definitionId=utility,parentId="root",socket="body"});
                    return d;
                }
                var stepProperty=typeof(HeightWorkshop).GetProperty("Step");var lift=typeof(WorkshopSession).GetMethod("Liftoff",Private);var finish=typeof(WorkshopSession).GetMethod("Finish",Private);
                async Task<FlightReport> Fly(SavedDesign design)
                {
                    var previous=s.bottle?s.bottle.GetComponent<RocketPhysics>():null;if(previous){previous.Stop();previous.enabled=true;}
                    s.phase=SessionPhase.Build;stepProperty.SetValue(club,HeightStep.Assembly);
                    if(!wallet.SupportActive){s.ClearAssembly();await Frames();Check(s.RestoreDesign(design),"Production blueprint restores "+design.name);await Frames();}
                    else Check(HeightWorkshop.SupportDesignMatches(s.CaptureDesign()),"The actual support craft stays fixed without enabling ordinary blueprint editing");
                    stepProperty.SetValue(club,HeightStep.Power);club.SetFill(design.fill,false);club.SetPressure(design.preparedPressure,false);
                    Check(club.AssemblyReady&&club.CanMount,"Real preflight accepts "+design.name);
                    s.ApproveMaterialQuote(wallet.QuoteMaterials(s.CaptureMaterialManifest()));s.Mount();
                    float until=Time.realtimeSinceStartup+12;while(s.IsTransferring&&Time.realtimeSinceStartup<until)await Task.Yield();
                    Check(!s.IsTransferring&&s.phase==SessionPhase.Mounted,"Real pad transfer completes for "+design.name);
                    s.pressure=club.PreparedPressure;lift.Invoke(s,null);
                    var model=(RocketFlight)typeof(WorkshopSession).GetField("flight",Private).GetValue(s);
                    var physics=s.bottle.GetComponent<RocketPhysics>();if(physics)physics.enabled=false;
                    int ticks=0;bool canopySeen=false;
                    while(!model.finished&&ticks<7200)
                    {
                        for(int i=0;i<72&&!model.finished&&ticks<7200;i++)
                        {physics.SimulateStep(Time.fixedDeltaTime,ticks*Time.fixedDeltaTime);isolated.GetPhysicsScene().Simulate(Time.fixedDeltaTime);physics.Snapshot();ticks++;}
                        if(model.RecoveryInflation>.8f)
                        {var canopy=s.parts.Where(p=>p.attached&&!p.flightDetached).Select(p=>p.GetComponentInChildren<HeightRecoveryVisual>(true)).FirstOrDefault(p=>p);canopySeen|=canopy&&canopy.Expanded.gameObject.activeInHierarchy;}
                        await Task.Yield();
                    }
                    Check(model.finished,"Actual force/collision simulation finishes "+design.name);
                    if(s.phase!=SessionPhase.Result)finish.Invoke(s,new object[]{model.peak,model.failure,null});
                    var report=s.LastReport;result.flights.Add(JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(report)));Save();
                    Check(report.inventoryCharged&&report.materials.items.All(i=>i.state!=MaterialReturn.InFlight),"Actual flight checks out and resolves each physical item for "+design.name);
                    if(report.HasFlight&&report.peak>=2&&string.IsNullOrEmpty(report.failure)&&design.nodes.Any(n=>n.definitionId=="U06"||n.definitionId=="U07"))Check(report.RecoveryDeployed&&canopySeen,"Actual descending rocket deploys visible recovery fabric for "+design.name);
                    if(physics)physics.Stop();await Frames();return report;
                }
                if(SessionState.GetBool("JRC.Landing25",false))
                {await RunLanding25Flights(wallet,catalog,Fly,Check);Check(errors.Count==0,"No runtime errors in landing and lightweight commission verification");result.passed=true;return;}
                if(SessionState.GetBool("JRC.TrialIncome",false))
                {await RunTrialFlights(wallet,catalog,Fly,Check);Check(errors.Count==0,"No runtime errors during trial income physical verification");result.passed=true;return;}
                if(SessionState.GetBool("JRC.CareerAudit",false))
                {await RunCareerAudit(s,wallet,catalog,Fly,Check);Check(errors.Count==0,"No runtime errors during the complete career audit");result.passed=true;return;}
                if(padStress)
                {
                    bool bounded=false;
                    foreach(float pressure in new[]{72f,80f,88f})
                    {
                        var hard=await Fly(Design(pressure:pressure,utility:"U08"));var pad=hard.materials.items.First(i=>i.definitionId=="U08");
                        bounded|=pad.state==MaterialReturn.Consumed&&!hard.WaterLanding&&hard.materials.items.Any(i=>i.state==MaterialReturn.Damaged&&i.reason=="接地冲击");
                    }
                    var heavyPad=Design("B04","F04",112,"U08");
                    for(int i=0;i<2;i++)heavyPad.pieces.Add(new BlueprintPart{id="W02",slot=20+i,freePose=true,position=new Vector3(i==0?-.10f:.10f,.06f,0),rotation=Quaternion.identity});
                    var loaded=await Fly(heavyPad);bounded|=loaded.materials.items.First(i=>i.definitionId=="U08").state==MaterialReturn.Consumed&&!loaded.WaterLanding&&loaded.materials.items.Any(i=>i.state==MaterialReturn.Damaged&&i.reason=="接地冲击");
                    Check(bounded,"Actual ground impacts can consume the pad and still damage durable hardware beyond its finite absorption");
                    Check(errors.Count==0,"No runtime errors during the pad stress flight");result.passed=true;return;
                }
                var bare=await Fly(Design());var repeat=await Fly(Design());
                Check(bare.peak>=5&&bare.earnedCoins==1&&bare.earnedCoins+repeat.earnedCoins==24,"Actual height commission counts the ascent and pays 24 after two paid flights");
                Check(bare.MaterialLostCount>0&&bare.MaterialLossValue>0,"Actual unprotected ground impact damages visible material and creates a replacement need");
                void Board(string kind)
                {wallet.data.contracts.Clear();wallet.data.contracts.Add(new ClubContract{id="actual-"+kind,kind=kind});wallet.data.activeContract="actual-"+kind;wallet.EnsureContracts();}
                Board("recovery");var streamer=await Fly(Design(utility:"U06"));var chute=await Fly(Design(utility:"U07"));
                Check(streamer.landingSpeed<bare.landingSpeed&&chute.landingSpeed<streamer.landingSpeed,"Matched real flights show progressively lower contact speed with streamer and parachute");
                Check(chute.MaterialLostCount<bare.MaterialLostCount&&chute.SafeRecovery(6),"Actual parachute avoids material losses and qualifies as safe recovery");
                Check(streamer.economyReward.contractProgress==1&&streamer.earnedCoins+chute.earnedCoins==36,"Two actual intact recovery flights earn the configured 36-coin recovery commission");
                Check(chute.peak<=bare.peak*1.15f&&streamer.launchMass>bare.launchMass&&chute.launchMass>streamer.launchMass,"Recovery hardware carries real launch mass and does not create a height upgrade");
                Board("soft-landing");await Fly(Design(utility:"U07"));var soft=await Fly(Design(utility:"U07"));
                Check(soft.economyReward.contract+2*soft.economyReward.grant==44&&soft.SafeRecovery(4),"Actual low-speed parachute landings complete the 44-coin commission");
                Board("heavy-recovery");await Fly(Design("B04","F04",48,"U07"));var heavy=await Fly(Design("B04","F04",48,"U07"));
                Check(heavy.economyReward.contract+2*heavy.economyReward.grant==52&&heavy.buildCost>=75&&heavy.RecoveredDryMass>=.16f&&heavy.SafeRecovery(6),"Actual higher-budget recovery flights return at least 160 g dry mass and earn the fixed 52-coin advanced commission");
                var heavyBare=await Fly(Design("B04","F04",48));var heavyStreamer=await Fly(Design("B04","F04",48,"U06"));
                Check(heavy.landingSpeed<heavyStreamer.landingSpeed&&heavyStreamer.landingSpeed<heavyBare.landingSpeed&&heavy.launchMass>heavyStreamer.launchMass,
                    "Matched heavier rockets confirm the parachute buys extra slowing at greater launch mass");
                var ordinary=await Fly(Design("B04","F04",160));var thick=await Fly(Design("B09","F04",160));
                Check(ordinary.failure=="BOTTLE BURST"&&thick.peak>0&&thick.failure!="BOTTLE BURST","Thick-wall alternative survives a pressure that bursts the ordinary equal-volume bottle");
                var light=await Fly(Design("B10","F03",48));var lightBurst=await Fly(Design("B10","F03",72));
                Check(light.peak>5&&lightBurst.failure=="BOTTLE BURST","Ultralight bottle supports low-pressure flight but fails when its smaller pressure margin is exceeded");
                var foam=await Fly(Design(fins:"F07"));var extended=await Fly(Design(utility:"U05"));
                Check(foam.launchSpec.finStrength==60&&extended.launchSpec.stability>bare.launchSpec.stability,"Foam fin strength and longer rearward fin lever enter the actual launch evaluator");
                var taped=Design();taped.tape="R03";var lightTape=await Fly(taped);taped=Design();taped.tape="R01";var standardTape=await Fly(taped);
                Check(lightTape.launchSpec.strength<standardTape.launchSpec.strength&&lightTape.launchMass<standardTape.launchMass,"Real light tape changes both launch mass and pressure reinforcement");
                SavedDesign Connected(string connector,bool parallel)
                {
                    var d=Design("B04","F04",parallel?48:72);d.name=connector+" structural flight";d.pieces.RemoveAll(p=>p.id=="N01");
                    d.pieces.First(p=>p.id=="P01").id=parallel?"P01":"P03";
                    d.nodes.Add(new BuildNode{instanceId="test-connector",definitionId=connector,parentId="root",socket=parallel?"body":"top"});
                    for(int i=0;i<(parallel?2:1);i++)
                    {
                        string id="test-bottle-"+i;d.nodes.Add(new BuildNode{instanceId=id,definitionId=parallel?"B02":"B06",parentId="test-connector",socket=parallel?(i==0?"left":"right"):"upper"});
                        if(parallel)d.nodes.Add(new BuildNode{instanceId="test-nozzle-"+i,definitionId="P03",parentId=id,socket="bottom"});
                    }
                    return d;
                }
                var shortJoint=await Fly(Connected("J01",false));var strongJoint=await Fly(Connected("J07",false));
                Check(shortJoint.events.Any(e=>e.kind=="CONNECTION_FAILED")&&!strongJoint.events.Any(e=>e.kind=="CONNECTION_FAILED"),"Actual heavy serial joint preserves a loaded branch that overloads the ordinary short connector");
                var lightMount=await Fly(Connected("J06",true));var standardMount=await Fly(Connected("J03",true));
                Check(lightMount.events.Any(e=>e.kind=="CONNECTION_FAILED")&&!standardMount.events.Any(e=>e.kind=="CONNECTION_FAILED"),"Actual lighter parallel mount trades weight savings for a lower surviving thrust load");
                SavedDesign Valve(string id)
                {
                    var d=Design(fins:"F04");d.name=id+" delayed flight";d.pieces.RemoveAll(p=>p.id=="N01");
                    d.nodes.Add(new BuildNode{instanceId="test-valve",definitionId=id,parentId="root",socket="top",delay=.8f,autoSeparate=false});
                    d.nodes.Add(new BuildNode{instanceId="test-delayed-bottle",definitionId="B01",parentId="test-valve",socket="upper"});
                    d.nodes.Add(new BuildNode{instanceId="test-delayed-nozzle",definitionId="P01",parentId="test-delayed-bottle",socket="bottom"});return d;
                }
                var ordinaryValve=await Fly(Valve("J05"));var highFlow=await Fly(Valve("J08"));
                Check(highFlow.IgnitionThrough("J08")>=.7f&&highFlow.launchSpec.units[1].nozzleArea>ordinaryValve.launchSpec.units[1].nozzleArea&&highFlow.launchMass>ordinaryValve.launchMass,"High-flow valve actually delays the second unit and increases its effective nozzle flow at a mass cost");
                s.phase=SessionPhase.Build;stepProperty.SetValue(club,HeightStep.Assembly);wallet.data.coins=0;
                Check(club.StartSupportTask(),"Actual workshop supplies the fixed support craft to a zero-coin player");
                int stockBefore=wallet.StockCount("B02");var support=await Fly(HeightWorkshop.SupportDesign(catalog));
                Check(support.supportFlight&&support.earnedCoins==4&&wallet.data.coins==4&&wallet.StockCount("B02")==stockBefore,"An actual support flight pays four coins without consuming or granting personal material");
                s.phase=SessionPhase.Build;stepProperty.SetValue(club,HeightStep.Assembly);Check(club.EndSupportTask(),"Previous support fixture returns its loan");
                wallet=new ClubProgress(Path.Combine(Path.GetTempPath(),"newbie-restart-"+Guid.NewGuid().ToString("N"),"height-career.json"),true);
                wallet.data.coins=0;wallet.data.stock.Clear();wallet.data.tutorialSkipped=true;wallet.data.waterRocketHelpIntroduced=true;s.progress=wallet;
                s.ClearAssembly();await Frames();Check(s.RestoreDesign(HeightWorkshop.SupportDesign(catalog)),"A bankrupt new player retains the basic blueprint");
                Check(club.StartSupportTask(),"A real empty-stock, zero-cash restart can accept support");
                int supportWins=0;
                while(wallet.data.coins<wallet.SupportTarget&&supportWins<10){await Fly(HeightWorkshop.SupportDesign(catalog));supportWins++;}
                Check(supportWins==5&&wallet.data.coins==20&&wallet.data.stock.Sum(p=>p.count)==0,"Five real support successes fund an empty-stock restart without minting owned materials");
                s.phase=SessionPhase.Build;stepProperty.SetValue(club,HeightStep.Assembly);Check(club.EndSupportTask()&&club.LoadRecoveryStarter(),"Production recovery action buys a streamer and restores an affordable personal craft");
                Check(wallet.data.coins==15&&wallet.StockCount("U06")==1,"Recovery action spends exactly five coins once on the streamer");
                var restartFirst=await Fly(HeightWorkshop.RecoveryStarterDesign(catalog));var restartSecond=await Fly(HeightWorkshop.RecoveryStarterDesign(catalog));
                Check(restartFirst.MaterialLostCount==0&&restartSecond.MaterialLostCount==0&&restartSecond.earnedCoins==24&&wallet.data.coins==26,
                    "Two real paid recovery flights after insolvency complete the basic commission and leave 26 coins plus reusable stock");
                wallet=new ClubProgress(Path.Combine(Path.GetTempPath(),"supply-flight-"+Guid.NewGuid().ToString("N"),"height-career.json"),true);
                wallet.data.coins=10000;wallet.data.owned=catalog.Select(p=>p.id).ToList();wallet.data.stock=catalog.Select(p=>new ClubMaterialStock{id=p.id,count=100}).ToList();
                wallet.data.tutorialSkipped=true;wallet.data.waterRocketHelpIntroduced=true;s.progress=wallet;
                foreach(float fill in new[]{.15f,.3f,.6f})foreach(string gas in new[]{"air","nitrogen","helium"})
                {
                    var design=Design(utility:"U06");design.fill=fill;design.gasId=gas;design.name="Gas audit / "+gas+" / "+fill;
                    var f=await Fly(design);Check(f.materials.propellant==(gas=="air"?0:f.materials.specialGas)&&f.materials.compression==0,"Actual gas receipt matches charged fill and includes ordinary air in operating fee");
                }
                var buffered=await Fly(Design(utility:"U08"));
                Check(buffered.MaterialLossValue<bare.MaterialLossValue&&buffered.MaterialConsumedCount==1&&buffered.events.Any(e=>e.kind=="MATERIAL_CONSUMED"),"A real crush-pad impact consumes one pad and avoids measurable material damage");
                Check(buffered.duration<=8&&buffered.MaterialLostCount==0,"Measured pad flight offers a genuinely faster intact return than the nine-second streamer baseline");
                Check(buffered.landingSpeed>6&&!buffered.SafeRecovery(6),"A crush pad cannot forge a low-speed parachute landing or deployment event");
                var heavyBuffered=await Fly(Design("B09","F04",160,"U08"));
                Check(heavyBuffered.MaterialLostCount>0,"A bounded crush pad cannot make high-energy hard landings immune to damage");
                var burstPad=await Fly(Design(pressure:160,utility:"U08"));
                Check(burstPad.failure=="BOTTLE BURST"&&burstPad.materials.items.First(i=>i.definitionId=="U08").state==MaterialReturn.Recovered,"Pad neither prevents a bottle burst nor consumes itself without ground activation");
                var wrapped=Design(utility:"U07");wrapped.tape="R04";wrapped.name="Consumable wrap / gentle recovery";int wrapBefore=wallet.StockCount("R04");
                var firstWrap=await Fly(wrapped);var secondWrap=await Fly(wrapped);
                Check(firstWrap.MaterialConsumedCount==1&&secondWrap.MaterialConsumedCount==1&&wallet.StockCount("R04")==wrapBefore-2&&secondWrap.MaterialLostCount==0,"Two intact flights consume exactly two installed fibre wraps while returning durable hardware");
                var strong=Design("B02","F04",112,"U07");strong.tape="R01";strong.name="Reusable tape / pressure 112";var normalTape=await Fly(strong);
                strong.tape="R04";strong.name="Fibre wrap / pressure 112";var fibreTape=await Fly(strong);
                Check(normalTape.failure=="BOTTLE BURST"&&fibreTape.failure!="BOTTLE BURST"&&fibreTape.peak>5&&fibreTape.launchSpec.strength>normalTape.launchSpec.strength&&fibreTape.launchMass<normalTape.launchMass,
                    "Disposable fibre wrap buys real pressure tolerance and lower mass than ordinary reusable tape");
                var record=Design("B04","F04",80,"U07");record.gasId="helium";record.tape="R04";record.name="Paid specialist / helium 80 / fibre wrap";
                Board("heavy-recovery");await Fly(record);var paid=await Fly(record);
                Check(paid.materials.propellant>0&&paid.MaterialConsumedCount==1&&paid.SafeRecovery(6),"A specialist craft spends actual propellant and fibre while meeting a heavy recovery objective");
                Board("heavy-recovery");await Fly(record);var paidRepeat=await Fly(record);
                Check(paidRepeat.earnedCoins+paidRepeat.economyReward.grant==ClubEconomyRules.Active.Contract("heavy-recovery").repeatCoins,"A repeat paid specialist commission retains the recurring reward tier");
                Check(errors.Count==0,"No runtime errors in accelerated actual PhysX and inventory settlement");result.passed=true;
            }
            catch(Exception e){result.error=e.ToString();Debug.LogException(e);}
            finally
            {
                try
                {
                    if(s?.bottle){var p=s.bottle.GetComponent<RocketPhysics>();if(p)p.Stop();}
                    if(isolated.IsValid()&&isolated.isLoaded){SceneManager.SetActiveScene(home);foreach(var root in isolated.GetRootGameObjects())SceneManager.MoveGameObjectToScene(root,home);var unload=SceneManager.UnloadSceneAsync(isolated);while(unload!=null&&!unload.isDone)await Task.Yield();}
                    if(panel&&panelParent)panel.transform.SetParent(panelParent,true);if(s){s.enabled=oldEnabled;if(original!=null)s.progress=original;}
                }
                finally{Time.fixedDeltaTime=oldStep;Application.logMessageReceived-=log;Save();SessionState.SetBool("JRC.CareerAudit",false);SessionState.SetBool("JRC.TrialIncome",false);SessionState.SetBool("JRC.Landing25",false);EditorApplication.isPlaying=false;}
            }
        }
    }
}
#endif
