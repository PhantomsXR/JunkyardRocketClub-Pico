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
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyRoomLayout(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Func<string,Task> nativeTap)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomLayout"));Directory.CreateDirectory(folder);
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b)&&HeightWorkshopUI.Visible(b),"Button unavailable: "+id,8);
                var b=ui.Buttons[id];typeof(Clickable).GetMethod("Invoke",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(b.clickable,new object[]{null});
                if(id=="friends-create-confirm")
                {
                    var loading=ui.RoomConnectionSurface;
                    check(ui.RoomConnectionShowing&&loading!=null&&loading.Visible&&loading.TableAligned&&loading.Passive,"Creating a room immediately presents a passive tabletop connection status");
                    check(Quaternion.Angle(loading.Transform.rotation,s.Tabletop.Layout.playSpaceAnchor.rotation*Quaternion.Euler(90,0,0))<.1f&&Mathf.Abs(loading.Transform.position.y-s.Tabletop.Layout.materialAnchor.position.y)<.002f,"Connection status lies flat at the table height");
                    check(!loading.Root.ClassListContains("window")&&!loading.Document.GetComponent<BoxCollider>().enabled&&ui.Surfaces.Where(p=>p!=loading&&!p.Closing).All(p=>!p.Visible),"Loading uses a transparent ring with no floating card or other active UI");
                    await Frames(2);if(loading.Visible)CaptureUsabilityDetail(s,"04-tabletop-loading",loading.Transform.position,new Vector3(0,.36f,-.26f),folder,60);
                }
                await Frames(12);
            }
            async Task Centered(IEnumerable<string> ids,string message)
            {
                bool Settled()
                {
                    var tiles=ids.Select(id=>ui.Surfaces.Single(p=>p.Root.Contains(ui.Buttons[id]))).Where(p=>p.Visible).ToArray();
                    var angles=tiles.Select(p=>Mathf.Atan2(p.Offset.x,-p.Offset.z)*Mathf.Rad2Deg).OrderBy(a=>a).ToArray();
                    return !ui.MaterialRowTransitioning&&tiles.All(p=>p.InputReady)&&angles.Length>0&&Mathf.Abs(angles.Sum())<.3f&&(angles.Length<3||Enumerable.Range(1,angles.Length-2).All(i=>Mathf.Abs((angles[i]-angles[i-1])-(angles[i+1]-angles[i]))<.3f));
                }
                await Until(Settled,message,8);check(Settled(),message);
            }
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            check(s.RestoreDesign(HeightWorkshop.SupportDesign(s.shop.catalog)),"Standard assembly restores");await Frames(35);await Centered(new[]{"primary","dock-materials","dock-menu"},"Single-player tabletop controls form a centered row");
            Color LaunchColour(XRUIColorRole role)=>s.Tabletop.Workspace.UI.ActivePalette.Resolve(role,s.progress.data.uiHighContrast,s.progress.data.uiReduceTransparency);
            ui.Refresh();check(ui.Buttons["primary"].enabledSelf&&ui.Buttons["primary"].style.backgroundColor.value==LaunchColour(XRUIColorRole.LaunchReady),"A complete solo rocket shows an available red primary action");
            var materials=s.Tabletop.Spatial.Materials;check(materials.ReserveDetached(new[]{s.shop.catalog.First(d=>d.id=="F01")},out var previews),"A floating material is available");var token=previews[0];await Frames(12);
            move(token.GetComponent<Collider>().bounds.center);await Until(()=>ui.ApproachedPart?.Token==token&&ui.PartApproachTip.Visible&&ui.IsReady(ui.Buttons["part-stow"]),"Stow tooltip missing",8);
            var stow=ui.Buttons["part-stow"];var click=(XRNearClickable)stow.clickable;var originalDepth=click.ContactDepth;click.ContactDepth=_=>0;
            using(var down=PointerDownEvent.GetPooled())
            {
                down.target=stow;typeof(XRNearClickable).GetMethod("ProcessDownEvent",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(click,new object[]{down,stow.contentRect.center,PointerId.trackedPointerIdBase});
                check(token.Stowing,"One tracked-pointer down commits tooltip stow before later PointerDown callbacks");
            }
            using(var up=PointerUpEvent.GetPooled()){up.target=stow;typeof(XRNearClickable).GetMethod("ProcessUpEvent",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(click,new object[]{up,stow.contentRect.center,PointerId.trackedPointerIdBase});}click.ContactDepth=originalDepth;away();await Until(()=>!token,"Stow did not finish",5);
            // A real pre-liftoff burst has no flight samples; it still needs actions.
            var weak=HeightWorkshop.SupportDesign(s.shop.catalog);weak.pieces.First(p=>p.id=="B02").id="B01";check(s.RestoreDesign(weak),"Weak-bottle failure fixture restores");var club=s.heightWorkshop;
            club.Advance();club.SetFill(.3f);club.SetPressure(club.PressureLimit);club.Advance();ui.Refresh();await Frames(8);if(ui.PopoverOpen)await Tap("confirm");ui.Information("fixture","stale preparation dialog");
            await Until(()=>s.phase==SessionPhase.Result,"Overpressure did not burst",16);typeof(XRTabletopEffects).GetProperty("BurstHoldUntil").SetValue(s.Tabletop.Effects,Time.unscaledTime+60);await Until(()=>ui.ResultWindowOpen&&ui.Buttons.ContainsKey("result-edit"),"Burst result and return action missing",8);await Frames(20);
            check(s.LastReport.failure=="BOTTLE BURST"&&ui.DisplayedResult?.failure=="BOTTLE BURST","A zero-height explosion replaces stale preparation UI and escapes a stuck visual hold");
            check(ui.IsReady(ui.Buttons["result-edit"])&&ui.IsReady(ui.Buttons["result-save"]),"Burst results expose return-to-assembly and save-blueprint actions");
            CaptureUsabilityDetail(s,"01-burst-result",ui.Result.Transform.position,-ui.Result.Transform.forward*.43f,folder,60);await Tap("result-edit");await Until(()=>club.CanAssemble,"Burst return did not enter assembly",8);
            typeof(XRTabletopEffects).GetProperty("BurstHoldUntil").SetValue(s.Tabletop.Effects,Time.unscaledTime);check(!s.bottle&&!ui.ResultWindowOpen,"Returning after a real burst removes the broken bottle and restores assembly mode");
            ui.Refresh();check(!ui.Buttons["primary"].enabledSelf&&ui.Buttons["primary"].style.backgroundColor.value==LaunchColour(XRUIColorRole.LaunchUnavailable),"A missing solo bottle disables the primary action and changes it to gray");
            ui.OpenUtility("friends-open");await Frames(25);await Tap("friends-host");await Frames(25);
            var create=ui.Popup;var modes=create.Root.Q("friends-create-modes");var details=create.Root.Q("friends-create-details");
            var assembly=s.Tabletop.Layout.assemblyAnchor.position;var towardUser=Vector3.ProjectOnPlane(s.rig.view.transform.position-assembly,Vector3.up);
            check(!create.TableAligned&&create.Transform.position.y>=assembly.y+.2399f&&Vector3.Dot(create.Transform.position-assembly,towardUser)>0,"Room creation opens raised on the user side of the assembly area");
            check(modes!=null&&details!=null&&modes.worldBound.xMax<=details.worldBound.xMin+.5f&&modes.layout.width>150&&details.layout.width>180,"Room creation has real left-mode and right-details columns");
            check(HeightMatchModes.Choices.All(m=>create.Root.Q<Button>("friends-mode-"+m)!=null),"All six original multiplayer modes remain available");
            await Tap("friends-mode-HeightChallenge");check(create.Root.Q<Label>("friends-mode-description").text==ClubLocale.Translate(HeightMatchModes.Description(HeightMatchMode.HeightChallenge)),"Mode selection updates its real gameplay introduction");
            var password=create.Root.Q<TextField>("friends-create-password");check(password!=null&&password.isPasswordField&&details.Contains(password),"The password stays in the details column with native text input");
            password.value="x";await Frames(2);check(!ui.Buttons["friends-create-confirm"].enabledInHierarchy,"Invalid room passwords disable create");password.value="";await Frames(2);await Tap("friends-mode-TeamCoop");
            CaptureUsabilityDetail(s,"02-create-room",create.Transform.position,-create.Transform.forward*.43f,folder,60);
            var soloMaterials=materials.Tokens.ToArray();var presence=s.Tabletop.GetComponent<XRTabletopPresence>();bool capture=presence.Voice.CaptureAllowed;presence.Voice.CaptureAllowed=false;bool wasMuted=presence.Voice.Muted;
            var peers=new List<HeightLanSession>();
            try
            {
                await Tap("friends-create-confirm");await Until(()=>ui.RoomMode&&club.Friends.Network.Connected,"Host did not create the real room",12);var net=club.Friends.Network;var invite=new Uri(net.Invite);
                await Until(()=>ui.Buttons.TryGetValue("room-invite",out var inviteButton)&&ui.IsReady(inviteButton),"Member invitation did not appear",8);
                var inviteTile=ui.Surfaces.Single(p=>p.Root.Contains(ui.Buttons["room-invite"]));
                check(inviteTile.TableAligned&&ui.Popup==null,"A room with space shows the existing invitation action beside the tabletop members");
                await Centered(new[]{"room-player-"+net.ClientId,"room-invite"},"The member and invitation controls share the centered member row");
                var menu=((ValueTuple<string,string,string>[])typeof(XRToolkitWorkshopUI).GetMethod("MenuEntries",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ui,null));
                check(!menu.Any(entry=>entry.Item1=="room-invite"),"Invitation is removed from the multiplayer menu");
                string clipboard=GUIUtility.systemCopyBuffer;
                try
                {
                    if(Application.isFocused)await nativeTap("room-invite");else await Tap("room-invite");
                    check(GUIUtility.systemCopyBuffer==net.Invite&&ui.Popup==null,"Member invitation copies the existing player-room invite without opening a window");
                    check(inviteTile.Root.Q<Label>("room-invite-label").text==ClubLocale.Translate("已复制")&&s.Notice=="邀请地址已复制","Successful invitation immediately confirms on the existing member tile and notification");
                }
                finally{GUIUtility.systemCopyBuffer=clipboard;}
                for(int i=0;i<3;i++){var peer=new GameObject("Room layout peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"玩家 "+(i+2));await Until(()=>peer.Connected,"Peer did not join",8);}
                await Until(()=>net.State.members.Count==4&&net.State.members.All(m=>ui.Buttons.ContainsKey("room-player-"+m.id)),"Player row did not update to four peers",8);await Frames(30);
                check(!ui.Buttons.ContainsKey("room-invite"),"A full four-player room has no invitation button");
                string fullClipboard=GUIUtility.systemCopyBuffer;try{GUIUtility.systemCopyBuffer="full-room-invite-guard";ui.OpenUtility("room-invite");check(GUIUtility.systemCopyBuffer=="full-room-invite-guard","A stale invitation action cannot copy an invite after the room becomes full");}finally{GUIUtility.systemCopyBuffer=fullClipboard;}
                await Centered(new[]{"primary","dock-materials","dock-menu"},"Lobby controls close the hidden material-button gap and center the remaining two buttons");
                await Centered(net.State.members.Select(m=>"room-player-"+m.id),"Four player buttons are centered with equal spacing");
                check(soloMaterials.All(t=>!t.gameObject.activeInHierarchy),"Single-player floating previews are suspended while the room is active");
                check(ui.Popup==null&&!ui.WindowFocused&&ui.DesktopUIVisible,"The lobby uses tabletop member buttons without a blocking room window");
                foreach(var member in net.State.members)
                {var button=ui.Buttons["room-player-"+member.id];var surface=ui.Surfaces.Single(p=>p.Root.Contains(button));check(surface.TableAligned&&ui.IsReady(button)&&Mathf.Abs(surface.Transform.position.y-s.Tabletop.Layout.materialAnchor.position.y)<.002f,"Player nickname and microphone are available on a table-aligned tile: "+member.name);}
                Color MemberColour(XRUIColorRole role)=>s.Tabletop.Workspace.UI.ActivePalette.Resolve(role,s.progress.data.uiHighContrast,s.progress.data.uiReduceTransparency);
                VisualElement ReadyDot(string id)=>ui.Surfaces.Single(p=>p.Root.Contains(ui.Buttons["room-player-"+id])).Root.Q("room-player-ready-"+id)?.Q("room-player-ready-dot");
                foreach(var member in net.State.members)
                {
                    var dot=ReadyDot(member.id);bool ready=member.confirmed||member.id==net.State.hostId||member.submitted;
                    check(dot!=null&&dot.pickingMode==PickingMode.Ignore&&dot.resolvedStyle.display==DisplayStyle.Flex&&dot.resolvedStyle.backgroundColor==MemberColour(ready?XRUIColorRole.MemberReady:XRUIColorRole.MemberNotReady),"Readiness is an always-visible, passive palette dot: "+member.name);
                }
                string own="room-player-"+net.ClientId;check(ui.Buttons[own].ClassListContains("selected"),"The local member stays highlighted without speaking");
                bool muted=presence.Voice.Muted;await Tap(own);check(presence.Voice.Muted!=muted,"Own player tile toggles the real microphone mute control");
                check(ui.Buttons[own].ClassListContains("selected")&&ui.Buttons[own].resolvedStyle.backgroundColor==MemberColour(XRUIColorRole.Selected),"Local member highlighting persists after changing microphone mute");
                var peerButton=ui.Buttons["room-player-"+peers[0].ClientId];var peerBounds=peerButton.worldBound;
                await peers[0].SendCommand("confirm");await Until(()=>net.State.members.First(m=>m.id==peers[0].ClientId).confirmed,"Peer readiness did not arrive",8);await Frames(12);
                check(ReadyDot(peers[0].ClientId).resolvedStyle.backgroundColor==MemberColour(XRUIColorRole.MemberReady)&&ui.Buttons["room-player-"+peers[0].ClientId]==peerButton&&peerButton.worldBound==peerBounds,"A real peer becoming ready changes red to green without replacing or moving the member button");
                check(!peerButton.ClassListContains("selected"),"Readiness does not highlight a silent remote member as the local member");
                await peers[0].SendCommand("unconfirm");await Until(()=>!net.State.members.First(m=>m.id==peers[0].ClientId).confirmed,"Peer unready state did not arrive",8);await Frames(12);
                check(ReadyDot(peers[0].ClientId).resolvedStyle.backgroundColor==MemberColour(XRUIColorRole.MemberNotReady),"Clearing ready changes the dot back to red");
                var other=net.State.members.First(m=>m.id!=net.ClientId);await Tap("room-player-"+other.id);check(presence.Voice.IsUserMuted(other.id),"Remote player tile changes only that player's local listening mute");
                check(!ui.Buttons.ContainsKey("voice-open")&&ui.MobileWindows.SharedRoot.Q("room-panel-voice")==null,"Voice settings buttons are removed while member microphone controls remain");
                ui.Refresh();await Frames(2);
                check(!ui.Buttons["primary"].enabledInHierarchy&&ui.Buttons["primary"].resolvedStyle.backgroundColor==MemberColour(XRUIColorRole.LaunchUnavailable),"An unavailable multiplayer primary action is gray instead of red");
                foreach(string action in new[]{"room-rules","settings-open","room-leave"})
                {
                    ui.OpenUtility(action);await Frames(20);var shared=ui.MobileWindows;var legacy=shared.SharedRoot.Q("friends-layer");
                    check(ui.Popup!=null&&(action=="settings-open"?shared.SharedModalOpen:!shared.SharedModalOpen&&ui.Popup.Root.name==(action=="room-rules"?"room-match-rules":"room-match-leave")),"Only the requested multiplayer dialog opens, using native MR room dialogs: "+action);
                    for(int refresh=0;refresh<3;refresh++){shared.RefreshFriends();check(legacy.style.display.value==DisplayStyle.None,"Direct room refresh cannot expose the old member list behind "+action);await Frames(2);}
                    check(net.State.members.All(m=>!ui.IsReady(ui.Buttons["room-player-"+m.id])),"The requested dialog hides tabletop member controls: "+action);
                    ui.ClosePopover();await Frames(20);
                    check(!shared.SharedWindowOpen&&shared.SharedRoomOverview&&legacy.style.display.value==DisplayStyle.None,"Closing the dialog does not open the old member window: "+action);
                    check(!ui.Surfaces.Single(p=>p.Root==shared.SharedRoot).Visible,"The shared window surface is hidden after closing "+action);
                }
                await Until(()=>ui.IsReady(ui.Buttons[own]),"Member controls did not return after dialog close",8);
                ui.ShowRoomMembers(true);await Frames(30);
                var teamBack=ui.Surfaces.Single(p=>p.Root.Contains(ui.Buttons["room-teams-back"]));
                check(Mathf.Abs(Mathf.Atan2(teamBack.Offset.x,-teamBack.Offset.z)*Mathf.Rad2Deg+54)<.1f,"With every team control visible the authored layout is not redistributed");
                var opponent=net.State.members.First(m=>m.team!=club.Friends.Member.team);int ownTeam=club.Friends.Member.team;await Tap("room-player-"+opponent.id);await Until(()=>!net.CommandPending,"Swap command did not finish",8);check(net.State.members.First(m=>m.id==opponent.id).team==ownTeam,"Existing team swapping remains available without a player-list window");
                ui.ShowRoomMembers();await Until(()=>!ui.MaterialRowTransitioning&&ui.IsReady(ui.Buttons["room-player-"+net.ClientId]),"Member entrance did not finish before held-contact validation",8);var survivor=ui.Buttons["room-player-"+net.ClientId];var survivorSurface=ui.Surfaces.Single(p=>p.Root.Contains(survivor));var beforeDeparture=survivorSurface.Offset;
                var heldClick=(XRNearClickable)survivor.clickable;var heldDepth=heldClick.ContactDepth;var heldRelease=heldClick.ReleaseDepth;heldClick.ContactDepth=_=>0;heldClick.ReleaseDepth=_=>0;
                using(var d=PointerDownEvent.GetPooled()){d.target=survivor;typeof(XRNearClickable).GetMethod("ProcessDownEvent",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(heldClick,new object[]{d,survivor.contentRect.center,PointerId.trackedPointerIdBase});}
                await peers[2].LeaveRoom();await Until(()=>net.State.members.Count==3,"Departing peer did not leave",8);await Frames(15);check(survivorSurface.Offset==beforeDeparture,"A finger held on a player button freezes reflow while another player leaves");
                heldClick.ReleaseDepth=_=>.03f;typeof(XRNearClickable).GetMethod("CheckContact",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(heldClick,null);
                using(var u=PointerUpEvent.GetPooled()){u.target=survivor;typeof(XRNearClickable).GetMethod("ProcessUpEvent",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(heldClick,new object[]{u,survivor.contentRect.center,PointerId.trackedPointerIdBase});}heldClick.ContactDepth=heldDepth;heldClick.ReleaseDepth=heldRelease;
                await Frames(30);check(ui.Buttons.Keys.Count(id=>id.StartsWith("room-player-",StringComparison.Ordinal)&&!id.EndsWith("-label",StringComparison.Ordinal))==3,"Leaving players are removed from the live member buttons");await Until(()=>ui.Surfaces.Where(p=>p.Visible&&p.Root.ClassListContains("room-player-tile")).All(p=>p.InputReady),"Player reflow did not settle",5);check(ui.Buttons["room-player-"+net.ClientId]==survivor,"Surviving player buttons move in place rather than being destroyed and rebuilt");await Until(()=>ui.Buttons.TryGetValue("room-invite",out var returnedInvite)&&ui.IsReady(returnedInvite),"Invitation did not return when a seat became available",5);check(ui.Buttons.ContainsKey("room-invite"),"Invitation returns when a player leaves the full room");await Centered(net.State.members.Select(m=>"room-player-"+m.id).Append("room-invite"),"Remaining members and invitation contract toward the center without a vacant slot");
                UnityEngine.Object.DestroyImmediate(peers[2].gameObject);peers[2]=new GameObject("Room layout rejoined peer").AddComponent<HeightLanSession>();peers[2].Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peers[2].Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"玩家 4");await Until(()=>net.State.members.Count==4&&!ui.Buttons.ContainsKey("room-invite"),"Fourth player did not rejoin or invitation stayed visible",8);check(!ui.Buttons.ContainsKey("room-invite"),"Invitation hides again after the room fills");
                foreach(var peer in peers){await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending,"Readiness did not settle",8);}
                await Until(()=>ui.Buttons["primary"].enabledInHierarchy,"Room start action did not become available",8);check(ui.Buttons["primary"].style.backgroundColor.value==MemberColour(XRUIColorRole.LaunchReady),"An available multiplayer primary action switches from gray to red");await Tap("primary");await Until(()=>net.State.phase==HeightMatchPhase.Building,"Native host action did not start building",8);await Frames(20);
                check(ui.Popup==null&&ui.DesktopUIVisible&&ui.IsReady(ui.Buttons["dock-menu"]),"Starting the real team match preserves native workshop controls without a room overlay");ui.ShowRoomMembers();await Until(()=>!ui.MaterialRowTransitioning&&net.State.members.All(m=>ui.IsReady(ui.Buttons["room-player-"+m.id])),"Building member entrance did not settle",8);check(ui.Popup==null&&net.State.members.All(m=>ui.IsReady(ui.Buttons["room-player-"+m.id])),"Player microphone tiles remain reachable during building without reopening a member window");

            }
            finally{foreach(var peer in peers){if(peer){await peer.LeaveRoom();UnityEngine.Object.DestroyImmediate(peer.gameObject);}}if(club.Friends.Active)club.Friends.Leave();presence.Voice.CaptureAllowed=capture;presence.Voice.SetMuted(wasMuted);}
            await Frames(20);
            try{await club.Friends.Enter(false,"invalid-invite","connection failure fixture");throw new InvalidOperationException("Invalid invite unexpectedly joined");}
            catch(Exception error)when(error is ArgumentException||error.Message.Contains("邀请地址")){}
            ui.Refresh();check(!club.Friends.Connecting&&!ui.RoomConnectionShowing&&!ui.RoomMode&&!ui.RoomConnectionSurface.Visible,"A failed join clears tabletop loading and restores solo controls");
            check(soloMaterials.All(t=>t&&materials.Tokens.Contains(t)),"Leaving the room restores the original floating material instances");check(!ui.RoomMode&&!ui.Buttons.Keys.Any(k=>k.StartsWith("room-player-",StringComparison.Ordinal)),"Leaving multiplayer restores the solo UI and removes member controls");
        }
    }
}
#endif
