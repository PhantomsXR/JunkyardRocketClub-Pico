using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        ScrollView materialBrowser;
        readonly Dictionary<PartKind,Vector2> materialOffsets=new Dictionary<PartKind,Vector2>();
        PartKind? builtCategory;
        int browserPointer=-1;
        Vector2 browserDown,browserOffset;
        bool browserMoved,browserMouse;
        bool selectionDetails;
        bool restoringMaterialOffset;
        Vector2 pendingMaterialOffset;
        int materialRestoreAfter,restoreDecelerationAfter;
        float browserDeceleration;
        bool TinyWindow=>Touch&&hud.resolvedStyle.width<400;
        float PlacementHeight=>TinyWindow?112:60;

        void SetupMaterialBrowser()
        {
            materialBrowser=root.Q<ScrollView>("part-browser");
            materialBrowser.mode=Touch?ScrollViewMode.Horizontal:ScrollViewMode.Vertical;
            materialBrowser.horizontalScrollerVisibility=Touch?ScrollerVisibility.Auto:ScrollerVisibility.Hidden;
            materialBrowser.verticalScrollerVisibility=Touch?ScrollerVisibility.Hidden:ScrollerVisibility.Auto;
            root.Q<ScrollView>("category-scroll").mode=Touch?ScrollViewMode.Horizontal:ScrollViewMode.Vertical;
            materialBrowser.touchScrollBehavior=ScrollView.TouchScrollBehavior.Clamped;
            browserDeceleration=materialBrowser.scrollDecelerationRate;
            materialBrowser.RegisterCallback<PointerDownEvent>(e=>
            {
                if(!Touch||e.button>0||!e.isPrimary)return;
                browserPointer=e.pointerId;browserDown=e.position;browserOffset=materialBrowser.scrollOffset;
                browserMoved=false;browserMouse=e.pointerType==UnityEngine.UIElements.PointerType.mouse;suppressClickUntil=0;
            },TrickleDown.TrickleDown);
            RegisterBrowserPointerTracking(materialBrowser);
            RegisterBrowserPointerTracking(materialBrowser.contentContainer);

        }
        void RegisterBrowserPointerTracking(VisualElement surface)
        {
            surface.RegisterCallback<PointerMoveEvent>(TrackBrowserMove,TrickleDown.TrickleDown);
            surface.RegisterCallback<PointerUpEvent>(e=>{if(e.pointerId==browserPointer)EndBrowserGesture();},TrickleDown.TrickleDown);
            surface.RegisterCallback<PointerCancelEvent>(e=>{if(e.pointerId==browserPointer)CancelMaterialGesture();},TrickleDown.TrickleDown);
        }
        void TrackBrowserMove(PointerMoveEvent e)
        {
            if(e.pointerId!=browserPointer)return;
            Vector2 delta=(Vector2)e.position-browserDown;
            if(!browserMoved&&delta.magnitude>8)
            {
                browserMoved=true;suppressClickUntil=Time.unscaledTime+.2f;
                // Only emulate mouse panning in touch preview; native touch belongs to ScrollView.
                if(browserMouse)materialBrowser.contentContainer.CapturePointer(e.pointerId);
            }
            if(!browserMoved)return;suppressClickUntil=Time.unscaledTime+.2f;
            if(browserMouse)materialBrowser.scrollOffset=new Vector2(Mathf.Clamp(browserOffset.x-delta.x,0,materialBrowser.horizontalScroller.highValue),0);
        }
        void EndBrowserGesture()
        {
            if(browserMoved)suppressClickUntil=Time.unscaledTime+.2f;
            int pointer=browserPointer;browserPointer=-1;
            if(browserMouse&&browserMoved&&pointer>=0&&materialBrowser.contentContainer.HasPointerCapture(pointer))materialBrowser.contentContainer.ReleasePointer(pointer);
            browserMoved=false;
        }
        void RememberMaterialOffset()
        {if(materialBrowser!=null&&builtCategory.HasValue)materialOffsets[builtCategory.Value]=materialBrowser.scrollOffset;}
        void RestoreMaterialOffset(PartKind kind)
        {
            pendingMaterialOffset=materialOffsets.TryGetValue(kind,out var saved)?saved:Vector2.zero;
            restoringMaterialOffset=true;materialRestoreAfter=Time.frameCount+2;StopMaterialInertia();
        }
        void StopMaterialInertia()
        {if(materialBrowser==null)return;materialBrowser.scrollDecelerationRate=0;restoreDecelerationAfter=Time.frameCount+2;}
        public void CancelMaterialGesture()
        {
            if(materialBrowser==null)return;EndBrowserGesture();StopMaterialInertia();
            var part=dragPart;int pointer=dragPointer;bool wasDragging=draggingMaterial;
            if(part||wasDragging)suppressClickUntil=Time.unscaledTime+.2f;
            dragPointer=-1;dragPart=null;draggingMaterial=false;
            var tile=part?root.Q<Button>("part-"+part.id):null;
            if(pointer>=0&&tile!=null&&tile.HasPointerCapture(pointer))tile.ReleasePointer(pointer);
            if(wasDragging)CancelSelection();
        }
        void TickMaterialBrowser()
        {
            if(materialBrowser==null)return;
            if(restoringMaterialOffset&&Time.frameCount>=materialRestoreAfter)
            {
                var grid=root.Q("part-pages");float expected=Touch?grid.resolvedStyle.width-materialBrowser.contentViewport.resolvedStyle.width:grid.resolvedStyle.height-materialBrowser.contentViewport.resolvedStyle.height;
                float range=Touch?materialBrowser.horizontalScroller.highValue:materialBrowser.verticalScroller.highValue;
                if(Mathf.Abs(Mathf.Max(0,expected)-Mathf.Max(0,range))<2)
                {materialBrowser.scrollOffset=pendingMaterialOffset;restoringMaterialOffset=false;}
            }
            if(!restoringMaterialOffset&&Time.frameCount>=restoreDecelerationAfter&&materialBrowser.scrollDecelerationRate==0)materialBrowser.scrollDecelerationRate=browserDeceleration;
        }
        void ToggleSelectionDetails(){selectionDetails=!selectionDetails;Refresh();}
        void BeginReplacement()
        {
            if(mode!=SelectionMode.Edit||!selected)return;
            choosingReplacement=true;mode=SelectionMode.None;selectionDetails=false;targetChosen=false;ClearGhost();
            Toast("选择一种同类材料，再点要更换的位置。");Refresh();
        }
        void PlacementInformation()
        {
            if(!selected)return;
            bool error=mobileStatusImportant&&Time.unscaledTime<mobileStatusUntil;
            var body=OpenModal(error?"安装提示":selected.title);
            if(error)Label(body,mobileStatusRaw,"modal-copy");
            Label(body,selected.description,"modal-copy");Label(body,"单件质量 "+(selected.mass*1000).ToString("F0")+" g","modal-copy");
            ModalAction("返回",CloseModal,"modal-close");
        }
        void PlacementQuantity()
        {
            var body=OpenModal(selected&&selected.kind==PartKind.Fin?"对称片数":"安装数量");
            var row=new VisualElement();row.AddToClassList("row");body.Add(row);
            for(int n=1;n<=4;n++)
            {
                int value=n;var button=ActionButton(row,n+(selected&&selected.kind==PartKind.Fin?" 片":" 件"),()=>{count=value;CloseModal();UpdateGhost();Refresh();},"quantity-choice-"+n);
                button.EnableInClassList("selected",n==count);
            }
            ModalAction("返回",CloseModal,"modal-close");
        }
        void RefreshPlacementBar()
        {
            bool show=Touch&&mode==SelectionMode.Place&&owner.CanAssemble&&!CollectionOpen&&!ModalOpen;
            Show("placement-bar",show);if(!show||!selected)return;
            bool own=S.progress.Owns(selected);Text("placement-name",selected.title);
            bool quantity=selected.kind==PartKind.Fin||selected.kind==PartKind.Weight&&targetKey=="root";
            Button("placement-count",count+(selected.kind==PartKind.Fin?" 片对称":" 件"),true);Show("placement-count",own&&quantity);
            Show("placement-targets",own);Show("placement-buy",!own);
            Button("placement-targets",sockets.Count==0?"无可用位置":"选位置",sockets.Count>0);
            Button("placement-buy",S.progress.data.goals<selected.unlockGoal?"解锁条件":"解锁 · "+S.progress.UnlockPrice(selected)+" 币",true);
            bool replacing=sockets.Count==1&&(sockets[0].key.StartsWith("replace:")||sockets[0].label.Contains("更换"));
            bool error=mobileStatusImportant&&Time.unscaledTime<mobileStatusUntil&&mobileStatusSelection==(selected?selected.id:"")+"|"+nodeKey;
            root.Q("placement-bar").EnableInClassList("placement-error",error);Button("placement-info",error?"原因":"详情",true);
            Text("placement-caption",error?(mobileStatusRaw.Length<=14?mobileStatusRaw:"无法安装 · 点原因查看"):!own?"永久解锁后可重复安装":sockets.Count==0?"当前没有兼容的空位置":replacing?"点高亮位置更换":"点高亮位置安装");
        }
    }
}
