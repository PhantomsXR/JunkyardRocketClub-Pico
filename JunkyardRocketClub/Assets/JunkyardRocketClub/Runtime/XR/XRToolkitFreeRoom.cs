using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        bool FreeRoomActive=>Table.FreeRoom&&Table.FreeRoom.Active;
        bool CarryingRoomRocket=>FreeRoomActive&&Table.FreeRoom.Placing;
        Surface carryTip;
        public void ShowPlayModes()
        {
            if(RoomMode||TutorialActive)return;
            var w=Window("单人模式",280,440);w.Root.name="play-modes";
            var tabletop=Button(w.Root,"mode-tabletop","桌面工坊",()=>{if(Table.FreeRoom.Choose(false))ClosePopover();});tabletop.AddToClassList("footer");
            var room=Button(w.Root,"mode-free-room","自由 MR",()=>{if(Table.FreeRoom.Choose(true))ClosePopover();});room.AddToClassList("footer");
            PaintTileSelection(tabletop,!FreeRoomActive);PaintTileSelection(room,FreeRoomActive);
        }
        public void RefreshFreeRoomMode()
        {state=null;ClosePopover();MaterialsExpanded=MenuExpanded=false;RequestRow(Club.CanAddPower?"power":"none",true);Refresh();}
        public void ShowFreeRoomLaunch()
        {
            if(!CarryingRoomRocket)return;
            var w=Window("火箭已放置",270,420);w.Root.name="free-room-launch";
            var launch=Button(w.Root,"free-room-fire","发射",()=>Table.FreeRoom.Launch());launch.AddToClassList("footer");MakePrimary(launch);
            Button(w.Root,"free-room-reposition","重新放置",()=>Table.FreeRoom.Reposition()).AddToClassList("footer");
            Buttons["popover-close"].clicked+=()=>Table.FreeRoom.Reposition();ApplyWindowFocus();
        }
        public void CloseFreeRoomPlacement()
        {if(Popup?.Root.name=="free-room-launch")ClosePopover();if(carryTip!=null)Show(carryTip,false);}
        void RefreshFreeRoomPlacement()
        {
            if(Popup?.Root.name=="free-room-launch"&&Buttons.TryGetValue("free-room-fire",out var launch)){launch.SetEnabled(Table.FreeRoom.Placed&&Club.CanMount);PaintLaunchAvailability(launch);}
            if(!CarryingRoomRocket){if(carryTip!=null)Show(carryTip,false);return;}
            if(carryTip==null)
            {
                carryTip=NewSurface("free-room-carry",new Vector2(360,180));TooltipShell(carryTip,"room-carry-card",true);
                var title=Text(carryTip.Root,"room-carry-title","放置火箭",21);Absolute(title,new Vector2(18,14),new Vector2(324,30));
                var copy=Text(carryTip.Root,"room-carry-copy","抓起整枚火箭，放到房间中的目标位置后松手。",19);Absolute(copy,new Vector2(18,52),new Vector2(324,62));copy.style.whiteSpace=WhiteSpace.Normal;
                var back=Button(carryTip.Root,"free-room-cancel","返回准备",()=>Table.FreeRoom.CancelPlacement());Absolute(back,new Vector2(18,124),new Vector2(140,44));
            }
            Show(carryTip,!WindowFocused);if(carryTip.Visible){var pose=GoalPose(Mathf.Clamp(S.progress.data.uiScale,1,1.5f));carryTip.Transform.SetPositionAndRotation(pose.position,pose.rotation);carryTip.Transform.localScale=Vector3.one*.32f*.82f*Mathf.Clamp(S.progress.data.uiScale,1,1.5f);}
        }
    }
}
