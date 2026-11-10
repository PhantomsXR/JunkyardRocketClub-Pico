using System;
using System.Linq;
using TMPro;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        HeightLanDiscovery roomBrowser;string roomName,roomRevision;float roomTick;bool roomWindow;int roomGeneration;
        HeightMatchMode createMode=HeightMatchMode.HeightChallenge;
        WindowFlow roomFlow;string roomOffers;
        void ShowFriends()
        {
            BeginPopover(Club.Friends.Active?"好友房":"一起上天 · 好友",null,540);roomWindow=true;
            roomName=roomName??PlayerPrefs.GetString("JRC.Friends.PlayerName","火箭搭子");
            if(Club.Friends.Active){DrawFriendRoom();return;}
            var name=MakeInput(popup,"friend-name",roomName,new Vector2(0,175),new Vector2(420,48));name.onValueChanged.AddListener(value=>roomName=value);
            MakeButton(popup,"friends-refresh","查找附近好友房",StartRoomBrowse,new Vector2(0,110),new Vector2(420,40));
            var flow=new WindowFlow(this,202);((RectTransform)flow.body.parent.parent).anchoredPosition=new Vector2(0,-20);
            roomFlow=flow;roomOffers=null;DrawRoomOffers();
            MakeButton(popup,"friends-manual","通过地址加入",()=>ShowFriendJoin(""),new Vector2(-110,-218),new Vector2(200,48));
            MakeButton(popup,"friends-host","创建房间",ShowFriendCreate,new Vector2(110,-218),new Vector2(200,48));
        }
        async void StartRoomBrowse()
        {
            int generation=++roomGeneration;roomBrowser?.Dispose();roomBrowser=null;
            try{await HeightLanPlatform.EnsurePermission();if(!this||!roomWindow||generation!=roomGeneration)return;roomBrowser=new HeightLanDiscovery(HeightLanSession.CompatibilitySignature(WorkshopAssets.Active.matchWorld));roomBrowser.Browse();ShowFriends();}
            catch(Exception e){if(this&&generation==roomGeneration)ShowInformation("连接方法",e.Message);}
        }
        void ShowFriendJoin(string invite)
        {
            BeginPopover("通过地址加入",null,400);roomWindow=true;
            var address=MakeInput(popup,"friend-invite",invite,new Vector2(-55,65),new Vector2(310,52));MakeButton(popup,"friend-paste","粘贴",()=>address.text=GUIUtility.systemCopyBuffer,new Vector2(165,65),new Vector2(90,52));
            var password=MakeInput(popup,"friend-password","",new Vector2(0,-10),new Vector2(420,52));
            MakeButton(popup,"friends-entry-back","返回",ShowFriends,new Vector2(-110,-125),new Vector2(200,48));MakeButton(popup,"friend-join","加入房间",()=>EnterFriend(false,address.text,password.text),new Vector2(110,-125),new Vector2(200,48));
        }
        void ShowFriendCreate()
        {
            BeginPopover("创建好友房",null,540);roomWindow=true;
            for(int i=0;i<HeightMatchModes.Choices.Length;i++){var mode=HeightMatchModes.Choices[i];var button=MakeButton(popup,"friends-mode-"+mode,HeightMatchModes.Name(mode),()=>{createMode=mode;ShowFriendCreate();},new Vector2(-110+i%2*220,155-i/2*58),new Vector2(200,48));button.GetComponentInChildren<TMP_Text>().fontSize=15;StyleButton(button,mode==createMode);}
            MakeText(popup,"friends-mode-description",HeightMatchModes.Description(createMode),new Vector2(0,-48),new Vector2(420,100),15);
            var password=MakeInput(popup,"friend-password","",new Vector2(0,-133),new Vector2(420,48));password.characterLimit=32;
            MakeButton(popup,"friends-entry-back","返回",ShowFriends,new Vector2(-110,-218),new Vector2(200,48));
            var create=MakeButton(popup,"friend-host","创建房间",()=>EnterFriend(true,null,password.text),new Vector2(110,-218),new Vector2(200,48));password.onValueChanged.AddListener(value=>create.interactable=HeightLanSession.ValidPassword(value));
        }
        async void EnterFriend(bool host,string invite,string password)
        {try{DisposeRoomBrowser();PlayerPrefs.SetString("JRC.Friends.PlayerName",roomName??"火箭搭子");await Club.Friends.Enter(host,invite,roomName??"火箭搭子",password,createMode);if(this)ShowFriends();}catch(Exception e){if(this)ShowInformation("好友房",e.Message);}}
        void DrawFriendRoom()
        {
            var friends=Club.Friends;var net=friends.Network;var state=net.State;var flow=new WindowFlow(this,330);
            roomRevision=state?.revision.ToString();
            if(state==null){flow.Text("friend-state","正在连接好友房…");return;}
            flow.Text("friend-state",HeightMatchModes.Name(state.mode)+"\n"+HeightMatchModes.Description(state.mode));
            foreach(var member in state.members)
            {
                var other=member;flow.Text("friend-seat-"+member.seat,member.name+(member.id==net.ClientId?" · 你":"")+" · "+(!member.connected?"重连中":member.confirmed||member.id==state.hostId?"已准备":"未准备")+"\n本轮 "+(member.roundScore*.1f).ToString("F1")+" m · 积分 "+member.totalPoints);
                if(state.mode==HeightMatchMode.TeamCoop&&member.team!=friends.Member?.team)flow.Button("friends-swap-"+member.seat,"与 "+member.name+" 换队",()=>friends.Action("swap-team/"+other.id));
            }
            if(friends.InRoom)flow.Button("friend-action",net.IsHost?"开始比赛":friends.Member?.confirmed==true?"取消准备":"准备",()=>friends.Action(net.IsHost?"start":friends.Member?.confirmed==true?"unconfirm":"confirm"));
            else if(state.phase==HeightMatchPhase.Drafting)
            {
                flow.Text("friends-draft-turn","第 "+HeightScrapDraft.PickRound(state)+" 轮选材 · "+(state.DraftTurn==net.ClientId?"轮到你":"等待其他玩家"));
                foreach(var stock in state.draftPool){var value=stock;var definition=S.shop.catalog.FirstOrDefault(d=>d.id==stock.definitionId);flow.Button("draft-pick-"+stock.definitionId,(definition?definition.title:stock.definitionId)+" ×"+stock.packSize+" · 剩余 "+stock.remaining,()=>friends.Action("draft-pick/"+value.definitionId),state.DraftTurn==net.ClientId&&HeightScrapDraft.Available(state,stock));}
            }
            else if(state.phase==HeightMatchPhase.Building)
            {
                flow.Text("friends-budget","本轮构筑预算 · "+state.Budget+" 金币");flow.Button("friend-build","回到组装",ClosePopover);
                flow.Button("friend-submit",friends.Member?.submitted==true?"取消提交":"提交当前作品",()=>friends.Action(friends.Member?.submitted==true?"unready":"submit"),friends.Member?.eliminated!=true);
                if(state.mode==HeightMatchMode.TeamCoop)flow.Button("friends-handover",friends.Team?.editorId==net.ClientId?"交给队友改装":"请求接手改装",()=>friends.Action(friends.Team?.editorId==net.ClientId?"pass-edit":"request-edit"));
            }
            else if(state.phase==HeightMatchPhase.Results)flow.Button("friend-next","确认 / 下一轮",()=>friends.Action("next"));
            else if(state.phase==HeightMatchPhase.Complete)flow.Button("friend-return-room","返回房间",()=>friends.Action("return-room"));
            flow.Button("friend-copy","复制邀请",()=>GUIUtility.systemCopyBuffer=net.Invite);
            flow.Button("friend-leave","离开房间",()=>{friends.Leave();ShowFriends();});
            if(!string.IsNullOrEmpty(friends.BusyError))flow.Text("friend-error",friends.BusyError);
        }
        void TickMobileWindows()
        {
            if(!roomWindow||!Popover||Time.unscaledTime<roomTick)return;roomTick=Time.unscaledTime+.3f;roomBrowser?.Tick();
            if(Club.Friends.Active&&roomRevision!=Club.Friends.Network.State?.revision.ToString())ShowFriends();
            else if(!Club.Friends.Active&&roomFlow!=null&&roomFlow.body)DrawRoomOffers();
        }
        void DrawRoomOffers()
        {
            var key=(roomBrowser?.Error??"")+string.Join("/",roomBrowser?.Rooms.Select(r=>r.roomId+r.compatible)??Enumerable.Empty<string>());if(roomOffers==key)return;roomOffers=key;roomFlow.Clear();
            roomFlow.Text("friends-search-status",roomBrowser?.Error??"查找同一网络的好友房，或通过邀请地址加入。",15);
            if(roomBrowser!=null)foreach(var offer in roomBrowser.Rooms){var value=offer;roomFlow.Button("friend-room-"+offer.roomId,offer.name+" · "+HeightMatchModes.Name(offer.mode)+(offer.hasPassword?" · 需要密码":""),()=>ShowFriendJoin(value.Invite),offer.compatible,60);}
        }
        void StopRoomWindow(){roomWindow=false;roomRevision=null;roomFlow=null;}
        void DisposeRoomBrowser(){roomGeneration++;roomBrowser?.Dispose();roomBrowser=null;}
    }
}
