using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightCollectionPanel:MonoBehaviour
    {
        HeightWorkshop owner;HeightWorkshopUI UI=>owner.UI;HeightBlueprintLibrary Library=>owner.Library;
        VisualElement page,grid,main;ScrollView scroll;Label heading,status;bool opened,logs;string selectedId;
        Button tabDesigns,tabLogs,undoDelete;readonly List<VisualElement> cards=new List<VisualElement>();List<FlightReport> reports=new List<FlightReport>();
        public bool IsOpen=>opened;
        public void Setup(HeightWorkshop club,VisualElement root)
        {
            owner=club;page=new VisualElement{name="collection-panel"};page.AddToClassList("archive-page");var hud=root.Q("height-hud");hud.Insert(hud.IndexOf(hud.Q("modal-layer")),page);
            var sidebar=new VisualElement();sidebar.AddToClassList("archive-sidebar");page.Add(sidebar);HeightWorkshopUI.Label(sidebar,"俱乐部档案");var nav=new ScrollView{name="archive-nav"};nav.horizontalScrollerVisibility=ScrollerVisibility.Hidden;nav.verticalScrollerVisibility=ScrollerVisibility.Hidden;sidebar.Add(nav);
            tabDesigns=UI.ActionButton(nav,"我的蓝图",()=>{logs=false;Refresh();},"library-designs");tabLogs=UI.ActionButton(nav,"试验记录",()=>{logs=true;Refresh();},"library-logs");
            UI.ActionButton(nav,"导入 / 分享",()=>Share(selectedId),"library-share");undoDelete=UI.ActionButton(nav,"恢复上次删除",()=>{if(Library.UndoDelete()){Refresh();UI.Toast("已恢复删除的蓝图");}},"library-undo-delete");
            UI.ActionButton(sidebar,"返回工坊",Close,"library-close");
            main=new VisualElement();main.AddToClassList("archive-main");page.Add(main);var top=new VisualElement();top.AddToClassList("archive-heading");main.Add(top);heading=HeightWorkshopUI.Label(top,"");
            UI.ActionButton(top,"对比",Compare,"library-compare");UI.ActionButton(top,"＋ 另存当前",SaveCurrent,"library-new");
            scroll=new ScrollView(ScrollViewMode.Vertical);scroll.AddToClassList("archive-scroll");main.Add(scroll);grid=new VisualElement();grid.AddToClassList("blueprint-grid");scroll.Add(grid);status=HeightWorkshopUI.Label(main,"","archive-status");
            main.RegisterCallback<GeometryChangedEvent>(_=>Resize());Close();
        }
        public void Open(){if(!owner.CanAssemble&&!owner.CanAddPower&&owner.session.phase!=SessionPhase.Result)return;opened=true;page.style.display=DisplayStyle.Flex;reports=Library.Reports.Reverse().ToList();Refresh();UI.Refresh();}
        public void OpenLogs(){logs=true;Open();}
        public void Close(){opened=false;page.style.display=DisplayStyle.None;UI?.Refresh();}
        void Refresh()
        {
            if(!opened)return;UI.Clear(grid);cards.Clear();tabDesigns.EnableInClassList("selected",!logs);tabLogs.EnableInClassList("selected",logs);undoDelete.SetEnabled(Library.CanUndoDelete);
            ClubLocaleView.Set(heading,logs?"每次试验，都留一点线索。":"收藏你的好点子。");grid.EnableInClassList("log-list",logs);ClubLocaleView.Set(status,logs?"最近 20 次试验 · 恢复不重新发放奖励":"已保存 "+Library.Designs.Count+" / "+HeightBlueprintLibrary.MaxDesigns+" · 删除后可以恢复");
            if(logs){RenderReports();return;}
            var ordered=Library.Designs.OrderByDescending(d=>d.favorite).ThenBy(d=>d.name).ToList();if(!ordered.Any(d=>d.libraryId==selectedId))selectedId=ordered.FirstOrDefault()?.libraryId;
            if(ordered.Count==0){HeightWorkshopUI.Label(grid,"还没有收藏的造法。\n把当前作品另存为第一份蓝图，再大胆改一版。","empty-archive");return;}
            foreach(var d in ordered)
            {
                var design=d;bool selected=design.libraryId==selectedId;var card=new VisualElement();card.AddToClassList("blueprint-card");card.EnableInClassList("selected",selected);grid.Add(card);cards.Add(card);
                var thumb=new VisualElement();thumb.AddToClassList("blueprint-thumb");card.Add(thumb);var image=new Image{image=UI.Thumbnails.Get(design),scaleMode=ScaleMode.ScaleToFit};thumb.Add(image);image.pickingMode=PickingMode.Ignore;
                UI.ActionButton(thumb,design.favorite?"★":"☆",()=>{Library.Favorite(design.libraryId);selectedId=design.libraryId;Refresh();},selected?"library-favorite":"favorite-"+design.libraryId,"favorite-button").SetEnabled(Library.CanManage);
                var copy=new VisualElement();copy.AddToClassList("blueprint-copy");card.Add(copy);HeightWorkshopUI.Label(copy,design.name,"blueprint-name");HeightWorkshopUI.Label(copy,design.bestHeight.ToString("F1")+" m","blueprint-height");
                string metrics=Library.Metrics(design);HeightWorkshopUI.Label(copy,metrics.Split('\n')[0].Replace("稳定倾向", "稳定"),"blueprint-meta");
                var actions=new VisualElement();actions.AddToClassList("blueprint-actions");copy.Add(actions);UI.ActionButton(actions,"载入改装",()=>Load(design.libraryId),selected?"library-load":"load-"+design.libraryId).SetEnabled(owner.CanAssemble||owner.CanAddPower||owner.session.phase==SessionPhase.Result&&owner.PrimaryAvailable);
                UI.ActionButton(actions,"···",()=>{selectedId=design.libraryId;More(design);},selected?"library-more":"more-"+design.libraryId,"more");
            }
            Resize();
        }
        void RenderReports()
        {
            if(reports.Count==0){HeightWorkshopUI.Label(grid,"完成第一次发射后，实测轨迹与原因会留在这里。","empty-archive");return;}
            foreach(var report in reports)
            {
                var r=report;var row=new VisualElement();row.AddToClassList("log-row");row.style.width=Length.Percent(100);grid.Add(row);
                HeightWorkshopUI.Label(row,r.peak.ToString("F1")+" m","log-height");var copy=new VisualElement();copy.AddToClassList("log-copy");row.Add(copy);
                HeightWorkshopUI.Label(copy,(r.design!=null?ClubLocale.Raw(r.design.name):"旧试验")+(r.wasRecord?" / 新纪录":""),"log-title");
                string time=DateTime.TryParse(r.completedUtc,out var utc)?utc.ToLocalTime().ToString("MM-dd HH:mm"):"旧记录";
                HeightWorkshopUI.Label(copy,time+" · "+(r.landed?"已落地":"提前结束")+"\n"+(r.design!=null?"水量 "+(r.design.fill*100).ToString("F0")+"% · 压力 "+r.design.preparedPressure.ToString("F0")+" 格":"历史数据"));
                UI.ActionButton(row,"查看 / 改装",()=>Report(r),"log-"+r.flightId);
            }
        }
        public void Resize()
        {
            if(!opened||scroll==null)return;page.Q<ScrollView>("archive-nav").mode=UI.Touch&&page.resolvedStyle.width<500?ScrollViewMode.Horizontal:ScrollViewMode.Vertical;
            if(logs)return;float width=scroll.contentViewport.resolvedStyle.width;if(!float.IsFinite(width)||width<50)return;
            int columns=UI.Touch?(width>=560?3:width>=340?2:1):(width>=780?3:2);float margin=UI.Touch?11:16;foreach(var card in cards)card.style.width=(width-margin*columns-4)/columns;
        }
        void Load(string id){if(Library.Load(id)){Close();UI.Toast("已恢复蓝图 · 载入也可以撤销");}else UI.Toast("当前还不能载入，待火箭回到工坊后再试。");}
        public void SaveCurrent()
        {
            if(!Library.CanCapture){UI.Information("先装好一个瓶体。","有作品后才能另存蓝图。当前材料和金币都保持不变。");return;}
            if(Library.Designs.Count>=HeightBlueprintLibrary.MaxDesigns)
            {UI.Confirm("蓝图库已满。","当前作品仍在自动保存。可以先整理旧蓝图，空出一个位置；删除可以恢复。","整理蓝图",()=>{logs=false;Open();});return;}
            var body=UI.OpenModal("给这次好点子起个名。");var field=new TextField("蓝图名称"){name="library-name",maxLength=24,value=owner.session.ActiveDesignName};body.Add(field);HeightWorkshopUI.Label(body,"另存一份，保留原设计，下一次大胆一点。","modal-copy");
            UI.ModalAction("返回",UI.CloseModal,"modal-close");UI.ModalAction("另存蓝图",()=>{var saved=Library.SaveAs(field.value);if(saved==null){UI.Toast("当前不能保存，请稍后再试");return;}selectedId=saved.libraryId;UI.CloseModal();if(opened)Refresh();UI.Toast("已另存为 "+ClubLocale.Raw(saved.name)+" · 原设计保留");},"library-save",true);
        }
        void More(SavedDesign design)
        {
            var body=UI.OpenModal(ClubLocale.Raw(design.name));HeightWorkshopUI.Label(body,Library.Metrics(design),"modal-copy");
            UI.ActionButton(body,"复制为新蓝图",()=>{var copy=Library.Duplicate(design.libraryId);if(copy!=null){selectedId=copy.libraryId;UI.CloseModal();Refresh();UI.Toast("副本已保存，原设计保留");}else UI.Information("蓝图库已满。","先整理一份旧蓝图，再复制；当前作品不会丢失。");},"library-duplicate","secondary-button").SetEnabled(Library.CanManage);
            UI.ActionButton(body,"重命名",()=>Rename(design),"library-rename","secondary-button").SetEnabled(Library.CanManage);
            UI.ActionButton(body,"生成蓝图码",()=>Share(design.libraryId),"library-export-open","secondary-button");
            UI.ActionButton(body,"删除这份蓝图",()=>UI.Confirm("删除 "+ClubLocale.Raw(design.name)+"？","不会删除当前正在装配的作品。可从档案的“恢复上次删除”找回。","删除蓝图",()=>{if(Library.Delete(design.libraryId)){Refresh();UI.Toast("已删除蓝图",()=>{if(Library.UndoDelete())Refresh();});}}),"library-delete","secondary-button").SetEnabled(Library.CanManage);
            UI.ModalAction("返回",UI.CloseModal,"modal-close");
        }
        void Rename(SavedDesign d)
        {
            var body=UI.OpenModal("给这个造法换个名字。");var field=new TextField("蓝图名称"){name="library-name",maxLength=24,value=d.name};body.Add(field);UI.ModalAction("返回",UI.CloseModal,"modal-close");UI.ModalAction("保存名称",()=>{if(Library.Rename(d.libraryId,field.value)){UI.CloseModal();Refresh();}},"library-rename-confirm",true);
        }
        void Share(string id)
        {
            var design=Library.Designs.FirstOrDefault(d=>d.libraryId==id);var body=UI.OpenModal("把你的造法带走。");HeightWorkshopUI.Label(body,"蓝图码包含零件、参数和预设时序。导入会创建独立蓝图，不覆盖当前作品。","modal-copy");
            var code=new TextField("蓝图码"){name="blueprint-code",multiline=true,maxLength=65536,value=design!=null?Library.Export(design):""};body.Add(code);var message=HeightWorkshopUI.Label(body,"","modal-copy");
            UI.ActionButton(body,"生成蓝图码",()=>{code.value=design!=null?Library.Export(design):"";ClubLocaleView.Set(message,design!=null?"已生成 "+ClubLocale.Raw(design.name)+" 的蓝图码":"请先保存或选择一份蓝图");},"library-export","secondary-button");
            UI.ActionButton(body,"复制蓝图码",()=>{if(code.value.Length>0){GUIUtility.systemCopyBuffer=code.value;ClubLocaleView.Set(message,"已复制到剪贴板");}},"library-copy-code","secondary-button");
            UI.ActionButton(body,"导入为独立蓝图",()=>{if(Library.Import(code.value,out var error)){ClubLocaleView.Set(message,"导入成功，当前作品保留");selectedId=Library.Designs.Last().libraryId;if(opened)Refresh();}else ClubLocaleView.Set(message,error);},"library-import","secondary-button").SetEnabled(Library.CanManage);
            UI.ModalAction("返回",UI.CloseModal,"modal-close");
        }
        void Compare()
        {
            if(Library.Designs.Count<2){UI.Information("先保存两种造法。","另存或复制一份设计，再比较成本、起飞质量和历史高度。原设计会保留。");return;}
            var all=Library.Designs.ToList();var body=UI.OpenModal("把取舍摆在一起。");var first=new DropdownField("方案一",all.Select((d,i)=>d.name+"（"+(i+1)+"）").ToList(),Mathf.Max(0,all.FindIndex(d=>d.libraryId==selectedId))){name="compare-first"};var second=new DropdownField("方案二",first.choices,1){name="compare-second"};first.AddToClassList("locale-authored");second.AddToClassList("locale-authored");body.Add(first);body.Add(second);
            var content=new VisualElement();content.AddToClassList("comparison-columns");body.Add(content);
            void Draw(){content.Clear();foreach(int index in new[]{first.choices.IndexOf(first.value),second.choices.IndexOf(second.value)}){if(index<0)continue;var d=all[index];var column=new VisualElement();content.Add(column);HeightWorkshopUI.Label(column,ClubLocale.Raw(d.name),"modal-subheading");var image=new Image{image=UI.Thumbnails.Get(d),scaleMode=ScaleMode.ScaleToFit};image.style.height=UI.Touch?80:140;column.Add(image);HeightWorkshopUI.Label(column,Library.Metrics(d),"modal-copy");}}
            first.RegisterValueChangedCallback(_=>Draw());second.RegisterValueChangedCallback(_=>Draw());Draw();HeightWorkshopUI.Label(body,"历史高度受水量、压力与仿真版本影响，不等于某个零件一定更强。","modal-copy");UI.ModalAction("返回",UI.CloseModal,"modal-close");
        }
        void Report(FlightReport r)
        {
            var body=UI.OpenModal(r.peak.ToString("F1")+" m · "+(r.design!=null?ClubLocale.Raw(r.design.name):"试验记录"));HeightWorkshopUI.Label(body,r.ObservationText,"modal-copy");HeightWorkshopUI.Label(body,r.Advice(owner.session.Mission),"modal-copy");
            var plot=new FlightComparisonPlot{PaperTheme=true};plot.style.height=UI.Touch?95:170;plot.Set(null,r);body.Add(plot);
            HeightWorkshopUI.Label(body,"模型 v"+r.physicsVersion+" · "+r.earnedCoins+" 金币 · "+(r.landed?"已落地":"提前结束"),"modal-copy");UI.ModalAction("返回",UI.CloseModal,"modal-close");
            UI.ModalAction("用这次造法改装",()=>{if(Library.RestoreReport(r.flightId)){UI.CloseModal();Close();UI.Toast("已恢复记录中的造法，不重新发放奖励");}},"report-restore",true).SetEnabled(owner.CanAssemble||owner.CanAddPower||owner.session.phase==SessionPhase.Result&&owner.PrimaryAvailable);
        }
        void Update(){if(opened&&!owner.CanAssemble&&!owner.CanAddPower&&owner.session.phase!=SessionPhase.Result)Close();}
    }
}
