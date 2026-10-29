using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopDashboard
    {
        sealed class Control {public Button button;public Action action;public Func<bool> available;public Func<string> caption;public Func<bool> visible;}
        readonly List<Control> controls=new List<Control>();VisualElement menu,menuBody,toolbar;Label menuHeading,menuReason;
        int exhibitIndex;string menuPage="调校";Label[] missionLabels;public bool MenuOpen {get;private set;}
        void BindControls()
        {
            var root=document.rootVisualElement;root.Q("console-controls")?.RemoveFromHierarchy();root.Q("console-menu")?.RemoveFromHierarchy();controls.Clear();
            root.Q("mission-strip")?.RemoveFromHierarchy();var strip=new VisualElement{name="mission-strip"};strip.AddToClassList("mission-strip");root.Add(strip);missionLabels=new Label[WorkshopMission.All.Length];
            string[] shortNames={"高度","预算","载荷","穿环"};for(int i=0;i<missionLabels.Length;i++){missionLabels[i]=new Label(shortNames[i]);strip.Add(missionLabels[i]);}
            root.AddToClassList("has-console");root.EnableInClassList("phone-console",flow.session.rig.touch);toolbar=new VisualElement{name="console-controls"};toolbar.AddToClassList("console-controls");root.Add(toolbar);
            AddControl(toolbar,()=>"调校",()=>OpenMenu("调校"),()=>!flow.session.IsPaused,()=>flow.session.phase==SessionPhase.Build);
            AddControl(toolbar,()=>"方案",()=>OpenMenu("方案"),()=>!flow.session.IsPaused,()=>flow.session.phase==SessionPhase.Build);
            AddControl(toolbar,()=>flow.primary?flow.primary.label.text:"返回拼装",()=>flow.Advance(),()=>flow.primary&&flow.primary.Available&&!flow.session.IsPaused,()=>flow.session.phase==SessionPhase.Result);
            AddControl(toolbar,()=>"原样复测",()=>flow.session.RepeatFlight(),()=>!flow.session.IsPaused&&!flow.session.Repeating&&flow.session.LastReport?.design!=null,()=>flow.session.phase==SessionPhase.Result);
            AddControl(toolbar,()=>flow.session.ShowingComparison?"看报告":"看对比",()=>flow.session.ToggleComparison(),()=>flow.session.CanCompareReports,()=>flow.session.phase==SessionPhase.Result);
            AddControl(toolbar,()=>"菜单",ToggleMenu,()=>!flow.session.IsPaused,()=>flow.session.phase!=SessionPhase.Build);
            menu=new VisualElement{name="console-menu"};menu.AddToClassList("console-menu");root.Add(menu);
            menuHeading=new Label();menuHeading.AddToClassList("menu-heading");menu.Add(menuHeading);
            var tabs=new VisualElement();tabs.AddToClassList("menu-tabs");menu.Add(tabs);
            foreach(var title in new[]{"调校","方案","工具"}){var page=title;AddControl(tabs,()=>page,()=>{menuPage=page;BuildMenuPage();},()=>true);}
            menuReason=new Label();menuReason.AddToClassList("menu-reason");menu.Add(menuReason);
            menuBody=new VisualElement();menuBody.AddToClassList("menu-body");menu.Add(menuBody);
            AddControl(menu,()=>"返回任务 / 报告",()=>{MenuOpen=false;RefreshControls();},()=>true);
            BuildMenuPage();RefreshControls();
        }
        void AddControl(VisualElement parent,Func<string> text,Action action,Func<bool> enabled,Func<bool> visible=null)
        {
            var button=new Button(action);button.AddToClassList("console-button");parent.Add(button);
            controls.Add(new Control{button=button,action=action,available=enabled,caption=text,visible=visible??(()=>true)});
        }
        void BuildMenuPage()
        {
            controls.RemoveAll(c=>c.button.parent==menuBody);menuBody.Clear();var s=flow.session;
            Func<bool> edit=()=>s.CanChangeMission;
            if(menuPage=="调校")
            {
                AddControl(menuBody,()=>"液量 "+Mathf.RoundToInt(s.fill*100)+"%  ›",()=>s.CycleWater(),edit);
                AddControl(menuBody,()=>"气压预设 "+Mathf.RoundToInt(s.launchPower*100)+"%  ›",()=>s.CyclePower(),edit);
                AddControl(menuBody,()=>"发射角 "+s.launchAngle.ToString("F0")+"°  ›",()=>s.CycleLaunchAngle(),edit);
                AddControl(menuBody,()=>"手动上架打气",()=>s.Mount(),()=>edit()&&s.bottle,()=>s.phase==SessionPhase.Build);
                AddControl(menuBody,()=>"打气一次",()=>s.AddPump(),()=>!s.IsTransferring&&!s.autoPreparing&&!s.IsPaused,()=>s.phase==SessionPhase.Mounted||s.phase==SessionPhase.Pumping);
                AddControl(menuBody,()=>"放气 · 返回拼装",()=>s.Vent(),()=>!s.IsPaused,()=>s.phase==SessionPhase.Mounted||s.phase==SessionPhase.Pumping||s.phase==SessionPhase.Countdown);
            }
            else if(menuPage=="方案")
            {
                AddControl(menuBody,()=>"当前 "+s.DesignLabel+"  ›",()=>s.SelectDesign(),edit);
                AddControl(menuBody,()=>"保存当前构筑",()=>s.StoreDesign(),()=>s.CanStoreDesign);
                AddControl(menuBody,()=>"读取已存方案",()=>s.LoadDesign(),()=>s.CanLoadDesign);
                AddControl(menuBody,()=>"方案改名",()=>s.CycleDesignName(),edit);
                AddControl(menuBody,()=>ExhibitCaption(),()=>{for(int i=1;i<=WorkshopMission.All.Length;i++){int next=(exhibitIndex+i)%WorkshopMission.All.Length;if(s.progress.data.exhibits.Exists(e=>e.missionId==WorkshopMission.All[next].id)){exhibitIndex=next;break;}}},()=>s.progress.data.exhibits.Count>0,()=>s.progress!=null&&s.progress.data.exhibits.Count>0);
                AddControl(menuBody,()=>"取回选中的作品构筑",()=>s.RestoreExhibit(exhibitIndex),()=>edit()&&s.progress.data.exhibits.Exists(e=>e.missionId==WorkshopMission.All[exhibitIndex].id),()=>s.progress!=null&&s.progress.data.exhibits.Count>0);
            }
            else
            {
                AddControl(menuBody,()=>"找回散落零件",()=>s.Recall(),edit);
                AddControl(menuBody,()=>"调整坐姿高度",()=>s.SeatHeight(),()=>!s.IsPaused,()=>!s.rig.touch);
                if(s.rig.touch)AddControl(menuBody,()=>"手机画质："+(WorkshopMobileQuality.High?"精细":"省电"),()=>WorkshopMobileQuality.Set(!WorkshopMobileQuality.High),()=>true);
                AddControl(menuBody,()=>s.progress?.data.muted==true?"开启声音":"关闭声音",()=>s.ToggleSound(),()=>s.progress!=null);
                AddControl(menuBody,()=>"到发射架",()=>{if(s.rig.touch)s.GetComponent<WorkshopMobileController>().SetView(PhoneView.Flight);else s.rig.Teleport(new Vector3(0,0,4.25f));},()=>!s.IsPaused);
                AddControl(menuBody,()=>"回工作台",()=>{if(s.rig.touch)s.GetComponent<WorkshopMobileController>().SetView(PhoneView.Workbench);else s.rig.Teleport(new Vector3(0,0,-1.35f));},()=>!s.IsPaused);
            }
        }
        string ExhibitCaption()
        {
            var s=flow.session;if(s.progress==null)return "暂无作品";
            if(!s.progress.data.exhibits.Exists(e=>e.missionId==WorkshopMission.All[exhibitIndex].id))for(int i=0;i<WorkshopMission.All.Length;i++)if(s.progress.data.exhibits.Exists(e=>e.missionId==WorkshopMission.All[i].id)){exhibitIndex=i;break;}
            var report=s.progress.data.exhibits.Find(e=>e.missionId==WorkshopMission.All[exhibitIndex].id)?.report;
            return "作品 · "+WorkshopMission.All[exhibitIndex].title+(report==null?"": " · "+report.peak.ToString("F1")+" m")+"  ›";
        }
        void RefreshMissionStrip()
        {
            if(missionLabels==null||flow.session.progress==null)return;var p=flow.session.progress;
            string[] names={"高度","预算","载荷","穿环"};for(int i=0;i<missionLabels.Length;i++)
            {bool done=p.data.completedMissions.Contains(WorkshopMission.All[i].id);missionLabels[i].text=(done?"✓ ":i==p.data.activeMission?"● ":"○ ")+names[i];missionLabels[i].EnableInClassList("current",i==p.data.activeMission&&!done);}
        }
        public void ToggleMenu(){MenuOpen=!MenuOpen;RefreshControls();}
        public void OpenMenu(string page){MenuOpen=true;menuPage=page;BuildMenuPage();RefreshControls();}
        public void RefreshControls()
        {
            if(flow.session.heightWorkshop)return;
            if(menu==null)return;var s=flow.session;menu.style.display=MenuOpen?DisplayStyle.Flex:DisplayStyle.None;toolbar.style.display=MenuOpen?DisplayStyle.None:DisplayStyle.Flex;
            ClubLocaleView.Set(menuHeading,menuPage+" · "+(s.progress==null?"":s.Mission.title));
            ClubLocaleView.Set(menuReason,s.IsTransferring?"火箭正在转运":s.parts.Exists(p=>p.IsHeld)?"先放下手中的零件再调校":!s.CanEdit?"已上架或正在飞行 · 放气后可修改构筑":"瓶体即可发射 · 所有配件均可选");
            foreach(var control in controls){ClubLocaleView.Set(control.button,control.caption());control.button.SetEnabled(control.available());control.button.style.display=control.visible()?DisplayStyle.Flex:DisplayStyle.None;}
        }
        static bool Within(VisualElement child,VisualElement ancestor)
        {for(var p=child.parent;p!=null;p=p.parent)if(p==ancestor)return true;return false;}
        Vector2 PanelPoint(Vector2 uv)=>new Vector2(uv.x*620,(1-uv.y)*465);
        public bool ActivateAt(Vector2 uv)
        {
            var point=PanelPoint(uv);foreach(var control in controls)
            {
                if(!control.button.enabledInHierarchy||control.button.resolvedStyle.display==DisplayStyle.None||!control.button.worldBound.Contains(point))continue;
                if(MenuOpen&&!Within(control.button,menu)||!MenuOpen&&!Within(control.button,toolbar))continue;
                if(!control.available())return false;control.action();flow.session.feedback.Play("tap",transform.position);RefreshControls();return true;
            }
            return false;
        }
        public void HoverAt(Vector2 uv)
        {var point=PanelPoint(uv);foreach(var c in controls)c.button.EnableInClassList("screen-hover",c.button.enabledInHierarchy&&c.button.worldBound.Contains(point));}
        public Vector2 ControlUV(string text)
        {foreach(var c in controls)if(c.button.text==text&&c.button.resolvedStyle.display!=DisplayStyle.None){var p=c.button.worldBound.center;return new Vector2(p.x/620,1-p.y/465);}return new Vector2(-1,-1);}
    }
}
