using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        VisualElement mobileCategories,mobileMenuDismiss;
        Button mobileCategoryButton;
        bool mobileCategoryOpen,mobileStatusImportant;
        float mobileStatusUntil,mobileMenuDismissUntil;
        string mobileStatus="",mobileStatusRaw="",mobileStatusSelection="";
        public bool MobileCategoryOpen=>Touch&&mobileCategoryOpen;

        void SetupMobileHud()
        {
            if(!Touch||mobileCategories!=null)return;
            // Phone tools share the header instead of covering the left side of the rocket.
            var top=root.Q("top-bar");var tools=root.Q("workshop-tools");tools.RemoveFromHierarchy();top.Insert(top.IndexOf(root.Q("points")),tools);
            mobileCategoryButton=ActionButton(root.Q("selection-panel"),"材料",()=>
            {if(MobileCategoryOpen)CloseMobileCategories();else{mobileCategoryOpen=true;RefreshMobileHud();}},"category-menu","mobile-category-menu");
            mobileCategoryButton.PlaceBehind(root.Q(className:"material-content"));
            // Reuse the actual category commands; only their mobile presentation changes.
            mobileMenuDismiss=new VisualElement{name="mobile-menu-dismiss"};mobileMenuDismiss.AddToClassList("screen-blocker");
            hud.Insert(hud.IndexOf(root.Q("modal-layer")),mobileMenuDismiss);mobileMenuDismiss.style.display=DisplayStyle.None;
            mobileMenuDismiss.RegisterCallback<PointerDownEvent>(e=>{CloseMobileCategories();e.StopImmediatePropagation();});
            mobileCategories=new VisualElement{name="category-popover"};mobileCategories.AddToClassList("screen-blocker");
            hud.Insert(hud.IndexOf(root.Q("modal-layer")),mobileCategories);mobileCategories.Add(root.Q("category-scroll"));
            mobileCategories.style.display=DisplayStyle.None;
        }
        public void CloseMobileCategories()
        {
            if(!mobileCategoryOpen)return;mobileCategoryOpen=false;mobileMenuDismissUntil=Time.unscaledTime+.12f;
            if(mobileCategories!=null)mobileCategories.style.display=DisplayStyle.None;
            if(mobileMenuDismiss!=null)mobileMenuDismiss.style.display=DisplayStyle.None;
        }
        void SetMobileStatus(string text,bool important)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            // A session notice echoed after an explicit error must not downgrade that error.
            if(!important&&text==mobileStatusRaw&&Time.unscaledTime<mobileStatusUntil)return;
            mobileStatusRaw=text;mobileStatusImportant=important;mobileStatusUntil=Time.unscaledTime+(important?5:2.2f);
            mobileStatusSelection=(selected?selected.id:"")+"|"+nodeKey;
            string shortText=text.StartsWith("设计已返回")?"已回到工作台":text.StartsWith("已撤销")?"已撤销":text.StartsWith("已重做")?"已重做":text.Split('·','\n')[0].Trim();
            mobileStatus=shortText;
        }
        void ClearMobileWarning()
        {if(Touch&&mobileStatusImportant){mobileStatusImportant=false;mobileStatusUntil=0;}}
        void RefreshMobileHud()
        {
            if(!Touch||mobileCategories==null)return;
            if(!owner.CanAssemble||CollectionOpen||ModalOpen)CloseMobileCategories();
            mobileCategories.style.display=MobileCategoryOpen?DisplayStyle.Flex:DisplayStyle.None;
            // A phone-sized invisible dismissal layer blocks every spatial
            // button behind a local category popover. XR uses the category
            // button to close it, or closes it when another action is chosen.
            mobileMenuDismiss.style.display=MobileCategoryOpen&&!xrWorkspace?DisplayStyle.Flex:DisplayStyle.None;
            mobileCategories.style.width=Mathf.Min(xrWorkspace?440:344,Mathf.Max(200,hud.resolvedStyle.width-32));
            float contentWidth=mobileCategories.style.width.value.value-22;
            int columns=contentWidth>=304?4:contentWidth>=228?3:2;
            root.Q("categories").style.width=contentWidth;
            int column=0;
            foreach(var element in root.Q("categories").Children())
            {element.style.width=xrWorkspace?Mathf.Floor((contentWidth-20*(columns-1))/columns):Mathf.Floor(contentWidth/columns)-3;element.style.minWidth=48;if(xrWorkspace){element.style.marginRight=++column%columns==0?0:20;element.style.marginBottom=20;}}
            float rowHeight=xrWorkspace?82:52;
            root.Q("category-scroll").style.height=Mathf.Ceil(8f/columns)*rowHeight;
            root.Q("category-scroll").style.minHeight=Mathf.Ceil(8f/columns)*rowHeight;
            float popupHeight=Mathf.Ceil(8f/columns)*rowHeight+22;
            if(!xrWorkspace)mobileCategories.style.bottom=Mathf.Min(NarrowWindow?180:102,Mathf.Max(8,hud.resolvedStyle.height-popupHeight-8));
            ClubLocaleView.Set(mobileCategoryButton,ClubLocale.IsCjk?"材料\n"+CategoryName(category):CategoryName(category));mobileCategoryButton.tooltip="选择材料类别";
            mobileCategoryButton.EnableInClassList("selected",MobileCategoryOpen);
            Show("undo",S.CanUndo);Show("redo",S.CanRedo);
            bool active=Time.unscaledTime<mobileStatusUntil;
            string status=ClubLocale.Translate(mobileStatus);if(status.Length>24)status=status.Substring(0,23)+"…";
            Text("autosave",active?ClubLocale.Raw(status):ExperimentGoalCompact());root.Q("autosave").tooltip=active?mobileStatusRaw:ClubLocale.Translate(HeightExperimentGoals.Current(S.progress).RequiredConditions);
            bool contextError=active&&mobileStatusImportant&&ContextOpen&&mobileStatusSelection==(selected?selected.id:"")+"|"+nodeKey;
            root.Q("part-context").EnableInClassList("mobile-inline-feedback",contextError);
            if(contextError)Text("context-hint",mobileStatusRaw);
            else if(active&&mobileStatusImportant&&!ModalOpen&&!CollectionOpen&&(owner.CanAssemble||owner.CanAddPower))Text("hint",mobileStatusRaw);
        }
    }
}
