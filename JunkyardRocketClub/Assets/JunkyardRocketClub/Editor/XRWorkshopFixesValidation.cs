#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyWorkshopFixes(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away)
        {
            var club=s.heightWorkshop;var table=s.Tabletop;var wallet=s.progress;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWorkshopFixes"));Directory.CreateDirectory(folder);
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b)&&HeightWorkshopUI.Visible(b),"Action unavailable: "+id,8);
                var button=ui.Buttons[id];int n=ui.Clicks.GetValueOrDefault(id);
                typeof(Clickable).GetMethod("Invoke",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(button.clickable,new object[]{null});await Frames(12);
                check(ui.Clicks.GetValueOrDefault(id)==n+1,"Production UI action fires once: "+id);
            }
            void Last(FlightReport report)=>typeof(WorkshopSession).GetProperty("LastReport").SetValue(s,report);
            void Starter()
            {ui.ClosePopover();s.phase=SessionPhase.Build;if(!club.CanAssemble)club.Back();check(s.RestoreDesign(HeightWorkshop.SupportDesign(s.shop.catalog)),"Standard editable rocket restores");s.ResetDesignHistory();}
            int cards=0;
            foreach(string window in new[]{"goal-open","points","friends-open","ranking-open","collection-open","settings-open"})
            {
                ui.OpenUtility(window);await Frames(24);
                foreach(var card in ui.Popup.Root.Query<Button>(className:"xr-list-card").ToList())
                {if(card.layout.width<=0||card.layout.height<=0)continue;cards++;check(Mathf.Abs(card.resolvedStyle.borderTopLeftRadius-12)<.1f,"List card retains rectangular corners: "+card.name);}
                var ordinary=ui.Popup.Root.Query<Button>().ToList().FirstOrDefault(b=>!b.ClassListContains("xr-list-card")&&b.layout.height>0&&b.layout.width>0);
                if(ordinary!=null)check(Mathf.Abs(ordinary.resolvedStyle.borderTopLeftRadius-Mathf.Min(ordinary.layout.width,ordinary.layout.height)*.5f)<.1f,"Action buttons remain capsules: "+window);
                if(window=="goal-open"||window=="points"){CaptureUsabilityDetail(s,window,ui.Popup.Transform.position,-ui.Popup.Transform.forward*.43f,folder,60);}
                ui.ClosePopover();await Frames(12);
            }
            check(cards>2,"Multiple production list styles were checked");
            await Frames(4);s.feedback.Play("snap",s.buildPosition);int audio=s.feedback.AudioEventCount;s.feedback.UIAudio();
            check(s.feedback.AudioEventCount==audio+1&&s.feedback.LastAudioClip=="ui-tap","A physics sound cannot suppress a UI tap; generated fallback is available");
            var uiAudio=s.feedback.GetComponentsInChildren<AudioSource>().First(a=>a.name=="UI interaction audio");
            check(uiAudio.spatialBlend==0&&uiAudio.isPlaying&&uiAudio.clip.samples>0&&uiAudio.volume>0,"UI taps play through an independent audible 2D channel");
            await Frames(4);audio=s.feedback.AudioEventCount;await Tap("dock-menu");check(s.feedback.AudioEventCount>audio,"Dock button produces its interaction sound");ui.ToggleMenu();await Frames(12);
            // Regression: exact five percent and legacy sub-display pressure values.
            Starter();var design=s.CaptureDesign();design.fill=.30f;design.preparedPressure=34.8f;
            var flight=new FlightReport{missionId="height-club",liquidId="water",completed=true,landed=true,physicsVersion=FlightReport.CurrentPhysicsVersion,peak=8,duration=4,design=design.Copy()};flight.samples.Add(new FlightSample());flight.samples.Add(new FlightSample());
            var advance=typeof(ClubProgress).GetMethod("AdvanceContract",BindingFlags.NonPublic|BindingFlags.Instance);var rule=ClubEconomyRules.Active.Contract("water");
            bool Advance(ClubContract state,FlightReport report)=>(bool)advance.Invoke(wallet,new object[]{state,rule,report,s.shop.catalog});
            var contract=new ClubContract{id="water-regression",kind="water"};check(!Advance(contract,flight)&&contract.progress==1,"First qualifying flight establishes the liquid comparison baseline");
            wallet.data.contracts.Add(contract);wallet.Save();var reloaded=new ClubProgress(wallet.SavePath,true);contract=reloaded.data.contracts.First(c=>c.id==contract.id);
            flight.design.fill=.35f;flight.design.preparedPressure=35.2f;
            check(Advance(contract,flight)&&contract.progress==rule.flights,"Exactly five percent and the same displayed pressure complete a saved liquid comparison");
            contract.progress=1;flight.design.preparedPressure=36;check(!Advance(contract,flight),"A visibly changed pressure cannot complete the comparison");flight.design.preparedPressure=35;flight.design.nozzleMode++;
            check(!Advance(contract,flight),"A changed nozzle cannot complete the comparison");flight.design.nozzleMode--;flight.design.fill=.34f;check(!Advance(contract,flight),"Four percent does not count as five percent");flight.design.fill=.35f;flight.completed=false;check(!Advance(contract,flight),"An incomplete flight cannot complete the comparison");
            var previous=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(flight));previous.completed=true;previous.design.fill=.30f;previous.design.preparedPressure=34.8f;previous.launchSpec.fill=.30f;previous.launchSpec.pressure=34.8f;
            flight.completed=true;flight.launchSpec.fill=.35f;flight.launchSpec.pressure=35.2f;flight.CaptureClubComparison(previous,s.shop.catalog);
            File.WriteAllText(Path.Combine(folder,"research.json"),JsonUtility.ToJson(flight,true)+"\nprevious\n"+JsonUtility.ToJson(previous,true)+"\nrule\n"+JsonUtility.ToJson(HeightCareerRules.Active.research.First(r=>r.id=="water-control"))+"\nchanges\n"+string.Join(",",flight.ChangesFrom(previous,s.shop.catalog)));
            check(flight.comparisonType=="液量"&&HeightCareerRules.Active.research.First(r=>r.id=="water-control").Meets(flight),"The research liquid-comparison task also completes at identical displayed pressure");
            flight.launchSpec.pressure=36;flight.CaptureClubComparison(previous,s.shop.catalog);check(flight.comparisonType==null,"Research rejects changing both pressure and liquid volume");
            // Partial and full destruction use the report's individual material IDs.
            Starter();s.reinforced=true;s.tape=s.shop.catalog.First(d=>d.kind==PartKind.Tape);var fin=s.parts.First(p=>p.attached&&p.definition.kind==PartKind.Fin);string dead=s.MaterialPartId(fin);var ledger=s.CaptureMaterialManifest();foreach(var item in ledger.items)item.state=item.id==dead||item.id=="root-tape"?MaterialReturn.Damaged:MaterialReturn.Recovered;
            var report=new FlightReport{design=s.CaptureDesign(),materials=ledger};Last(report);s.phase=SessionPhase.Result;s.Retry();await Frames(16);
            check(s.bottle&&s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==2&&!fin.attached&&!s.reinforced&&!s.tape,"Return to assembly removes only the damaged fin and preserves healthy mounted parts");
            Starter();ledger=s.CaptureMaterialManifest();foreach(var item in ledger.items)item.state=item.id=="root"?MaterialReturn.Damaged:MaterialReturn.Recovered;report=new FlightReport{design=s.CaptureDesign(),materials=ledger};Last(report);s.phase=SessionPhase.Result;s.Retry();await Frames(16);
            check(!s.bottle&&!s.parts.Any(p=>p.attached),"A destroyed root bottle cannot reappear assembled after retry");
            check(table.Spatial.Materials.Tokens.Sum(t=>t.AssemblyQuantity)==ledger.items.Count(i=>i.id!="root"&&i.state==MaterialReturn.Recovered),"Healthy accessories from a destroyed rocket return as floating materials with their quantities");
            foreach(var token in table.Spatial.Materials.Tokens.ToArray())table.Spatial.Materials.Consume(token);await Frames(4);Starter();
            check(!table.Spatial.Root.GetComponentsInChildren<Collider>(true).Any(c=>c.name.StartsWith("Material surface")),"Obsolete invisible material supports no longer block the assembly workspace");
            foreach(var part in s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).ToArray())s.Detach(part,true);
            var definition=s.shop.catalog.Where(d=>d.kind==PartKind.Fin).OrderByDescending(d=>d.finArea).First();wallet.data.owned.Add(definition.id);
            check(table.Spatial.Materials.ReserveDetached(new[]{definition,definition,definition},out var reserved),"A large three-fin set is available as one material");var pickup=reserved[0];await Frames(16);
            near.selectInput.QueueManualState(false,0);away();await Frames(8);
            for(int n=0;n<3;n++){move(poke.GetAttachTransform(null).position+pickup.GetComponent<Collider>().bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(4);}
            near.selectInput.QueueManualState(true,1);await Until(()=>pickup.Grab.interactorsSelecting.Contains(near),"Native hand cannot select material",6);
            check(pickup.GetComponent<Rigidbody>().isKinematic&&!pickup.GetComponent<Rigidbody>().useGravity,"Held material respects XRI kinematic movement instead of fighting gravity and collisions");
            await Until(()=>table.Spatial.Sockets.Any(socket=>table.Spatial.CanPlace(pickup,socket.Key)),"No fin socket available",6);var socket=table.Spatial.Sockets.First(socket=>table.Spatial.CanPlace(pickup,socket.Key));
            for(int n=0;n<50&&!table.Spatial.SocketReady;n++){move(poke.GetAttachTransform(null).position+(socket.transform.position-pickup.transform.position)*.45f);await Frames(3);}
            check(table.Spatial.SocketReady,"A native held large material reaches its socket without an invisible collision wall");near.selectInput.QueueManualState(false,0);await Frames(3);away();await Frames(18);
            check(s.parts.Count(p=>p.attached&&p.definition.id==definition.id)==3,"Releasing the native grab installs the full three-fin set");
            Starter();wallet.data.stock.Clear();club.Advance();club.SetFill(.30f);club.SetPressure(35);ui.Refresh();await Frames(15);int before=wallet.data.coins;
            await Tap("primary");if(ui.PopoverOpen){check(ui.Popup.Root.Q("modal-body").Query<Label>().ToList().Where(HeightWorkshopUI.Visible).Sum(l=>l.text?.Length??0)<80,"Expense confirmation stays concise");CaptureUsabilityDetail(s,"expense",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.43f,folder,60);await Tap("confirm");}
            await Until(()=>s.phase==SessionPhase.Countdown,"Launch countdown missing",8);s.Vent();await Until(()=>club.CanAddPower,"Cancel did not finish returning to the bench",8);await Frames(10);check(wallet.data.coins==before,"Cancelling countdown does not deduct coins or play a transaction");
            club.SetPressure(35);ui.Refresh();await Frames(6);await Tap("primary");if(ui.PopoverOpen)await Tap("confirm");await Until(()=>s.phase==SessionPhase.Flying,"Rocket did not lift off",12);await Frames(3);
            check(wallet.data.coins<before&&ui.WalletSpending&&s.feedback.LastAudioClip=="ui-spend","Actual liftoff starts the coin deduction count animation and dedicated sound");
            check(ui.DisplayedWalletBalance>=wallet.data.coins&&ui.DisplayedWalletBalance<=before,"Animated balance stays between the old and committed balance");
            await Until(()=>s.phase==SessionPhase.Result,"Flight did not settle",40);await Frames(20);check(s.LastReport.completed&&s.LastReport.inventoryCharged,"A real physics flight still completes and settles its original material transaction");
            var actual=s.LastReport;await Tap("result-edit");await Frames(15);check(!actual.materials.items.Any(i=>i.id=="root"&&(i.state==MaterialReturn.Damaged||i.state==MaterialReturn.Lost))||!s.bottle,"A real flight cannot resurrect a destroyed root on return");
            File.WriteAllText(Path.Combine(folder,"validation-scope.txt"),"Production UI callbacks in background; native XRI tracked-hand near grab and release; real physics flight and inventory settlement. Physical UI fingertip input, headset performance, and speaker listening are deferred. No build.");
        }
    }
}
#endif
