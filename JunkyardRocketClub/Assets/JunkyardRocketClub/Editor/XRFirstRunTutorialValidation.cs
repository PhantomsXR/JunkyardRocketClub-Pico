#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyFirstRunTutorial(WorkshopSession s,XRToolkitWorkshopUI ui,Func<string,Task> tap,Action<bool,string> check,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var guide=table.Tutorial;var stock=table.Spatial.Materials;var profile=s.progress;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRFirstRunTutorial"));Directory.CreateDirectory(folder);
            var nativeTap=tap;tap=async id=>{if(!Application.isFocused){var game=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Focus();await Until(()=>Application.isFocused,"Focus Unity for native tutorial input",10);}await nativeTap(id);};
            async Task Stage(XRFirstRunTutorial.Stage step)=>await Until(()=>guide.Step==step,"Tutorial did not reach "+step,6);
            Vector3 Point(VisualElement element,Vector2 p)
            {var surface=ui.Surfaces.First(a=>a.Root.Contains(element));var local=surface.Root.WorldToLocal(element.LocalToWorld(p));return surface.Transform.TransformPoint(new Vector3((local.x-surface.Size.x*.5f)/500,(surface.Size.y*.5f-local.y)/500,0));}
            async Task Drag(VisualElement element,Func<float,Vector2> path)
            {
                var surface=ui.Surfaces.First(a=>a.Root.Contains(element));var normal=-surface.Transform.forward;var first=Point(element,path(0));move(first+normal*.07f);await Frames(20);
                for(int n=0;n<=12;n++){move(first+normal*Mathf.Lerp(.05f,-.008f,n/12f));await Frames(2);}
                for(int n=0;n<=24;n++){move(Point(element,path(n/24f))-normal*.008f);await Frames(2);}
                move(Point(element,path(1))+normal*.07f);await Frames(8);away();await Frames(8);
            }
            async Task Grip(XRSpatialPartToken token)
            {
                near.selectInput.QueueManualState(false,0);away();await Frames(8);
                for(int n=0;n<3;n++){move(poke.GetAttachTransform(null).position+token.GetComponent<Collider>().bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(4);}
                near.selectInput.QueueManualState(true,1);await Until(()=>table.Spatial.Held==token&&token.Grab.interactorsSelecting.Contains(near),"Native grip did not acquire tutorial material",5);
            }
            async Task Install(string id)
            {
                var token=stock.Tokens.Last(t=>t&&t.Definition.id==id);await Grip(token);
                await Until(()=>table.Spatial.Sockets.Any(),"Tutorial socket missing",4);
                for(int n=0;n<48&&!table.Spatial.SocketReady;n++)
                {
                    var socket=table.Spatial.Sockets.First(a=>a.Key=="root");
                    move(poke.GetAttachTransform(null).position+(socket.transform.position-token.transform.position)*.45f);await Frames(3);
                }
                File.WriteAllText(Path.Combine(folder,"last-socket.txt"),id+" selected="+token.Grab.isSelected+" held="+(table.Spatial.Held==token)+" ready="+table.Spatial.SocketReady+" position="+token.transform.position+" sockets="+string.Join(",",table.Spatial.Sockets.Select(p=>p.Key+":"+p.transform.position)));
                check(table.Spatial.SocketReady,"Physical tutorial "+id+" aligns with its real XRI socket");
                near.selectInput.QueueManualState(false,0);await Frames(3);away();await Until(()=>!table.Spatial.Held,"Released tutorial material did not install",5);await Frames(8);
                check(s.parts.Any(p=>p&&p.attached&&p.definition.id==id),"Native grab and release installs tutorial "+id);
            }
            try
            {
                ui.ClosePopover();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(12);
                profile.data.xrTutorialCompleted=profile.data.xrTutorialSkipped=false;profile.Save();check(guide.NeedsFirstRun,"XR first entry has its own onboarding flag even when mobile tutorial is skipped");
                UnityEditor.SessionState.SetBool("JRC.XR.TraceGestureFixture",false);await Until(()=>guide.Active&&ui.TutorialWelcomeOpen,"First entry did not automatically offer the tutorial",5);UnityEditor.SessionState.SetBool("JRC.XR.TraceGestureFixture",true);check(guide.Active,"First entry automatically offers an independent welcome");await Frames(20);check(ui.TutorialWelcomeOpen&&!ui.DesktopUIVisible,"Welcome hides the working UI and its action row");
                CaptureUsabilityDetail(s,"01-welcome",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.43f,folder,60);
                await tap("tutorial-skip");await Frames(10);check(!guide.Active&&profile.data.xrTutorialSkipped&&!guide.NeedsFirstRun&&new ClubProgress(profile.SavePath,true).data.xrTutorialSkipped,"Skipping persists once without entering practice");
                profile.data.xrTutorialSkipped=false;profile.Save();var original=JsonUtility.ToJson(profile.data);var design=JsonUtility.ToJson(s.CaptureDesign());bool undo=s.CanUndo;
                stock.Dispense(s.shop.catalog.First(d=>d.id=="B01"));await Frames(4);var savedToken=stock.Tokens.Single();
                check(guide.Offer(),"Tutorial can be offered after a reset in the isolated fixture");await tap("tutorial-start");await Stage(XRFirstRunTutorial.Stage.Materials);await Frames(15);
                check(s.progress!=profile&&!s.progress.HasPermanentWallet&&!s.bottle&&profile.data.coins==500,"Practice uses a disposable wallet and an empty rocket without spending real coins");
                check(!savedToken.gameObject.activeSelf&&stock.Count==0,"Existing floating stock is suspended without being consumed");
                check(!ui.AssemblyGoalTip.Visible&&!ui.IsReady(ui.Buttons["points"])&&!ui.IsReady(ui.Buttons["dock-menu"])&&!ui.Buttons["primary"].enabledInHierarchy,"Practice replaces career/currency/menu UI and gates premature launch");
                await tap("dock-materials");await Stage(XRFirstRunTutorial.Stage.Bottle);check(ui.Surfaces.Count(p=>p.Visible&&p.Root.name.StartsWith("part-"))==1,"Practice shows only the recommended bottle in the current category");
                await tap("part-B01");await Stage(XRFirstRunTutorial.Stage.Take);await tap("material-select");await Stage(XRFirstRunTutorial.Stage.Grab);
                var bottle=stock.Tokens.Single();await Grip(bottle);await Stage(XRFirstRunTutorial.Stage.Attach);near.selectInput.QueueManualState(false,0);away();await Frames(30);check(guide.Step==XRFirstRunTutorial.Stage.Attach&&bottle.Floating,"A missed release returns the sample and leaves the learning step retryable");
                await Install("B01");await Stage(XRFirstRunTutorial.Stage.Nozzle);
                await tap("category-menu");await tap("category-Nozzle");await tap("part-P01");await tap("material-select");await Install("P01");await Stage(XRFirstRunTutorial.Stage.Fins);
                await tap("category-menu");await tap("category-Fin");await tap("part-F01");await tap("quantity-3");await tap("material-select");await Install("F01");await Stage(XRFirstRunTutorial.Stage.Rotate);
                check(s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)==3,"The practice installs a three-fin group through the real material flow");
                var ring=ui.Surfaces.First(p=>p.Root.name=="rotation-ring").Root.Q<XRToolkitRing>();
                await Drag(ring,t=>{float a=t*90*Mathf.Deg2Rad;return new Vector2(275+Mathf.Cos(a)*150,275+Mathf.Sin(a)*150);});await Stage(XRFirstRunTutorial.Stage.Assembly);
                CaptureUsabilityDetail(s,"02-practice",table.Layout.assemblyAnchor.position+Vector3.up*.10f,table.Layout.playSpaceAnchor.rotation*new Vector3(.18f,.30f,-.55f),folder,65);
                await tap("primary");await Stage(XRFirstRunTutorial.Stage.Water);await Frames(15);var water=ui.Surfaces.First(p=>p.Root.name=="water-arc").Root.Q<XRToolkitArc>();
                await Drag(water,t=>water.Point(Mathf.Lerp(.05f,.3f/.85f,t)));await Stage(XRFirstRunTutorial.Stage.Air);
                var pressure=ui.Surfaces.First(p=>p.Root.name=="pressure-arc").Root.Q<XRToolkitArc>();await Drag(pressure,t=>pressure.Point(Mathf.Lerp(.03f,35/club.PressureLimit,t)));await Stage(XRFirstRunTutorial.Stage.Launch);
                check(s.fill>=.25f&&s.fill<=.4f&&club.PreparedPressure>=28&&club.PreparedPressure<=48,"Real fingertip drags produce the guided safe water and air settings");
                await tap("primary");await Until(()=>s.phase==SessionPhase.Countdown||s.phase==SessionPhase.Flying,"Practice did not launch",8);await Stage(XRFirstRunTutorial.Stage.Flight);
                await Until(()=>guide.Step==XRFirstRunTutorial.Stage.Complete&&ui.Popup?.Root.name=="tutorial-complete","Real practice flight did not reach completion",45);
                check(s.LastReport?.completed==true&&ui.Result==null&&!ui.Buttons.ContainsKey("result-save"),"Practice uses the actual flight but its own completion instead of formal settlement and blueprint rewards");
                check(ui.Popup.Root.Q<UnityEngine.UIElements.Label>("tutorial-completion").text.Contains(s.LastReport.failure=="BOTTLE BURST"?"承压":s.LastReport.peak.ToString("F1"))&&ui.Popup.Root.Q<UnityEngine.UIElements.Label>("tutorial-completion").text.Contains("瓶体和喷嘴"),"The existing tutorial completion copy uses the measured height and a concrete first independent assembly action");
                await Frames(20);CaptureUsabilityDetail(s,"03-complete",ui.Popup.Transform.position,-ui.Popup.Transform.forward*.43f,folder,60);await tap("tutorial-finish");await Frames(12);
                check(!guide.Active&&s.progress==profile&&profile.data.xrTutorialCompleted&&!profile.data.xrTutorialSkipped&&!guide.NeedsFirstRun,"Completion persists only the XR completion flag and returns to the real profile");
                check(JsonUtility.ToJson(s.CaptureDesign())==design&&s.CanUndo==undo&&stock.Tokens.Contains(savedToken)&&savedToken.gameObject.activeSelf,"Returning restores the real design, undo availability and the same floating-stock objects");
                var after=JsonUtility.FromJson<ClubSave>(JsonUtility.ToJson(profile.data));after.xrTutorialCompleted=false;check(JsonUtility.ToJson(after)==original,"Practice leaves every other permanent save field unchanged");
                ui.OpenUtility("settings-open");await Frames(15);await tap("tutorial-restart");check(ui.TutorialWelcomeOpen,"Help reopens the independent tutorial rather than the old text guide");await tap("tutorial-start");await Stage(XRFirstRunTutorial.Stage.Materials);await Frames(10);
                check(stock.Dispense(s.shop.catalog.First(d=>d.id=="B01")),"Replay also dispenses from disposable materials");await Grip(stock.Tokens.Single());guide.End(false);near.selectInput.QueueManualState(false,0);away();await Frames(12);
                check(!guide.Active&&!table.Spatial.Held&&s.progress==profile&&profile.data.xrTutorialCompleted&&JsonUtility.ToJson(s.CaptureDesign())==design,"Exiting while holding a part releases native selection and restores the real design without resetting completion");
                check(!Directory.EnumerateDirectories(Application.temporaryCachePath,"jrc-xr-tutorial-*").Any(),"Finished and interrupted practice profiles are cleaned up");
            }
            finally {UnityEditor.SessionState.SetBool("JRC.XR.TraceGestureFixture",true);near.selectInput.QueueManualState(false,0);away();if(guide.Active)guide.End(false);ui.ClosePopover();}
        }
    }
}
#endif
