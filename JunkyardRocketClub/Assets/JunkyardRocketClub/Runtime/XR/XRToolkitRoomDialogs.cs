using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        // Room transactions remain on HeightFriendMatch. These XR-only views do
        // not clone the phone's modal tree, stylesheet or screen coordinates.
        bool TryOpenNativeRoomDialog(string id)
        {
            if(!RoomMode)return false;
            switch(id)
            {
                case "room-rules":OpenNativeRoomRules();return true;
                case "room-leave":OpenNativeRoomLeave();return true;
                case "room-match-data":if(Club.Friends.Network.State?.phase==HeightMatchPhase.Complete)OpenNativeRoomMatchData();return true;
                default:return false;
            }
        }
        Surface RoomDialog(string title,string id,float height,bool tabletop=false)
        {
            var window=Window(title,height,500);RestoreWindowGeometry(window);window.Root.name=id;
            // Retain only the original dialog actions. Window()'s general-purpose
            // close control must not introduce an extra entry into these dialogs.
            if(Buttons.TryGetValue("popover-close",out var close)){Forget(close);close.RemoveFromHierarchy();}
            window.TableAligned=tabletop;
            if(tabletop)PlaceRoomPanel(window);
            if(tabletop)
            {
                // A horizontal panel already has the authored table yaw. Removing
                // roll from a straight-down forward vector makes yaw ambiguous.
                window.Root.EnableInClassList("reduced-motion",S.progress.data.uiReduceMotion);BeginWindowIntro(window);
            }
            else FrameWindow(window);
            return window;
        }
        public void OpenNativeRoomMenu()
        {
            if(!RoomMode)return;
            var window=RoomDialog("这场比赛","room-match-menu",390,true);var body=Body(window);
            Button(body,"friends-menu-members","查看成员",()=>ShowRoomMembers());
            Button(body,"friends-menu-rules","规则",OpenNativeRoomRules);
            if(Club.Friends.Network.State?.phase==HeightMatchPhase.Complete)Button(body,"friends-match-data","本局数据",OpenNativeRoomMatchData);
            Button(body,"friends-menu-leave","离开房间并返回工坊",OpenNativeRoomLeave);
            Button(window.Root,"modal-close","返回",ClosePopover).AddToClassList("footer");
        }
        public void OpenNativeRoomRules()
        {
            if(!RoomMode)return;
            var match=Club.Friends.Network.State;if(match==null)return;
            var window=RoomDialog("这局怎么比？","room-match-rules",480);var body=Body(window);
            Text(body,"room-rules-mode",match.AwaitingMode?"待选玩法":HeightMatchModes.Name(match.mode),21);
            Text(body,"room-rules-description",match.AwaitingMode?"等待房主选择玩法":HeightMatchModes.Description(match.mode),19);
            Text(body,"room-rules-common","统一 20 种材料，最多 3 瓶、24 件、六层。水＋空气，水量 10%–70%，自动安全充气。飞行、风和碰撞规则与单人工坊相同。高度精确到 0.1 m。",19);
            Text(body,"room-rules-scope","仅好友赛，不影响正式排行榜、单人金币或生涯奖励。有效零高度参与排名；未提交没有有效成绩。",19);
            var done=Button(window.Root,"modal-close","知道了",ClosePopover);done.AddToClassList("footer");MakePrimary(done);
        }
        public void OpenNativeRoomMatchData()
        {
            if(!RoomMode)return;var me=Club.Friends.Member;if(me==null)return;
            var window=RoomDialog("你的本局数据","room-match-data",300);var body=Body(window);
            RoomDataRow(body,"height-total","累计高度",(me.totalHeight*.1f).ToString("F1")+" m");
            RoomDataRow(body,"height-best","最高高度",(me.bestHeight*.1f).ToString("F1")+" m");
            RoomDataRow(body,"points","总积分",me.totalPoints.ToString());
            Button(window.Root,"modal-close","返回",ClosePopover).AddToClassList("footer");
        }
        void RoomDataRow(VisualElement parent,string id,string title,string value)
        {
            var row=new VisualElement{name="room-data-"+id};row.style.flexDirection=FlexDirection.Row;row.style.minHeight=48;row.style.alignItems=Align.Center;parent.Add(row);
            var label=Text(row,"room-data-"+id+"-title",title,19);label.style.flexGrow=1;
            Text(row,"room-data-"+id+"-value",value,21);
        }
        public void OpenNativeRoomLeave()
        {
            if(!RoomMode)return;
            var friends=Club.Friends;bool host=friends.Network.IsHost;
            var window=RoomDialog(host?"结束这个好友房？":"离开这场比赛？","room-match-leave",280);var body=Body(window);
            Text(body,"room-leave-message",host?"你是房主，离开会结束房间。已确认轮次保留，未完成轮次不授予冠军。":"已冻结的设计继续按本轮规则结算；单人工坊蓝图和金币会恢复。",19);
            var actions=new VisualElement();actions.AddToClassList("actions");actions.AddToClassList("footer");window.Root.Add(actions);
            Button(actions,"modal-close","留在这里",ClosePopover);
            var leave=Button(actions,"modal-confirm","离开并返回工坊",()=>{ClosePopover();if(Club.Friends.Active)Club.Friends.Leave();});
            Theme(leave,XRUIColorRole.ActionText);Theme(leave,XRUIColorRole.PressureDanger,1);Theme(leave,XRUIColorRole.PressureDanger,2);
        }
    }
}
