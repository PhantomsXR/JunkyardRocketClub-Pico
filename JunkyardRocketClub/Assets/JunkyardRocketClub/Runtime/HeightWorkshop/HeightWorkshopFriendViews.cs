using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        readonly Dictionary<VisualElement,StyleEnum<DisplayStyle>> friendDisplays=new Dictionary<VisualElement,StyleEnum<DisplayStyle>>();
        float friendUiScale=-1;bool friendWasTouch;
        void FriendSheet(string title,string subtitle,bool lobby=false)
        {
            friendPanel=FriendElement(friendLayer,"friends-panel","friend-sheet screen-blocker");friendPanel.pickingMode=PickingMode.Position;
            friendHeader=FriendElement(friendPanel,"friends-sheet-head","friend-sheet-head");var copy=FriendElement(friendHeader,null,"friend-grow");
            friendTitle=FriendLabel(copy,title,"friend-title","friends-title");FriendLabel(copy,subtitle,"friend-caption");
            if(lobby){bool online=friends.Network.IsPublic;friendSecondary=FriendButton(friendHeader,online?"规则":"邀请",online?"help":"copy",FriendSecondary,"friends-secondary");friendBack=FriendButton(friendHeader,"离开","exit",LeaveFriends,"friends-leave");}
            else FriendButton(friendHeader,"更多","more",ShowFriendMenu,"friends-menu");
            friendStatus=FriendLabel(friendPanel,"","friend-banner","friends-status");
            var scroll=new ScrollView(ScrollViewMode.Vertical){name="friends-body",horizontalScrollerVisibility=ScrollerVisibility.Hidden};scroll.AddToClassList("friend-sheet-body");friendPanel.Add(scroll);friendRows=scroll.contentContainer;friendRows.AddToClassList("friend-sheet-content");
            friendFooter=FriendElement(friendPanel,"friends-actions","friend-sheet-foot");friendReason=FriendLabel(friendFooter,"","friend-foot-reason","friends-reason");
            friendMain=FriendButton(friendFooter,"","check",FriendPrimary,"friends-primary","friend-primary");
        }
        void FriendPhaseHeader(string phase,bool timing)
        {
            friendHeader=FriendElement(friendLayer,"friends-hud-head","friend-hud-head");
            friendPhase=FriendLabel(friendHeader,phase,"friend-phase friend-paper screen-blocker","friends-phase");
            if(timing){friendMembers=FriendButton(friendHeader,"查看成员","users",ShowFriendMembers,"friends-members","friend-paper");}
            var menu=FriendButton(friendHeader,"菜单","more",ShowFriendMenu,"friends-menu","friend-paper");if(timing)menu.style.marginLeft=0;
            if(timing){friendTimer=FriendLabel(friendLayer,"","friend-timer friend-paper","friends-timer");}
        }
        void BuildFriendView(string view)
        {
            Clear(friendLayer);friendHeightValues.Clear();friendWorldTags.Clear();friendRosterKey=friendScoreKey=null;
            friendMain=friendSecondary=friendBack=friendRules=friendMembers=friendWide=friendSelf=null;friendTitle=friendStatus=friendGold=friendTimer=friendPhase=friendProgress=friendReason=friendMetric=friendPlace=friendBonus=friendConnection=null;
            friendPanel=friendRows=friendInspector=friendLabels=null;friendView=view;
            var state=friends.Network.State;
            if(state==null){FriendPhaseHeader("正在连接房间…",false);return;}
            var phase=friends.InRoom?HeightMatchPhase.Lobby:state.phase;
            if(view=="reconnect")
            {
                FriendPhaseHeader("连接中断",false);var connection=FriendElement(friendLayer,"friends-reconnect","friend-connection friend-paper screen-blocker");
                connection.Add(new HeightIcon("wifi"));var copy=FriendElement(connection,null,"friend-grow");friendConnection=FriendLabel(copy,"正在重连","friend-section-title");FriendLabel(copy,"已提交设计与已确认积分保留。","friend-caption");FriendButton(connection,"离开","exit",LeaveFriends,"friends-leave");return;
            }
            if(phase==HeightMatchPhase.Lobby)
            {
                var network=state.publicMatch?"公开房间":"同一局域网";
                FriendSheet(friends.Network.IsHost?"你的火箭局":"好友的火箭局",network+(state.mode==HeightMatchMode.TeamCoop&&!state.AwaitingMode?" · 2v2 · 4 人":" · 2–4 人"),true);
                var summary=FriendElement(friendRows,null,"friend-lobby-summary");var chips=FriendElement(summary,null,"friend-rule-chips");
                FriendLabel(chips,state.AwaitingMode?"待选玩法":HeightMatchModes.Name(state.mode),"friend-chip");
                FriendLabel(chips,state.AwaitingMode?"—":state.mode==HeightMatchMode.ScrapDraft?"共享有限材料":HeightMatchModes.Budget(state.mode,1)+" 金币"+(state.mode==HeightMatchMode.TeamCoop?" / 队":" / 人"),"friend-chip");
                FriendLabel(chips,state.AwaitingMode?"—":state.mode==HeightMatchMode.ScrapDraft?"6 轮选材 · 3 分钟搭建":state.mode==HeightMatchMode.TeamCoop?"4 人 · 5 分钟":state.mode==HeightMatchMode.ClassicBudget?"3 轮":state.mode==HeightMatchMode.Elimination?"每轮 +30 金币":"3 分钟","friend-chip friend-lobby-duration");
                friendRules=FriendButton(summary,"规则","help",ShowFriendRules,"friends-rules");
                friendRows=FriendElement(friendRows,"friends-players","friend-player-grid");
            }
            else if(phase==HeightMatchPhase.Drafting)BuildDraftView();
            else if(phase==HeightMatchPhase.Building)
            {
                bool submitted=friends.Member?.submitted==true;
                if(friends.Member?.eliminated==true)
                {
                    FriendPhaseHeader("已淘汰 · 观赛",true);var dock=FriendElement(friendLayer,"friends-submitted","friend-submitted friend-paper screen-blocker");FriendLabel(dock,"你已淘汰 · 等待下一次共同发射","friend-copy friend-grow");friendMain=FriendButton(dock,"查看成员","users",ShowFriendMembers,"friends-primary");
                }
                else if(submitted)
                {
                    FriendPhaseHeader("设计已提交",true);var dock=FriendElement(friendLayer,"friends-submitted","friend-submitted friend-paper screen-blocker");dock.Add(new HeightIcon("check"));var copy=FriendElement(dock,null,"friend-grow");FriendLabel(copy,"你的设计已提交","friend-section-title");friendProgress=FriendLabel(copy,"冻结前仍可修改","friend-caption");
                    friendMain=FriendButton(dock,"继续修改","undo",FriendPrimary,"friends-primary","friend-confirmed");
                }
                else friendMain=root.Q<Button>("primary");
            }
            else if(phase==HeightMatchPhase.Computing||phase==HeightMatchPhase.Buffering||phase==HeightMatchPhase.Countdown)
            {
                FriendPhaseHeader(phase==HeightMatchPhase.Countdown?"准备发射":"同步中",false);
                if(phase!=HeightMatchPhase.Countdown)
                {var cue=FriendElement(friendLayer,"friends-launch-cue","friend-launch-cue friend-paper");FriendLabel(cue,"正在准备共同发射…","friend-caption");}
                friendStatus=FriendLabel(friendLayer,"","friend-sync-error friend-paper","friends-status");
                if(phase==HeightMatchPhase.Countdown)BuildFriendWorldLabels();
            }
            else if(phase==HeightMatchPhase.Flying)
            {
                FriendPhaseHeader("观赛",false);friendPanel=FriendElement(friendLayer,"friends-heights","friend-heights");FriendLabel(friendPanel,"当前高度 · 非名次","friend-height-heading");friendRows=FriendElement(friendPanel,"friends-players","friend-height-rows");
                var views=FriendElement(friendLayer,"friends-camera","friend-camera friend-paper screen-blocker");friendWide=FriendButton(views,"查看全员","users",()=>FriendLook(false),"friends-view-wide");friendSelf=FriendButton(views,"跟随自己","target",()=>FriendLook(true),"friends-view-self");
                BuildFriendWorldLabels();
            }
            else if(phase==HeightMatchPhase.Results||phase==HeightMatchPhase.Complete)
            {
                bool final=phase==HeightMatchPhase.Complete;FriendSheet(final?"最终成绩":"本轮成绩",HeightMatchModes.Name(state.mode)+(final?" · 已确认完成":" · 第 "+state.round+" 轮"));
                friendPanel.EnableInClassList("friend-final",final);
                var result=FriendElement(friendRows,null,"friend-result-body");var hero=FriendElement(result,"friends-own-result","friend-result-hero");FriendLabel(hero,HeightMatchResultCopy.Caption(state),"friend-hero-caption");
                friendMetric=FriendLabel(hero,"","friend-result-number","friends-metric");if(state.mode==HeightMatchMode.Efficiency)FriendLabel(hero,"m/金币","friend-hero-caption","friends-metric-unit");friendPlace=FriendLabel(hero,"","friend-result-place","friends-place");friendBonus=FriendLabel(hero,"","friend-result-bonus");
                friendRows=FriendElement(result,"friends-players","friend-score-table");
            }
            else
            {
                FriendSheet("这场比赛已结束","单人工坊进度已保留");friendPanel.AddToClassList("friend-closed");friendRows.Add(new HeightIcon("flag"));FriendLabel(friendRows,state.reason??"好友房已关闭。","friend-section-title");FriendLabel(friendRows,"已确认轮次保留，未完成轮次不授予冠军。","friend-copy");
            }
            WorkshopControlSkin.Apply(friendLayer,Touch);foreach(var id in new[]{"friends-panel","friends-inspector","friends-submitted","friends-launch-cue","friends-heights"}){var panel=friendLayer.Q(id);if(panel!=null)EnterMotion(panel);}
        }
        void BuildFriendWorldLabels()
        {
            friendLabels=FriendElement(friendLayer,"friends-world-labels","friend-world-labels");
            foreach(var p in FriendRaceMembers().Where(p=>p.submitted))
            {
                string id=HeightMatchModes.ReplayKey(friends.Network.State,p);var tag=FriendButton(friendLabels,"",null,()=>{friendFollow=id==friends.OwnReplayKey;friendFocusId=id;friends.LookAt(id);},"friend-tag-"+FriendNumber(id),"friend-world-tag");
                FriendIdentity(tag,id);FriendLabel(tag,FriendRaceName(p),"friend-tag-name");tag.tooltip=FriendRaceName(p);friendWorldTags.Add(id,tag);
            }
        }
        void RefreshFriendRoster()
        {
            var state=friends.Network.State;bool lobby=friends.InRoom;
            string key=string.Join("|",FriendMembers().Select(p=>p.id+"/"+p.name+"/"+p.confirmed+"/"+p.connected+"/"+p.team+"/"+p.eliminated+"/"+p.returnedToRoom));
            if(key==friendRosterKey||friendRows==null)return;friendRosterKey=key;Clear(friendRows);friendHeightValues.Clear();
            var members=(lobby?FriendMembers():FriendRaceMembers()).ToArray();
            foreach(var p in members)
            {
                if(lobby)
                {
                    var ticket=FriendElement(friendRows,"friend-seat-"+FriendNumber(p.id),"friend-player-ticket");ticket.EnableInClassList("friend-own",p.id==friends.Network.ClientId);
                    var identity=FriendElement(ticket,null,"friend-ticket-id");FriendIdentity(identity,p.id);FriendLabel(identity,"PLAYER "+FriendNumber(p.id).ToString("00"),"friend-ticket-number");
                    var art=new Image{image=thumbnails.Get(HeightMatchRules.Starter(S.shop.catalog)),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};art.AddToClassList("friend-ticket-art");ticket.Add(art);
                    var copy=FriendElement(ticket,null,"friend-ticket-copy");FriendLabel(copy,ClubLocale.Raw(p.name)+(p.id==friends.Network.ClientId?" · 你":"")+(state.mode==HeightMatchMode.TeamCoop?" · "+(p.team==1?"A 队":"B 队"):""),"friend-player-name");
                    if(state.mode==HeightMatchMode.TeamCoop&&p.team!=friends.Member?.team){var swapId=p.id;FriendButton(copy,"与我换队","users",()=>friends.Action("swap-team/"+swapId),"friends-swap-"+p.seat);}
                    FriendLabel(copy,FriendMemberStatus(p),p.connected&&(p.confirmed||p.id==state.hostId)?"friend-player-ready":"friend-player-waiting");
                }
                else
                {
                    string keyId=HeightMatchModes.ReplayKey(state,p);var row=FriendElement(friendRows,"friend-height-row-"+FriendNumber(keyId),"friend-height-row");FriendIdentity(row,keyId);FriendLabel(row,FriendRaceName(p),"friend-height-name");friendHeightValues[keyId]=FriendLabel(row,"—","friend-height-value");
                }
            }
            if(lobby)for(int i=members.Length;i<4;i++){var empty=FriendElement(friendRows,null,"friend-player-ticket friend-empty-seat");empty.Add(new HeightIcon("plus"));FriendLabel(empty,"等待加入","friend-caption");}
        }
        IEnumerable<HeightMatchMember> FriendRaceMembers()=>HeightMatchModes.Competitors(friends.Network.State).OrderBy(p=>FriendNumber(HeightMatchModes.ReplayKey(friends.Network.State,p)));
        string FriendRaceName(HeightMatchMember p)=>friends.Network.State.mode==HeightMatchMode.TeamCoop?(p.team==1?"A 队":"B 队")+(p.team==friends.Member?.team?" · 你们":""):p.id==friends.Network.ClientId?"你":ClubLocale.Raw(p.name);
        void RefreshFriendResults()
        {
            var state=friends.Network.State;bool final=state.phase==HeightMatchPhase.Complete,classic=state.mode==HeightMatchMode.ClassicBudget,efficiency=state.mode==HeightMatchMode.Efficiency;
            var all=FriendRaceMembers().ToArray();var me=friends.Member;
            string key=state.revision+"/"+state.phase;if(key==friendScoreKey)return;friendScoreKey=key;Clear(friendRows);
            if(me!=null)
            {
                FriendText(friendMetric,HeightMatchResultCopy.Metric(state,me));
                FriendText(friendPlace,HeightMatchResultCopy.Place(state,me));
                FriendText(friendBonus,HeightMatchResultCopy.Bonus(state,me));
            }
            var head=FriendElement(friendRows,null,"friend-score-row friend-score-head");FriendLabel(head,state.mode==HeightMatchMode.TeamCoop?"队伍":"玩家","friend-score-person");FriendLabel(head,HeightMatchResultCopy.MetricHeading(state),"friend-score-height");FriendLabel(head,HeightMatchResultCopy.SecondaryHeading(state),"friend-score-points");if(classic&&!final)FriendLabel(head,"总积分","friend-score-total");
            foreach(var p in all.OrderBy(p=>p,Comparer<HeightMatchMember>.Create((a,b)=>HeightMatchModes.Compare(state,a,b,final))))
            {
                string id=HeightMatchModes.ReplayKey(state,p);var row=FriendElement(friendRows,"friend-score-row-"+FriendNumber(id),"friend-score-row");row.EnableInClassList("friend-own",id==friends.OwnReplayKey);
                var who=FriendElement(row,null,"friend-score-person");FriendLabel(who,!p.submitted&&!final?"—":HeightMatchModes.Place(state,p,final).ToString(),"friend-rank");FriendIdentity(who,id);FriendLabel(who,FriendRaceName(p)+(p.eliminated?" · 淘汰":""),"friend-score-name");
                FriendLabel(row,HeightMatchResultCopy.RowMetric(state,p),"friend-score-height");FriendLabel(row,HeightMatchResultCopy.RowSecondary(state,p),"friend-score-points");if(classic&&!final)FriendLabel(row,p.totalPoints.ToString(),"friend-score-total");
            }
        }
        void UpdateFriendIdentities(HeightMatchSnapshot state)
        {
            if(friendRoomId!=state.roomId){friendRoomId=state.roomId;friendNumbers.Clear();friendFollow=false;friendFocusId=null;}
            foreach(var removed in friendNumbers.Keys.Where(id=>!state.members.Any(m=>m.id==id)).ToArray())friendNumbers.Remove(removed);
            foreach(var p in state.members)if(p.seat>=1&&p.seat<=4)friendNumbers[p.id]=p.seat;
            foreach(var p in state.members)if(!friendNumbers.ContainsKey(p.id))friendNumbers[p.id]=Enumerable.Range(1,4).First(n=>!friendNumbers.Values.Contains(n));
        }
        string FriendView(HeightMatchSnapshot state)
        {
            if(state==null)return "connecting";
            if(!friends.Network.Connected&&state.phase!=HeightMatchPhase.Closed)return "reconnect";
            return state.mode+"/"+state.matchIndex+"/"+state.phase+"/"+state.round+(state.AwaitingMode?"/mode-pending":"")+(friends.InRoom?"/room":"")+(state.phase==HeightMatchPhase.Building?(friends.Member?.eliminated==true?"/spectator":friends.Member?.submitted==true?"/submitted":"/editing"):"");
        }
        void SetFriendWorkshopLayout(bool active,bool editing)
        {
            // Assembly keeps the exact single-player visual tree, layout and gestures.
            bool awaiting=active&&friends.Network?.State?.phase==HeightMatchPhase.Building&&friends.Member?.submitted==false&&friends.Network.Connected&&friends.Network.CommandPending;
            hud.EnableInClassList("friend-match",active);
            root.Q("points").Q<HeightIcon>()?.SetSymbol(active&&friends.LimitedMaterials?"Connector":"coin");
            ClubLocaleView.Set(root.Q<Label>(className:"material-footnote"),active&&friends.LimitedMaterials?"只可使用已选数量。\n拆下后可再次使用。":"完整回收后可继续使用。\n损坏与丢失的部件需要补购。");
            if(active&&!friendWasActive)friendWalletTooltip=root.Q("points").tooltip;
            if(active&&!friendWasActive)foreach(var child in hud.Children())if(child!=friendLayer&&child.name!="modal-layer")friendDisplays[child]=child.style.display;
            if(active&&!editing)
            {
                foreach(var child in hud.Children())
                {
                    if(child==friendLayer||child.name=="modal-layer"||child.name=="camera-fade"||awaiting&&child.name=="top-bar")continue;
                    bool shade=child.name=="scene-shade"&&(friends.Network?.State?.phase==HeightMatchPhase.Lobby||friends.Network?.State?.phase==HeightMatchPhase.Drafting||friends.Network?.State?.phase==HeightMatchPhase.Results||friends.Network?.State?.phase==HeightMatchPhase.Complete||friends.Network?.State?.phase==HeightMatchPhase.Closed);
                    if(!shade)child.style.display=DisplayStyle.None;
                }
            }
            else if(!active&&friendWasActive)
            {root.Q("points").tooltip=friendWalletTooltip??"";foreach(var old in friendDisplays)if(old.Key!=null)old.Key.style.display=old.Value;friendDisplays.Clear();}
            if(friendBuildInfo!=null)friendBuildInfo.style.display=editing||awaiting?DisplayStyle.Flex:DisplayStyle.None;
            if(friendBuildInfo!=null)friendBuildInfo.SetEnabled(editing);
            if(friendPreparation!=null){friendPreparation.style.display=editing||awaiting?DisplayStyle.Flex:DisplayStyle.None;friendPreparation.SetEnabled(friends.Editing);}
            if(active)Show("countdown-panel",friends.Network?.State?.phase==HeightMatchPhase.Countdown);
            Show("countdown-cancel",!active);
            RefreshFriendHeader(active,editing||awaiting);
            if(editing||awaiting)
            {
                // Career/library actions do not apply inside an isolated friend match.
                foreach(var id in new[]{"brand","goal-note","goal-mobile","ranking-open","collection-open","settings-open","help-nudge","assembly-summary"})Show(id,false);
                Text("points",friends.LimitedMaterials?ClubLocale.Get("{0} 件",friends.MaterialsRemaining):Mathf.Max(0,friends.Budget-S.BuildCost).ToString());root.Q("points").tooltip=friends.LimitedMaterials?"剩余可装材料 · 拆下后归还":"比赛金币 · 已用 "+S.BuildCost+" / "+friends.Budget;
            }
        }
        public void RefreshFriends()
        {
            RefreshFriendBrowser();if(friends==null||friendLayer==null)return;
            bool active=friends.Active;var state=friends.Network?.State;bool editing=active&&friends.AssemblySurface;
            SetFriendWorkshopLayout(active,editing);friendLayer.style.display=active&&(!sharedWindowsOnly||SharedFriendLayerVisible)?DisplayStyle.Flex:DisplayStyle.None;
            if(!active)
            {
                if(friendWasActive){friendWasActive=false;friendView=null;friendRoomId=null;friendNumbers.Clear();Refresh();}return;
            }
            friendWasActive=true;if(state!=null)UpdateFriendIdentities(state);
            // Native MR phases own these surfaces; do not build an invisible
            // phone scoreboard/camera HUD behind the world-space presentation.
            if(sharedWindowsOnly&&NativeRoomPhases&&NativeRoomPhaseVisible){friendView=null;return;}
            string view=FriendView(state);float scale=S.progress.data.uiScale;
            friendLayer.EnableInClassList("friends-touch",Touch);friendLayer.EnableInClassList("friends-large",scale>=1.25f);
            if(view!=friendView||friendWasTouch!=Touch||Mathf.Abs(friendUiScale-scale)>.01f){friendUiScale=scale;friendWasTouch=Touch;BuildFriendView(view);}
            if(state==null)return;
            var me=friends.Member;bool connected=friends.Network.Connected,building=state.phase==HeightMatchPhase.Building,results=state.phase==HeightMatchPhase.Results,final=state.phase==HeightMatchPhase.Complete,closed=state.phase==HeightMatchPhase.Closed;
            bool pending=friends.Network.CommandPending;double remaining=Math.Max(0,state.deadline-friends.Network.ServerNow);
            if(view=="reconnect")
            {
                if(friendLostAt<0)friendLostAt=friends.Network.ServerNow;double since=me?.disconnectedAt>0?friends.Network.ServerNow-me.disconnectedAt:friends.Network.ServerNow-friendLostAt;
                FriendText(friendConnection,"正在重连 · 还剩 "+Mathf.Max(0,30-Mathf.CeilToInt((float)since))+" 秒");return;
            }
            friendLostAt=-1;
            if(state.phase==HeightMatchPhase.Drafting){RefreshDraftView();FitFriendButtons();return;}
            if(friendPhase!=null)FriendText(friendPhase,ClubLocale.Get("第 {0} 轮 · {1}",Mathf.Max(1,state.round),ClubLocale.Translate(building?(me?.eliminated==true?"已淘汰 · 观赛":me?.submitted==true?"已提交":"搭建中"):state.phase==HeightMatchPhase.Flying?"观赛":state.phase==HeightMatchPhase.Countdown?"准备发射":"同步中")));
            if(friendTimer!=null)FriendText(friendTimer,state.phase==HeightMatchPhase.Countdown?Math.Ceiling(remaining).ToString():TimeSpan.FromSeconds(remaining).ToString(@"mm\:ss"));
            if(friendMembers!=null)FriendText(friendMembers,state.members.Count(p=>!p.eliminated&&p.submitted)+" / "+state.members.Count(p=>!p.eliminated)+" 已提交");
            if(friendProgress!=null)FriendText(friendProgress,state.members.Count(p=>p.submitted)+" / "+state.members.Count+" 已提交 · 冻结前仍可修改");
            string error=friends.BusyError??friends.Network.Failure;
            if(friends.InRoom)
            {
                RefreshFriendRoster();FriendText(friendTitle,friends.Network.IsHost?"你的火箭局":ClubLocale.Raw(state.members.FirstOrDefault(m=>m.id==state.hostId)?.name??"好友")+"的火箭局");
                bool ready=!state.waitingForPublicPlayers&&state.members.Count>=(state.mode==HeightMatchMode.TeamCoop?4:2)&&state.members.All(p=>p.connected&&(p.id==state.hostId||p.confirmed));
                FriendText(friendReason,Time.unscaledTime<friendCopiedUntil?"已复制邀请地址":state.members.Count<2?"等待朋友加入":friends.Network.IsHost?ready?"大家都准备好了":"等待其他玩家确认规则":me?.confirmed==true?"你已准备，等待房主开始":"确认规则后，即可准备开工");
                FriendText(friendMain,pending?"正在同步…":friends.Network.IsHost?state.mode==HeightMatchMode.ScrapDraft?"开始选材":"开始搭建":me?.confirmed==true?"取消准备":"确认规则并准备");friendMain.SetEnabled(connected&&!pending&&(!friends.Network.IsHost||ready));
                if(state.AwaitingMode)
                {
                    FriendText(friendReason,friends.Network.IsHost?"进房后选择本局玩法":"等待房主选择玩法");
                    FriendText(friendMain,pending?"正在同步…":friends.Network.IsHost?"选择玩法":"等待选择玩法");
                    friendMain.SetEnabled(connected&&!pending&&friends.Network.IsHost);
                }
                else if(state.waitingForPublicPlayers)
                    FriendText(friendReason,"正在等待匹配的玩家进房");
                error=error??friends.Network.DiscoveryError;
                if(state.phase==HeightMatchPhase.Complete)
                {FriendText(friendReason,"等待其他玩家返回房间 · "+state.members.Count(p=>p.returnedToRoom)+" / "+state.members.Count);FriendText(friendMain,"等待其他玩家返回");friendMain.SetEnabled(false);}

            }
            else if(building)
            {
                bool spectator=me?.eliminated==true,coop=state.mode==HeightMatchMode.TeamCoop,canEdit=friends.Editing;
                string preflight=!spectator&&me?.submitted==false?friends.Preflight(out _):null;error=error??preflight;
                bool confirmTeam=coop&&friends.Team?.editorId!=friends.Network.ClientId&&state.members.Any(p=>p.team==me?.team&&p.submitted);
                FriendText(friendMain,spectator?"查看成员":pending?"正在同步…":me?.submitted==true?"取消确认":coop&&!canEdit?confirmTeam?"确认队伍设计":"等待队友提交":"提交设计");
                friendMain?.SetEnabled(spectator||connected&&!pending&&(me?.submitted==true||preflight==null&&(canEdit||confirmTeam)));
                if(editing)
                {
                    bool compactHeader=Touch&&hud.resolvedStyle.width<680;
                    string stage=friends.LimitedMaterials?"按已选材料搭建":coop?(friends.Team?.editorId==friends.Network.ClientId?"你在改装":"队友改装中"):"搭建中";
                    FriendText(friendBuildRound,compactHeader?ClubLocale.Raw(state.round+" · "+(friends.LimitedMaterials?friends.MaterialsRemaining+" "+ClubLocale.Translate("剩余材料"):Mathf.Max(0,friends.Budget-S.BuildCost)+"/"+friends.Budget+" "+ClubLocale.Translate("金币"))):"第 "+state.round+" 轮 · "+stage);
                    FriendText(friendBuildClock,TimeSpan.FromSeconds(remaining).ToString(@"mm\:ss"));
                    FriendText(friendBuildProgress,coop?stage+" · 交接见详情":state.members.Count(p=>!p.eliminated&&p.submitted)+" / "+state.members.Count(p=>!p.eliminated)+" 已提交");
                    friendBuildInfo.EnableInClassList("friend-time-low",remaining<=30);
                    friendWater.SetValueWithoutNotify(S.fill);FriendText(friendWaterValue,ClubLocale.Get("水量 {0}% · 空气 {1}%",Mathf.RoundToInt(S.fill*100),Mathf.RoundToInt((1-S.fill)*100)));
                    Text("hint",error??(coop&&!canEdit?"共享设计 · 在详情中请求接手改装":"准备好后提交，等朋友一起发射"));
                }
            }
            else if(state.phase==HeightMatchPhase.Countdown)Text("countdown",Mathf.Max(1,Mathf.CeilToInt((float)remaining)).ToString());
            else if(state.phase==HeightMatchPhase.Flying)
            {
                RefreshFriendRoster();float at=friends.FlightTime;
                foreach(var p in FriendRaceMembers()){string id=HeightMatchModes.ReplayKey(state,p);if(friendHeightValues.TryGetValue(id,out var value))FriendText(value,friends.Network.Replays.TryGetValue(id,out var clip)?Mathf.Max(0,clip.At(at).height).ToString("F1")+" m":"—");}
                friendWide.EnableInClassList("friend-selected",friendFocusId==null);friendSelf.EnableInClassList("friend-selected",friendFocusId==friends.OwnReplayKey);
                foreach(var tag in friendWorldTags)tag.Value.EnableInClassList("friend-selected",tag.Key==friendFocusId);
            }
            else if(results||final)
            {
                RefreshFriendResults();FriendText(friendReason,final?"返回房间后，可以与当前成员再来一局":me?.eliminated==true?"你已淘汰，可继续观看剩余比赛":me?.nextReady==true?"你已准备 · 等待其他玩家":(state.mode==HeightMatchMode.Elimination?"下一轮 +30 金币 · ":"下一轮沿用设计 · ")+Math.Ceiling(remaining)+" 秒后共同开始");
                FriendText(friendMain,final?pending?"正在同步…":"返回房间":pending?"正在同步…":me?.nextReady==true?"已准备":"下一轮准备");friendMain.SetEnabled(connected&&!pending&&(final||me?.nextReady==false));
            }
            else if(closed){FriendText(friendMain,"返回房间列表");friendMain.SetEnabled(true);FriendText(friendReason,"好友赛已结束");}
            if(friendStatus!=null){FriendText(friendStatus,error??"");friendStatus.style.display=string.IsNullOrEmpty(error)?DisplayStyle.None:DisplayStyle.Flex;}
            FitFriendButtons();TickFriendWorldLabels();
        }
        void TickFriendWorldLabels()
        {
            if(friendLabels==null||friendLabels.panel==null)return;var occupied=new List<Rect>();
            foreach(var name in new[]{"friends-heights","friends-hud-head","friends-camera","friends-launch-cue"}){var e=friendLayer.Q(name);if(e!=null&&Visible(e))occupied.Add(e.worldBound);}
            var countdownPanel=root.Q("countdown-panel");if(Visible(countdownPanel))occupied.Add(countdownPanel.worldBound);
            Rect safe=friendLayer.worldBound;var frame=safe;frame.xMin+=12;frame.yMin+=12;frame.xMax-=12;frame.yMax-=12;
            foreach(var p in FriendRaceMembers())if(friendWorldTags.TryGetValue(HeightMatchModes.ReplayKey(friends.Network.State,p),out var tag))
            {
                bool visible=friends.TryGetScreenAnchor(HeightMatchModes.ReplayKey(friends.Network.State,p),out var screen);tag.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;if(!visible)continue;
                var preferred=ScreenPoint(new Vector2(screen.x,screen.y));float w=Mathf.Max(Touch?52:68,tag.layout.width),h=Mathf.Max(Touch?50:40,tag.layout.height);
                Rect box=new Rect(Mathf.Clamp(preferred.x-w*.5f,frame.xMin,Mathf.Max(frame.xMin,frame.xMax-w)),Mathf.Clamp(preferred.y+12,frame.yMin,Mathf.Max(frame.yMin,frame.yMax-h)),w,h);
                int attempts=0;while(occupied.Any(r=>r.Overlaps(box))&&attempts++<8){box.y-=h+6;if(box.y<frame.yMin){box.y=frame.yMax-h;box.x=Mathf.Clamp(box.x+w*.6f,frame.xMin,frame.xMax-w);}}
                if(occupied.Any(r=>r.Overlaps(box))){tag.style.display=DisplayStyle.None;continue;}occupied.Add(box);var local=friendLabels.WorldToLocal(box.position);tag.style.left=local.x;tag.style.top=local.y;
            }
        }
    }
}
