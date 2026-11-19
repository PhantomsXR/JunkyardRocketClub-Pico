using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        float memberInviteCopiedUntil;string memberRowSignature;int memberRowNominalCount;Surface memberInvite;bool memberInviteIntroducing;float memberInviteAt;
        bool MemberInviteAvailable=>RoomMode&&Club.Friends.Network.State?.members.Count<4;
        readonly System.Collections.Generic.Dictionary<string,Surface> memberTiles=new();
        public void ShowRoomMembers(bool teams=false)
        {if(!RoomMode)return;ClearRoomPhaseWindow();ClosePopover();EnsureMobileSurface();mobileUI.UseNativeMemberControls();MenuExpanded=MaterialsExpanded=false;Controller.CancelSelection();RequestRow(teams?"room-teams":"room-members");}
        void BuildRoomMembers(float radius,bool teams)
        {
            memberTiles.Clear();memberInvite=null;memberInviteIntroducing=false;SyncRoomMemberTiles(radius,teams,true);
            if(teams)Tile(row,"room-teams-back","返回成员","back",radius,-54,()=>ShowRoomMembers());
            memberRowNominalCount=row.Count;memberRowSignature=RoomMemberSignature();RefreshRoomMembers();
        }
        void SyncRoomMemberTiles(float radius,bool teams,bool building=false)
        {
            var f=Club.Friends;var state=f.Network.State;if(state==null)return;
            var members=state.members.OrderBy(m=>m.seat).ToArray();bool invite=!teams&&MemberInviteAvailable;int count=members.Length+(invite?1:0);float? vacancy=null;
            foreach(var id in memberTiles.Keys.Where(id=>!members.Any(m=>m.id==id)).ToArray())
            {var old=memberTiles[id];vacancy=Mathf.Atan2(old.Offset.x,-old.Offset.z)*Mathf.Rad2Deg;memberTiles.Remove(id);row.Remove(old);Remove(old);}
            for(int i=0;i<members.Length;i++)
            {
                var member=members[i];string id=member.id;if(memberTiles.TryGetValue(id,out var existing)){if(centeredSlots.TryGetValue(existing,out var slot))slot.order=member.seat;continue;}
                float angle=(i-(count-1)*.5f)*18;
                var surface=Tile(row,"room-player-"+id,member.name,"microphone",radius,angle,()=>
                {
                    if(teams){if(f.Network.State.mode==HeightMatchMode.TeamCoop&&f.Member?.team!=f.Network.State.members.FirstOrDefault(m=>m.id==id)?.team)f.Action("swap-team/"+id);return;}
                    var voice=RoomVoice;if(!voice)return;
                    if(id==f.Network.ClientId)voice.ToggleLocalMicrophone();
                    else voice.MuteUser(id,!voice.IsUserMuted(id));
                    RefreshRoomMembers();
                });
                BindMemberVoiceTooltip(surface,id);
                memberTiles[id]=surface;centeredSlots[surface]=new CenteredSlot{order=member.seat,radius=radius,angle=angle};
                surface.Root.AddToClassList("room-player-tile");
                var ready=new VisualElement{name="room-player-ready-"+id,pickingMode=PickingMode.Ignore};Absolute(ready,new Vector2(61,0),new Vector2(22,22));surface.Root.Add(ready);
                var dot=new VisualElement{name="room-player-ready-dot",pickingMode=PickingMode.Ignore};Absolute(dot,new Vector2(5,5),new Vector2(12,12));
                dot.style.borderTopLeftRadius=dot.style.borderTopRightRadius=dot.style.borderBottomLeftRadius=dot.style.borderBottomRightRadius=6;ready.Add(dot);
            }
            if(invite&&memberInvite==null)
            {
                float angle=vacancy??(count-1)*9;
                memberInvite=Tile(row,"room-invite","邀请","plus",radius,angle,()=>{if(MemberInviteAvailable)OpenUtility(f.Network.IsPublic?"room-rules":"room-invite");});
                centeredSlots[memberInvite]=new CenteredSlot{order=5,radius=radius,angle=angle};
                if(!building)
                {
                    // Fill the vacated slot without rebuilding surviving member controls.
                    memberRowNominalCount=Mathf.Max(memberRowNominalCount,row.Count+1);
                    memberInviteIntroducing=true;memberInviteAt=Time.unscaledTime;memberInvite.Root.style.opacity=0;SetInputReady(memberInvite,false);
                }
            }
        }
        void AnimateMemberInvite()
        {
            if(!memberInviteIntroducing||memberInvite==null)return;
            if(rowChanging||rowEntering){memberInviteIntroducing=false;return;}
            float progress=S.progress.data.uiReduceMotion?1:Mathf.Clamp01((Time.unscaledTime-memberInviteAt)/XRRadialReveal.TravelSeconds);
            RevealTile(memberInvite,progress);
            bool moving=centeredSlots.TryGetValue(memberInvite,out var slot)&&slot.inputBlocked;
            SetInputReady(memberInvite,progress>=1&&!moving);if(progress>=1)memberInviteIntroducing=false;
        }
        string RoomMemberSignature()=>!RoomMode?"":Club.Friends.Network.State==null?"":Club.Friends.Network.State.mode+"/"+string.Join("/",Club.Friends.Network.State.members.OrderBy(m=>m.seat).Select(m=>m.id+":"+m.name+":"+m.seat+":"+m.team));
        void RefreshRoomMembers()
        {
            if(!RoomMode){memberRowSignature=null;memberInviteCopiedUntil=0;return;}
            var f=Club.Friends;var state=f.Network.State;if(state==null)return;
            if(f.InRoom&&!MenuExpanded&&nextRow==null&&(rowMode=="none"||rowMode=="power"))RequestRow("room-members");
            if(rowMode!="room-members"&&rowMode!="room-teams")return;
            if(memberInvite!=null&&!MemberInviteAvailable){row.Remove(memberInvite);Remove(memberInvite);memberInvite=null;memberInviteIntroducing=false;}
            if(!rowChanging&&memberRowSignature!=RoomMemberSignature())
            {
                // Keep the original row transition for additions and mode/name
                // changes. Only a removed player's empty slot contracts in place.
                if(state.members.Any(m=>!memberTiles.ContainsKey(m.id))||state.members.Count==memberTiles.Count){RequestRow(rowMode,true);return;}
                SyncRoomMemberTiles(XRAssemblySceneLayout.InteractionRowRadius,rowMode=="room-teams");memberRowSignature=RoomMemberSignature();
            }
            if(memberInvite!=null)
            {
                bool copied=Time.unscaledTime<memberInviteCopiedUntil;
                Set("room-invite-label",f.Network.IsPublic?"规则":copied?"已复制":"邀请");
                if(Buttons.TryGetValue("room-invite",out var inviteButton))inviteButton.Q<HeightIcon>()?.SetSymbol(f.Network.IsPublic?"book":copied?"check":"plus");
            }
            var voice=RoomVoice;bool teams=rowMode=="room-teams";
            foreach(var member in state.members)
            {
                string id="room-player-"+member.id;if(!Buttons.TryGetValue(id,out var b))continue;
                bool local=member.id==f.Network.ClientId;bool muted=voice&&(local?voice.Muted||voice.CaptureError!=null:voice.IsUserMuted(member.id));
                b.SetEnabled(member.connected&&f.Network.Connected&&(teams?!f.Network.CommandPending&&state.mode==HeightMatchMode.TeamCoop&&f.Member?.team!=member.team:voice&&!f.Network.IsPublic));
                var status=voice?voice.MemberStatus(member.id,member.connected):new XRMemberVoiceStatus(XRMemberVoiceState.Connecting,"语音连接中");
                b.Q<HeightIcon>()?.SetSymbol(teams||f.Network.IsPublic?"users":status.Icon);
                PaintTileSelection(b,local||!teams&&voice&&voice.IsSpeaking(member.id)&&!muted);
                if(!teams&&status.Warning&&b.Q<HeightIcon>() is HeightIcon glyph)glyph.style.color=Colour(XRUIColorRole.PressureWarning);
                b.tooltip=teams||f.Network.IsPublic?null:ClubLocale.Translate(status.Text);
                string name=state.mode==HeightMatchMode.TeamCoop?(member.team==1?"A · ":"B · ")+member.name:member.name;
                Set(id+"-label",name);var surface=surfaces.FirstOrDefault(s=>s.Root.Contains(b));
                var dot=surface?.Root.Q("room-player-ready-"+member.id)?.Q("room-player-ready-dot");
                if(dot!=null)dot.style.backgroundColor=Colour(member.confirmed||member.id==state.hostId||member.submitted?XRUIColorRole.MemberReady:XRUIColorRole.MemberNotReady);
            }
        }
    }
}
