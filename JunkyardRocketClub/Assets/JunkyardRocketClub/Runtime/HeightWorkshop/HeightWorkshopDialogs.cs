using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        bool modalOpen;VisualElement focusBeforeModal;float shortcutAt;
        public VisualElement OpenModal(string title)
        {
            if(!modalOpen)focusBeforeModal=root.focusController?.focusedElement as VisualElement;
            modalOpen=true;Clear(root.Q("modal-body"));Clear(root.Q("modal-actions"));Text("modal-title",title);Show("modal-layer",true);ClearGhost();
            root.schedule.Execute(()=>FocusFirstModal());return root.Q("modal-body");
        }
        public void CloseModal()
        {modalOpen=false;Show("modal-layer",false);Clear(root.Q("modal-body"));Clear(root.Q("modal-actions"));if(focusBeforeModal!=null&&focusBeforeModal.panel!=null&&Visible(focusBeforeModal))focusBeforeModal.Focus();focusBeforeModal=null;Refresh();}
        public Button ModalAction(string text,Action action,string name=null,bool primary=false)
        {var b=ActionButton(root.Q("modal-actions"),text,action,name,primary?"primary":"secondary-button");return b;}
        public void Information(string title,string message)
        {var body=OpenModal(title);Label(body,message,"modal-copy");ModalAction("返回",CloseModal,"modal-close");}
        public void Confirm(string title,string message,string yes,Action accepted)
        {var body=OpenModal(title);Label(body,message,"modal-copy");ModalAction("返回",CloseModal,"modal-close");ModalAction(yes,()=>{CloseModal();accepted();Refresh();},"modal-confirm",true);}
        void FocusFirstModal()
        {if(!modalOpen)return;var first=ModalFocusables().FirstOrDefault();first?.Focus();}
        IEnumerable<VisualElement> ModalFocusables()=>root.Q("modal-dialog").Query<VisualElement>().ToList().Where(e=>(e is Button||e is TextField||e is Slider||e is Toggle||e is DropdownField)&&Visible(e)&&e.enabledInHierarchy);
        void KeyDown(KeyDownEvent e)
        {
            if(e.keyCode==KeyCode.Escape){shortcutAt=Time.unscaledTime;Escape();e.StopImmediatePropagation();return;}
            if(modalOpen&&e.keyCode==KeyCode.Tab)
            {
                var focus=ModalFocusables().ToList();if(focus.Count==0)return;var current=root.focusController?.focusedElement as VisualElement;int index=focus.FindIndex(x=>x==current||current!=null&&x.Contains(current));index=(index+(e.shiftKey?-1:1)+focus.Count)%focus.Count;focus[index].Focus();e.StopImmediatePropagation();return;
            }
            if(modalOpen||EditingText())return;
            if((e.ctrlKey||e.commandKey)&&e.keyCode==KeyCode.Z){if(e.shiftKey)S.RedoDesign();else Undo();e.StopImmediatePropagation();}
        }
        void Escape()
        {if(modalOpen){CloseModal();return;}if(MobileCategoryOpen){CloseMobileCategories();return;}if(CollectionOpen){collection.Close();return;}if(S.phase==SessionPhase.Countdown){owner.Advance();return;}if(mode!=SelectionMode.None||choosingReplacement){CancelSelection();return;}if(owner.CanAddPower)owner.Back();}
        bool EditingText(){for(var at=root.focusController?.focusedElement as VisualElement;at!=null;at=at.parent)if(at is TextField||at.ClassListContains("unity-base-text-field__input")||at.name=="unity-text-input")return true;return false;}
        void PollShortcuts()
        {
            // Also works while the player is manipulating the 3D view and UI has no keyboard focus.
            var k=Keyboard.current;if(k==null||Time.unscaledTime-shortcutAt<.12f)return;
            if(EditingText())return;
            bool focused=root.focusController?.focusedElement is Button||root.focusController?.focusedElement is Slider||modalOpen;
            if(!focused&&k.escapeKey.wasPressedThisFrame){shortcutAt=Time.unscaledTime;Escape();}
            if(!focused&&(k.ctrlKey.isPressed||k.leftMetaKey.isPressed||k.rightMetaKey.isPressed)&&k.zKey.wasPressedThisFrame){shortcutAt=Time.unscaledTime;if(k.shiftKey.isPressed)S.RedoDesign();else Undo();Refresh();}
        }
        void Settings()
        {
            var body=OpenModal("按舒服的方式做实验。");Label(body,"界面和文字","modal-subheading");
            var scale=new DropdownField("界面缩放",new List<string>{"100%","125%","150%"},Mathf.Clamp(Mathf.RoundToInt((S.progress.data.uiScale-1)*4),0,2));scale.name="settings-scale";scale.AddToClassList("settings-field");body.Add(scale);
            scale.RegisterValueChangedCallback(e=>{int i=scale.choices.IndexOf(e.newValue);S.progress.data.uiScale=1+Mathf.Max(0,i)*.25f;S.progress.Save();ApplyPreferences();});
            Toggle Preference(string label,string name,bool value,Action<bool> set)
            {var toggle=new Toggle(label){name=name,value=value};toggle.AddToClassList("settings-field");body.Add(toggle);toggle.RegisterValueChangedCallback(e=>{set(e.newValue);S.progress.Save();Refresh();});return toggle;}
            Preference("左手操作（手机镜像布局）","settings-left-hand",S.progress.data.uiLeftHanded,v=>S.progress.data.uiLeftHanded=v);
            Preference("减少动态","settings-reduce-motion",S.progress.data.uiReduceMotion,v=>S.progress.data.uiReduceMotion=v);
            Preference("增强界面对比","settings-contrast",S.progress.data.uiHighContrast,v=>S.progress.data.uiHighContrast=v);
            Preference("静音","settings-muted",S.progress.data.muted,v=>{if(S.progress.data.muted!=v)S.ToggleSound();});
            if(Touch)Preference("流畅画质 · 60 帧（关闭为省电 30 帧）","settings-quality",WorkshopMobileQuality.High,WorkshopMobileQuality.Set);
            Label(body,Touch?"点材料，再点高亮接口。单指拖空白旋转，双指缩放。所有拖动编辑都有可点击替代。":"点材料，再点接口；也可从材料盘拖放。拖空白旋转，滚轮缩放。Ctrl / Cmd + Z 撤销，Shift + Z 重做，Esc 取消或返回。","modal-copy");
            if(owner.CanAssemble)ActionButton(body,"清空当前作品",ConfirmClear,"clear-settings","destructive");
            ActionButton(body,"重看入门引导",()=>{CloseModal();collection.Close();owner.Tutorial.Restart();},"tutorial-restart","secondary-button");
            var quick= new VisualElement();quick.AddToClassList("row");body.Add(quick);Label(body,"A/B 快速实验槽","modal-subheading");
            ActionButton(body,"保存到当前快速槽",()=>{owner.SaveDesign();Toast("已保存到 "+S.DesignLabel);},"design-save","secondary-button").SetEnabled(owner.CanAssemble&&S.CanStoreDesign);
            ActionButton(body,"读取当前快速槽",()=>{if(S.LoadDesign())CloseModal();},"design-load","secondary-button").SetEnabled(owner.CanAssemble&&S.CanLoadDesign);
            ActionButton(body,"复制到另一快速槽",()=>{owner.DuplicateDesign();Toast("已保留原设计，复制到另一槽");},"design-copy","secondary-button").SetEnabled(owner.CanAssemble&&S.CanStoreDesign);
            ActionButton(body,"切换 A / B",()=>{S.SelectDesign();Toast(S.DesignLabel);},"design-slot","secondary-button").SetEnabled(owner.CanAssemble);
            Label(body,"研究订单 · 首次完成领奖","modal-subheading");foreach(var order in HeightCareerRules.Active.research)Label(body,(S.progress.data.heightResearch.Contains(order.id)?"✓ ":"○ ")+order.title+" · +"+order.coins,"modal-copy");
            ModalAction("返回",CloseModal,"modal-close");
        }
    }
}
