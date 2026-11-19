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
        void ResetModalPresentation()
        {
            owner.GetComponent<ClubSceneAppearance>()?.EndPreview();
            ReleaseEconomyPreview();
            CancelPublicMatch();StopFriendBrowse();CancelRankingIdentityFlow();ResetRankingPresentation();
            foreach(var style in new[]{"principles-dialog","settings-dialog","settings-guide-dialog","experiment-goals-dialog","highlights-dialog","club-progression-dialog","gas-dialog","ranking-dialog","ranking-account-dialog","friends-dialog","friends-entry-dialog","mr-friends-create"})root.Q("modal-dialog").RemoveFromClassList(style);
            Clear(root.Q("modal-nav"));Show("modal-nav",false);Show("modal-dismiss",false);
        }
        public VisualElement OpenModal(string title)
        {
            sharedTabletopModal=false;
            if(sharedWindowsOnly)SharedPageChanging?.Invoke();
            PrepareXRModalAnchor();
            ReleaseHighlightView();
            ResetModalPresentation();
            if(!modalOpen)focusBeforeModal=root.focusController?.focusedElement as VisualElement;
            if(xrWorkspace)
            {
                S.Tabletop?.Workspace.CloseKeyboard();
                var focused=root.focusController?.focusedElement as VisualElement;if(TextInput(focused))focused.Blur();
            }
            modalOpen=true;Clear(root.Q("modal-body"));Clear(root.Q("modal-actions"));Text("modal-title",title);Show("modal-layer",true);ClearGhost();
            if(sharedWindowsOnly&&friendLayer!=null)friendLayer.style.display=DisplayStyle.None;
            root.Q<ScrollView>("modal-body").scrollOffset=Vector2.zero;
            if(!xrWorkspace)root.schedule.Execute(()=>FocusFirstModal());return root.Q("modal-body");
        }
        public void CloseModal()
        {if(highlightExporting){highlightCancel=true;return;}if(xrWorkspace)S.Tabletop?.Workspace.CloseKeyboard();ReleaseHighlightView();modalOpen=false;ResetModalPresentation();Show("modal-layer",false);Clear(root.Q("modal-body"));Clear(root.Q("modal-actions"));if(focusBeforeModal!=null&&focusBeforeModal.panel!=null&&Visible(focusBeforeModal)&&(!xrWorkspace||!TextInput(focusBeforeModal)))focusBeforeModal.Focus();focusBeforeModal=null;Refresh();}
        public Button ModalAction(string text,Action action,string name=null,bool primary=false)
        {var b=ActionButton(root.Q("modal-actions"),text,action,name,primary?"primary":"secondary-button");return b;}
        public void Information(string title,string message)
        {var body=OpenModal(title);Label(body,message,"modal-copy");ModalAction("返回",CloseModal,"modal-close");}
        public void Confirm(string title,string message,string yes,Action accepted)
        {var body=OpenModal(title);Label(body,message,"modal-copy");ModalAction("返回",CloseModal,"modal-close");ModalAction(yes,()=>{CloseModal();accepted();Refresh();},"modal-confirm",true);}
        void FocusFirstModal()
        {if(!modalOpen||xrWorkspace)return;var first=ModalFocusables().FirstOrDefault();first?.Focus();}
        IEnumerable<VisualElement> ModalFocusables()=>root.Q("modal-dialog").Query<VisualElement>().ToList().Where(e=>(e is Button||e is TextField||e is Slider||e is Toggle||e is DropdownField)&&Visible(e)&&e.enabledInHierarchy);
        void KeyDown(KeyDownEvent e)
        {
            if(e.keyCode==KeyCode.Escape){EscapeOnce();e.StopImmediatePropagation();return;}
            if(modalOpen&&e.keyCode==KeyCode.Tab)
            {
                var focus=ModalFocusables().ToList();if(focus.Count==0)return;var current=root.focusController?.focusedElement as VisualElement;int index=focus.FindIndex(x=>x==current||current!=null&&x.Contains(current));index=(index+(e.shiftKey?-1:1)+focus.Count)%focus.Count;focus[index].Focus();e.StopImmediatePropagation();return;
            }
            if(modalOpen||EditingText())return;
            if(e.keyCode==KeyCode.Delete||e.keyCode==KeyCode.Backspace){if(QuickDetachOnce())e.StopImmediatePropagation();return;}
            if(!xrWorkspace&&(e.ctrlKey||e.commandKey)&&e.keyCode==KeyCode.Z){if(e.shiftKey)S.RedoDesign();else Undo();e.StopImmediatePropagation();}
        }
        void Escape()
        {if(friends!=null&&friends.Active&&!modalOpen&&mode==SelectionMode.None){ShowFriendMenu();return;}if(RankingOpen){RankingBack();return;}if(modalOpen){CloseModal();return;}if(MobileCategoryOpen){CloseMobileCategories();return;}if(CollectionOpen){collection.Close();return;}if(S.phase==SessionPhase.Countdown){owner.Advance();return;}if(mode!=SelectionMode.None||choosingReplacement){CancelSelection();return;}if(owner.CanAddPower)owner.Back();}
        void EscapeOnce(){if(Time.unscaledTime-shortcutAt<.12f)return;shortcutAt=Time.unscaledTime;Escape();}
        bool QuickDetachOnce(){if(Time.unscaledTime-shortcutAt<.12f||!QuickDetachSelected())return false;shortcutAt=Time.unscaledTime;return true;}
        static bool TextInput(VisualElement element){for(var at=element;at!=null;at=at.parent)if(at is TextField||at.ClassListContains("unity-base-text-field__input")||at.name=="unity-text-input")return true;return false;}
        bool EditingText()=>TextInput(root.focusController?.focusedElement as VisualElement);
        void PollShortcuts()
        {
            // Also works while the player is manipulating the 3D view and UI has no keyboard focus.
            var k=Keyboard.current;if(k==null||Time.unscaledTime-shortcutAt<.12f)return;
            if(EditingText())return;
            bool focused=root.focusController?.focusedElement is Button||root.focusController?.focusedElement is Slider||modalOpen;
            if(k.escapeKey.wasPressedThisFrame)EscapeOnce();
            if(!modalOpen&&(k.deleteKey.wasPressedThisFrame||k.backspaceKey.wasPressedThisFrame))QuickDetachOnce();
            if(!xrWorkspace&&!focused&&(k.ctrlKey.isPressed||k.leftMetaKey.isPressed||k.rightMetaKey.isPressed)&&k.zKey.wasPressedThisFrame){shortcutAt=Time.unscaledTime;if(k.shiftKey.isPressed)S.RedoDesign();else Undo();Refresh();}
        }
    }
}
