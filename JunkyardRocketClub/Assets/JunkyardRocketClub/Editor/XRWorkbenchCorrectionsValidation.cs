#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class SocketPoseAudit
        {public List<SocketPoseCase> cases=new();}
        [Serializable]sealed class SocketPoseCase
        {public string bottle,part,key;public int quantity;public float positionError,rotationError;}
        static async Task VerifyCatalogSocketPoses(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,string folder)
        {
            var club=s.heightWorkshop;var graph=club.Build;var control=s.Tabletop.Workspace.Controller;var tray=s.Tabletop.Spatial.Materials;var audit=new SocketPoseAudit();
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            var parallel=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);var extension=s.shop.catalog.First(d=>d.ability==ModuleAbility.FinExtension);var fin=s.shop.catalog.First(d=>d.kind==PartKind.Fin);
            string output=Path.Combine(folder,"all-socket-poses.json");
            void Reset(RocketPartDefinition bottle){control.CancelSelection();tray.Clear();s.ClearAssembly();club.Install(bottle,1);}
            void Install(RocketPartDefinition bottle,RocketPartDefinition d,string key,int quantity)
            {
                var previous=d.kind==PartKind.Fin?s.parts.Where(p=>p&&p.attached&&p.definition==d).ToHashSet():null;
                control.BeginAssembly(d,quantity);var expected=control.PreviewPoses(key);var node=control.TargetNode(key);
                bool available=control.Targets().Any(t=>t.key==key);bool installed=available&&control.InstallAt(key);
                var actual=new List<Pose>();
                if(installed)
                {
                    if(node!=null)actual.AddRange(graph.Nodes.Where(n=>n.parentId==node.parentId&&graph.Definition(n)==d).Select(n=>graph.PartFor(n.instanceId)).Where(p=>previous==null||!previous.Contains(p)).Select(p=>new Pose(p.MountPosition,p.assemblyRotation)));
                    else if(d.kind==PartKind.Tape){var seam=s.bottle.transform.Find("Reinforced seam");if(seam)actual.Add(new Pose(seam.localPosition,seam.localRotation));}
                    else actual.AddRange(s.parts.Where(p=>p&&p.attached&&!graph.OwnsPart(p)&&p.definition==d&&(previous==null||!previous.Contains(p))).Select(p=>new Pose(p.MountPosition,p.assemblyRotation)));
                }
                float positionError=0,rotationError=0;
                foreach(var pose in expected)
                {
                    var nearest=actual.OrderBy(a=>Vector3.Distance(a.position,pose.position)).FirstOrDefault();
                    positionError=Mathf.Max(positionError,Vector3.Distance(nearest.position,pose.position));rotationError=Mathf.Max(rotationError,Quaternion.Angle(nearest.rotation,pose.rotation));
                }
                audit.cases.Add(new SocketPoseCase{bottle=bottle.id,part=d.id,key=key,quantity=expected.Count,positionError=positionError,rotationError=rotationError});
                bool ok=installed&&actual.Count==expected.Count&&positionError<.0005f&&rotationError<.1f;
                if(!ok)File.WriteAllText(output,JsonUtility.ToJson(audit,true));
                check(ok,"Socket matches every final mounted pose: "+bottle.id+" / "+d.id+" / "+key+" ×"+expected.Count+" ("+positionError.ToString("F5")+" m, "+rotationError.ToString("F2")+" deg)");
            }
            foreach(var bottle in s.shop.catalog.Where(d=>d.kind==PartKind.Bottle))
            {
                foreach(var d in s.shop.catalog.Where(d=>d.kind!=PartKind.Bottle))
                {
                    Reset(bottle);
                    if(d.ability==ModuleAbility.FinExtension)club.Install(fin,3);
                    if(d.kind==PartKind.Fin)graph.Add(extension,"root");
                    Install(bottle,d,"root",XRPartGeometry.Grouped(d)?3:1);await Frames(1);
                }
                foreach(var d in s.shop.catalog.Where(d=>d.kind!=PartKind.Bottle))
                {
                    string port=HeightBuildGraph.Compatible(bottle,d,"top")?"top":HeightBuildGraph.Compatible(bottle,d,"bottom")?"bottom":"body";
                    if(!HeightBuildGraph.Compatible(bottle,d,port))continue;
                    Reset(bottle);graph.Add(parallel,"root");var bridge=graph.Nodes.First();graph.Add(bottle,bridge.instanceId+"/left");var parent=graph.Nodes.First(n=>graph.Definition(n).kind==PartKind.Bottle);
                    if(d.kind==PartKind.Fin)graph.Add(extension,parent.instanceId+"/body");
                    Install(bottle,d,parent.instanceId+"/"+port,d.kind==PartKind.Fin?3:1);await Frames(1);
                    var mounted=graph.Nodes.First(n=>n.parentId==parent.instanceId&&graph.Definition(n)==d);graph.MoveNode(mounted.instanceId,Vector3.up*.013f);
                    Install(bottle,d,d.kind==PartKind.Fin?parent.instanceId+"/body":"replace:"+mounted.instanceId,1);await Frames(1);
                }
                foreach(var connector in s.shop.catalog.Where(d=>d.kind==PartKind.Connector))
                foreach(string port in connector.ability==ModuleAbility.Parallel?new[]{"left","right"}:new[]{"upper"})
                {
                    Reset(bottle);graph.Add(connector,"root");Install(bottle,bottle,graph.Nodes.First().instanceId+"/"+port,1);await Frames(1);
                }
            }
            foreach(var utility in s.shop.catalog.Where(d=>d.kind==PartKind.Utility))
            {
                control.CancelSelection();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));var bottle=s.bottle.definition;
                Install(bottle,utility,"root",1);check(s.parts.Any(p=>p&&p.attached&&p.definition.kind==PartKind.Nose),"Body utility keeps its valid socket while the nose remains installed: "+utility.id);await Frames(1);
            }
            File.WriteAllText(output,JsonUtility.ToJson(audit,true));check(audit.cases.Count>100,"Audited all catalog accessories against all eight bottles, nested interfaces, moved replacements, fin extensions and connector bottle ports");
        }
        static async Task VerifyNativeGroupRoundtrip(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check,string folder)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            void Restore(){control.CancelSelection();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
            Restore();await Frames(15);var finDefinition=s.parts.First(p=>p&&p.attached&&p.definition.kind==PartKind.Fin).definition;
            var mounted=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(h=>h.Part&&h.Part.definition.kind==PartKind.Fin);
            check(!mounted.IsHoverableBy((IXRHoverInteractor)poke)&&!mounted.IsSelectableBy((IXRSelectInteractor)poke)&&!ui.PopoverOpen,"A fingertip touching a mounted part cannot open a popup before the grab gesture");
            foreach(int quantity in new[]{2,1})
            {
            Restore();club.Install(finDefinition,4-quantity);await Frames(8);var previous=s.parts.Where(p=>p&&p.attached&&p.definition==finDefinition).ToArray();
            control.BeginAssembly(finDefinition,quantity);
            // Before the grip drives the angle, the default pose points into a free gap.
            var localPort=control.TargetLocalPose("root").position;
            check(tray.Dispense(finDefinition),"A "+quantity+"-fin pickup is ready for real native socket release");var pair=tray.Tokens.Single();
            near.StartManualInteraction((IXRSelectInteractable)pair.Grab);await Frames(5);
            check(pair.Grab.isSelected&&table.Spatial.Held==pair,"The native grip remains held while moving the "+quantity+"-fin bundle");
            localPort.y=-s.bottle.definition.height*.25f;
            var port=table.Assembly.Map(s.bottle.transform.TransformPoint(localPort));
            for(int i=0;i<4;i++){move(poke.GetAttachTransform(null).position+port-pair.transform.position);await Frames(5);}
            check(table.Spatial.SocketReady&&table.Spatial.LockedTarget=="root","The held fin group reaches a valid height on the main bottle");
            File.WriteAllText(Path.Combine(folder,"native-bundle-snap-"+quantity+".txt"),"token="+pair.transform.position+" target="+port+" held="+(table.Spatial.Held==pair)+" selected="+pair.Grab.isSelected+" ready="+table.Spatial.SocketReady+" slots="+tray.Count+" sockets="+string.Join(",",table.Spatial.Sockets.Select(x=>x.Key+":"+x.transform.position)));
            near.EndManualInteraction();await Frames(18);away();await Frames(32);
            File.AppendAllText(Path.Combine(folder,"native-bundle-snap-"+quantity+".txt"),"\nafter: token="+(pair?pair.transform.position.ToString():"consumed")+" held="+(table.Spatial.Held==pair)+" released="+(pair&&pair.ReleasedForSocket)+" selected="+(pair&&pair.Grab.isSelected)+" count="+tray.Count+" fins="+s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)+" notice="+s.Notice+" sockets="+string.Join(",",table.Spatial.Sockets.Select(x=>x.Key+" hover="+x.interactablesHovered.Count+" enabled="+x.enabled+" canHover="+(pair&&x.CanHover((IXRHoverInteractable)pair.Grab)))));
            await Until(()=>s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)==4&&table.Spatial.Held==null,"Native socket did not receive the "+quantity+"-fin pickup",8);
            check(previous.All(p=>p.attached)&&tray.Count==0,"Native socket adds "+quantity+" selected fins and keeps the original batch");
            }
            Restore();await Frames(8);club.RemoveCore(PartKind.Fin);var parallel=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);
            club.Build.Add(parallel,"root");var bridge=club.Build.Nodes.First(n=>club.Build.Definition(n)==parallel);club.Build.Add(s.bottle.definition,bridge.instanceId+"/left");
            var parent=club.Build.Nodes.First(n=>club.Build.Definition(n).kind==PartKind.Bottle);club.Build.Add(finDefinition,parent.instanceId+"/body",3);
            var group=club.Build.Nodes.Where(n=>n.parentId==parent.instanceId&&club.Build.Definition(n).kind==PartKind.Fin).ToArray();
            check(control.TryDetachToMaterials(club.Build.PartFor(group[1].instanceId),out var bundle)&&bundle.DetachedNodes.Count==3&&bundle.VisibleQuantity==3&&group.All(n=>club.Build.PartFor(n.instanceId)==null),"Grabbing a child fin detaches its complete sibling group and preserves all three node identities");
            table.Spatial.PickMaterial(bundle);check(control.InstallAt("restore-node")&&group.All(n=>club.Build.PartFor(n.instanceId)),"The complete child fin group returns atomically to its original parent and interfaces");bundle.Complete();table.Spatial.ReleaseMaterial(bundle);await Frames(6);
            Restore();await Frames(10);


        }
        static async Task VerifyFinTapeSwap(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,string folder)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;
            bool desktop=s.rig.desktop,touch=s.rig.touch;
            try
            {
            s.rig.desktop=s.rig.touch=false;
            foreach(var part in s.parts)if(part)part.ResetPresentation();
            var small=s.shop.catalog.First(d=>d.id=="F01");var large=s.shop.catalog.First(d=>d.id=="F02");var tape=s.shop.catalog.First(d=>d.id=="R01");
            foreach(var d in new[]{small,large,tape})if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            control.CancelSelection();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));club.RemoveCore(PartKind.Fin);club.Install(small,1);await Frames(15);
            var old=s.parts.First(p=>p&&p.attached&&p.definition==small);string log=Path.Combine(folder,"fin-tape-swap.txt");File.WriteAllText(log,"");
            void Snapshot(string phase)
            {
                File.AppendAllText(log,"\n"+phase+"\n"+string.Join("\n",s.parts.Where(p=>p).Select(p=>p.instanceNumber+" "+p.definition.id+" attached="+p.attached+" pos="+p.transform.position+" local="+p.assemblyPosition+" parent="+p.transform.parent.name+" visual="+p.Visual.name+" render="+string.Join(",",p.Visual.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+":"+r.gameObject.activeInHierarchy+"/"+r.forceRenderingOff))))+"\ncopies="+string.Join(",",table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>(true).Select(h=>h.Part.definition.id+":"+h.Part.attached))+"\n");
            }
            check(control.TryDetachToMaterials(old,out var removed)&&removed.AssemblyQuantity==1,"The single red small fin detaches into stock");check(!old.Visual.gameObject.activeSelf,"The detached simulation mesh hides in the same frame");await Frames(8);Snapshot("small removed");
            async Task Install(RocketPartDefinition d,int quantity)
            {
                control.BeginAssembly(d,quantity);check(tray.Dispense(d),"Dispense "+d.id+" ×"+quantity);var token=tray.Tokens.Last();table.Spatial.PickMaterial(token);
                check(control.InstallAt("root"),"Install "+d.id+" ×"+quantity);token.Complete();table.Spatial.ReleaseMaterial(token);await Frames(15);
            }
            await Install(large,3);Snapshot("large fins installed");await Install(tape,1);Snapshot("tape installed");
            check(removed&&removed.GetComponentsInChildren<Renderer>().Any(r=>r.gameObject.activeInHierarchy&&!r.forceRenderingOff),"The detached small fin remains visible as the real material-area pickup");
            check(s.parts.Where(p=>p&&!p.attached&&!p.flightDetached&&!p.IsHeld).All(p=>!p.Visual.gameObject.activeInHierarchy),"Parked simulation parts and the unused tape roll stay hidden during MR assembly");
            var bottleCopy=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(h=>h.Part==s.bottle).transform;var band=bottleCopy.Find("Reinforced seam");
            File.AppendAllText(log,"band="+(band?band.localPosition.ToString():"missing")+" expected="+new Vector3(0,-.08f,0)+"\n");
            CaptureUsabilityDetail(s,"08-fin-swap-tape-assembly",bottleCopy.position,table.Layout.playSpaceAnchor.rotation*new Vector3(.32f,.22f,-.42f),folder,50);
            bool bandCorrect=band&&Vector3.Distance(band.localPosition,Vector3.down*.08f)<.0001f;
            club.Advance();await Until(()=>club.CanAddPower,"Power after fin/tape swap",6);club.SetFill(.3f);club.SetPressure(70);club.Advance();await Until(()=>s.phase==SessionPhase.Countdown,"Countdown after fin/tape swap",12);await Frames(10);Snapshot("countdown");
            var flight=table.Flights.Single();var root=flight.PresentationRoot;
            File.AppendAllText(log,"tracks="+string.Join(",",flight.Clip.tracks.Select(t=>t.id+":"+t.definitionId+":"+t.partId))+"\nflightObjects="+string.Join(",",root.GetComponentsInChildren<Transform>(true).Select(t=>t.name))+"\n");
            CaptureUsabilityDetail(s,"09-fin-swap-tape-flight",flight.MarkerPosition,table.Layout.playSpaceAnchor.rotation*new Vector3(.18f,.12f,-.24f),folder,45);
            check(bandCorrect,"Tape stays on the bottle after a single small-fin to three large-fin swap");
            check(flight.Clip.tracks.All(t=>t.definitionId!=small.id)&&flight.Clip.tracks.Count(t=>t.definitionId==large.id)==3,"Flight recording contains only the three installed large fins");
            check(!old.attached&&old.Visual.GetComponentsInChildren<Renderer>(true).All(r=>!r.gameObject.activeInHierarchy||r.forceRenderingOff),"The detached simulation fin cannot reappear beside the flying rocket");
            check(!root.GetComponentsInChildren<Transform>(true).Any(t=>t.name.Contains(small.title)),"The flight presenter does not recreate the removed small fin");
            await Until(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Launch after fin/tape swap",10);await Frames(8);Snapshot("after liftoff");
            check(s.parts.Where(p=>p&&!p.attached&&!p.flightDetached&&!p.IsHeld).All(p=>!p.Visual.gameObject.activeInHierarchy),"Loose simulation fins and tape remain hidden after liftoff in headset mode");
            }
            finally{s.rig.desktop=desktop;s.rig.touch=touch;}
        }
        static void InvokeAuditButton(Button button)=>typeof(Clickable).GetMethod("Invoke",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});
        [Serializable]sealed class MRParityReview
        {public List<string> passed=new();public List<string> findings=new();}
        static async Task VerifyMRParityReview(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRParityReview"));Directory.CreateDirectory(folder);var report=new MRParityReview();
            void Save()=>File.WriteAllText(Path.Combine(folder,"review.json"),JsonUtility.ToJson(report,true));
            void Record(bool ok,string text){(ok?report.passed:report.findings).Add(text);Save();}
            var club=s.heightWorkshop;var graph=club.Build;var control=s.Tabletop.Workspace.Controller;var palette=s.Tabletop.Workspace.UI.ActivePalette;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            control.CancelSelection();s.Tabletop.Spatial.Materials.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(12);
            ui.OpenUtility("settings-open");await Frames(15);Record(ui.MobileWindows.SharedRoot.ClassListContains("club-controls"),"Shared windows load the mobile control skin");
            bool handed=s.progress.data.uiLeftHanded,contrast=s.progress.data.uiHighContrast;
            s.progress.data.uiLeftHanded=true;s.progress.data.uiHighContrast=true;ui.MobileWindows.Refresh();await Frames(3);
            Record(ui.MobileWindows.SharedRoot.Q("height-hud").ClassListContains("left-handed")&&ui.MobileWindows.SharedRoot.Q("height-hud").ClassListContains("high-contrast"),"Shared windows apply the same saved preference classes as mobile");
            s.progress.data.uiLeftHanded=handed;s.progress.data.uiHighContrast=contrast;ui.MobileWindows.Refresh();ui.Refresh();
            ui.SaveDesign();await Frames(15);var save=ui.Buttons.GetValueOrDefault("library-save");
            Record(save!=null&&Vector4.Distance(save.resolvedStyle.backgroundColor,palette.Resolve(XRUIColorRole.Action,contrast,false))<.001f,"Mobile save primary action retains its accent role");
            Record(ui.Popup.Root.Q<TextField>("library-name")!=null&&ui.Popup.Root.Q("modal-actions")!=null,"Save uses the complete mobile name field and action footer");ui.ClosePopover();
            club.Library.SaveAs("窗口对齐检查方案");ui.OpenUtility("collection-open");await Frames(15);
            var card=ui.Popup.Root.Q(className:"blueprint-card");var selected=ui.Popup.Root.Query<VisualElement>(className:"blueprint-card").ToList().FirstOrDefault(e=>e.ClassListContains("selected"));
            Record(selected!=null&&Vector4.Distance(selected.Q<Label>(className:"blueprint-name").resolvedStyle.color,palette.Resolve(XRUIColorRole.WindowText,contrast,false))<.001f,"Outlined selected blueprint cards keep readable normal text");
            Record(selected!=null&&Vector4.Distance(selected.resolvedStyle.borderLeftColor,palette.Resolve(XRUIColorRole.Action,contrast,false))<.001f,"Blueprint selection keeps the mobile accent outline");ui.ClosePopover();
            ui.Information("信息检查","正文来自共用窗口内容。");await Frames(15);Record(ui.Popup.Root.Q("modal-dialog")!=null&&ui.Buttons.ContainsKey("modal-close"),"Information uses the mobile dialog and explicit return action");Record(ui.Popup.Root.Q<ScrollView>("modal-body")?.contentViewport.layout.height>=16,"Information body stays visible above its footer");ui.ClosePopover();
            ui.Confirm("确认检查","确认前保持当前设计。",()=>{});await Frames(15);Record(ui.Popup.Root.Q("modal-dialog")!=null&&ui.Popup.Root.Q("modal-actions")?.Query<Button>().ToList().Count==2,"Confirmation uses the mobile two-action footer");ui.ClosePopover();
            ui.OpenUtility("points");await Frames(15);Record(ui.Popup.Root.Q("club-page-0")!=null,"Wallet opens the existing mobile journey and rewards page");ui.ClosePopover();
            foreach(string id in new[]{"settings-open","goal-open","collection-open","friends-open","ranking-open"})
            {ui.OpenUtility(id);await Frames(12);Record(ui.Popup==null?false:ui.MobileWindows.SharedWindowOpen,"Production mobile window opens: "+id);ui.ClosePopover();}
            // A live root-bottle replacement must refit the already installed graph.
            s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));club.RemoveCore(PartKind.Nose);
            var connector=s.shop.catalog.First(d=>d.ability==ModuleAbility.Serial);var childBottle=s.shop.catalog.Where(d=>d.kind==PartKind.Bottle&&HeightMatchRules.Allows(d)).OrderByDescending(WorkshopPolishedArt.BottleRadius).First();
            graph.Add(connector,"root");var bridge=graph.Nodes.First();graph.Add(childBottle,bridge.instanceId+"/upper");var parent=graph.Nodes.First(n=>graph.Definition(n).kind==PartKind.Bottle);
            var tape=s.shop.catalog.First(d=>d.id=="R01");graph.Add(tape,parent.instanceId+"/body");var extension=s.shop.catalog.First(d=>d.ability==ModuleAbility.FinExtension);graph.Add(extension,parent.instanceId+"/body");graph.Add(s.shop.catalog.First(d=>d.kind==PartKind.Fin),parent.instanceId+"/body",3);club.Install(tape,1);
            ui.Installed(graph.PartFor(bridge.instanceId));await Frames(12);Record(!ui.Buttons.ContainsKey("part-timing"),"Ordinary connectors do not expose invented automatic-timing controls");ui.ClosePopover();
            var valve=s.shop.catalog.First(d=>d.ability==ModuleAbility.DelayValve);graph.ReplaceNode(bridge.instanceId,valve);ui.Installed(graph.PartFor(bridge.instanceId));await Frames(12);InvokeAuditButton(ui.Buttons["part-timing"]);await Frames(12);
            var delay=ui.Popup.Root.Q<Slider>("stage-delay");Record(delay!=null&&delay.showInputField&&delay.ClassListContains("club-value-slider")&&ui.Popup.Root.Q<Slider>("stage-time")==null&&!ui.Buttons.ContainsKey("stage-split"),"Delay valves retain the mobile delay value control without separation controls");
            delay.value=1.26f;InvokeAuditButton(ui.Buttons["stage-apply"]);Record(Mathf.Abs(graph.Nodes.First(n=>n.instanceId==bridge.instanceId).delay-1.3f)<.001f&&!ui.PopoverOpen,"Timing saves at the mobile tenth-second precision");
            graph.ReplaceNode(bridge.instanceId,s.shop.catalog.First(d=>d.ability==ModuleAbility.Separation));ui.Installed(graph.PartFor(bridge.instanceId));await Frames(12);InvokeAuditButton(ui.Buttons["part-timing"]);await Frames(12);
            var start=ui.Popup.Root.Q<Slider>("stage-delay");var split=ui.Popup.Root.Q<Slider>("stage-time");start.value=2;split.value=.5f;InvokeAuditButton(ui.Buttons["stage-apply"]);
            Record(ui.PopoverOpen&&ui.Popup.Root.Q<Label>("timing-message").text.Contains("0.2"),"Timing reports the original mobile validation instead of silently failing");
            split.value=2.2f;InvokeAuditButton(ui.Buttons["stage-split"]);InvokeAuditButton(ui.Buttons["stage-apply"]);Record(!ui.PopoverOpen&&Mathf.Abs(graph.Nodes.First(n=>n.instanceId==bridge.instanceId).separation-2.2f)<.001f,"Valid separation timing applies through the production graph");graph.ReplaceNode(bridge.instanceId,connector);
            var replacement=s.shop.catalog.Where(d=>d.kind==PartKind.Bottle&&HeightMatchRules.Allows(d)&&d!=s.bottle.definition).OrderByDescending(d=>d.height).First();Record(club.Install(replacement,1),"Root bottle can be replaced while keeping its child graph");await Frames(8);
            foreach(var node in graph.Nodes)
            {var actual=graph.PartFor(node.instanceId);Record(Vector3.Distance(actual.assemblyPosition,graph.Position(node))<.0001f&&Vector3.Distance(actual.transform.localPosition,graph.NodeMountPosition(node))<.0001f,"Existing child refits after root replacement: "+graph.Definition(node).id);}
            // Refit explicitly here so the independent replay check still runs on a broken baseline.
            graph.Restore(graph.Capture());await Frames(5);
            var parts=s.parts.Where(p=>p&&p.attached).ToArray();var origin=s.bottle.transform.position;
            var clip=new HeightMatchReplay{rootTape=tape.id,runId="read-only-parity",inputHash=new string('a',64),duration=1,score=0,peak=0};
            clip.tracks=parts.Select((p,i)=>HeightMatchTrack.Capture(s,p,p==s.bottle?"root":"audit-"+i)).ToArray();
            HeightMatchPose[] Poses()=>parts.Select(p=>new HeightMatchPose{position=p.transform.position-origin,rotation=p.transform.rotation,visible=true}).ToArray();
            clip.frames.Add(new HeightMatchFrame{time=0,poses=Poses()});clip.frames.Add(new HeightMatchFrame{time=1,poses=Poses()});
            bool wire=true;try
            {
                var decoded=HeightMatchReplayCodec.Decode(HeightMatchReplayCodec.Encode(clip));
                wire=decoded.rootTape==clip.rootTape&&decoded.tracks.Length==clip.tracks.Length&&decoded.tracks.Zip(clip.tracks,(a,b)=>a.parentDefinitionId==b.parentDefinitionId&&Mathf.Abs(a.mountHeight-b.mountHeight)<.00001f&&Mathf.Abs(a.mountRadius-b.mountRadius)<.00001f).All(x=>x);clip=decoded;
            }catch(System.IO.InvalidDataException e){wire=false;Record(false,"Replay roundtrip failed: "+e.Message);}
            Record(wire,"Attachment geometry survives the production replay codec");var recordedBounds=new Dictionary<string,Bounds>();
            using(var flight=new XRTabletopFlight(s,s.Tabletop.Board,"remote-parity","只读回放检查",clip,-1,Color.white))
            {
                Record(flight.PresentationRoot.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Reinforced seam"),"Remote replay shows the authoritative root reinforcement");
                foreach(int i in Enumerable.Range(0,parts.Length).Where(i=>parts[i].definition.kind==PartKind.Tape||parts[i].definition.ability==ModuleAbility.FinExtension))
                {
                    var rendered=flight.PresentationRoot.Find("Recorded part "+clip.tracks[i].id);var expected=new GameObject("Expected recorded attachment");XRPartGeometry.CreateMounted(parts[i],s,expected.transform);
                    var actualBounds=XRPartGeometry.BoundsIn(rendered.gameObject,rendered);var expectedBounds=XRPartGeometry.BoundsIn(expected,expected.transform);
                    Record(Vector3.Distance(actualBounds.center,expectedBounds.center)<.0001f&&Vector3.Distance(actualBounds.size,expectedBounds.size)<.0001f,"Remote mounted accessory uses its recorded parent geometry: "+parts[i].definition.id);recordedBounds[clip.tracks[i].id]=expectedBounds;UnityEngine.Object.Destroy(expected);
                }
            }
            bool valid=true;try{HeightMatchReplayCodec.Validate(clip);}catch(System.IO.InvalidDataException e){valid=false;Record(false,"Valid recorded geometry rejected: "+e.Message);}Record(valid,"Valid attachment-context replay passes codec validation");
            var changed=s.shop.catalog.First(d=>d.kind==PartKind.Bottle&&HeightMatchRules.Allows(d)&&d!=childBottle);graph.ReplaceNode(parent.instanceId,changed);club.RemoveCore(PartKind.Tape);await Frames(5);
            using(var historical=new XRTabletopFlight(s,s.Tabletop.Board,"solo","历史回放检查",clip,-1,Color.white))
            {
                Record(historical.PresentationRoot.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Reinforced seam"),"Historical replay retains its own root tape after the current design changes");
                foreach(var entry in recordedBounds){var rendered=historical.PresentationRoot.Find("Recorded part "+entry.Key);var bounds=XRPartGeometry.BoundsIn(rendered.gameObject,rendered);Record(Vector3.Distance(bounds.center,entry.Value.center)<.0001f&&Vector3.Distance(bounds.size,entry.Value.size)<.0001f,"Historical attachment ignores the current parent geometry: "+entry.Key);}
            }
            string old=clip.tracks[0].parentDefinitionId;clip.tracks[0].parentDefinitionId="unknown-parent";bool rejected=false;
            try{HeightMatchReplayCodec.Validate(clip);}catch(System.IO.InvalidDataException){rejected=true;}finally{clip.tracks[0].parentDefinitionId=old;}
            Record(rejected,"Replay rejects invalid parent geometry metadata");
            Save();check(report.findings.Count==0,"MR lifecycle and mobile-window parity review: "+report.passed.Count+" checks passed; "+report.findings.Count+" findings");
        }
        static async Task VerifyWorkbenchCorrections(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWorkbenchCorrections"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var club=s.heightWorkshop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;
            if(UnityEditor.SessionState.GetBool("JRC.XR.AvatarsOnly",false)){await VerifyXRAvatars(s,ui,poke,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.AssemblyGoalOnly",false)){await VerifyAssemblyGoalUI(s,ui,poke,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.LightingOnly",false)){await VerifyTabletopLighting(s,ui,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.ReplacementCuesOnly",false)){await VerifyReplacementCues(s,ui,poke,near,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.GrabRecycleOnly",false)){await VerifyGrabRecycle(s,ui,poke,near,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.NativeRecoveryOnly",false)){await VerifyNativeRecovery(s,ui,poke,near,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.PartApproachOnly",false)){await VerifyPartApproach(s,ui,poke,near,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.SurfacePolishOnly",false)){await VerifySurfacePolish(s,ui,near,move,away,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.ParityReviewOnly",false)){await VerifyMRParityReview(s,ui,check);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.TapeSwapOnly",false)){await VerifyFinTapeSwap(s,ui,check,folder);return;}
            if(UnityEditor.SessionState.GetBool("JRC.XR.BundleOnly",false)){await VerifyNativeGroupRoundtrip(s,ui,poke,near,move,away,check,folder);return;}
            void Restore(){control.CancelSelection();ui.ClosePopover();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
            Restore();await Frames(18);
            check(tray.Tray&&tray.Tray.GetComponent<MeshFilter>().sharedMesh.vertexCount>16&&!tray.Tray.GetComponent<Renderer>().forceRenderingOff&&tray.Tray.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").a<=.1f&&tray.Tray.GetComponent<Renderer>().sharedMaterial.GetFloat("_ZWrite")==0,"Material area is represented by a visible rounded white tabletop plate with at least 90 percent transparency and no depth writing");
            var outline=tray.Tray.Find("Material tray · solid white outline");check(outline&&outline.GetComponent<MeshRenderer>().sharedMaterial.color==Color.white&&outline.GetComponent<Collider>()==null,"Material area has a continuous opaque white rounded outline without a competing collider");
            check(Mathf.Approximately(tray.Tray.GetComponent<MeshFilter>().sharedMesh.bounds.size.x,tray.Tray.GetComponent<MeshFilter>().sharedMesh.bounds.size.y)&&s.GetComponentsInChildren<WorkshopLiquidContainer>(true).All(c=>!c.gameObject.activeInHierarchy),"Right-side material area is square and legacy liquid bottles are hidden");
            var finDefinition=s.parts.First(p=>p&&p.attached&&p.definition.kind==PartKind.Fin).definition;
            foreach(int quantity in new[]{1,2,3,4})
            {
                tray.Clear();control.BeginAssembly(finDefinition,quantity);check(tray.Dispense(finDefinition),"Can dispense the selected "+quantity+" fin bundle");
                var token=tray.Tokens.Single();check(token.AssemblyQuantity==quantity&&token.VisibleQuantity==quantity&&tray.Count==quantity,"Tray displays and counts exactly "+quantity+" selected fins");
                if(quantity==2||quantity==4){await Frames(3);CaptureUsabilityDetail(s,quantity==2?"05-two-fin-group":"06-four-fin-group",tray.PickupPoint,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.48f,-.28f),folder,55);}
            }
            Restore();await Frames(8);
            var sample=s.shop.catalog.First(d=>d.kind==PartKind.Nozzle&&s.progress.Owns(d));
            for(int i=0;i<XRDesktopMaterials.Capacity;i++)check(tray.Dispense(sample),"Material slot "+(i+1)+" can be allocated");
            check(tray.Count==10&&!tray.Dispense(sample)&&tray.Count==10,"The eleventh component is rejected without creating an extra token");
            var fin=s.parts.First(p=>p&&p.attached&&p.definition.kind==PartKind.Fin);string before=JsonUtility.ToJson(s.CaptureDesign());
            check(!control.TryDetachToMaterials(fin,out _)&&fin.attached&&JsonUtility.ToJson(s.CaptureDesign())==before,"A full tray blocks detachment and leaves the assembled design unchanged");
            tray.Clear();for(int i=0;i<8;i++)tray.Dispense(sample);check(!control.TryDetachToMaterials(fin,out _)&&fin.attached&&tray.Count==8,"Two free slots cannot partially detach a three-fin bundle");
            tray.Clear();check(control.TryDetachToMaterials(fin,out var returned)&&!fin.attached&&returned.ReturnToMaterialArea,"The complete core fin group detaches into one reserved material-area bundle");
            check(s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)==0&&returned.AssemblyQuantity==3&&returned.VisibleQuantity==3&&tray.Count==3,"Removing a fin removes all three together and shows all three pieces in the tray");
            returned.transform.position=tray.PickupPoint+Vector3.down*2;await Frames(2);returned.ReturnHome();check(tray.Contains(returned.transform.position),"A removed component has a reserved home inside the material area");
            returned.ReturnHome();table.Spatial.PickMaterial(returned);await Frames(4);
            check(control.Targets().Any(t=>t.key=="core-return")&&control.InstallAt("core-return"),"A removed fin group can return to its original mounting positions");
            returned.Complete();table.Spatial.ReleaseMaterial(returned);await Frames(8);
            check(s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)==3,"Returning the bundle reinstalls the complete three-fin group");
            Restore();await Frames(18);if(ui.QuickDetachMode)ui.ToggleQuickDetach();await Frames(2);
            check(!ui.QuickDetachMode&&!ui.PopoverOpen,"Direct grab needs no quick-detach toggle or confirmation popup");
            fin=s.parts.First(p=>p&&p.attached&&p.definition.kind==PartKind.Fin);var handle=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(p=>p.Part==fin);
            move(handle.transform.position+table.Layout.playSpaceAnchor.up*.025f);await Frames(5);
            handle.interactionManager.SelectEnter((IXRSelectInteractor)near,(IXRSelectInteractable)handle);
            var held=table.Spatial.Held;check(held&&!fin.attached&&held.Grab.interactorsSelecting.Contains(near)&&!ui.PopoverOpen,"A native XRI grab detaches the mounted part directly and transfers the same hand to the loose token");
            var areaHome=held.transform.position;held.transform.position=tray.PickupPoint+new Vector3(1,.6f,0);held.GetComponent<Rigidbody>().position=held.transform.position;
            held.Grab.interactionManager.SelectExit((IXRSelectInteractor)near,(IXRSelectInteractable)held.Grab);away();await Frames(60);
            check(!held.Grab.isSelected&&tray.Contains(held.transform.position)&&table.Spatial.Held==null,"Discarding a detached component automatically returns it to the material tray after release");
            Restore();await Frames(18);handle=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(p=>p.Part&&p.Part.attached&&p.Part.definition.kind==PartKind.Fin);
            move(handle.transform.position+table.Layout.playSpaceAnchor.up*.025f);await Frames(3);handle.interactionManager.SelectEnter((IXRSelectInteractor)near,(IXRSelectInteractable)handle);held=table.Spatial.Held;check(held,"Another installed part can be freely grabbed after the previous return");
            held.transform.position=tray.PickupPoint+Vector3.up*.03f;held.GetComponent<Rigidbody>().position=held.transform.position;held.Grab.interactionManager.SelectExit((IXRSelectInteractor)near,(IXRSelectInteractable)held.Grab);away();await Frames(60);
            check(tray.Contains(held.transform.position)&&table.Spatial.Held==null,"Dropping a detached component over the tray also returns it to its allocated home");
            Restore();await Frames(15);
            // Root and nested bottle bands must be fitted, not a pickup roll or a solid disk.
            var tape=s.shop.catalog.First(d=>d.kind==PartKind.Tape);if(!s.progress.data.owned.Contains(tape.id))s.progress.data.owned.Add(tape.id);
            check(club.Install(tape,1)&&s.reinforced,"Production tape installation succeeds");await Frames(15);
            var rootCopy=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(h=>h.Part==s.bottle).transform;
            check(rootCopy.Find("Reinforced seam")!=null,"Applied root reinforcement is carried into the MR assembly presentation");
            foreach(var bottle in s.shop.catalog.Where(d=>d.kind==PartKind.Bottle))
            {
                var holder=new GameObject("Tape fit fixture "+bottle.id);var band=WorkshopPolishedArt.AppliedReinforcement(bottle,holder.transform);var vertices=band.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;var meshTransform=band.GetComponentInChildren<MeshFilter>().transform;
                var shell=WorkshopPolishedArt.Bottle(bottle,holder.transform).transform.Find("PET shell");var shape=shell.GetComponent<MeshFilter>().sharedMesh;
                using var meshData=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(shape);using var readVertices=new Unity.Collections.NativeArray<Vector3>(meshData[0].vertexCount,Unity.Collections.Allocator.Temp);meshData[0].GetVertices(readVertices);
                var profile=readVertices.ToArray().GroupBy(v=>Mathf.RoundToInt(v.y*100000)).Select(g=>new Vector2(g.Average(v=>v.y)*bottle.height,g.Max(v=>new Vector2(v.x,v.z).magnitude)*WorkshopPolishedArt.BottleRadius(bottle))).OrderBy(v=>v.x).ToArray();
                float Radius(float y){int k=Array.FindIndex(profile,v=>v.x>=y);if(k<=0)return profile[0].y;return Mathf.Lerp(profile[k-1].y,profile[k].y,Mathf.InverseLerp(profile[k-1].x,profile[k].x,y));}
                float largestGap=0,deepest=0;foreach(var v in vertices){var point=holder.transform.InverseTransformPoint(meshTransform.TransformPoint(v));float gap=new Vector2(point.x,point.z).magnitude-Radius(point.y);largestGap=Mathf.Max(largestGap,gap);deepest=Mathf.Min(deepest,gap);}
                check(largestGap<.0035f&&deepest>-.0015f,"Tape follows the actual PET shell profile without floating or cutting through: "+bottle.id+" (gap "+largestGap.ToString("F4")+")");UnityEngine.Object.Destroy(holder);
            }
            var bottleBounds=WorkshopArt.VisibleModelBounds(rootCopy.gameObject);var nosePart=s.parts.First(p=>p&&p.attached&&p.definition.kind==PartKind.Nose);var noseHandle=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(h=>h.Part==nosePart);
            var bottleVisual=rootCopy.Cast<Transform>().First(t=>t.name.StartsWith("Visual "));var shellBounds=WorkshopArt.VisibleModelBounds(bottleVisual.gameObject);var noseBounds=WorkshopArt.VisibleModelBounds(noseHandle.gameObject);
            File.WriteAllText(Path.Combine(folder,"mount-poses.txt"),"inspection="+s.inspection?.IsOpen+"\n"+string.Join("\n",s.parts.Where(p=>p&&p.attached).Select(p=>p.definition.id+" pose="+p.assemblyPosition+" local="+p.transform.localPosition+" root="+p.transform.position))+"\nbottle="+shellBounds+" nose="+noseBounds);
            check(Mathf.Abs(noseBounds.min.y-shellBounds.max.y)<.004f,"Installed nose connection face touches the bottle top without an exploded-view offset");
            CaptureUsabilityDetail(s,"01-fitted-tape",table.Layout.assemblyAnchor.position+Vector3.up*.09f,table.Layout.playSpaceAnchor.rotation*new Vector3(.25f,.15f,-.32f),folder,50);
            tray.Clear();control.CancelSelection();ui.ClosePopover();await Frames(10);
            var ring=ui.Surfaces.SelectMany(p=>p.Root.Query<XRToolkitRing>().ToList()).Single();var plane=ui.Surfaces.Single(p=>p.Root.Contains(ring));
            check(ring.ContainsPoint(new Vector2(275,275))&&ring.ContainsPoint(new Vector2(180,275))&&!ring.ContainsPoint(Vector2.zero),"The entire assembly disk, including its centre, is a rotation target while the outer square corners are excluded");
            Vector3 Point(Vector2 p)=>plane.Transform.TransformPoint(new Vector3((p.x-275)/500,(275-p.y)/500,0));
            var start=new Vector2(170,275);var normal=-plane.Transform.forward;float yaw=table.Assembly.ViewYaw;
            move(Point(start)+normal*.06f);await Frames(18);for(int i=0;i<=15;i++){move(Point(start)+normal*Mathf.Lerp(.04f,-.004f,i/15f));await Frames(2);}
            for(int i=0;i<=20;i++){move(Point(start+new Vector2(0,i*2))-normal*.004f);await Frames(2);}move(Point(start+new Vector2(0,40))+normal*.06f);await Frames(8);away();
            check(Mathf.Abs(Mathf.DeltaAngle(yaw,table.Assembly.ViewYaw))>3,"A real native fingertip drag inside the disk rotates the rocket, not only the rim");
            check(Mathf.Abs(XRToolkitRing.RotationDelta(new Vector2(275,275),new Vector2(279,275)))<5,"Crossing the exact centre produces a bounded rotation instead of an angle singularity");
            Restore();await Frames(8);CaptureUsabilityDetail(s,"02-white-material-tray",tray.PickupPoint,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.42f,-.24f),folder,55);
            check(Mathf.Approximately(ring.Fill().a,.02f),"The assembly disk fill is 98 percent transparent");
            float originalScale=s.progress.data.uiScale;
            foreach(float scale in new[]{1f,1.5f})
            {
                s.progress.data.uiScale=scale;ui.Refresh();await Frames(10);
                var frame=table.Layout.playSpaceAnchor;
                float trayLeft=frame.InverseTransformPoint(tray.Tray.TransformPoint(Vector3.left*(XRDesktopMaterials.Side*.5f))).x;
                float diskRight=frame.InverseTransformPoint(plane.Transform.TransformPoint(Vector3.right*(XRToolkitRing.InteractionRadius/500))).x;
                check(trayLeft-diskRight>=XRDesktopMaterials.AssemblyGap-.0001f,"Material tray stays at least 35 mm outside the whole interactive rotation disk at UI scale "+scale.ToString("F2"));
                var centre=(tray.Tray.position+table.Layout.assemblyAnchor.position)*.5f;
                CaptureUsabilityDetail(s,scale==1?"03-separated-tray-dashed-ring":"04-separated-tray-scale150",centre,frame.rotation*new Vector3(0,.70f,-.48f),folder,60);
            }
            s.progress.data.uiScale=originalScale;ui.Refresh();
            Restore();await Frames(8);
            var cancel=ui.Buttons["countdown-cancel"];check(!cancel.ClassListContains("control")&&cancel.Q(className:"interaction-sheen")==null&&cancel.resolvedStyle.backgroundColor.a==0,"Countdown has no square background, hover sheen or control frame");
            ui.EnsureMaterialsVisible();await Frames(90);control.Inspect(finDefinition);await Frames(30);var tag=ui.Popup;
            check(tag!=null&&tag.Source!=null&&tag.Document.GetComponent<XRToolkitTagTether>(),"Item tooltip remains attached to its real source item");
            var sourcePlane=ui.Surfaces.First(x=>x.Root.Contains(tag.Source));sourcePlane.Root.style.display=DisplayStyle.None;await Frames(4);
            check(!ui.MaterialPopover&&!HeightWorkshopUI.Visible(tag.Root),"Hiding an item immediately hides its tooltip and tether");sourcePlane.Root.style.display=DisplayStyle.Flex;
            control.Inspect(finDefinition);await Frames(20);var closingTag=ui.Popup;ui.ClosePopover();sourcePlane.Root.style.display=DisplayStyle.None;await Frames(2);
            check(closingTag!=null&&!HeightWorkshopUI.Visible(closingTag.Root),"An already-dismissing tooltip also disappears immediately when its item hides");sourcePlane.Root.style.display=DisplayStyle.Flex;
            await VerifyCatalogSocketPoses(s,ui,check,folder);Restore();await Frames(10);
            await VerifyNativeGroupRoundtrip(s,ui,poke,near,move,away,check,folder);
        }
    }
}
#endif
