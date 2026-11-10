#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyFreeRoom(WorkshopSession s,XRToolkitWorkshopUI ui,Func<string,Task> tap,Action<bool,string> check,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var room=table.FreeRoom;var profile=s.progress;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRFreeRoom"));Directory.CreateDirectory(folder);
            float gravity=Physics.gravity.y,step=Time.fixedDeltaTime;
            var native=tap;tap=async id=>{if(!Application.isFocused){var game=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Focus();await Until(()=>Application.isFocused,"Focus Unity for native free MR input",10);}await native(id);};
            bool programmatic=UnityEditor.SessionState.GetBool("JRC.XR.FreeRoomLogicOnly",false);
            if(programmatic)tap=async id=>
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b)&&HeightWorkshopUI.Visible(b),"Programmatic UI action unavailable: "+id,6);
                var button=ui.Buttons[id];int before=ui.Clicks.GetValueOrDefault(id);
                typeof(Clickable).GetMethod("Invoke",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(button.clickable,new object[]{null});await Frames(12);
                check(ui.Clicks.GetValueOrDefault(id)==before+1,"Programmatic UI Toolkit action commits "+id+" exactly once");
            };
            async Task Grip()
            {
                near.selectInput.QueueManualState(false,0);away();await Frames(8);var grab=room.RocketGrab;
                for(int n=0;n<3;n++){move(poke.GetAttachTransform(null).position+grab.GetComponent<Collider>().bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(4);}
                near.selectInput.QueueManualState(true,1);await Until(()=>grab.interactorsSelecting.Contains(near),"Native hand did not grip the assembled room rocket",5);
            }
            async Task Place(Vector3 destination)
            {
                await Grip();for(int n=0;n<36;n++){var delta=destination-room.RocketGrab.transform.position;move(poke.GetAttachTransform(null).position+delta*.45f);await Frames(3);if(delta.magnitude<.003f)break;}
                near.selectInput.QueueManualState(false,0);await Frames(4);away();await Until(()=>room.Placed&&ui.Popup?.Root.name=="free-room-launch","Whole rocket release did not offer room launch",6);await Frames(15);
                check(ui.Buttons["free-room-fire"].enabledSelf&&ui.Buttons["free-room-fire"].resolvedStyle.backgroundColor==table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.LaunchReady,profile.data.uiHighContrast,profile.data.uiReduceTransparency),"An armed Free MR launch uses the same red availability color");
            }
            try
            {
                profile.data.xrTutorialSkipped=true;ui.ClosePopover();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(12);
                check(!room.Active&&table.Diorama.Root.gameObject.activeInHierarchy,"The existing tabletop mode remains the default");
                await tap("dock-menu");await tap("menu-next");await tap("play-mode");await tap("mode-free-room");await Frames(20);
                check(room.Active&&profile.data.xrFreeRoom&&new ClubProgress(profile.SavePath,true).data.xrFreeRoom,"Single-player menu selects and persists the independent Free MR mode");
                check(!table.Diorama.Root.gameObject.activeInHierarchy&&table.Board==room.LaunchAnchor,"Free MR hides the complete launch landscape and uses a separate world launch frame");
                await tap("dock-menu");check(!ui.Buttons.ContainsKey("friends-open"),"The Free MR menu has no multiplayer entry");await tap("dock-menu");
                await tap("primary");await Until(()=>club.CanAddPower,"Free MR did not enter power preparation");club.SetFill(.3f);club.SetPressure(35);ui.Refresh();await Frames(10);
                check(ui.Buttons["primary"].parent.Q<Label>("primary-label").text==ClubLocale.Translate("放置火箭"),"Prepared Free MR rockets offer placement rather than the fixed launch pad");
                await tap("primary");await Until(()=>room.Placing||ui.PopoverOpen,"Room placement/expense approval did not open");if(!room.Placing){await Until(()=>ui.Buttons.ContainsKey("confirm"),"Material confirmation missing");await tap("confirm");}await Until(()=>room.Placing,"Room carrying did not start");await Frames(15);
                check(room.RocketGrab&&!ui.DesktopUIVisible&&!table.Assembly.DisplayRoot.gameObject.activeSelf,"The prepared rocket becomes one native grabbable and replaces its workbench copy");
                await Grip();var grab=room.RocketGrab;grab.enabled=false;near.selectInput.QueueManualState(false,0);away();await Frames(8);grab.enabled=true;await Frames(8);
                check(!room.Placed&&!ui.PopoverOpen&&room.Placing,"A cancelled native selection returns home without arming a launch");
                var first=table.Layout.assemblyAnchor.position+new Vector3(1.2f,-.6f,1.4f);await Place(first);var firstPoint=room.LaunchPoint;
                check(Vector3.Distance(firstPoint,table.Layout.assemblyAnchor.position)>1&&Mathf.Abs(firstPoint.y-table.Layout.assemblyAnchor.position.y)>.3f,"A hand can place the whole rocket far outside the former island and at another height");
                check(!ui.DesktopUIVisible&&ui.Surfaces.Where(p=>p!=ui.Popup&&!p.Closing).All(p=>!p.Visible&&!p.Document.GetComponent<BoxCollider>().enabled),"Release confirmation owns UI focus and disables every other UI hit target");
                CaptureUsabilityDetail(s,"01-room-placement",room.RocketGrab.GetComponent<Collider>().bounds.center,new Vector3(.30f,.28f,-.48f),folder,60);
                await tap("free-room-reposition");await Frames(10);check(room.Placing&&!room.Placed&&!ui.PopoverOpen,"Reposition closes confirmation and keeps the complete rocket available to grab");
                var second=table.Layout.assemblyAnchor.position+new Vector3(-.8f,-.25f,1.0f);await Place(second);var launch=room.LaunchPoint;var yaw=room.LaunchAnchor.rotation;float modelScale=room.ModelScale;var sourceSize=s.bottle.transform.localScale;
                check(Vector3.Distance(firstPoint,launch)>.5f,"Repositioning actually replaces the launch origin");
                await tap("free-room-fire");await Until(()=>s.phase==SessionPhase.Countdown,"Free MR countdown did not begin",8);await Frames(5);
                check(!room.Placing&&!s.IsTransferring&&table.Flights.Count==1,"A room launch enters countdown without teleporting to a hidden pad");
                var flight=table.Flights[0];check(Mathf.Abs(flight.ModelDisplayScale-modelScale)<.0001f&&Mathf.Abs(flight.DistanceDisplayScale-room.DistanceScale)<.0001f,"Room launch keeps assembly model size and uses its own fixed trajectory scale");
                check(Vector3.Distance(flight.RootPosition,launch)<.035f&&Quaternion.Angle(table.Board.rotation,yaw)<.01f,"Countdown rocket starts at the user's world-locked placement pose");
                check(s.bottle.transform.localScale==sourceSize&&Physics.gravity.y==gravity&&Time.fixedDeltaTime==step,"The room presenter leaves the simulation model, gravity and solver timestep unchanged");
                CaptureUsabilityDetail(s,"02-countdown",launch+Vector3.up*.15f,new Vector3(.38f,.3f,-.6f),folder,65);
                await Until(()=>s.phase==SessionPhase.Result&&ui.ResultWindowOpen,"Room flight did not land and settle",40);
                check(s.LastReport.completed&&!s.LastReport.WaterLanding,"Room flight produces measured results without the hidden lake's water contacts");
                check(s.LastReport.launchSpec.weather==null&&table.Weather.Current==null&&table.Weather.VisibleParticles==0&&table.Weather.RainAudio.volume==0,"The actual Free MR launch, flight and settlement carry no virtual weather or weather audio");
                check(Vector3.Distance(ui.Result.Transform.position,s.rig.view.transform.TransformPoint(Vector3.forward*.42f))<.02f,"Room results open near the observing user instead of back at the old workbench");
                await Frames(20);CaptureUsabilityDetail(s,"03-room-results",ui.Result.Transform.position,-ui.Result.Transform.forward*.43f,folder,60);await tap("result-edit");await Until(()=>club.CanAssemble,"Room flight did not return to assembly");await Frames(15);
                check(room.Active&&table.Assembly.Active&&!table.Diorama.Root.gameObject.activeInHierarchy,"Return to modify restores assembly while retaining Free MR");
                await Until(()=>ui.MaterialsExpanded&&ui.Buttons.Keys.Any(k=>k.StartsWith("part-")),"Return to modify did not reveal usable materials",6);
                check(true,"Returning after flight automatically reveals the material row instead of leaving a dead-end empty bench");
                await tap("dock-menu");await tap("menu-next");await tap("play-mode");await tap("mode-tabletop");await Frames(20);
                check(!room.Active&&table.Diorama.Root.gameObject.activeInHierarchy&&table.Board!=room.LaunchAnchor,"Switching back restores the full tabletop scene and its original flight frame");
                await tap("dock-menu");check(ui.Buttons.ContainsKey("friends-open"),"Tabletop mode restores its multiplayer entry");
            }
            finally
            {
                near.selectInput.QueueManualState(false,0);away();ui.ClosePopover();room.CancelPlacement();if(s.phase!=SessionPhase.Build){s.ClearAssembly();s.phase=SessionPhase.Build;}club.Back();if(club.Step!=HeightStep.Assembly)club.Back();room.Choose(false);
            }
        }
    }
}
#endif
