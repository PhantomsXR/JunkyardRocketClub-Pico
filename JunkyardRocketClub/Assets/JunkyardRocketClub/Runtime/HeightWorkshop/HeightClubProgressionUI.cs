using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        void OpenClubProgression(int selected)
        {
            var body=OpenModal("成长与实验");var dialog=root.Q("modal-dialog");dialog.AddToClassList("settings-dialog");dialog.AddToClassList("club-progression-dialog");Show("modal-dismiss",true);Show("modal-nav",true);
            var pages=new VisualElement[3];var tabs=new Button[3];string[] titles={"社团旅程","研究路线","成果墙"};
            void Choose(int index)
            {for(int i=0;i<3;i++){pages[i].style.display=i==index?DisplayStyle.Flex:DisplayStyle.None;tabs[i].EnableInClassList("selected",i==index);}root.Q<ScrollView>("modal-body").scrollOffset=Vector2.zero;}
            for(int i=0;i<3;i++){int index=i;tabs[i]=ActionButton(root.Q("modal-nav"),titles[i],()=>Choose(index),"club-tab-"+i,"settings-tab");pages[i]=new VisualElement{name="club-page-"+i};body.Add(pages[i]);}
            BuildClubJourney(pages[0]);BuildClubResearch(pages[1]);BuildClubAchievements(pages[2]);Choose(selected);ModalAction("回到工坊",CloseModal,"modal-close").AddToClassList("settings-done");
        }
        void ClubHero(VisualElement parent,bool compact=false)
        {
            var card=new VisualElement{name="club-hero"};card.AddToClassList("club-hero");card.EnableInClassList("club-hero-compact",compact);parent.Add(card);
            Label(card,S.progress.ClubTitle,"club-rank");Label(card,"个人纪录 "+S.progress.data.best.ToString("F1")+" m · 研究 "+S.progress.data.heightResearch.Count(id=>HeightCareerRules.Active.research.Any(r=>r.id==id))+" / "+HeightCareerRules.Active.research.Length,"club-hero-meta");
            if(compact)return;
            var next=S.progress.NextClubStage;Label(card,next==null?"社团阶段已全部达成 · 继续打磨自己的作品":"下一阶段 · "+next.title+" / "+next.height.ToString("F0")+" m","club-hero-meta");
            if(next!=null){var track=new VisualElement();track.AddToClassList("club-progress-track");var fill=new VisualElement();fill.AddToClassList("club-progress-fill");fill.style.width=Length.Percent(100*Mathf.InverseLerp(S.progress.ClubStage.height,next.height,S.progress.data.best));track.Add(fill);card.Add(track);}
        }
        void BuildClubJourney(VisualElement page)
        {
            ClubHero(page);Label(page,"每一阶段都带来新的设计选择。研究路线可自由切换，不必反复刷同一项。","settings-section-caption");
            foreach(var stage in HeightCareerRules.Active.stages)
            {
                bool reached=S.progress.data.best>=stage.height;var card=new VisualElement{name="club-stage-"+stage.id};card.AddToClassList("club-stage");card.EnableInClassList("reached",reached);page.Add(card);
                Label(card,(stage==S.progress.ClubStage?"当前 · ":reached?"已达成 · ":"")+stage.title+(stage.height>0?"  /  "+stage.height.ToString("F0")+" m":""),"club-stage-title");Label(card,stage.description,"settings-section-caption");
            }
            Label(page,"接下来可以获得","settings-section-title");
            foreach(var milestone in HeightCareerRules.Active.milestones.Where(m=>m.height>S.progress.data.best))
            {
                int count=Array.IndexOf(HeightCareerRules.Active.milestones,milestone)+1;
                var parts=S.shop.catalog.Where(p=>!S.progress.Owns(p)&&!S.progress.HasPartAccess(p)&&ClubProgress.RequiredMilestones(p)==count).Select(p=>p.title).ToArray();
                Label(page,milestone.height.ToString("F0")+" m · 高度成就","club-unlock-row");
            }
        }
        void BuildClubResearch(VisualElement page)
        {
            ClubHero(page,true);var current=HeightExperimentGoals.Current(S.progress);
            var filters=new VisualElement();filters.AddToClassList("club-branch-filters");page.Add(filters);var content=new VisualElement{name="experiment-goal-list"};page.Add(content);
            var auto=ActionButton(filters,"自动推荐",()=>PickExperimentGoal(null),"goal-pick-auto","club-filter");auto.tooltip="符合条件的研究自动完成；切换目标不会改变火箭。";
            void Card(HeightExperimentGoal goal,bool completed,string selection)
            {
                var card=ActionButton(content,"",()=>PickExperimentGoal(selection),"goal-pick-"+selection,"experiment-goal-card");card.EnableInClassList("selected",!completed&&current.id==goal.id);card.SetEnabled(!completed);card.EnableInClassList("goal-completed",completed);
                Label(card,(completed?"已完成 · ":current.id==goal.id?"当前 · ":"")+goal.title,"experiment-goal-name").pickingMode=PickingMode.Ignore;
                var requirements=Label(card,goal.RequiredConditions,"experiment-goal-condition");
                requirements.AddToClassList(completed?"goal-requirement-met":"goal-requirement-pending");
                requirements.pickingMode=PickingMode.Ignore;
                Label(card,completed?"奖励已领取":goal.research!=null?S.progress.ResearchReward(goal.research,S.shop.catalog):goal.coins>0?"首次 +"+goal.coins+" 金币":"继续刷新纪录","experiment-goal-reward").pickingMode=PickingMode.Ignore;
            }
            void Draw(string branch)
            {
                Clear(content);foreach(var child in filters.Children())child.EnableInClassList("selected",child.name!="goal-pick-auto"&&(string)child.userData==branch);
                if(branch==null)Card(HeightExperimentGoals.Milestone(S.progress),false,"height");
                // Completion takes precedence over branch grouping in both the full
                // list and individual filters. Keep every original goal and reward.
                foreach(bool completed in new[]{false,true})
                {
                    bool heading=false;
                    foreach(var route in HeightCareerRules.Active.branches.Where(b=>branch==null||b.id==branch))
                    {
                        var orders=HeightCareerRules.Active.research.Where(r=>r.branch==route.id&&S.progress.data.heightResearch.Contains(r.id)==completed).ToArray();if(orders.Length==0)continue;
                        if(completed&&!heading){Label(content,"已完成","settings-section-title");heading=true;}
                        Label(content,route.title+" · "+S.progress.BranchCount(route.id)+" / "+HeightCareerRules.Active.research.Count(r=>r.branch==route.id),"settings-section-title");
                        if(!completed)Label(content,"完成 "+route.badgeCount+" 项，获得「"+route.badge+"」称号。","settings-section-caption");
                        foreach(var order in orders)Card(HeightExperimentGoals.Research(order),completed,order.id);
                    }
                }
            }
            ActionButton(filters,"全部",()=>Draw(null),"club-filter-all","club-filter").userData=null;
            foreach(var branch in HeightCareerRules.Active.branches){var b=branch;ActionButton(filters,b.title,()=>Draw(b.id),"club-filter-"+b.id,"club-filter").userData=b.id;}
            Draw(null);
        }
        void BuildClubAchievements(VisualElement page)
        {
            Clear(page);ClubHero(page,true);Label(page,"出场称号","settings-section-title");Label(page,"称号会显示在结算页。每条研究路线完成两项即可获得对应称号。","settings-section-caption");
            var ranks=new VisualElement();ranks.AddToClassList("club-badge-list");page.Add(ranks);
            var basic=ActionButton(ranks,"社团阶段 · "+S.progress.ClubStage.title,()=>{S.progress.EquipBadge(null);BuildClubAchievements(page);Refresh();},"club-badge-default","club-badge");basic.EnableInClassList("selected",!S.progress.HasBadge(S.progress.data.clubBadge));
            foreach(var branch in HeightCareerRules.Active.branches)
            {
                var b=branch;bool unlocked=S.progress.HasBadge(b.id);var badge=ActionButton(ranks,b.badge+" · "+(unlocked?S.progress.data.clubBadge==b.id?"使用中":"可使用":S.progress.BranchCount(b.id)+" / "+b.badgeCount+" 项研究"),()=>{S.progress.EquipBadge(b.id);BuildClubAchievements(page);Refresh();},"club-badge-"+b.id,"club-badge");badge.SetEnabled(unlocked);badge.EnableInClassList("selected",S.progress.data.clubBadge==b.id&&unlocked);
            }
            Label(page,"我的代表作品","settings-section-title");Label(page,"自动保留最高纪录、稳定飞行和多瓶创意的代表造法，新试飞不会挤掉更好的作品。","settings-section-caption");
            foreach(string id in new[]{"record","steady","inventive"})
            {
                var work=S.progress.data.clubWorks.FirstOrDefault(w=>w.id==id);var card=new VisualElement{name="club-work-"+id};card.AddToClassList("club-work");page.Add(card);string name=id=="record"?"最高纪录":id=="steady"?"稳定飞行":"多瓶创意";
                if(work==null){Label(card,name,"club-stage-title");Label(card,id=="record"?"完成一次试飞，留下第一份作品。":id=="steady"?"完整飞过 10 m，且没有结构失效。":"用至少两个瓶体完成试飞。","settings-section-caption");continue;}
                var image=new Image{image=thumbnails.Get(work.design),scaleMode=ScaleMode.ScaleToFit};image.AddToClassList("club-work-image");card.Add(image);var copy=new VisualElement();copy.AddToClassList("club-work-copy");card.Add(copy);Label(copy,name+" · "+work.design.name,"club-stage-title");Label(copy,work.height.ToString("F1")+" m · "+(id=="steady"?"上升倾角 "+work.tilt.ToString("F0")+"°":work.bottles+" 个瓶体")+" · 模型 v"+work.physicsVersion,"settings-section-caption");
            }
        }
        void RefreshClubSettlement(HeightSettlementContent content)
        {
            var label=root.Q<Label>("result-growth");if(label==null){label=new Label{name="result-growth"};label.AddToClassList("club-result-reward");root.Q<ScrollView>("result-reading").Insert(0,label);}
            ClubLocaleView.Set(label,content.Growth);label.style.display=content.ShowGrowth?DisplayStyle.Flex:DisplayStyle.None;
        }
    }
}
