using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        void Settings()
        {
            AcknowledgeHelpNudge();var body=OpenModal("帮助与设置");
            root.Q("modal-dialog").AddToClassList("settings-dialog");Show("modal-dismiss",true);Show("modal-nav",true);
            var pages=new VisualElement[4];var tabs=new Button[4];string[] titles={"帮助","界面","声画","实验"};
            void Choose(int index)
            {
                for(int i=0;i<4;i++){pages[i].style.display=i==index?DisplayStyle.Flex:DisplayStyle.None;tabs[i].EnableInClassList("selected",i==index);}
                root.Q<ScrollView>("modal-body").scrollOffset=Vector2.zero;
            }
            for(int i=0;i<4;i++)
            {
                int index=i;tabs[i]=ActionButton(root.Q("modal-nav"),titles[i],()=>Choose(index),"settings-tab-"+i,"settings-tab");
                pages[i]=new VisualElement{name="settings-page-"+i};pages[i].AddToClassList("settings-page");body.Add(pages[i]);
            }
            BuildHelpPage(pages[0]);BuildDisplayPage(pages[1]);BuildSoundPage(pages[2]);BuildExperimentPage(pages[3]);Choose(0);
            Label(root.Q("modal-actions"),"设置自动保存","settings-save-status","settings-status");
            ModalAction("回到工坊",CloseModal,"modal-close").AddToClassList("settings-done");
        }
        VisualElement SettingsSection(VisualElement page,string heading,string caption=null)
        {
            if(heading!=null)Label(page,heading,"settings-section-title");if(caption!=null)Label(page,caption,"settings-section-caption");
            var card=new VisualElement();card.AddToClassList("settings-card");page.Add(card);return card;
        }
        VisualElement SettingsRow(VisualElement parent,string title,string description=null)
        {
            var row=new VisualElement();row.AddToClassList("settings-option");parent.Add(row);
            var copy=new VisualElement();copy.AddToClassList("settings-option-copy");row.Add(copy);Label(copy,title,"settings-option-title");
            if(description!=null)Label(copy,description,"settings-option-description");return row;
        }
        void SettingSaved(){S.progress.Save();Text("settings-status","✓ 已保存");}
        void SettingsChoice(VisualElement parent,string title,string description,string name,string[] choices,int selected,Action<int> changed)
        {
            var row=SettingsRow(parent,title,description);var group=new VisualElement{name=name};group.AddToClassList("settings-segments");row.Add(group);
            for(int i=0;i<choices.Length;i++)
            {
                int value=i;var button=ActionButton(group,choices[i],()=>
                {foreach(var child in group.Children())child.EnableInClassList("selected",(int)child.userData==value);changed(value);SettingSaved();},name+"-"+i,"settings-segment");
                button.userData=i;button.EnableInClassList("selected",i==selected);
            }
        }
        void SettingsSwitch(VisualElement parent,string title,string description,string name,bool enabled,Action<bool> changed)
        {
            var row=SettingsRow(parent,title,description);row.AddToClassList("settings-option-switch");
            row.Q(className:"settings-option-copy").name=name+"-copy";
            var toggle=new Toggle(title){name=name,value=enabled,tooltip=title};toggle.AddToClassList("settings-switch");row.Add(toggle);toggle.EnableInClassList("is-on",enabled);
            var mark=toggle.Q(className:"unity-toggle__checkmark");
            var knob=new VisualElement{pickingMode=PickingMode.Ignore};knob.AddToClassList("settings-switch-knob");mark?.Add(knob);
            toggle.RegisterValueChangedCallback(e=>{toggle.EnableInClassList("is-on",e.newValue);changed(e.newValue);SettingSaved();});
            // The text side is a generous click alternative; native Toggle owns its own side.
            row.RegisterCallback<ClickEvent>(e=>{if(toggle.enabledInHierarchy&&e.target is VisualElement target&&target!=toggle&&!toggle.Contains(target))toggle.value=!toggle.value;});
        }
        void BuildHelpPage(VisualElement page)
        {
            var hero=ActionButton(page,"",()=>OpenWaterRocketPrinciples(true),"help-open","settings-hero");hero.tooltip="了解水火箭原理";
            var art=new VisualElement();art.AddToClassList("settings-hero-art");hero.Add(art);var picture=new HeightIcon("Bottle");art.Add(picture);
            var copy=new VisualElement();copy.AddToClassList("settings-hero-copy");hero.Add(copy);
            Label(copy,"实验室小课堂 · 约 15 秒","settings-kicker");Label(copy,"水火箭为什么能飞？","settings-hero-title");Label(copy,"看看空气怎样推水，再亲手试试水量的取舍。","settings-hero-description");
            Label(copy,"看原理动画  →","settings-hero-action");
            var links=new VisualElement();links.AddToClassList("settings-quick-links");page.Add(links);
            ActionButton(links,"操作指南  ›",()=>{if(S.Tabletop)XRGuide();else SettingsGuide();},"settings-guide","settings-link");
            ActionButton(links,"重看入门引导  ›",()=>{CloseModal();collection.Close();if(S.Tabletop){if(!S.Tabletop.Tutorial.Offer(true))Information("暂时无法开始练习","请先返回单人组装台并放下手中的部件。");}else owner.Tutorial.Restart();},"tutorial-restart","settings-link");
            Label(page,"从一个瓶子开始，每次改一点，再试飞一次。","settings-page-note");
        }
        void BuildDisplayPage(VisualElement page)
        {
            var card=SettingsSection(page,null);
            BuildLanguageSetting(card);
            SettingsChoice(card,"界面缩放","文字与按钮一起调整。","settings-scale",new[]{"100%","125%","150%"},Mathf.Clamp(Mathf.RoundToInt((S.progress.data.uiScale-1)*4),0,2),i=>{S.progress.data.uiScale=1+i*.25f;ApplyPreferences();});
            if(Touch||S.Tabletop)SettingsChoice(card,"操作侧","将常用操作放在顺手的一侧。","settings-hand",new[]{"右手","左手"},S.progress.data.uiLeftHanded?1:0,i=>{S.progress.data.uiLeftHanded=i==1;Refresh();S.Tabletop?.Workspace.Recenter();});
            if(S.Tabletop&&S.Tabletop.Relocation)
                ActionButton(card,"重新定位",()=>S.Tabletop.Relocation.Begin(),"settings-reposition","settings-link").SetEnabled(S.Tabletop.Relocation.CanBegin);
            SettingsSwitch(card,"减少动态","简化界面过渡，原理动画改为手动播放。","settings-reduce-motion",S.progress.data.uiReduceMotion,v=>S.progress.data.uiReduceMotion=v);
            SettingsSwitch(card,"增强对比","加深文字和控件，提高辨识度。","settings-contrast",S.progress.data.uiHighContrast,v=>{S.progress.data.uiHighContrast=v;Refresh();});
        }
        void BuildLanguageSetting(VisualElement card)
        {
            var row=SettingsRow(card,"语言","选择界面语言。无需重新启动。");row.AddToClassList("settings-language-row");
            var choices=new System.Collections.Generic.List<string>{ClubLocale.Translate("跟随系统")};choices.AddRange(ClubLocale.NativeNames);
            int selected=ClubLocale.Preference=="system"?0:Array.IndexOf(ClubLocale.Codes,ClubLocale.Preference)+1;
            var picker=new DropdownField(choices,Mathf.Max(0,selected)){name="settings-language"};picker.AddToClassList("locale-native");row.Add(picker);
            picker.RegisterValueChangedCallback(e=>
            {
                int index=picker.choices.IndexOf(e.newValue);if(index<0)return;
                ClubLocale.Select(index==0?"system":ClubLocale.Codes[index-1]);
                var refreshed=new System.Collections.Generic.List<string>{ClubLocale.Translate("跟随系统")};refreshed.AddRange(ClubLocale.NativeNames);
                picker.choices=refreshed;picker.SetValueWithoutNotify(refreshed[index]);SettingSaved();ClubLocaleView.ApplyTree(root);
            });
        }
        void BuildSoundPage(VisualElement page)
        {
            var card=SettingsSection(page,"声音与画质");
            SettingsSwitch(card,"游戏声音","实验音效、操作提示与环境声。","settings-muted",!S.progress.data.muted,v=>{if(S.progress.data.muted==v)S.ToggleSound();});
            if(sharedWindowsOnly)BuildSharedQualitySetting(card);
            else if(Touch)SettingsChoice(card,"画质模式","按设备状态选择流畅体验或节省电量。","settings-quality",new[]{"流畅 · 60 帧","省电 · 30 帧"},WorkshopMobileQuality.High?0:1,i=>WorkshopMobileQuality.Set(i==0));
            else Label(page,"画面质量随当前 PC 配置运行。","settings-page-note");
        }
        void BuildExperimentPage(VisualElement page)
        {
            var card=SettingsSection(page,"快速对照实验","当前快速槽："+S.DesignLabel);
            var actions=new VisualElement();actions.AddToClassList("settings-tool-grid");card.Add(actions);
            Button save=null,load=null,duplicate=null,slot=null;
            void RefreshTools()
            {
                save?.SetEnabled(owner.CanAssemble&&S.CanStoreDesign);load?.SetEnabled(owner.CanAssemble&&S.CanLoadDesign);duplicate?.SetEnabled(owner.CanAssemble&&S.CanStoreDesign);slot?.SetEnabled(owner.CanAssemble);
                page.Q<Label>(className:"settings-section-caption").text="当前快速槽："+S.DesignLabel;
            }
            save=ActionButton(actions,"保存到当前槽",()=>{owner.SaveDesign();Text("settings-status","✓ 已保存到 "+S.DesignLabel);RefreshTools();},"design-save","settings-tool");
            load=ActionButton(actions,"读取当前槽",()=>{if(S.LoadDesign())CloseModal();},"design-load","settings-tool");
            duplicate=ActionButton(actions,"复制到另一槽",()=>{owner.DuplicateDesign();Text("settings-status","✓ 已复制到另一快速槽");RefreshTools();},"design-copy","settings-tool");
            slot=ActionButton(actions,"切换 A / B",()=>{S.SelectDesign();Text("settings-status","当前快速槽："+S.DesignLabel);RefreshTools();},"design-slot","settings-tool");RefreshTools();
            ActionButton(page,"选择下一次实验目标  ›",ExperimentGoals,"experiment-goals","settings-link");
            ActionButton(page,"金币、委托与收藏商店  ›",()=>OpenEconomy(),"economy-open","settings-link");
            var orders=new VisualElement();orders.AddToClassList("settings-orders");orders.style.display=DisplayStyle.None;
            Button research=null;research=ActionButton(page,"查看研究订单  +",()=>{bool open=orders.style.display.value==DisplayStyle.None;orders.style.display=open?DisplayStyle.Flex:DisplayStyle.None;ClubLocaleView.Set(research,open?"收起研究订单  −":"查看研究订单  +");},"settings-research-open","settings-link");page.Add(orders);
            foreach(var order in HeightCareerRules.Active.research)Label(orders,(S.progress.data.heightResearch.Contains(order.id)?"✓ ":"○ ")+order.title+" · "+S.progress.ResearchReward(order,S.shop.catalog),"settings-order");
            if(owner.CanAssemble)ActionButton(page,"清空当前作品…",ConfirmClear,"clear-settings","settings-destructive");
        }
        void SettingsGuide()
        {
            var body=OpenModal("操作指南");root.Q("modal-dialog").AddToClassList("settings-guide-dialog");Show("modal-dismiss",true);
            void Step(string number,string title,string description)
            {
                var card=new VisualElement();card.AddToClassList("settings-guide-step");body.Add(card);Label(card,number,"settings-guide-number");
                var copy=new VisualElement();copy.AddToClassList("settings-guide-text");card.Add(copy);Label(copy,title,"settings-option-title");Label(copy,description,"settings-guide-copy");
            }
            Step("01","组装","点材料，再点高亮位置安装。点已装部件可更换、拆下或调整；整组尾翼可一次撤销。");
            Step("02","观察",(Touch?"单指拖空白旋转，双指缩放。":"拖动空白旋转，滚轮缩放。")+"用视角按钮回到工作台正面。");
            Step("03","改一点，再试一次",(Touch?"顶部撤销按钮可返回上一步。":"Ctrl / Cmd + Z 撤销，Shift + Z 重做，Esc 返回。")+"帮助里的示意操作不会改变火箭。");
            ModalAction("返回帮助",Settings,"settings-guide-back");ModalAction("回到工坊",CloseModal,"modal-close",true);
        }
    }
}
