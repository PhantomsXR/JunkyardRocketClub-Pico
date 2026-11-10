using System;
using System.Linq;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        Slider MakeSlider(Transform parent,string id,Vector2 at,float width,float initial,Action<float> changed,Action commit=null)
        {
            var r=Rect(parent,id,at,new Vector2(width,62));var slider=r.gameObject.AddComponent<Slider>();
            var track=Box(r,"Track",Vector2.zero,new Vector2(width,12),ColorFor(XRUIColorRole.Track),false);
            var progress=Box(track,"Progress",Vector2.zero,Vector2.zero,ColorFor(XRUIColorRole.Progress),false);progress.GetComponent<XRSpatialUISurface>().Radius=6;
            progress.anchorMin=Vector2.zero;progress.anchorMax=Vector2.one;
            var area=Rect(r,"Handle area",Vector2.zero,new Vector2(width-50,62));
            var handle=Box(area,"Handle",Vector2.zero,new Vector2(50,50),ColorFor(XRUIColorRole.Thumb),true);handle.anchorMin=handle.anchorMax=new Vector2(initial,.5f);
            slider.handleRect=handle;slider.fillRect=progress;slider.targetGraphic=handle.GetComponent<Image>();slider.direction=Slider.Direction.LeftToRight;slider.minValue=0;slider.maxValue=1;slider.SetValueWithoutNotify(initial);slider.navigation=new Navigation{mode=Navigation.Mode.None};
            // Slider stretches the handle's cross-axis anchors from 0 to 1.
            // Subtract the container height so its rendered diameter stays 50.
            handle.sizeDelta=new Vector2(50,50-area.rect.height);
            slider.onValueChanged.AddListener(value=>changed(value));var gesture=r.gameObject.AddComponent<XRUGUISliderGesture>();gesture.Commit=commit;sliders[id]=slider;
            slider.transition=Selectable.Transition.None;var feedback=handle.gameObject.AddComponent<XRUGUIButtonFeedback>();feedback.Setup(handle.GetComponent<XRSpatialUISurface>(),slider);feedback.Appearance(ColorFor(XRUIColorRole.Thumb),Ink,false,Opaque,S.progress.data.uiReduceMotion,ActivePalette.disabledAlpha);
            // A transparent graphic confined to the actual slider provides a
            // native uGUI drag target; there is no document-wide collider/mask.
            var hit=r.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);hit.raycastTarget=true;return slider;
        }
        TMP_InputField MakeInput(Transform parent,string id,string value,Vector2 at,Vector2 size)
        {
            var r=Box(parent,id,at,size,ColorFor(XRUIColorRole.Input));r.GetComponent<XRSpatialUISurface>().ColorRole=XRUIColorRole.WindowInput;r.GetComponent<XRSpatialUISurface>().color=ColorFor(XRUIColorRole.WindowInput);r.GetComponent<XRSpatialUISurface>().WhiteOutline=false;var field=r.gameObject.AddComponent<TMP_InputField>();
            var text=(TextMeshProUGUI)MakeText(r,id+"-text",value,Vector2.zero,size-new Vector2(14,4),19,XRUIColorRole.Text);
            field.textViewport=(RectTransform)text.transform;field.textComponent=text;field.text=value??"";field.characterLimit=id=="import-code"?200000:id=="friend-invite"?512:id=="friend-password"?64:24;field.shouldHideSoftKeyboard=true;field.shouldHideMobileInput=true;field.navigation=new Navigation{mode=Navigation.Mode.None};
            var hint=MakeText(r,id+"-placeholder",id=="import-code"?"粘贴分享码":id=="friend-invite"?"邀请地址":id=="friend-password"?"房间密码（可选）":"蓝图或玩家名称",Vector2.zero,size-new Vector2(14,4),18,XRUIColorRole.SecondaryText);field.placeholder=(UnityEngine.UI.Graphic)hint;field.caretColor=ColorFor(XRUIColorRole.Caret);field.selectionColor=ColorFor(XRUIColorRole.TextSelection);if(id=="friend-password")field.contentType=TMP_InputField.ContentType.Password;
            field.ForceLabelUpdate();var click=r.gameObject.AddComponent<XRUGUIInputRequest>();click.Request=()=>{ActiveInput=field;Table.Workspace.OpenKeyboard(field);};return field;
        }
        RectTransform ScrollBody(float height=220)
        {
            var host=Rect(popup,"Popover scrolling body",new Vector2(0,-10),new Vector2(440,height));
            var viewport=Rect(host,"Viewport",Vector2.zero,new Vector2(440,height));viewport.gameObject.AddComponent<RectMask2D>();
            var content=Rect(viewport,"Content",Vector2.zero,new Vector2(440,height));content.anchorMin=content.anchorMax=new Vector2(.5f,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;
            var scroll=host.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.decelerationRate=.12f;
            var hit=host.gameObject.AddComponent<Image>();hit.color=Color.clear;return content;
        }
        void RebuildPhase()
        {
            ResetDockExpansion();if(S.phase!=SessionPhase.Result)ResetResultSnapshot();Clear(phasePanel);resultFollow.enabled=false;bool assemble=Club.CanAssemble;materials.gameObject.SetActive(false);phasePanel.gameObject.SetActive(!assemble);
            if(assemble){ShowMaterials();return;}
            if(Club.CanAddPower){preparationRow=PreparationRow.Overview;SwitchPreparationRow(preparationRow);}
            if(Club.CanAddPower||S.phase==SessionPhase.Countdown||S.phase==SessionPhase.Flying||S.phase==SessionPhase.Result&&!ResultPresentationReady)
            {phasePanel.gameObject.SetActive(false);return;}
            if(S.phase==SessionPhase.Result)
            {
                BuildFlightResult();return;
            }
            phasePanel.gameObject.SetActive(false);
        }
        public void ShowInstalled(WorkshopPart part)
        {if(Toolkit){Toolkit.Installed(part);return;}
            BeginPopover("已装 · "+part.definition.title,null,440);
            MakeText(popup,"installed-description",part.definition.description,new Vector2(0,125),new Vector2(430,85),18,XRUIColorRole.Text);
            var node=Club.Build.Nodes.FirstOrDefault(n=>n.instanceId==Club.Build.PartId(part));
            if(node!=null||part.definition.kind==PartKind.Fin||part.definition.kind==PartKind.Weight)
            {
                MakeButton(popup,"part-up","上移",()=>Controller.MoveSelected(Vector3.up*.02f),new Vector2(-110,40),new Vector2(180,58));
                MakeButton(popup,"part-down","下移",()=>Controller.MoveSelected(Vector3.down*.02f),new Vector2(110,40),new Vector2(180,58));
                MakeButton(popup,"part-left",node!=null?"左移":"旋转 −",()=>{if(node!=null)Controller.MoveSelected(Vector3.left*.01f);else Controller.RotateSelected(-5);},new Vector2(-110,-35),new Vector2(180,58));
                MakeButton(popup,"part-right",node!=null?"右移":"旋转 +",()=>{if(node!=null)Controller.MoveSelected(Vector3.right*.01f);else Controller.RotateSelected(5);},new Vector2(110,-35),new Vector2(180,58));
            }
            else if(part==S.bottle)MakeButton(popup,"installed-parts","已装部件",ShowInstalledParts,new Vector2(0,20),new Vector2(400,62));
            if(node!=null)MakeButton(popup,"part-timing","自动时序",()=>ShowTiming(node),new Vector2(0,-110),new Vector2(400,58));
            else if(part.definition.id=="P04")MakeButton(popup,"nozzle-mode","切换喷嘴工况",()=>Club.CycleNozzle(),new Vector2(0,-110),new Vector2(400,58));
            MakeButton(popup,"quick-detach","快拆",()=>Controller.Detach(),new Vector2(0,-184),new Vector2(400,62));
        }
        void ShowInstalledParts()
        {
            BeginPopover("已装部件",null,430);var list=ScrollBody(290);int i=0;
            foreach(var group in S.parts.Where(p=>p.attached&&p!=S.bottle).GroupBy(p=>p.definition.kind))
            {var part=group.First();MakeButton(list,"installed-"+part.definition.id,part.definition.title+" · "+group.Count()+" 件",()=>Controller.SelectInstance(part),new Vector2(0,-36-i++*80),new Vector2(420,62));}
            if(S.reinforced)MakeButton(list,"detach-tape","加固带 · 快拆",()=>Controller.TryDetachReinforcement(),new Vector2(0,-36-i++*80),new Vector2(420,62));list.sizeDelta=new Vector2(440,Mathf.Max(290,i*80));
        }
        void ShowTiming(BuildNode node)
        {
            BeginPopover("自动时序",null,360);float delay=node.delay,separation=node.separation;bool split=node.autoSeparate;
            MakeText(popup,"delay-label","启动延时 / s",new Vector2(0,80),new Vector2(420,38),20,XRUIColorRole.Text);
            MakeSlider(popup,"stage-delay",new Vector2(0,30),390,delay/3,value=>delay=value*3);
            MakeSlider(popup,"stage-separation",new Vector2(0,-50),390,separation/8,value=>separation=value*8);
            MakeButton(popup,"stage-split",split?"自动分离 · 开":"自动分离 · 关",()=>{split=!split;SetText("stage-split-label",split?"自动分离 · 开":"自动分离 · 关");},new Vector2(-110,-135),new Vector2(200,62));
            MakeButton(popup,"stage-apply","保存时序",()=>{Club.Build.SetTiming(node.instanceId,delay,Mathf.Max(.2f,separation),split);ClosePopover();},new Vector2(110,-135),new Vector2(200,62));
        }
        void ShowGas()
        {
            BeginPopover("推进气体");int i=0;foreach(var gas in RocketGasDefinition.All)
            {var value=gas;MakeButton(popup,"gas-"+value.id,value.title,()=>{if(Club.CanAddPower){S.BeginDesignEdit();S.gasId=value.id;Club.ResetAirCharge();S.SaveBlueprint();ClosePopover();}},new Vector2(-110+(i%2)*220,65-(i/2)*80),new Vector2(200,62));i++;}
        }
        public void OpenUtility(string id)
        {if(Toolkit){Toolkit.OpenUtility(id);return;}
            if(id=="goal-open"){ShowGoals();return;}if(id=="collection-open"){ShowLibrary();return;}if(id=="ranking-open"){ShowClub();return;}if(id=="friends-open"){ShowFriends();return;}if(id=="settings-open"){ShowHelp();return;}
            ShowInformation("金币与成长","金币 "+S.progress.data.coins+"\n个人纪录 "+S.progress.data.best.ToString("F1")+" m\n"+S.progress.ClubTitle+"\n"+S.progress.NextClubReward(S.shop.catalog)+"\n\n材料按件购买，完整回收后继续使用，损坏与丢失需要补购。");
        }
        public void ShowSaveDesign()
        {if(Toolkit){Toolkit.SaveDesign();return;}
            if(!Club.Library.CanCapture){ShowInformation("先装好一个瓶体。","有作品后才能另存蓝图。当前材料和金币都保持不变。");return;}
            if(Club.Library.Designs.Count>=HeightBlueprintLibrary.MaxDesigns){Confirm("蓝图库已满。","当前作品仍在自动保存。可以先整理旧蓝图，空出一个位置；删除可以恢复。",ShowLibrary,"整理蓝图");return;}
            BeginPopover("保存蓝图",null,310);var input=MakeInput(popup,"blueprint-name",S.ActiveDesignName,new Vector2(0,25),new Vector2(420,64));
            MakeButton(popup,"save-blueprint","另存为新蓝图",()=>{if(Club.Library.SaveAs(input.text)==null)return;if(S.phase==SessionPhase.Result)ClosePopover();else ShowLibrary();},new Vector2(0,-95),new Vector2(420,62));
        }
        void ShowLibrary()
        {
            BeginPopover("蓝图库",null,430);ArchiveOpen=true;var list=ScrollBody(200);((RectTransform)list.parent.parent).anchoredPosition=new Vector2(0,12);int i=0;MakeButton(list,"library-compare","对比两个造法",()=>ShowBlueprintCompare(),new Vector2(0,-36-i++*80),new Vector2(420,48));
            foreach(var design in Club.Library.Designs.OrderByDescending(d=>d.favorite).ThenBy(d=>d.name))
            {var d=design;MakeButton(list,"blueprint-"+d.libraryId,d.name+" · "+d.bestHeight.ToString("F1")+" m",()=>ShowDesign(d),new Vector2(0,-36-i++*80),new Vector2(420,62));}
            if(Club.Library.Designs.Count==0)MakeText(list,"library-empty","保存自己的造法，再与不同试飞做对比。",new Vector2(0,-60),new Vector2(420,110),20,XRUIColorRole.Text);
            list.sizeDelta=new Vector2(440,Mathf.Max(240,i*80));MakeButton(popup,"library-save","保存当前造法",ShowSaveDesign,new Vector2(-110,-175),new Vector2(200,48));MakeButton(popup,"flight-history","试验记录",ShowHistory,new Vector2(110,-175),new Vector2(200,48));MakeButton(popup,"library-share","导入 / 分享",()=>ShowBlueprintShare(Club.Library.Designs.FirstOrDefault()),new Vector2(-110,-120),new Vector2(200,42));var undo=MakeButton(popup,"library-undo-delete","恢复上次删除",()=>{Club.Library.UndoDelete();ShowLibrary();},new Vector2(110,-120),new Vector2(200,42));undo.interactable=Club.Library.CanUndoDelete;
        }
        void ShowDesign(SavedDesign d)
        {
            BeginPopover(d.name,null,440);ArchiveOpen=true;MakeText(popup,"blueprint-metrics",Club.Library.Metrics(d),new Vector2(0,120),new Vector2(430,110),18,XRUIColorRole.Text);
            MakeButton(popup,"blueprint-load","载入",()=>{ClosePopover();Club.Library.Load(d.libraryId);},new Vector2(-110,25),new Vector2(200,62));
            MakeButton(popup,"blueprint-favorite",d.favorite?"取消收藏":"收藏",()=>{Club.Library.Favorite(d.libraryId);ShowDesign(d);},new Vector2(110,25),new Vector2(200,62));
            MakeButton(popup,"blueprint-copy","复制",()=>{Club.Library.Duplicate(d.libraryId);ShowLibrary();},new Vector2(-110,-55),new Vector2(200,62));
            MakeButton(popup,"blueprint-rename","重命名",()=>{BeginPopover("重命名",null,310);var field=MakeInput(popup,"rename-design",d.name,new Vector2(0,25),new Vector2(420,62));MakeButton(popup,"rename-save","保存",()=>{Club.Library.Rename(d.libraryId,field.text);ShowLibrary();},new Vector2(0,-90),new Vector2(420,62));},new Vector2(110,-55),new Vector2(200,62));
            MakeButton(popup,"blueprint-export","复制分享码",()=>{GUIUtility.systemCopyBuffer=Club.Library.Export(d);S.Notify("分享码已复制");},new Vector2(-110,-135),new Vector2(200,62));
            MakeButton(popup,"blueprint-delete","删除",()=>Confirm("删除蓝图",d.name,()=>{Club.Library.Delete(d.libraryId);ShowLibrary();}),new Vector2(110,-135),new Vector2(200,62));
        }
        void ShowHistory()
        {
            BeginPopover("试飞档案",null,430);ArchiveOpen=true;var list=ScrollBody(290);int i=0;
            foreach(var report in Club.Library.Reports.Reverse().Take(20)){var r=report;MakeButton(list,"report-"+r.flightId,(r.design?.name??"试飞")+" · "+r.peak.ToString("F1")+" m",()=>{ShowReport(r);},new Vector2(0,-36-i++*80),new Vector2(420,62));}list.sizeDelta=new Vector2(440,Mathf.Max(290,i*80));
        }
        void ShowReport()=>ShowReport(S.LastReport);
        void ShowReport(FlightReport report)
        {
            if(report==null)return;BeginPopover(report.peak.ToString("F1")+" m · "+(report.design!=null?ClubLocale.Raw(report.design.name):"试验记录"),null,540);
            var flow=new WindowFlow(this,300);flow.Text("archive-observation",report.ObservationText);flow.Text("archive-advice",report.Advice(S.Mission));
            var chart=Rect(flow.body,"Flight comparison plot",Vector2.zero,new Vector2(420,150)).gameObject.AddComponent<XRFlightPlotGraphic>();chart.Setup(report,null);chart.ApplyPalette(ActivePalette,HighContrast);chart.raycastTarget=false;flow.Add(chart.rectTransform,150);
            flow.Text("archive-model","模型 v"+report.physicsVersion+" · "+report.earnedCoins+" 金币 · "+(report.landed?"已落地":"提前结束"));
            var restore=MakeButton(popup,"report-restore","用这次造法改装",()=>{if(Club.Library.RestoreReport(report.flightId)){ClosePopover();S.Notify("已恢复记录中的造法，不重新发放奖励");}},new Vector2(0,-225),new Vector2(420,48));restore.interactable=Club.CanAssemble||Club.CanAddPower||S.phase==SessionPhase.Result&&Club.PrimaryAvailable;
        }

        async void ShowRanking()
        {
            BeginPopover("俱乐部排行榜",null,430);MakeText(popup,"ranking-status","正在读取排行榜…",new Vector2(0,120),new Vector2(430,65),18,XRUIColorRole.Text);var expected=Popover;
            try
            {
                var page=await Club.Rankings.Source.ReadAsync(HeightRankingPeriod.Weekly,HeightRankingRange.Top,CancellationToken.None);if(!this||Popover!=expected)return;
                SetText("ranking-status",page.state==HeightRankingState.Ready?page.challenge?.title??"本周排行":"当前排行榜不可用，可继续自由试飞");var list=ScrollBody(200);int i=0;
                foreach(var entry in page.entries??Array.Empty<HeightRankingEntry>()){var e=entry;MakeButton(list,"rank-"+e.playerId,e.rank+" · "+e.playerName+" · "+e.height.ToString("F1")+" m",()=>ShowInformation(e.workName,e.structure+"\n"+e.gas+" · "+Mathf.RoundToInt(e.fill*100)+"% 液量"),new Vector2(0,-36-i++*80),new Vector2(420,62));}list.sizeDelta=new Vector2(440,Mathf.Max(200,i*80));
                if(page.challenge?.referenceDesign!=null)MakeButton(popup,"ranking-enter",Club.Rankings.Participating?"退出挑战":"参加标准挑战",()=>{ClosePopover();if(Club.Rankings.Participating)Club.Rankings.Leave();else Club.Rankings.Enter(page.challenge);},new Vector2(0,-175),new Vector2(420,62));
            }
            catch(Exception e){if(this&&Popover==expected)SetText("ranking-status",e.Message);}
        }
        void ShowSoundSettings()
        {
            BeginPopover("声音",null,360,400);
            MakeButton(popup,"sound-master-toggle",S.progress.data.muted?"总声音 · 关":"总声音 · 开",()=>{S.ToggleSound();ShowSoundSettings();},new Vector2(0,70),new Vector2(320,62));
            MakeButton(popup,"xr-music-toggle",S.progress.data.xrMusicMuted?"音乐 · 关":"音乐 · 开",()=>{S.progress.data.xrMusicMuted=!S.progress.data.xrMusicMuted;S.progress.Save();ShowSoundSettings();},new Vector2(0,-10),new Vector2(320,62));
            MakeButton(popup,"xr-ambience-toggle",S.progress.data.xrAmbienceMuted?"环境音 · 关":"环境音 · 开",()=>{S.progress.data.xrAmbienceMuted=!S.progress.data.xrAmbienceMuted;S.progress.Save();ShowSoundSettings();},new Vector2(0,-90),new Vector2(320,62));
        }
        void ShowLanguages()
        {
            BeginPopover("语言 / Language",null,430);var list=ScrollBody(290);
            for(int i=0;i<ClubLocale.Codes.Length;i++)
            {string code=ClubLocale.Codes[i];MakeButton(list,"locale-"+code,ClubLocale.NativeNames[i],()=>{ClubLocale.Select(code);ClosePopover();},new Vector2(-110+(i%2)*220,-36-(i/2)*80),new Vector2(200,62));}list.sizeDelta=new Vector2(440,Mathf.Ceil(ClubLocale.Codes.Length/2f)*80);
        }
        void ApplyContrast()
        {
            ApplySpatialTheme();
        }
    }
    public sealed class XRUGUIInputRequest:MonoBehaviour,IPointerClickHandler
    {public Action Request;public void OnPointerClick(PointerEventData e)=>Request?.Invoke();}
}
