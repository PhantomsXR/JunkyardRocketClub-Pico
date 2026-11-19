using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        int menuPage,menuPages=1;
        Surface BuildRowPager(string prefix,int page,int pages,Action<int> turn)
        {
            if(pages<=1)return null;
            float a=42*Mathf.Deg2Rad,radius=XRAssemblySceneLayout.InteractionRowRadius;
            var pager=TableSurface(prefix+"-page-plane",new Vector2(88,118),new Vector3(Mathf.Sin(a)*radius,-.012f,-Mathf.Cos(a)*radius));row.Add(pager);
            var disk=new XRToolkitPagerDisk();Absolute(disk,new Vector2(8,0),new Vector2(72,76));pager.Root.Add(disk);Theme(disk,XRUIColorRole.Icon);
            for(int side=0;side<2;side++)
            {
                int direction=side==0?-1:1;var button=Button(disk,prefix+(side==0?"-previous":"-next"),"",()=>turn(direction),side==0?page>0:page<pages-1,new XRToolkitHalfButton(side));
                button.AddToClassList(side==0?"page-previous":"page-next");button.style.left=0;button.style.top=side*40;
                var icon=new HeightIcon(side==0?"arrow-up":"arrow-down");icon.AddToClassList("page-icon");button.Add(icon);Theme(icon,XRUIColorRole.Icon);
            }
            Text(pager.Root,prefix+"-page",(page+1)+" / "+pages,15,true).AddToClassList("page-caption");return pager;
        }
        (string id,string title,string icon)[] MenuEntries()
        {
            var entries=RoomMode?new[]{("room-members","成员","users"),("room-rules","规则","book"),("settings-open","帮助","help"),("room-leave","离开房间","exit")}:
                new[]{("ranking-open","俱乐部","users"),("collection-open","蓝图","book"),("friends-open","多人","account"),("avatar-open","形象","account"),("settings-open","帮助","help"),("goal-open","目标","target"),("play-mode","模式","grid")};
            if(RoomMode&&Club.Friends.InRoom&&Club.Friends.Network.State.mode==Multiplayer.HeightMatchMode.TeamCoop)entries=entries.Concat(new[]{("room-teams","换队","users")}).ToArray();
            if(FreeRoomActive)entries=entries.Where(e=>e.Item1!="friends-open").ToArray();
            if(Club.Rankings.Participating)entries=entries.Where(e=>e.Item1!="play-mode").ToArray();
            if(RoomMode&&Club.Friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Complete)entries=entries.Concat(new[]{("room-match-data","本局数据","chart")}).ToArray();
            return entries;
        }
        void BuildMenuRow(float radius)
        {
            var all=MenuEntries();int pages=Mathf.Max(1,Mathf.CeilToInt(all.Length/4f));menuPage=Mathf.Clamp(menuPage,0,pages-1);menuPages=pages;
            var entries=all.Skip(menuPage*4).Take(4).ToArray();
            for(int i=0;i<entries.Length;i++){var e=entries[i];Tile(row,e.id,e.title,e.icon,radius,(i-(entries.Length-1)*.5f)*14,()=>OpenUtility(e.id));}
            BuildRowPager("menu",menuPage,pages,delta=>{int page=Mathf.Clamp(menuPage+delta,0,pages-1);if(page==menuPage||rowChanging||rowEntering||pageSliding)return;ClosePopover();menuPage=page;RequestRow("menu",true);});
            PrepareRokidMenuPlacement();
        }
        void RefreshRowPager(string prefix,int page,int pages)
        {
            bool ready=!rowChanging&&!rowEntering&&!pageSliding&&Time.unscaledTime>=pageReadyAt;
            if(Buttons.TryGetValue(prefix+"-previous",out var previous))previous.SetEnabled(ready&&page>0);
            if(Buttons.TryGetValue(prefix+"-next",out var next))next.SetEnabled(ready&&page<pages-1);
        }
    }
}
