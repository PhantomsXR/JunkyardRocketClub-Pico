#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Hands;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        sealed class RelocationPalm:XRPalmPlacementSource
        {
            public bool focused=true,tracked;public XRPalmPlacementSample sample;
            public bool Focused=>focused;
            public bool TryRead(Handedness hand,out XRPalmPlacementSample value)
            {value=sample;return tracked&&hand==sample.hand;}
        }
        static async Task VerifyTabletopRelocation(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            var table=s.Tabletop;var mode=table.Relocation;var frame=table.Layout.playSpaceAnchor;var head=s.rig.view.transform;
            var originalFrame=new Pose(frame.position,frame.rotation);var originalHead=new Pose(head.position,head.rotation);
            var source=mode.Source;var fixture=new RelocationPalm();mode.Source=fixture;
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletopRelocation"));Directory.CreateDirectory(folder);
            var friends=s.heightWorkshop.Friends;HeightLanSession guest=null;
            void Point(Vector3 point)
            {fixture.tracked=true;fixture.sample=new XRPalmPlacementSample{hand=Handedness.Left,position=point,normal=Vector3.up,head=head.position,open=true};}
            bool Same(Pose pose)=>Vector3.Distance(frame.position,pose.position)<.0001f&&Quaternion.Angle(frame.rotation,pose.rotation)<.01f;
            async Task Complete()
            {await Until(()=>!mode.Active,"Relocation palm hold did not complete",12);await Frames(12);}
            try
            {
                if(table.FreeRoom.Active)table.FreeRoom.Choose(false);
                s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(20);
                var bottle=s.bottle;var simulation=new Pose(bottle.transform.position,bottle.transform.rotation);var design=JsonUtility.ToJson(s.CaptureDesign());
                int coins=s.progress.data.coins;float gravity=Physics.gravity.y,step=Time.fixedDeltaTime;
                var bodyScale=bottle.transform.localScale;var rootPose=new Pose(s.rig.NativeOrigin.transform.position,s.rig.NativeOrigin.transform.rotation);
                var definition=s.shop.catalog.First(p=>p.id=="B01");check(table.Spatial.Materials.Dispense(definition),"A floating material exists before relocation");
                var token=table.Spatial.Materials.Tokens.Single();var tokenLocal=frame.InverseTransformPoint(token.transform.position);var tokenTurn=Quaternion.Inverse(frame.rotation)*token.transform.rotation;
                check(mode.CanBegin&&!mode.Active,"Relocation is explicitly armed and never listens for a palm during ordinary assembly");
                ui.OpenUtility("settings-open");await tap("settings-tab-1");
                check(ui.Buttons.ContainsKey("settings-reposition")&&ui.Buttons["settings-reposition"].enabledInHierarchy,"Only XR settings expose the relocation action in the existing display page");
                await tap("settings-reposition");await Frames(8);
                check(mode.Active&&ui.RelocationPromptOpen&&!ui.MaterialPopover,"A real native finger tap starts the relocation window through existing settings");
                check(Same(originalFrame)&&!mode.HasPreview&&!mode.PreviewRoot.activeSelf,"Entering without a tracked palm leaves the old scene exactly in place");
                check(ui.Surfaces.Where(p=>p!=ui.Popup&&!p.Closing).All(p=>!p.Visible&&!p.Document.GetComponent<BoxCollider>().enabled),"The relocation window hides all other UI and its interaction targets");
                check(table.Workspace.Controller.InputBlocked&&!token.gameObject.activeSelf&&table.Spatial.Materials.PresentationSuspended,"Loose-material and assembly interactions are suspended during placement");
                Point(frame.TransformPoint(table.Layout.PlacementReferenceLocal)+new Vector3(.20f,.04f,.10f));
                await Until(()=>mode.Hold.Elapsed>.6f,"Palm hold did not begin",6);
                check(Same(originalFrame)&&mode.HasPreview&&mode.PreviewRoot.GetComponentsInChildren<Collider>(true).Length==0,"The footprint preview is passive and does not move the old scene before confirmation");
                fixture.sample.position+=Vector3.right*.06f;await Frames(2);
                check(mode.Hold.Elapsed<.3f&&Same(originalFrame),"Moving the palm beyond 25 mm restarts its continuous hold");
                fixture.tracked=false;await Frames(3);
                check(mode.Hold.Elapsed==0&&!mode.HasPreview&&!mode.PreviewRoot.activeSelf,"Lost hand tracking resets progress and hides the candidate footprint");
                await tap("popover-close");await Frames(12);
                check(!mode.Active&&mode.CommitCount==0&&Same(originalFrame),"The existing close control cancels without committing or moving the scene");
                check(!table.Spatial.Materials.PresentationSuspended&&token.gameObject.activeSelf&&token.Grab.enabled,"Cancel restores the same material and its original interaction state");
                check(s.rig.view.clearFlags==CameraClearFlags.Skybox,"Cancel restores the authored tabletop backdrop after temporary placement passthrough");
                check(mode.Begin(),"A cancelled placement can be started again");
                Point(frame.TransformPoint(table.Layout.PlacementReferenceLocal)+new Vector3(.24f,.035f,.13f));head.rotation=Quaternion.Euler(18,37,14);
                await Until(()=>mode.Hold.Elapsed>.5f,"New continuous hold did not advance",6);
                CaptureUsabilityDetail(s,"01-footprint-preview",mode.PreviewPose.position,new Vector3(.7f,1.45f,-1.1f),folder,65);
                await Complete();
                check(mode.CommitCount==1&&!Same(originalFrame),"A complete three-second hold commits exactly once");
                check(Vector3.Dot(frame.up,Vector3.up)>.99999f&&Mathf.Abs(Mathf.DeltaAngle(frame.eulerAngles.y,37))<.1f,"Placement preserves a horizontal table and applies head yaw without pitch or roll");
                check(Vector3.Distance(frame.InverseTransformPoint(token.transform.position),tokenLocal)<.001f&&Quaternion.Angle(Quaternion.Inverse(frame.rotation)*token.transform.rotation,tokenTurn)<.01f,"Floating material position and orientation move with the presentation frame");
                var afterToken=token.transform.position;token.ReturnHome();check(Vector3.Distance(token.transform.position,afterToken)<.001f,"A relocated loose material returns to its relocated home instead of the old table");
                check(Vector3.Distance(bottle.transform.position,simulation.position)<.0001f&&Quaternion.Angle(bottle.transform.rotation,simulation.rotation)<.01f&&bottle.transform.localScale==bodyScale,"Simulation body position, rotation and scale remain unchanged");
                check(JsonUtility.ToJson(s.CaptureDesign())==design&&s.progress.data.coins==coins&&Physics.gravity.y==gravity&&Time.fixedDeltaTime==step,"Relocation preserves the design, economy, gravity and solver timestep");
                check(Vector3.Distance(s.rig.NativeOrigin.transform.position,rootPose.position)<.0001f&&Quaternion.Angle(s.rig.NativeOrigin.transform.rotation,rootPose.rotation)<.01f&&Vector3.Distance(head.position,originalHead.position)<.0001f,"Relocation never translates the tracked origin or the user's head");
                var lighting=table.Layout.GetComponent<XRTabletopLighting>();check(!lighting||Vector3.Distance(lighting.AssemblyProbe.transform.position,table.Layout.assemblyAnchor.position)<.8f,"Baked lighting reflection volumes follow the moved assembly station");
                await Frames(20);check(ui.Surfaces.Where(p=>p.TableAligned&&p.Visible).All(p=>Vector3.Dot(p.Transform.forward,Vector3.down)>.999f),"All restored tabletop UI retains horizontal alignment");
                var committed=new Pose(frame.position,frame.rotation);fixture.tracked=false;check(mode.Begin(),"Focus-loss scenario begins");fixture.focused=false;await Frames(3);
                check(!mode.Active&&Same(committed)&&mode.CommitCount==1,"Application tracking focus loss cancels without changing the accepted position");fixture.focused=true;
                foreach(var phase in new[]{SessionPhase.Mounted,SessionPhase.Pumping,SessionPhase.Countdown,SessionPhase.Flying})
                {s.phase=phase;check(!mode.CanBegin&&!mode.Begin(),phase+": relocation cannot start during launch preparation or flight");s.phase=SessionPhase.Build;}
                ui.ClosePopover();await Frames(12);table.Spatial.Materials.Refresh();
                bool stowed=table.Spatial.Materials.Stow(token);
                File.WriteAllText(Path.Combine(folder,"stow-state.txt"),"stowed="+stowed+" canStow="+token.CanStow+" active="+token.gameObject.activeInHierarchy+" floating="+token.Floating+" step="+s.heightWorkshop.Step+" edit="+s.CanEdit+" assemble="+s.heightWorkshop.CanAssemble+" suspended="+table.Spatial.Materials.PresentationSuspended+" popup="+ui.Popup?.Root.name);
                check(stowed&&!mode.CanBegin,"A stowing or recently released material cannot be moved mid-transition");await Until(()=>table.Spatial.Materials.Tokens.Count==0,"Stowing token did not finish",4);
                ui.ClosePopover();check(table.FreeRoom.Choose(true),"Free MR can be selected after relocation");await Frames(28);
                fixture.tracked=false;check(mode.Begin(),"The assembly workspace can be relocated in Free MR");Point(frame.TransformPoint(table.Layout.PlacementReferenceLocal)+new Vector3(-.10f,-.02f,.04f));await Complete();
                check(table.FreeRoom.Active&&!table.Diorama.Root.gameObject.activeInHierarchy&&table.Weather.Current==null&&mode.CommitCount==2,"Free MR stays free of landscape and virtual weather after moving its workbench");
                check(table.FreeRoom.Choose(false),"Returning from Free MR preserves the relocation action");await Frames(28);
                await friends.Enter(true,null,"定位回归",null,HeightMatchMode.HeightChallenge);var host=friends.Network;
                await Until(()=>host.Connected&&!friends.Connecting,"Relocation host did not connect",12);
                var invite=new Uri(host.Invite);guest=new GameObject("Relocation validation peer").AddComponent<HeightLanSession>();guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"第二名玩家");await Until(()=>guest.Connected&&host.State.members.Count==2,"Relocation guest did not join",10);await Frames(25);
                var state=host.State;string roomId=state.roomId,weatherHash=state.weatherHash;int revision=state.revision,round=state.round;
                var phaseBefore=state.phase;var guestPhase=guest.State.phase;int commits=mode.CommitCount;
                fixture.tracked=false;check(mode.Begin(),"A real two-peer LAN lobby permits local presentation relocation");
                Point(frame.TransformPoint(table.Layout.PlacementReferenceLocal)+new Vector3(.07f,.02f,-.04f));await Complete();
                check(mode.CommitCount==commits+1&&host.Connected&&guest.Connected&&host.State.roomId==roomId&&host.State.members.Count==2,"Local repositioning keeps both authenticated room members connected");
                check(host.State.revision==revision&&host.State.round==round&&host.State.phase==phaseBefore&&guest.State.phase==guestPhase&&host.State.weatherHash==weatherHash,"Repositioning sends no room mutation and preserves shared match phase, round and weather");
                var preserved=new Pose(frame.position,frame.rotation);fixture.tracked=false;check(mode.Begin(),"A room-exit cancellation can be exercised while choosing a position");friends.Leave();await Frames(15);
                check(!mode.Active&&Same(preserved),"Leaving a room cancels an unfinished relocation and retains the accepted local pose");
                CaptureUsabilityDetail(s,"02-relocated-workshop",table.Layout.assemblyAnchor.position,new Vector3(.65f,.85f,-1.10f),folder,65);
            }
            finally
            {
                mode.Cancel();mode.Source=source;ui.ClosePopover();
                if(guest){await guest.LeaveRoom();UnityEngine.Object.DestroyImmediate(guest.gameObject);}
                if(friends.Active)friends.Leave();
                if(s.phase!=SessionPhase.Build)s.phase=SessionPhase.Build;
                table.FreeRoom.CancelPlacement();if(table.FreeRoom.Active)table.FreeRoom.Choose(false);
                table.Spatial.Materials.Clear();table.Layout.Place(originalFrame);var arena=table.Layout.GetComponent<XRSharedArenaLayout>();if(arena)arena.ApplyDimensions();head.SetPositionAndRotation(originalHead.position,originalHead.rotation);await Frames(5);
            }
        }
    }
}
#endif
