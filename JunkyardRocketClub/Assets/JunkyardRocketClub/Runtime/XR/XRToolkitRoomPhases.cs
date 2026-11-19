using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        Surface roomPhaseWindow;HeightLanSession roomPhaseNetwork;string roomPhaseKey,roomScoreKey;
        public Surface RoomPhaseWindow=>roomPhaseWindow;
        bool RoomPhaseWindowOpen=>roomPhaseWindow!=null&&!roomPhaseWindow.Closing;
        void ClearRoomPhaseWindow()
        {
            if(roomPhaseWindow!=null){var old=roomPhaseWindow;roomPhaseWindow=null;Dismiss(old);}roomScoreKey=null;
        }
        void RefreshRoomPhases()
        {
            var friends=Club.Friends;var net=RoomMode?friends.Network:null;var match=net?net.State:null;
            bool reconnect=match!=null&&!net.Connected&&match.phase!=HeightMatchPhase.Closed;
            bool result=match!=null&&!friends.InRoom&&(match.phase is HeightMatchPhase.Results or HeightMatchPhase.Complete or HeightMatchPhase.Closed);
            string key=reconnect?"reconnect":result?match.roomId+"/"+match.matchIndex+"/"+match.round+"/"+match.phase:null;
            if(roomPhaseNetwork!=net||roomPhaseKey!=key)
            {
                ClearRoomPhaseWindow();roomPhaseNetwork=net;roomPhaseKey=key;
                if(key!=null)
                {
                    // An automatic phase owns the UI; discard the preceding phase's
                    // dialogs without reopening the legacy mobile phase underneath.
                    ClosePopover();BuildRoomPhaseWindow(match,reconnect);
                }
            }
            if(roomPhaseWindow==null)return;
            var window=roomPhaseWindow;
            if(!reconnect&&match.phase!=HeightMatchPhase.Closed)
            {
                string scoreKey=match.revision+"/"+ClubLocale.Generation;
                if(roomScoreKey!=scoreKey){roomScoreKey=scoreKey;PopulateRoomResult(match);}
                Set("room-phase-primary",RoomPrimaryText());Buttons["room-phase-primary"].SetEnabled(RoomPrimaryAvailable());
            }
            if(reconnect)Set("room-phase-message","正在重连");
            string error=friends.BusyError??net.Failure;Set("room-phase-error",error??"");
            if(labels.TryGetValue("room-phase-error",out var status))status.style.display=string.IsNullOrEmpty(error)||reconnect?DisplayStyle.None:DisplayStyle.Flex;
            Show(window,Popup==null&&!RoomConnectionShowing);
        }
        void BuildRoomPhaseWindow(HeightMatchSnapshot match,bool reconnect)
        {
            bool closed=match.phase==HeightMatchPhase.Closed;
            var window=NewSurface("room-phase-window",new Vector2(600,reconnect||closed?250:550));roomPhaseWindow=window;
            window.Root.AddToClassList("window");Theme(window.Root,XRUIColorRole.WindowSurface,1);Theme(window.Root,XRUIColorRole.WindowRule,2);window.Transform.localScale*=.76f;
            var point=Table.Layout.assemblyAnchor.position+Vector3.up*(.28f*XRDisplayPolicy.WorkspaceScale);var head=S.rig.view.transform;if(reconnect)point=head.TransformPoint(Vector3.forward*(XRDisplayPolicy.RokidDevice?.6f:.42f));
            // Open once at the local station; neither head motion nor network
            // revisions move the result. Vertical up removes all roll.
            window.Transform.SetPositionAndRotation(point,Quaternion.LookRotation(point-head.position,Vector3.up));
            var heading=new VisualElement();heading.AddToClassList("heading");window.Root.Add(heading);
            Text(heading,"room-phase-title",reconnect?"连接中断":closed?"这场比赛已结束":match.phase==HeightMatchPhase.Complete?"最终成绩":"本轮成绩",21);
            if(!reconnect&&!closed)
            {
                var more=Button(heading,"room-phase-more","更多",OpenNativeRoomMenu);more.style.width=80;more.style.marginLeft=StyleKeyword.Auto;
            }
            Rule(window.Root,"room-phase-rule");
            var status=Text(window.Root,"room-phase-error","",18);status.style.display=DisplayStyle.None;Theme(status,XRUIColorRole.PressureWarning);
            if(reconnect||closed)
            {
                Text(Body(window),"room-phase-message",reconnect?"正在重连":match.reason??"房间已关闭",19);
            }
            else Body(window);
            var action=Button(window.Root,"room-phase-primary",reconnect?"离开":closed?"返回房间列表":RoomPrimaryText(),()=>
            {
                if(reconnect)OpenNativeRoomLeave();
                else if(closed){EnsureMobileSurface();mobileUI.InvokeSharedRoomPrimary();}
                else if(RoomPrimaryAvailable()&&Club.Friends.Network.State?.phase==match.phase)Club.Friends.Action(match.phase==HeightMatchPhase.Results?"next":"return-room");
            });action.AddToClassList("footer");MakePrimary(action);FrameWindow(window);
        }
        void PopulateRoomResult(HeightMatchSnapshot match)
        {
            var body=roomPhaseWindow.Root.Q<ScrollView>("window-body");var offset=body.scrollOffset;Forget(body.contentContainer);body.Clear();
            bool final=match.phase==HeightMatchPhase.Complete;var me=Club.Friends.Member;var own=Club.Friends.OwnReplayKey;
            Text(body,"room-result-mode",HeightMatchModes.Name(match.mode)+(final?"":" · 第 "+match.round+" 轮"),17);
            if(me!=null)
            {
                Text(body,"room-result-caption",HeightMatchResultCopy.Caption(match),18);
                Text(body,"room-result-metric",HeightMatchResultCopy.Metric(match,me)+(match.mode==HeightMatchMode.Efficiency?" m/金币":""),32);
                Text(body,"room-result-place",HeightMatchResultCopy.Place(match,me),19);
                Text(body,"room-result-bonus",HeightMatchResultCopy.Bonus(match,me),17);
            }
            Rule(body,"room-score-rule");
            ScoreRow(body,"head",match.mode==HeightMatchMode.TeamCoop?"队伍":"玩家",HeightMatchResultCopy.MetricHeading(match),HeightMatchResultCopy.SecondaryHeading(match),HeightMatchResultCopy.HasTotal(match)?"总积分":null,false);
            int index=0;
            foreach(var player in HeightMatchModes.Competitors(match).OrderBy(p=>p,Comparer<HeightMatchMember>.Create((a,b)=>HeightMatchModes.Compare(match,a,b,final))))
            {
                string replay=HeightMatchModes.ReplayKey(match,player);
                string name=match.mode==HeightMatchMode.TeamCoop?(player.team==1?"A 队":"B 队"):(player.id==Club.Friends.Network.ClientId?"你":ClubLocale.Raw(player.name));
                string rank=!player.submitted&&!final?"—":HeightMatchModes.Place(match,player,final).ToString();
                ScoreRow(body,(index++).ToString(),rank+"  "+name+(player.eliminated?" · 淘汰":""),HeightMatchResultCopy.RowMetric(match,player),HeightMatchResultCopy.RowSecondary(match,player),HeightMatchResultCopy.HasTotal(match)?player.totalPoints.ToString():null,replay==own);
            }
            body.scrollOffset=offset;
        }
        void ScoreRow(VisualElement parent,string id,string name,string metric,string secondary,string total,bool own)
        {
            var row=new VisualElement{name="room-score-row-"+id};row.style.flexDirection=FlexDirection.Row;row.style.minHeight=48;row.style.alignItems=Align.Center;row.style.flexShrink=0;row.style.borderBottomWidth=1;parent.Add(row);Theme(row,XRUIColorRole.WindowRule,2);
            if(own)Theme(row,XRUIColorRole.WindowSection,1);
            var person=Text(row,"room-score-name-"+id,name,17);person.style.flexGrow=1;person.style.flexBasis=0;person.style.minWidth=0;person.style.whiteSpace=WhiteSpace.Normal;
            foreach(var pair in new[]{("metric",metric),("secondary",secondary),("total",total)})
            {
                if(pair.Item2==null)continue;var label=Text(row,"room-score-"+pair.Item1+"-"+id,pair.Item2,17);label.style.width=Length.Percent(pair.Item1=="metric"?(total==null?35:29):pair.Item1=="secondary"?(total==null?20:19):16);label.style.unityTextAlign=TextAnchor.MiddleRight;label.style.whiteSpace=WhiteSpace.Normal;
            }
        }
    }
}
