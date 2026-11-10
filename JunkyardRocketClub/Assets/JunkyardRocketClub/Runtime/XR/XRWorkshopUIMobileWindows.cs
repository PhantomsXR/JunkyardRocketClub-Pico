using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        sealed class WindowFlow
        {
            readonly XRWorkshopUI ui;public readonly RectTransform body;float cursor;
            public WindowFlow(XRWorkshopUI owner,float height=320){ui=owner;body=ui.ScrollBody(height);((RectTransform)body.parent.parent).anchoredPosition=new Vector2(0,-18);}
            public void Clear(){ui.Clear(body);cursor=0;}
            public void Add(RectTransform rect,float height)=>Place(rect,height);
            public void Text(string id,string value,int size=16)
            {
                var label=ui.MakeText(body,id,value,Vector2.zero,new Vector2(420,32),size,XRUIColorRole.Text);label.alignment=TextAlignmentOptions.TopLeft;
                float h=Mathf.Max(28,label.GetPreferredValues(label.text,404,float.PositiveInfinity).y+12);Place(label.rectTransform,h);
            }
            public Button Button(string id,string value,Action action,bool enabled=true,float height=50)
            {
                var button=ui.MakeButton(body,id,value,action,Vector2.zero,new Vector2(420,height));button.interactable=enabled;Place((RectTransform)button.transform,height);return button;
            }
            void Place(RectTransform rect,float height){rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-cursor);rect.sizeDelta=new Vector2(420,height);cursor+=height+12;body.sizeDelta=new Vector2(440,Mathf.Max(320,cursor));}
        }
        void WindowTabs(string[] titles,int selected,Action<int> action,string prefix)
        {
            float width=432f/titles.Length;for(int i=0;i<titles.Length;i++){int index=i;var button=MakeButton(popup,prefix+i,titles[i],()=>action(index),new Vector2((i-(titles.Length-1)*.5f)*width,190),new Vector2(width-8,36));StyleButton(button,selected==i);}
        }
        void ShowHelp()=>ShowHelpPage(0);
        void ShowHelpPage(int page)
        {
            BeginPopover("帮助与设置",null,540);WindowTabs(new[]{"帮助","界面","声画","实验"},page,ShowHelpPage,"settings-tab-");var flow=new WindowFlow(this);
            if(page==0)
            {
                flow.Text("help-kicker","实验室小课堂 · 约 15 秒",14);
                flow.Button("help-open","水火箭为什么能飞？",ShowPrinciples);
                flow.Text("help-copy","看看空气怎样推水，再亲手试试水量的取舍。");
                flow.Button("settings-guide","操作指南",ShowOperationGuide);
                flow.Button("tutorial-restart","重看入门引导",ShowOperationGuide);
                flow.Text("help-note","从一个瓶子开始，每次改一点，再试飞一次。");
            }
            else if(page==1)
            {
                flow.Button("language","语言 / Language",ShowLanguages);
                foreach(float scale in new[]{1f,1.25f,1.5f}){float value=scale;flow.Button("settings-scale-"+scale,"界面缩放 · "+Mathf.RoundToInt(scale*100)+"%",()=>{S.progress.data.uiScale=value;S.progress.Save();ShowHelpPage(1);});}
                flow.Button("settings-hand","操作侧 · "+(S.progress.data.uiLeftHanded?"左手":"右手"),()=>{S.progress.data.uiLeftHanded=!S.progress.data.uiLeftHanded;S.progress.Save();Table.Workspace.Recenter();ShowHelpPage(1);});
                flow.Button("motion-toggle","减少动态 · "+(S.progress.data.uiReduceMotion?"开":"关"),()=>{S.progress.data.uiReduceMotion=!S.progress.data.uiReduceMotion;S.progress.Save();ShowHelpPage(1);});
                flow.Button("contrast-toggle","增强对比 · "+(S.progress.data.uiHighContrast?"开":"关"),()=>{S.progress.data.uiHighContrast=!S.progress.data.uiHighContrast;S.progress.Save();ShowHelpPage(1);});
                flow.Button("transparency-toggle","减少透明度 · "+(S.progress.data.uiReduceTransparency?"开":"关"),()=>{S.progress.data.uiReduceTransparency=!S.progress.data.uiReduceTransparency;S.progress.Save();ShowHelpPage(1);});
            }
            else if(page==2)
            {
                flow.Text("sound-heading","声音与画质",19);flow.Button("sound-master-toggle","游戏声音 · "+(S.progress.data.muted?"关":"开"),()=>{S.ToggleSound();ShowHelpPage(2);});
                flow.Button("xr-music-toggle","音乐 · "+(S.progress.data.xrMusicMuted?"关":"开"),()=>{S.progress.data.xrMusicMuted=!S.progress.data.xrMusicMuted;S.progress.Save();ShowHelpPage(2);});
                flow.Button("xr-ambience-toggle","环境音 · "+(S.progress.data.xrAmbienceMuted?"关":"开"),()=>{S.progress.data.xrAmbienceMuted=!S.progress.data.xrAmbienceMuted;S.progress.Save();ShowHelpPage(2);});
            }
            else
            {
                flow.Text("experiment-slot","快速对照实验\n当前快速槽："+S.DesignLabel,18);
                flow.Button("design-save","保存到当前槽",()=>{Club.SaveDesign();ShowHelpPage(3);},Club.CanAssemble&&S.CanStoreDesign);
                flow.Button("design-load","读取当前槽",()=>{if(S.LoadDesign())ClosePopover();},Club.CanAssemble&&S.CanLoadDesign);
                flow.Button("design-copy","复制到另一槽",()=>{Club.DuplicateDesign();ShowHelpPage(3);},Club.CanAssemble&&S.CanStoreDesign);
                flow.Button("design-slot","切换 A / B",()=>{S.SelectDesign();ShowHelpPage(3);},Club.CanAssemble);
                flow.Button("experiment-goals","选择下一次实验目标",ShowGoals);
                flow.Button("clear-settings","清空当前作品…",()=>Confirm("清空当前作品","蓝图部件将回到材料区；未发射不会消耗库存。",()=>{S.ClearAssembly();Controller.CancelSelection();}),Club.CanAssemble&&S.CanReset);
            }
            MakeText(popup,"settings-status","设置自动保存",new Vector2(0,-235),new Vector2(420,22),13,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
        }
        void ShowOperationGuide()
        {
            BeginPopover("操作指南",null,500);var flow=new WindowFlow(this,320);
            flow.Text("guide-assembly","01 · 组装\n轻触材料并确认取用，捏合拿起零件。亮环显示兼容接口，变绿后松手安装。点已装部件可以更换、拆下或调整。");
            flow.Text("guide-observe","02 · 观察\n在圆环上滑动旋转作品。组装完成后，在圆环两侧调节水量与压力。");
            flow.Text("guide-experiment","03 · 改一点，再试一次\n送上发射台后自动倒计时。每次只改一个条件，对照完整试飞记录。帮助里的示意操作不会改变火箭。");
            flow.Button("guide-back","返回帮助",ShowHelp);
        }
        void ShowPrinciples()
        {
            BeginPopover("水火箭为什么能飞？",null,540);var lesson=Popover.gameObject.AddComponent<XRWaterRocketLessonView>();
            var title=MakeText(popup,"principles-heading","",new Vector2(0,104),new Vector2(420,54),19);
            var description=MakeText(popup,"principles-explanation","",new Vector2(65,12),new Vector2(275,120),16);
            var key=MakeText(popup,"principles-key","",new Vector2(0,-76),new Vector2(420,46),15,XRUIColorRole.SecondaryText);
            var diagram=Rect(popup,"Principles diagram",new Vector2(-155,4),new Vector2(100,136)).gameObject.AddComponent<XRWaterRocketDiagramGraphic>();diagram.raycastTarget=false;
            lesson.Setup(S.fill,S.progress.data.uiReduceMotion,(stage,fill,phase)=>{SetText("principles-heading",HeightWaterRocketLessonContent.Titles[stage]);SetText("principles-explanation",HeightWaterRocketLessonContent.Descriptions[stage]);SetText("principles-key",HeightWaterRocketLessonContent.Keys[stage]);diagram.Set(fill,stage,phase);});
            for(int i=0;i<3;i++){int stage=i;MakeButton(popup,"principles-stage-"+i,HeightWaterRocketLessonContent.Stages[i],()=>lesson.SelectStage(stage),new Vector2(-144+i*144,190),new Vector2(132,36));}
            MakeSlider(popup,"principles-fill",new Vector2(0,-130),390,Mathf.InverseLerp(.05f,.85f,S.fill),value=>{lesson.SetFill(Mathf.Lerp(.05f,.85f,value));SetText("principles-tradeoff",HeightWaterRocketLessonContent.Tradeoff(lesson.Fill));});
            MakeText(popup,"principles-tradeoff",HeightWaterRocketLessonContent.Tradeoff(S.fill),new Vector2(0,-184),new Vector2(420,58),15,XRUIColorRole.SecondaryText);
            MakeButton(popup,"principles-play","播放 / 暂停",lesson.Toggle,new Vector2(-110,-239),new Vector2(200,40));MakeButton(popup,"principles-back","返回帮助",ShowHelp,new Vector2(110,-239),new Vector2(200,40));
        }
        void ShowClub()=>ShowClubPage(0,null);
        void ShowGoals()=>ShowClubPage(1,null);
        void ShowClubPage(int tab,string branch)
        {
            BeginPopover("成长与实验",null,540);WindowTabs(new[]{"社团旅程","研究路线","成果墙"},tab,index=>ShowClubPage(index,null),"club-tab-");var flow=new WindowFlow(this);
            flow.Text("club-hero",S.progress.ClubTitle+"\n个人纪录 "+S.progress.data.best.ToString("F1")+" m · 研究 "+S.progress.data.heightResearch.Count(id=>HeightCareerRules.Active.research.Any(r=>r.id==id))+" / "+HeightCareerRules.Active.research.Length,18);
            if(tab==0)
            {
                foreach(var stage in HeightCareerRules.Active.stages)flow.Text("club-stage-"+stage.id,(stage==S.progress.ClubStage?"当前 · ":S.progress.data.best>=stage.height?"已达成 · ":"")+stage.title+" / "+stage.height.ToString("F0")+" m\n"+stage.description);
                flow.Text("club-next","接下来可以获得\n"+S.progress.NextClubReward(S.shop.catalog));
                foreach(var milestone in HeightCareerRules.Active.milestones.Where(m=>m.height>S.progress.data.best))
                {
                    int count=Array.IndexOf(HeightCareerRules.Active.milestones,milestone)+1;
                    var parts=S.shop.catalog.Where(p=>!S.progress.Owns(p)&&!S.progress.HasPartAccess(p)&&ClubProgress.RequiredMilestones(p)==count).Select(p=>p.title).ToArray();
                    flow.Text("club-milestone-"+milestone.height,milestone.height.ToString("F0")+" m · 高度成就");
                }
                flow.Button("club-ranking","排行榜与标准挑战",ShowRanking);
            }
            else if(tab==1)
            {
                flow.Button("goal-pick-auto","自动推荐",()=>PickGoal(null));
                var routes=HeightCareerRules.Active.branches;int filterCount=routes.Length+1,columns=3,rows=Mathf.CeilToInt(filterCount/(float)columns);float height=rows*40;
                var filters=Rect(flow.body,"Research route filters",Vector2.zero,new Vector2(420,height));
                for(int i=0;i<filterCount;i++)
                {
                    var route=i==0?null:routes[i-1];string id=route?.id;var filter=MakeButton(filters,id==null?"club-filter-all":"club-filter-"+id,id==null?"全部":route.title+" · "+S.progress.BranchCount(id)+"/"+HeightCareerRules.Active.research.Count(r=>r.branch==id),()=>ShowClubPage(1,id),new Vector2((i%columns-1)*140,height*.5f-18-i/columns*40),new Vector2(132,32));filter.GetComponentInChildren<TMP_Text>().fontSize=13;StyleButton(filter,branch==id);
                }
                flow.Add(filters,height);
                var goal=HeightExperimentGoals.Milestone(S.progress);flow.Button("goal-height",goal.title+"\n"+goal.conditions,()=>PickGoal("height"),true,84);
                foreach(var order in HeightCareerRules.Active.research.Where(r=>branch==null||r.branch==branch))
                {
                    var value=order;bool complete=S.progress.data.heightResearch.Contains(order.id);var g=HeightExperimentGoals.Research(order);
                    var button=flow.Button("goal-"+order.id,(complete?"已完成 · ":S.progress.data.heightFocusGoal==order.id?"当前 · ":"")+g.title+"\n"+g.conditions+"\n"+(complete?"奖励已领取":S.progress.ResearchReward(order,S.shop.catalog)),()=>PickGoal(value.id),!complete,108);button.GetComponentInChildren<TMP_Text>().fontSize=15;
                }
            }
            else
            {
                flow.Text("club-badge-heading","出场称号\n称号会显示在结算页。每条研究路线完成两项即可获得对应称号。");
                flow.Button("club-badge-default","社团阶段 · "+S.progress.ClubStage.title,()=>{S.progress.EquipBadge(null);ShowClubPage(2,null);});
                foreach(var route in HeightCareerRules.Active.branches){var value=route;bool owned=S.progress.HasBadge(route.id);flow.Button("club-badge-"+route.id,route.badge+" · "+(owned?S.progress.data.clubBadge==route.id?"使用中":"可使用":S.progress.BranchCount(route.id)+" / "+route.badgeCount+" 项研究"),()=>{S.progress.EquipBadge(value.id);ShowClubPage(2,null);},owned);}
                flow.Text("club-works-heading","我的代表作品\n自动保留最高纪录、稳定飞行和多瓶创意的代表造法，新试飞不会挤掉更好的作品。");
                foreach(string id in new[]{"record","steady","inventive"}){var work=S.progress.data.clubWorks.FirstOrDefault(w=>w.id==id);string name=id=="record"?"最高纪录":id=="steady"?"稳定飞行":"多瓶创意";flow.Text("club-work-"+id,work==null?name+" · 完成对应试飞后留下作品。":name+" · "+work.design.name+"\n"+work.height.ToString("F1")+" m · "+work.bottles+" 个瓶体 · 模型 v"+work.physicsVersion);}
            }
        }
        void PickGoal(string id){S.progress.data.heightFocusGoal=id;S.progress.Save();ClosePopover();}
        void ShowBlueprintShare(SavedDesign design)
        {
            BeginPopover("把你的造法带走。",null,470);MakeText(popup,"share-copy","蓝图码包含零件、参数和预设时序。导入会创建独立蓝图，不覆盖当前作品。",new Vector2(0,118),new Vector2(420,76),16);
            var input=MakeInput(popup,"import-code",design==null?"":Club.Library.Export(design),new Vector2(0,22),new Vector2(420,96));
            MakeButton(popup,"import-paste","粘贴",()=>input.text=GUIUtility.systemCopyBuffer,new Vector2(-110,-68),new Vector2(200,44));MakeButton(popup,"export-copy","复制蓝图码",()=>GUIUtility.systemCopyBuffer=input.text,new Vector2(110,-68),new Vector2(200,44));
            MakeButton(popup,"import-apply","导入为独立蓝图",()=>{if(Club.Library.Import(input.text,out var error))ShowLibrary();else ShowInformation("无法导入",error);},new Vector2(0,-143),new Vector2(420,48));
        }
        void ShowBlueprintCompare(int first=0,int second=1)
        {
            var designs=Club.Library.Designs;if(designs.Count<2){ShowInformation("对比蓝图","至少保存两份蓝图，再选择两个造法作对照。");return;}
            first%=designs.Count;second%=designs.Count;BeginPopover("比较两个造法",null,540);
            int a=first,b=second;MakeButton(popup,"compare-first",designs[a].name,()=>ShowBlueprintCompare(a+1,b),new Vector2(-110,190),new Vector2(200,40));MakeButton(popup,"compare-second",designs[b].name,()=>ShowBlueprintCompare(a,b+1),new Vector2(110,190),new Vector2(200,40));
            var flow=new WindowFlow(this);flow.Text("compare-first-metrics",designs[a].name+"\n"+Club.Library.Metrics(designs[a]));flow.Text("compare-second-metrics",designs[b].name+"\n"+Club.Library.Metrics(designs[b]));flow.Text("compare-caution","历史高度受水量、压力与仿真版本影响，不等于某个零件一定更强。");
        }
    }
}
