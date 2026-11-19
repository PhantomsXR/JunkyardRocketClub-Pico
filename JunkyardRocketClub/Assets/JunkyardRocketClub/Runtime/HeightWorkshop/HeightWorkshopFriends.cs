using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        HeightFriendMatch friends;
        VisualElement friendLayer,friendPanel,friendRows,friendHeader,friendFooter,friendLabels,friendInspector;
        Label friendTitle,friendStatus,friendGold,friendTimer,friendPhase,friendProgress,friendReason,friendMetric,friendPlace,friendBonus,friendConnection;
        Button friendMain,friendSecondary,friendBack,friendRules,friendMembers,friendWide,friendSelf;
        VisualElement friendBuildInfo,friendPreparation;
        Label friendBuildRound,friendBuildClock,friendBuildProgress,friendWaterValue;
        Slider friendWater;
        string friendView,friendRosterKey,friendScoreKey,friendRoomId,friendName="火箭搭子",friendInvite="",friendEntryError,friendFocusId,friendWalletTooltip;
        bool friendFollow,friendWasActive,friendJoining;HeightMatchMode friendCreateMode=HeightMatchMode.HeightChallenge;
        double friendLostAt=-1;
        float friendCopiedUntil,friendBrowseRefreshAt;
        readonly Dictionary<string,int> friendNumbers=new Dictionary<string,int>();
        readonly Dictionary<string,Button> friendWorldTags=new Dictionary<string,Button>();
        readonly Dictionary<string,Label> friendHeightValues=new Dictionary<string,Label>();
        readonly Color[] friendColors={new Color32(40,95,107,255),new Color32(144,96,24,255),new Color32(118,96,133,255),new Color32(161,79,60,255)};
        HeightLanDiscovery friendBrowser;VisualElement friendRooms;Label friendSearchStatus;string friendRoomsKey;float friendSearchAt;int friendSearchGeneration;
        CancellationTokenSource publicMatchSearch;
        bool publicMatchRequest;
        bool FriendAssemblySurface=>friends!=null&&friends.AssemblySurface;
        bool FriendEntryOpen=>modalOpen&&root.Q("modal-dialog").ClassListContains("friends-entry-dialog");
        public void SetupFriendsUI(HeightFriendMatch controller)
        {
            friends=controller;var styles=Resources.Load<StyleSheet>("HeightFriendsStyles");if(styles)root.styleSheets.Add(styles);
            var open=FriendButton(root.Q("top-bar"),Touch?"好友":"一起上天","users",OpenFriends,"friends-open","hud-button");open.tooltip="一起上天 · 公开匹配与好友房";if(Touch)open.style.fontSize=14;
            open.PlaceBehind(root.Q("settings-open"));
            friendLayer=new VisualElement{name="friends-layer",pickingMode=PickingMode.Ignore};friendLayer.AddToClassList("friends-layer");
            hud.Insert(hud.IndexOf(root.Q("modal-layer")),friendLayer);friendLayer.style.display=DisplayStyle.None;
            friendBuildInfo=FriendElement(root.Q("top-bar"),"friends-build-info","friend-build-status");
            root.Q("top-bar").Insert(0,friendBuildInfo);friendBuildInfo.style.display=DisplayStyle.None;
            var status=FriendElement(friendBuildInfo,null,"friend-build-status-copy");
            friendBuildRound=FriendLabel(status,"","friend-build-round","friends-build-round");
            var timing=FriendElement(status,null,"friend-build-timing");friendBuildClock=FriendLabel(timing,"","friend-build-clock","friends-build-clock");friendBuildProgress=FriendLabel(timing,"","friend-build-progress","friends-build-progress");
            FriendButton(friendBuildInfo,"详情","help",ShowFriendBuildDetails,"friends-build-rules");
            friendPreparation=FriendElement(root.Q("bottom"),"friends-preparation","friend-preparation screen-blocker");root.Q("bottom").Insert(0,friendPreparation);friendPreparation.style.display=DisplayStyle.None;
            friendWaterValue=FriendLabel(friendPreparation,"","friend-water-value","friends-water-value");
            friendWater=new Slider(.1f,.7f){name="friends-water"};friendWater.AddToClassList("friend-water-inline");friendPreparation.Add(friendWater);
            friendWater.RegisterValueChangedCallback(e=>{if(friends.Editing)friends.SetFill(e.newValue);});
            FriendLabel(friendPreparation,"水＋空气 · 自动安全充气","friend-water-caption");WorkshopControlSkin.Apply(friendPreparation,Touch);
            friendName=PlayerPrefs.GetString("JRC.Friends.PlayerName","火箭搭子");
        }
        VisualElement FriendElement(VisualElement parent,string name,string style)
        {var e=new VisualElement{name=name,pickingMode=PickingMode.Ignore};if(style!=null)foreach(var c in style.Split(' '))if(c.Length>0)e.AddToClassList(c);parent.Add(e);return e;}
        void RefreshFriendHeader(bool active,bool editing)
        {
            var open=root.Q<Button>("friends-open");if(open==null)return;
            bool iconOnly=hud.resolvedStyle.width<(Touch?840:1200);
            bool wasIcon=open.ClassListContains("friend-entry-icon");
            FriendText(open,iconOnly?"":active?"房间":Touch?"好友":"一起上天");
            open.tooltip=active?"房间 · 成员与离开":"一起上天 · 公开匹配与好友房";
            open.EnableInClassList("friend-entry-icon",iconOnly);
            open.style.width=iconOnly?50:StyleKeyword.Null;
            if(iconOnly)open.style.minWidth=50;
            else if(wasIcon){open.style.minWidth=80;friendButtonMeasures.Remove(open);}
            hud.EnableInClassList("friend-header-compact",Touch&&editing&&hud.resolvedStyle.width<680);
        }
        Button FriendButton(VisualElement parent,string text,string icon,Action action,string name=null,string style=null)
        {
            var b=ActionButton(parent,text,action,name,"friend-button");if(style!=null)foreach(string c in style.Split(' '))if(c.Length>0)b.AddToClassList(c);
            if(icon!=null){b.Add(new HeightIcon(icon));b.AddToClassList("friend-icon-button");b.style.paddingLeft=42;b.style.unityTextAlign=TextAnchor.MiddleLeft;}return b;
        }
        sealed class FriendButtonMeasure{public FriendButtonMeasure(){}public string text;public float font,padding;}
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button,FriendButtonMeasure> friendButtonMeasures=new System.Runtime.CompilerServices.ConditionalWeakTable<Button,FriendButtonMeasure>();
        void FitFriendButtons()
        {
            if(root==null)return;
            foreach(var b in root.Query<Button>(className:"friend-button").ToList())
            {
                if(!Visible(b)||string.IsNullOrEmpty(b.text)||b.resolvedStyle.fontSize<=0)continue;
                float padding=b.resolvedStyle.paddingLeft+b.resolvedStyle.paddingRight;var measured=friendButtonMeasures.GetOrCreateValue(b);
                if(measured.text==b.text&&Mathf.Approximately(measured.font,b.resolvedStyle.fontSize)&&Mathf.Approximately(measured.padding,padding))continue;
                measured.text=b.text;measured.font=b.resolvedStyle.fontSize;measured.padding=padding;
                float width=b.MeasureTextSize(b.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x;
                float target=Mathf.Ceil(width+b.resolvedStyle.paddingLeft+b.resolvedStyle.paddingRight+4);
                target=Mathf.Max(Touch?90:80,target);
                if(Mathf.Abs(b.style.minWidth.value.value-target)>.5f)b.style.minWidth=target;
            }
        }
        Label FriendLabel(VisualElement parent,string text,string style,string name=null)
        {var label=Label(parent,text,null,name);if(style!=null)foreach(var c in style.Split(' '))if(c.Length>0)label.AddToClassList(c);return label;}
        static void FriendText(TextElement e,string text){if(e!=null)ClubLocaleView.Set(e,text);}
        int FriendNumber(string id)=>id=="team-1"?1:id=="team-2"?2:friendNumbers.TryGetValue(id??"",out var n)?n:1;
        Label FriendIdentity(VisualElement parent,string id)
        {var badge=FriendLabel(parent,FriendNumber(id).ToString("00"),"friend-identity");badge.style.backgroundColor=friendColors[FriendNumber(id)-1];return badge;}
        void RememberFriendName()
        {var input=root.Q<TextField>("friends-name");if(input!=null)friendName=input.value.Trim();}
        void StopFriendBrowse(){friendSearchGeneration++;friendBrowser?.Dispose();friendBrowser=null;friendRoomsKey=null;}
        void SetPublicMatchButton(bool searching)
        {
            var button=root.Q<Button>("friends-refresh");
            FriendText(button,searching?"取消匹配":"公开匹配");
            button?.Q<HeightIcon>()?.SetSymbol(searching?"close":"users");
        }
        void CancelPublicMatch()
        {
            var search=publicMatchSearch;
            publicMatchSearch=null;
            if(search==null)return;
            search.Cancel();
            if(FriendEntryOpen)SetPublicMatchButton(false);
        }
        async void TogglePublicMatch()
        {
            if(publicMatchSearch!=null)
            {
                CancelPublicMatch();
                FriendText(friendSearchStatus,"已取消匹配");
                friendEntryError="已取消匹配";
                RefreshFriends();
                return;
            }
            if(publicMatchRequest||friendJoining||friends.Connecting||!FriendEntryOpen)return;
            RememberFriendName();
            if(string.IsNullOrWhiteSpace(friendName)||friendName.Any(char.IsControl))
            {Toast("先填写一个有效的玩家名字",important:true);return;}
            PlayerPrefs.SetString("JRC.Friends.PlayerName",friendName);
            using var search=new CancellationTokenSource(TimeSpan.FromSeconds(100));
            publicMatchSearch=search;publicMatchRequest=true;
            bool matched=false;
            friendEntryError=null;
            SetPublicMatchButton(true);
            FriendText(friendSearchStatus,"正在匹配在线玩家…");
            RefreshFriends();
            try
            {
                await friends.EnterPublic(friendName,search.Token,()=>
                {
                    matched=friendJoining=true;
                    publicMatchSearch=null;
                    CloseModal();
                });
                if(this&&FriendEntryOpen)CloseModal();
            }
            catch(Exception error)
            {
                if(!this||!matched&&(publicMatchSearch!=search||!FriendEntryOpen))return;
                if(matched){friendJoining=false;OpenFriends();}
                friendEntryError=search.IsCancellationRequested?"匹配超时，请重试":"暂时无法完成公开匹配，请重试";
                if(!search.IsCancellationRequested)Debug.LogWarning("Public matchmaking: "+error.GetType().Name);
                FriendText(friendSearchStatus,friendEntryError);
            }
            finally
            {
                publicMatchRequest=false;
                if(matched)friendJoining=false;
                if(publicMatchSearch==search){publicMatchSearch=null;SetPublicMatchButton(false);}
                if(this)RefreshFriends();
            }
        }
        void StartFriendBrowse()=>BeginFriendBrowse(true);
        void ResumeFriendBrowse()=>BeginFriendBrowse(false);
        async void BeginFriendBrowse(bool allowPermissionPrompt)
        {
            RememberFriendName();StopFriendBrowse();int generation=friendSearchGeneration;friendSearchAt=Time.unscaledTime;friendEntryError=null;
            FriendText(friendSearchStatus,"正在查找同一网络的好友房…");if(friendRooms!=null)Clear(friendRooms);
            try
            {
                await HeightLanPlatform.EnsurePermission(allowPermissionPrompt);if(generation!=friendSearchGeneration||!FriendEntryOpen)return;
                friendBrowser=new HeightLanDiscovery(HeightLanSession.CompatibilitySignature(WorkshopAssets.Active.matchWorld));friendBrowser.Browse();RefreshFriendBrowser(true);
            }
            catch(Exception e)
            {
                if(generation!=friendSearchGeneration||!FriendEntryOpen)return;friendEntryError=e.Message;FriendText(friendSearchStatus,"需要本地网络权限");Clear(friendRooms);
                FriendLabel(friendRooms,e.Message,"friend-copy");FriendButton(friendRooms,"查看连接方法","help",ShowFriendNetworkHelp,"friends-permission");
            }
        }
        void RefreshFriendBrowser(bool force=false)
        {
            if(friendBrowser==null||!FriendEntryOpen||friendRooms==null)return;
            if(!force&&Time.unscaledTime<friendBrowseRefreshAt)return;friendBrowseRefreshAt=Time.unscaledTime+.25f;friendBrowser.Tick();
            var rooms=friendBrowser.Rooms;bool searching=Time.unscaledTime-friendSearchAt<3;
            FriendText(friendSearchStatus,publicMatchSearch!=null?"正在匹配在线玩家…":friendEntryError??friendBrowser.Error??(rooms.Count>0?"找到 "+rooms.Count+" 个好友房":searching?"正在查找同一网络的好友房…":"还没发现好友房 · 请让朋友创建房间"));
            string key=string.Join("/",rooms.Select(r=>r.roomId+"/"+r.address+"/"+r.port+"/"+r.version+"/"+r.pin+"/"+r.name+"/"+r.hasPassword+"/"+r.mode))+"/"+searching;
            if(key==friendRoomsKey&&!force)return;friendRoomsKey=key;Clear(friendRooms);
            if(rooms.Count==0)
            {
                var empty=FriendElement(friendRooms,null,"friend-empty");empty.Add(new HeightIcon("wifi"));FriendLabel(empty,searching?"正在发现附近房间":"同一网络，一起开工。","friend-empty-title");
                FriendLabel(empty,"找不到时，可以使用房主复制的完整邀请地址。","friend-copy");return;
            }
            foreach(var offer in rooms)
            {
                var row=FriendElement(friendRooms,null,"friend-room-card");row.Add(new HeightIcon(offer.hasPassword?"lock":"wifi"));var copy=FriendElement(row,null,"friend-room-copy");
                FriendLabel(copy,ClubLocale.Raw(offer.name)+"的火箭局","friend-room-name");FriendLabel(copy,offer.compatible?((offer.hasPassword?"需要密码 · ":"局域网 · ")+HeightMatchModes.Name(offer.mode)):"游戏或材料版本不同","friend-caption");
                var join=FriendButton(row,offer.compatible?"加入":"版本不同","forward",()=>{RememberFriendName();if(offer.hasPassword)OpenFriendPassword(offer.Invite);else EnterFriend(false,friendName,offer.Invite);},"friends-room-"+offer.roomId);
                join.SetEnabled(offer.compatible&&!friendJoining);
            }
            WorkshopControlSkin.Apply(friendRooms,Touch);
        }
        public void RefreshFriendCatalog(){builtCategory=(PartKind)(-1);ChooseCategory(category);Refresh();}
        void OpenFriends()
        {
            if(friendJoining)return;if(friends.Active){ShowFriendMenu();return;}
            if(owner.Rankings.Participating){Information("先返回自由工坊","请退出标准挑战，再加入好友房。单人设计会保留。");return;}
            var body=OpenModal("一起上天");var dialog=root.Q("modal-dialog");dialog.AddToClassList("friends-dialog");dialog.AddToClassList("friends-entry-dialog");
            var layout=FriendElement(body,"friends-entry-layout","friend-entry-layout");
            var intro=FriendElement(layout,null,"friend-entry-intro");FriendLabel(intro,"JUNKYARD ROCKET CLUB","friend-eyebrow");FriendLabel(intro,"好点子，\n一起飞。","friend-intro-title");
            intro.Add(new HeightIcon("Bottle"));FriendLabel(intro,"2–4 人 · 公开匹配与局域网","friend-copy");FriendLabel(intro,"多种玩法，一起改装。\n不扣单人工坊金币。","friend-copy");
            var discovery=FriendElement(layout,null,"friend-discovery");
            var name=new TextField("你的名字"){name="friends-name",value=friendName,maxLength=24};discovery.Add(name);name.RegisterValueChangedCallback(e=>friendName=e.newValue);
            var head=FriendElement(discovery,null,"friend-discovery-head");FriendLabel(head,"附近的好友房","friend-section-title");FriendButton(head,"公开匹配","users",TogglePublicMatch,"friends-refresh");
            friendSearchStatus=FriendLabel(discovery,friendEntryError??"正在搜索…","friend-caption","friends-search-status");
            var roomScroll=new ScrollView(ScrollViewMode.Vertical){name="friends-room-scroll",horizontalScrollerVisibility=ScrollerVisibility.Hidden};roomScroll.AddToClassList("friend-room-scroll");discovery.Add(roomScroll);friendRooms=roomScroll.contentContainer;friendRooms.name="friends-discovered";
            FriendButton(root.Q("modal-actions"),"返回","back",()=>{RememberFriendName();CloseModal();},"friends-entry-back");
            FriendButton(root.Q("modal-actions"),"通过地址加入","copy",OpenFriendManual,"friends-manual");
            FriendButton(root.Q("modal-actions"),"创建房间","plus",OpenFriendCreate,"friends-host","friend-primary");StartFriendBrowse();
        }
        void OpenFriendCreate()=>OpenFriendModePicker(false);
        void OpenFriendModePicker(bool publicRoom)
        {
            RememberFriendName();var body=OpenModal(publicRoom?"选择玩法":"创建房间");var dialog=root.Q("modal-dialog");dialog.AddToClassList("friends-dialog");
            VisualElement modes=body,details=body;
            if(sharedWindowsOnly)
            {
                sharedTabletopModal=false;dialog.AddToClassList("mr-friends-create");
                var columns=FriendElement(body,"friends-create-columns","friends-create-columns");
                modes=FriendElement(columns,"friends-create-modes","friends-create-modes");details=FriendElement(columns,"friends-create-details","friends-create-details");
            }
            var choices=FriendElement(modes,"friends-mode-choices","friend-mode-choices");
            var description=FriendLabel(details,HeightMatchModes.Description(friendCreateMode),"friend-copy","friends-mode-description");
            var modeButtons=new Dictionary<HeightMatchMode,Button>();
            if(publicRoom&&friendCreateMode==HeightMatchMode.TeamCoop&&friends.Network.State.members.Count(m=>m.connected)<4)
            {friendCreateMode=HeightMatchMode.HeightChallenge;FriendText(description,HeightMatchModes.Description(friendCreateMode));}
            foreach(var option in HeightMatchModes.Choices)
            {
                var selectedMode=option;var button=FriendButton(choices,HeightMatchModes.Name(option),option==HeightMatchMode.TeamCoop?"users":"flag",()=>
                {friendCreateMode=selectedMode;FriendText(description,HeightMatchModes.Description(selectedMode));foreach(var pair in modeButtons)pair.Value.EnableInClassList("friend-mode-selected",pair.Key==selectedMode);},"friends-mode-"+option);
                button.EnableInClassList("friend-mode-selected",option==friendCreateMode);modeButtons.Add(option,button);
                if(publicRoom&&option==HeightMatchMode.TeamCoop)button.SetEnabled(friends.Network.State.members.Count(m=>m.connected)==4);
            }
            var password=new TextField("房间密码"){name="friends-create-password",isPasswordField=true,maxLength=32};details.Add(password);
            if(publicRoom)
            {
                password.style.visibility=Visibility.Hidden;
                if(!sharedWindowsOnly)FriendLabel(body,"","friend-copy");
                FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"friends-entry-back");
                FriendButton(root.Q("modal-actions"),"确认玩法","check",()=>
                {CloseModal();friends.Action("mode/"+(int)friendCreateMode);},"friends-create-confirm","friend-primary");
                return;
            }
            if(!sharedWindowsOnly)FriendLabel(body,"可留空；设置后，朋友需要输入 4–32 个字符的密码。","friend-copy");
            FriendButton(root.Q("modal-actions"),"返回","back",OpenFriends,"friends-entry-back");
            var create=FriendButton(root.Q("modal-actions"),"创建房间","plus",()=>EnterFriend(true,friendName,null,password.value,friendCreateMode),"friends-create-confirm","friend-primary");
            password.RegisterValueChangedCallback(e=>create.SetEnabled(HeightLanSession.ValidPassword(e.newValue)));
        }
        void OpenFriendPassword(string invite,string error=null)
        {
            var body=OpenModal("输入房间密码");root.Q("modal-dialog").AddToClassList("friends-dialog");
            if(error!=null)FriendLabel(body,error,"friend-error");
            var password=new TextField("房间密码"){name="friends-join-password",isPasswordField=true,maxLength=32};body.Add(password);
            FriendButton(root.Q("modal-actions"),"返回","back",OpenFriends,"friends-entry-back");
            var join=FriendButton(root.Q("modal-actions"),"加入房间","forward",()=>EnterFriend(false,friendName,invite,password.value),"friends-password-join","friend-primary");join.SetEnabled(false);
            password.RegisterValueChangedCallback(e=>join.SetEnabled(!string.IsNullOrEmpty(e.newValue)));
        }
        void OpenFriendManual()
        {
            RememberFriendName();var body=OpenModal("通过邀请地址加入");root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendLabel(body,"请粘贴房主复制的完整邀请地址。","friend-copy");
            var invite=new TextField{value=friendInvite,name="friends-invite",maxLength=256};body.Add(invite);invite.isDelayed=false;
            var password=new TextField("房间密码"){name="friends-manual-password",isPasswordField=true,maxLength=32};body.Add(password);
            FriendLabel(body,"无密码的房间留空。","friend-caption");
            FriendLabel(body,"两台设备需要连接同一网络，并允许本地网络访问。","friend-caption");
            FriendButton(root.Q("modal-actions"),"返回","back",OpenFriends,"friends-entry-back");
            var join=FriendButton(root.Q("modal-actions"),"加入房间","forward",()=>EnterFriend(false,friendName,invite.value,password.value),"friends-join","friend-primary");
            bool Valid(string value)=>Uri.TryCreate(value?.Trim(),UriKind.Absolute,out var uri)&&uri.Scheme=="jrc"&&!string.IsNullOrEmpty(uri.Host)&&uri.Port>0&&uri.Port<=65535&&uri.AbsolutePath.Length>1;
            join.SetEnabled(Valid(invite.value));invite.RegisterValueChangedCallback(e=>{friendInvite=e.newValue;join.SetEnabled(Valid(e.newValue));});
        }
        void ShowFriendNetworkHelp()
        {
            var body=OpenModal("连接同一网络");root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendLabel(body,"两台设备连接同一 Wi-Fi 或可互通的局域网。手机需在系统设置中允许本游戏访问“本地网络”。电脑防火墙需允许本游戏的局域网连接。","friend-copy");
            FriendLabel(body,"路由器的访客网络或设备隔离可能阻止好友互相连接。邀请地址同样需要网络权限。","friend-caption");
            FriendButton(root.Q("modal-actions"),"返回房间列表","back",OpenFriends,"friends-entry-back","friend-primary");
        }
        async void EnterFriend(bool host,string name,string invite,string password=null,HeightMatchMode mode=HeightMatchMode.ClassicBudget)
        {
            if(friendJoining)return;
            if(string.IsNullOrWhiteSpace(name)||name.Any(char.IsControl)){Toast("先填写一个有效的玩家名字",important:true);return;}
            friendName=name.Trim();PlayerPrefs.SetString("JRC.Friends.PlayerName",friendName);friendJoining=true;CloseModal();
            try{await friends.Enter(host,invite,friendName,password,mode);friendEntryError=null;}
            catch(Exception e)
            {
                var message=e.Message;
                if(!host&&message.StartsWith("房间密码")){friendJoining=false;OpenFriendPassword(invite,message);}
                else{OpenFriendsAfterFailure();friendEntryError=message;FriendText(friendSearchStatus,message);}
            }
            finally{friendJoining=false;}
            RefreshFriends();
        }
        void OpenFriendsAfterFailure()
        {friendJoining=false;OpenFriends();friendEntryError=friendEntryError??"连接未成功，请刷新后重试。";FriendText(friendSearchStatus,friendEntryError);}
        void LeaveFriends()
        {
            if(sharedWindowsOnly&&NativeRoomPhases&&friends.Active&&owner.XRUI?.Toolkit!=null){owner.XRUI.Toolkit.OpenNativeRoomLeave();return;}
            if(!friends.Active){CloseModal();return;}
            var body=OpenModal(friends.Network.IsHost?"结束这个好友房？":"离开这场比赛？");root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendLabel(body,friends.Network.IsHost?"你是房主，离开会结束房间。已确认轮次保留，未完成轮次不授予冠军。":"已冻结的设计继续按本轮规则结算；单人工坊蓝图和金币会恢复。","friend-copy");
            FriendButton(root.Q("modal-actions"),"留在这里","back",CloseModal,"modal-close");FriendButton(root.Q("modal-actions"),"离开并返回工坊","exit",()=>{CloseModal();friends.Leave();},"modal-confirm","friend-danger");
        }
        void ShowFriendMenu()
        {
            if(sharedWindowsOnly&&NativeRoomPhases&&friends.Active&&owner.XRUI?.Toolkit!=null){owner.XRUI.Toolkit.OpenNativeRoomMenu();return;}
            if(!friends.Active)return;var body=OpenModal("这场比赛");sharedTabletopModal=true;root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendButton(body,"查看成员","users",ShowFriendMembers,"friends-menu-members");FriendButton(body,"规则","help",ShowFriendRules,"friends-menu-rules");
            if(friends.Network.State?.phase==HeightMatchPhase.Complete)FriendButton(body,"本局数据","chart",ShowFriendMatchData,"friends-match-data");
            FriendButton(body,"离开房间并返回工坊","exit",LeaveFriends,"friends-menu-leave","friend-danger");FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"modal-close");
        }
        void CopyFriendInvite()
        {GUIUtility.systemCopyBuffer=friends.Network.Invite;friendCopiedUntil=Time.unscaledTime+2.5f;RefreshFriends();}
        void ShowFriendMembers()
        {
            if(sharedWindowsOnly&&owner.XRUI?.Toolkit!=null){owner.XRUI.Toolkit.ShowRoomMembers();return;}
            if(!friends.Active)return;var body=OpenModal("这一局的火箭搭子");sharedTabletopModal=true;root.Q("modal-dialog").AddToClassList("friends-dialog");
            foreach(var p in FriendMembers())
            {var row=FriendElement(body,null,"friend-member-detail");FriendIdentity(row,p.id);var copy=FriendElement(row,null,"friend-grow");FriendLabel(copy,ClubLocale.Raw(p.name)+(p.id==friends.Network.ClientId?" · 你":""),"friend-player-name");FriendLabel(copy,FriendMemberStatus(p),"friend-caption");}
            FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"modal-close");
        }
        void ShowFriendMatchData()
        {
            if(sharedWindowsOnly&&NativeRoomPhases&&friends.Active&&owner.XRUI?.Toolkit!=null){owner.XRUI.Toolkit.OpenNativeRoomMatchData();return;}
            var me=friends.Member;if(me==null)return;var body=OpenModal("你的本局数据");root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendLabel(body,"三轮总高度 · "+(me.totalHeight*.1f).ToString("F1")+" m","friend-section-title");FriendLabel(body,"单轮最高 · "+(me.bestHeight*.1f).ToString("F1")+" m\n总积分 · "+me.totalPoints,"friend-copy");FriendLabel(body,"仅好友赛，不影响正式排行榜。","friend-caption");FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"modal-close");
        }
        void ShowFriendBuildDetails()
        {
            if(!friends.Active)return;var body=OpenModal("本轮改装");root.Q("modal-dialog").AddToClassList("friends-dialog");
            FriendLabel(body,friends.LimitedMaterials?"按已选材料搭建 · 剩余 "+friends.MaterialsRemaining+" 件":HeightMatchModes.Name(friends.Network.State.mode)+" · 已用 "+S.BuildCost+" / "+friends.Budget+" 金币","friend-section-title");
            if(friends.LimitedMaterials)FriendButton(body,"我的材料","Bottle",ShowDraftInventory,"friends-build-inventory");
            if(friends.Network.State.mode==HeightMatchMode.TeamCoop&&friends.Team!=null)
            {
                var team=friends.Team;var editor=friends.Network.State.members.FirstOrDefault(m=>m.id==team.editorId);
                FriendLabel(body,"队伍 "+(team.number==1?"A":"B")+" · "+(editor?.name??"队友")+"正在改装 · 共享版本 "+team.revision,"friend-copy");
                FriendLabel(body,"先由改装者提交，另一位队友确认同一版本。改装中缺少主瓶或喷口的临时设计，会在补齐后同步。","friend-caption");
                bool mine=team.editorId==friends.Network.ClientId,locked=friends.Network.State.members.Any(m=>m.team==team.number&&m.submitted);
                if(!string.IsNullOrEmpty(team.requestedEditorId))FriendLabel(body,"队友请求接手改装","friend-copy");
                var handover=FriendButton(body,mine?"交给队友改装":"请求接手改装","users",()=>{CloseModal();friends.Action(mine?"pass-edit":"request-edit");},"friends-handover");handover.SetEnabled(!locked&&!friends.Network.CommandPending);
                if(locked)FriendButton(body,"取消队伍确认，继续改装","undo",()=>{CloseModal();friends.Action("unready");},"friends-team-unready");
            }
            FriendButton(body,"比赛规则","help",ShowFriendRules,"friends-build-rules-detail");FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"modal-close");
        }
        void ShowFriendRules()
        {
            if(sharedWindowsOnly&&NativeRoomPhases&&friends.Active&&owner.XRUI?.Toolkit!=null){owner.XRUI.Toolkit.OpenNativeRoomRules();return;}
            var body=OpenModal("这局怎么比？");root.Q("modal-dialog").AddToClassList("friends-dialog");
            var mode=friends.Active?friends.Network.State.mode:friendCreateMode;
            bool awaiting=friends.Network?.State?.AwaitingMode==true;
            FriendLabel(body,awaiting?"待选玩法":HeightMatchModes.Name(mode),"friend-section-title");FriendLabel(body,awaiting?"等待房主选择玩法":HeightMatchModes.Description(mode),"friend-copy");
            FriendLabel(body,"统一 20 种材料，最多 3 瓶、24 件、六层。水＋空气，水量 10%–70%，自动安全充气。飞行、风和碰撞规则与单人工坊相同。高度精确到 0.1 m。","friend-copy");
            FriendLabel(body,"仅好友赛，不影响正式排行榜、单人金币或生涯奖励。有效零高度参与排名；未提交没有有效成绩。","friend-caption");
            FriendButton(root.Q("modal-actions"),"知道了","check",CloseModal,"modal-close","friend-confirmed");
        }
        void FriendPrimary()
        {
            var state=friends.Network?.State;if(state==null)return;
            switch(state.phase)
            {case HeightMatchPhase.Lobby:
                if(state.AwaitingMode){if(friends.Network.IsHost)OpenFriendModePicker(true);break;}
                friends.Action(friends.Network.IsHost?"start":friends.Member?.confirmed==true?"unconfirm":"confirm");break;
             case HeightMatchPhase.Drafting:ConfirmDraftPick();break;
             case HeightMatchPhase.Building:friends.Action(friends.Member?.submitted==true?"unready":"submit");break;
             case HeightMatchPhase.Results:friends.Action("next");break;
             case HeightMatchPhase.Complete:if(modalOpen)CloseModal();friends.Action("return-room");break;
             case HeightMatchPhase.Closed:if(modalOpen)CloseModal();friends.Leave();OpenFriends();break;}
        }
        void FriendSecondary(){if(friends.Network?.State?.phase==HeightMatchPhase.Lobby){if(friends.Network.IsPublic)ShowFriendRules();else CopyFriendInvite();}else if(friends.Watching)FriendLook(!friendFollow);else if(friends.Editing)Undo();else ShowFriendRules();}
        void FriendLook(bool own){friendFollow=own;friendFocusId=own?friends.OwnReplayKey:null;friends.LookAt(own?"me":null);RefreshFriends();}
        IEnumerable<HeightMatchMember> FriendMembers()=>friends.Network.State.members.OrderBy(p=>FriendNumber(p.id));
        string FriendMemberStatus(HeightMatchMember p)
        {
            if(p.eliminated)return "已淘汰 · 观赛";if(!p.connected)return "正在重连";var phase=friends.Network.State.phase;
            if(phase==HeightMatchPhase.Complete)return p.returnedToRoom?"已返回房间":"查看比赛结果";
            if(phase==HeightMatchPhase.Lobby)return p.id==friends.Network.State.hostId?"房主 · 已准备":p.confirmed?"已准备":"等待确认规则";
            if(phase==HeightMatchPhase.Results)return !p.submitted?"未提交 · 不计分":p.nextReady?"已准备下一轮":"查看本轮成绩";
            return p.submitted?"已提交设计":"搭建中";
        }
    }
}
