#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyAssemblyGoalUI(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;var head=s.rig.view.transform;var headPose=new Pose(head.position,head.rotation);float oldScale=s.progress.data.uiScale;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRAssemblyGoals"));Directory.CreateDirectory(folder);
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            void Restore(){away();control.CancelSelection();ui.ClosePopover();tray.Clear();if(club.CanAddPower)club.Back();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));ui.Refresh();}
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&b.panel!=null&&ui.IsReady(b),"Unavailable goal UI button "+id,5);await Frames(6);var button=ui.Buttons[id];var scroll=button.GetFirstAncestorOfType<ScrollView>();if(scroll!=null){scroll.ScrollTo(button);await Frames(8);}
                var surface=ui.Surfaces.First(p=>p.Root.Contains(button));var point=ui.ButtonWorldPoint(id);var normal=-surface.Transform.forward;int count=ui.Clicks.GetValueOrDefault(id);
                move(point+normal*.07f);await Frames(16);for(int i=0;i<=16;i++){move(point+normal*Mathf.Lerp(.05f,-.008f,i/16f));await Frames(2);}move(point+normal*.025f);await Frames(14);away();await Frames(8);check(ui.Clicks.GetValueOrDefault(id)==count+1,"A native fingertip activates "+id+" once with the passive goal tag present");
            }
            try
            {
                Restore();await Frames(30);
                check(!ui.Buttons.ContainsKey("dock-detach")&&!ui.Surfaces.Any(p=>p.Root.name=="dock-detach-plane"),"The quick-detach button and its interaction surface are removed");
                var ids=new[]{"primary","dock-materials","dock-menu","points"};var frame=table.Layout.playSpaceAnchor;var origin=table.Layout.assemblyAnchor.position;
                var points=ids.Select(id=>frame.InverseTransformDirection(ui.ButtonWorldPoint(id)-origin)).ToArray();check(points.Zip(points.Skip(1),(a,b)=>a.x<b.x).All(x=>x)&&Mathf.Abs(points[0].x+points[3].x)<.002f&&Mathf.Abs(points[1].x+points[2].x)<.002f,"Four dock controls are centered, with coins last in the same row");
                var tip=ui.AssemblyGoalTip;check(tip!=null&&tip.Visible&&tip.Passive&&!tip.InputReady&&!tip.Document.GetComponent<Collider>().enabled&&tip.Root.Query<Button>().ToList().Count==0,"The current-goal tag is visible and passive with no clickable controls or collider");
                check(tip.Root.Q<XRToolkitPriceTag>().RightEyelet&&ui.AssemblyGoalTether.enabled&&ui.AssemblyGoalTether.positionCount==25,"The left goal tag uses a right-hand eyelet and a soft disk tether");
                foreach(float scale in new[]{1f,1.25f,1.5f})
                {
                    s.progress.data.uiScale=scale;ui.Refresh();await Frames(8);var ring=ui.Surfaces.First(p=>p.Root.name=="rotation-ring");var p=frame.InverseTransformDirection(tip.Transform.position-ring.Transform.position);float radius=XRToolkitRing.TabletopRadius(scale);
                    check(p.x<-radius-.03f&&Vector3.Distance(ui.AssemblyGoalTether.GetPosition(0),ring.Transform.position-frame.right*(XRToolkitRing.VisualRadius*.00064f*scale)+Vector3.up*.001f)<.001f,"The tag stays left of the assembly disk and the line remains on its rim at scale "+scale);
                }
                s.progress.data.uiScale=oldScale;ui.Refresh();await Frames(8);var position=tip.Transform.position;head.position+=new Vector3(.12f,.05f,0);head.rotation*=Quaternion.Euler(0,20,15);await Frames(8);
                check(Vector3.Dot(-tip.Transform.forward,(head.position-tip.Transform.position).normalized)>.999f&&Mathf.Abs(Vector3.Dot(tip.Transform.right,Vector3.up))<.001f&&Vector3.Distance(position,tip.Transform.position)<.001f,"The goal tag faces the user without roll and remains anchored to the assembly");head.SetPositionAndRotation(headPose.position,headPose.rotation);
                await Tap("dock-menu");check(ui.MenuExpanded,"The passive tag does not steal the menu touch");await Tap("goal-open");await Frames(15);check(!tip.Visible&&!ui.AssemblyGoalTether.enabled,"The goal tag and line hide behind full windows");
                foreach(var route in HeightCareerRules.Active.branches){var order=HeightCareerRules.Active.research.FirstOrDefault(r=>r.branch==route.id);if(order!=null&&!s.progress.data.heightResearch.Contains(order.id))s.progress.data.heightResearch.Add(order.id);}
                ui.ClosePopover();ui.OpenUtility("goal-open");await Frames(12);
                void ReviewOrder(string label)
                {
                    var cards=ui.Popup.Root.Q("experiment-goal-list").Query<Button>(className:"experiment-goal-card").ToList();bool completed=false;int finished=0;
                    foreach(var card in cards){bool done=card.ClassListContains("goal-completed");if(done){completed=true;finished++;}else check(!completed,"An unfinished goal precedes every completed goal in "+label);}
                    check(cards.Count>0&&finished>0&&cards.Where(b=>b.ClassListContains("goal-completed")).All(b=>!b.enabledInHierarchy),"Completed goals remain present, disabled and last in "+label);
                }
                ReviewOrder("all branches");foreach(var route in HeightCareerRules.Active.branches){InvokeAuditButton(ui.Buttons["club-filter-"+route.id]);await Frames(4);ReviewOrder(route.id);}
                InvokeAuditButton(ui.Buttons["club-filter-all"]);await Frames(5);var chosen=HeightCareerRules.Active.research.First(r=>!s.progress.data.heightResearch.Contains(r.id));InvokeAuditButton(ui.Buttons["goal-pick-"+chosen.id]);await Frames(20);
                check(tip.Visible&&tip.Root.Q<Label>("assembly-goal-title").text==HeightExperimentGoals.Research(chosen).title&&tip.Root.Q<Label>("assembly-goal-conditions").text==chosen.title,"Choosing a production research goal updates the linked tag with its original title and conditions");
                CaptureUsabilityDetail(s,"assembly-goal-and-status",(tip.Transform.position+origin+Vector3.up*.12f)*.5f,frame.rotation*new Vector3(.10f,.40f,-.70f),folder,60);
                CaptureUsabilityDetail(s,"assembly-goal-detail",tip.Transform.position,-tip.Transform.forward*.23f,folder,45);
                s.ClearAssembly();s.progress.data.heightResearch.Remove("light");s.progress.data.heightFocusGoal="light";s.fill=.85f;ui.Refresh();await Frames(6);check(ui.AssemblyStatusText.Contains("缺瓶体")&&!club.PrimaryAvailable&&tip.Root.Q<Label>("assembly-mass").text.Contains("—"),"An empty assembly explains the missing bottle instead of displaying a fake mass");check(tip.Root.Q<Label>("assembly-mass").resolvedStyle.color==table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.WindowMuted,s.progress.data.uiHighContrast,s.progress.data.uiReduceTransparency),"An unknown mass never receives a misleading research-overweight warning");
                Restore();await Frames(8);club.RemoveCore(PartKind.Nozzle);ui.Refresh();check(ui.AssemblyStatusText.Contains("缺喷嘴")&&!club.PrimaryAvailable,"A missing required nozzle is explained while the primary action remains unavailable");
                Restore();await Frames(8);club.RemoveCore(PartKind.Nose);club.RemoveCore(PartKind.Fin);ui.Refresh();check(club.PrimaryAvailable&&ui.AssemblyStatusText.Contains("就绪"),"Optional fins and nose cones are never invented as launch requirements");
                Restore();await Frames(8);club.RemoveCore(PartKind.Nose);var bridge=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);club.Build.Add(bridge,"root");var parent=club.Build.Nodes.First();club.Build.Add(s.bottle.definition,parent.instanceId+"/left");ui.Refresh();check(ui.AssemblyStatusText.Contains("缺少喷嘴")&&!club.PrimaryAvailable,"An independent side bottle reports its own missing nozzle");
                Restore();await Frames(8);s.progress.data.heightFocusGoal="light";s.fill=.85f;ui.Refresh();check(club.Mass>.25f&&club.Mass<HeightCareerRules.Active.maximumMass&&club.PrimaryAvailable&&tip.Root.Q<Label>("assembly-mass").text.Contains("目标≤250 g"),"Research mass targets are visible without incorrectly blocking a legal launch");
                club.Advance();await Frames(35);check(ui.Buttons.ContainsKey("power-back")&&!ui.Buttons.ContainsKey("dock-detach"),"Return to assembly is retained in the power row without bringing back quick-detach");
                club.SetFill(0);ui.Refresh();check(ui.AssemblyStatusText=="待加液体","Empty power preparation gives one concise next action");club.SetFill(.3f);ui.Refresh();check(ui.AssemblyStatusText=="待加压","Liquid preparation advances the hint to pressure");
                club.SetPressure(20);ui.Refresh();check(ui.AssemblyStatusText=="可送上发射台"&&tip.Root.Q<Label>("assembly-mass").text.Contains((club.Mass*1000).ToString("F0")+" g"),"The ready state and displayed mass use the production liquid and stored-gas mass");
                club.SetPressure(club.WeakestBottle*1.25f);ui.Refresh();check(ui.AssemblyStatusText.Contains("危险")&&club.PrimaryAvailable,"Actual overpressure shows a warning while retaining the existing danger-confirmation flow");await Tap("power-back");await Frames(24);check(club.CanAssemble&&!ui.Buttons.ContainsKey("power-back"),"The relocated return control restores assembly and releases its old row");
                Restore();await Frames(8);club.Install(s.shop.catalog.Where(d=>d.kind==PartKind.Bottle).OrderByDescending(d=>d.capacity).First(),1);club.Install(s.shop.catalog.Where(d=>d.kind==PartKind.Weight).OrderByDescending(d=>d.mass).First(),4);club.Advance();await Frames(24);club.SetFill(.85f);club.SetPressure(20);ui.Refresh();File.WriteAllText(Path.Combine(folder,"overweight.txt"),"mass="+club.Mass+" limit="+HeightCareerRules.Active.maximumMass+" status="+ui.AssemblyStatusText+" primary="+club.PrimaryAvailable);check(club.Mass>HeightCareerRules.Active.maximumMass&&ui.AssemblyStatusText.Contains("超重")&&!club.PrimaryAvailable,"The production global mass limit gives a clear reduce-mass reason");
                await Frames(8);check(tip.Root.Q<Label>("assembly-status").text==ui.AssemblyStatusText,"The visible goal tag retains the current launch blocker after the panel repaints");CaptureUsabilityDetail(s,"power-mass-warning",(tip.Transform.position+origin+Vector3.up*.12f)*.5f,frame.rotation*new Vector3(.10f,.43f,-.75f),folder,60);
                CaptureUsabilityDetail(s,"assembly-goal-warning-detail",tip.Transform.position,-tip.Transform.forward*.23f,folder,45);
            }
            finally{s.progress.data.uiScale=oldScale;head.SetPositionAndRotation(headPose.position,headPose.rotation);Restore();}
        }
    }
}
#endif
