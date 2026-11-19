using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        public bool RoomMode=>Club.Friends&&Club.Friends.Active;
        public bool AvatarEditing=>avatarStage!=null;
        bool CanEditMaterials=>!AvatarEditing&&Club.CanAssemble&&(!RoomMode||Club.Friends.Editing);
        bool MaterialContextVisible=>!AvatarEditing&&Club.Step==HeightStep.Assembly&&S.phase==SessionPhase.Build&&(!RoomMode||Club.Friends.AssemblySurface&&(Club.Friends.Network.State.mode!=HeightMatchMode.TeamCoop||Club.Friends.Team?.editorId==Club.Friends.Network.ClientId&&!Club.Friends.Network.State.members.Any(p=>p.team==Club.Friends.Member?.team&&p.submitted)));
        bool RoomControlsVisible=>RoomMode&&Club.Friends.Network.State?.phase!=HeightMatchPhase.Computing&&Club.Friends.Network.State?.phase!=HeightMatchPhase.Buffering&&Club.Friends.Network.State?.phase!=HeightMatchPhase.Countdown&&Club.Friends.Network.State?.phase!=HeightMatchPhase.Flying;
        bool BenchInputBlocked=>Controller.InputBlocked||WindowFocused;
        Surface walletSurface;
        bool previousRoomMode;bool modeInitialized,restoreSoloNavigation;
        Action restoreRoomMaterials;
        string soloRow;bool soloMaterials,soloMenu;int soloPage;PartKind soloCategory;
        void SyncUIMode()
        {
            bool room=RoomMode;if(modeInitialized&&room==previousRoomMode)return;
            bool leaving=modeInitialized&&previousRoomMode&&!room;
            if(modeInitialized&&!previousRoomMode&&room){soloRow=rowMode;soloMaterials=MaterialsExpanded;soloMenu=MenuExpanded;soloPage=MaterialPage;soloCategory=Controller.Category;}
            modeInitialized=true;previousRoomMode=room;restoreSoloNavigation=leaving;
            if(AvatarEditing)EndAvatarEditing();
            if(room)restoreRoomMaterials=Table.Spatial.Materials.SuspendForTutorial();
            else if(restoreRoomMaterials!=null){var restore=restoreRoomMaterials;restoreRoomMaterials=null;restore();}
            ClosePopover();pendingMaterial=null;ClearPartApproach();captured.Clear();
            foreach(var surface in surfaces)surface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();
            MenuExpanded=MaterialsExpanded=false;QuickDetachMode=false;FinishMaterialPage();
            foreach(var tile in row.ToArray())Remove(tile);row.Clear();rowMode="none";nextRow=null;rowChanging=rowEntering=false;
            RebuildModeDock();state=null;
        }
        void RebuildModeDock()
        {
            foreach(var tile in dock.ToArray())Remove(tile);dock.Clear();if(walletSurface!=null){Remove(walletSurface);walletSurface=null;}
            Tile(dock,"primary","","launch",.205f,-20,PrimaryAction);
            Tile(dock,"dock-materials","材料","grid",.205f,0,ToggleMaterials);
            Tile(dock,"dock-menu",RoomMode?"房间":"菜单",RoomMode?"users":"menu",.205f,20,ToggleMenu);
            if(!RoomMode)BuildWallet();
            MakePrimary(Buttons["primary"]);dockEntering=false;dockWasVisible=false;
        }
        void RestoreSoloNavigation()
        {if(!restoreSoloNavigation)return;restoreSoloNavigation=false;Controller.ChooseCategory(soloCategory);MaterialsExpanded=soloMaterials;MenuExpanded=soloMenu;MaterialPage=soloPage;RequestRow(soloRow??"none",true);}
        void BuildWallet()
        {
            var surface=NewSurface("points-plane",new Vector2(218,64));walletSurface=surface;
            Show(surface,false);
            var button=Button(surface.Root,"points","",()=>OpenUtility("points"));button.AddToClassList("wallet-capsule");
            var icon=new HeightIcon("coin");icon.AddToClassList("wallet-icon");button.Add(icon);Theme(icon,XRUIColorRole.Icon);
            Text(button,"points-label",S.progress.data.coins.ToString(),18).AddToClassList("wallet-value");
            walletDelta=new Label{pickingMode=PickingMode.Ignore};walletDelta.style.fontSize=19;walletDelta.style.unityFontStyleAndWeight=FontStyle.Bold;walletDelta.style.display=DisplayStyle.None;surface.Root.Add(walletDelta);Theme(walletDelta,XRUIColorRole.WindowText);
        }
        void PaintTileSelection(UnityEngine.UIElements.Button button,bool selected)
        {
            button.EnableInClassList("selected",selected);button.style.backgroundColor=selected?Colour(XRUIColorRole.Selected):Color.clear;
            var icon=button.Q<HeightIcon>();if(icon!=null)icon.style.color=Colour(selected?XRUIColorRole.SelectedText:XRUIColorRole.Icon);
        }
        void PaintLaunchAvailability(Button button)
        {
            bool available=button.enabledInHierarchy;var fill=Colour(available?XRUIColorRole.LaunchReady:XRUIColorRole.LaunchUnavailable);
            button.style.backgroundColor=fill;button.style.borderLeftColor=button.style.borderRightColor=button.style.borderTopColor=button.style.borderBottomColor=fill;
            button.style.color=Colour(available?XRUIColorRole.ActionText:XRUIColorRole.SecondaryText);
            var icon=button.Q<HeightIcon>();if(icon!=null)icon.style.color=button.style.color;
        }
        void PrimaryAction()
        {
            if(AvatarEditing){ApplyAvatarDraft();return;}
            if(!RoomMode){Controller.Primary();return;}
            if(!RoomPrimaryAvailable())return;
            EnsureMobileSurface();if(Club.Friends.Member?.eliminated==true)ShowRoomMembers();else mobileUI.InvokeSharedRoomPrimary();
        }
        string RoomPrimaryText()
        {
            var f=Club.Friends;var net=f.Network;var phase=net.State?.phase;var me=f.Member;
            if(net.CommandPending)return "同步中";
            if(f.InRoom&&phase==HeightMatchPhase.Complete)return "等待成员";
            switch(phase)
            {
                case HeightMatchPhase.Lobby:return net.State.AwaitingMode?net.IsHost?"选择玩法":"等待选择玩法":net.IsHost?(net.State.waitingForPublicPlayers?"等待玩家进房":net.State.mode==HeightMatchMode.ScrapDraft?"开始选材":"开始搭建"):me?.confirmed==true?"取消准备":"准备";
                case HeightMatchPhase.Building:
                    if(me?.eliminated==true)return "查看成员";
                    if(me?.submitted==true)return "取消确认";
                    if(net.State.mode==HeightMatchMode.TeamCoop&&!f.Editing)return net.State.members.Any(p=>p.team==me?.team&&p.submitted)?"确认队伍设计":"等待队友";
                    return "提交设计";
                case HeightMatchPhase.Results:return me?.nextReady==true?"等待下一轮":"下一轮";
                case HeightMatchPhase.Complete:return "返回房间";
                case HeightMatchPhase.Drafting:return "选择材料";
                case HeightMatchPhase.Closed:return "返回工坊";
                default:return "同步中";
            }
        }
        bool RoomPrimaryAvailable()
        {
            var f=Club.Friends;var net=f.Network;var state=net.State;var me=f.Member;
            if(state==null||net.CommandPending||(!net.Connected&&state.phase!=HeightMatchPhase.Closed)||S.parts.Any(p=>p.IsHeld))return false;
            if(f.InRoom&&state.phase==HeightMatchPhase.Complete)return false;
            switch(state.phase)
            {
                case HeightMatchPhase.Lobby:return state.AwaitingMode?net.IsHost:!net.IsHost||!state.waitingForPublicPlayers&&state.members.Count>=(state.mode==HeightMatchMode.TeamCoop?4:2)&&state.members.All(p=>p.connected&&(p.id==state.hostId||p.confirmed));
                case HeightMatchPhase.Building:return me?.eliminated==true||me?.submitted==true||f.Preflight(out _)==null&&(f.Editing||state.mode==HeightMatchMode.TeamCoop&&state.members.Any(p=>p.team==me?.team&&p.submitted));
                case HeightMatchPhase.Results:return me?.nextReady!=true;
                case HeightMatchPhase.Complete:return me?.returnedToRoom!=true;
                case HeightMatchPhase.Closed:return true;
                default:return false;
            }
        }
    }
}
