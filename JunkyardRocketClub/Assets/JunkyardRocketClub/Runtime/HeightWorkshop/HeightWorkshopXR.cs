using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    // A presentation adapter over the production UI: all transactions, validation,
    // blueprints, achievements, reports and network requests retain their original callbacks.
    public sealed partial class HeightWorkshopUI
    {
        bool xrWorkspace;
        readonly HashSet<TextField> xrFields=new HashSet<TextField>();
        ScrollView xrReading;string xrSection="";
        public Action<TextField> XRTextRequested;
        public bool XRWorkspaceEnabled=>xrWorkspace;
        public struct XRSocket {public string key,label;public Vector3 position;}
        public IEnumerable<XRSocket> XRTargets()
        {
            if(!xrWorkspace||mode!=SelectionMode.Place||!selected||!owner.CanAssemble||modalOpen||CollectionOpen||!S.progress.Owns(selected))yield break;
            foreach(var c in sockets)yield return new XRSocket{key=c.key,label=c.label,position=S.bottle?S.bottle.transform.TransformPoint(LocalPosition(c.key)):S.buildPosition};
        }
        public bool XRDialogOpen=>modalOpen;
        public bool XRHasConfirmation=>modalOpen&&root.Q<Button>("modal-confirm")!=null;
        public string XRConfirmationText=>root.Q<Label>("modal-title")?.text+"\n"+string.Join("\n",root.Q("modal-body").Query<Label>().ToList().Take(2).Select(l=>l.text));
        public bool XRSelectedWorld(out Vector3 point)
        {
            point=default;if(mode!=SelectionMode.Edit||!selected)return false;
            var part=nodeKey!=null?owner.Build.PartFor(nodeKey):S.parts.FirstOrDefault(p=>p.attached&&p.definition==selected);
            if(!part)return false;point=part.transform.position;return true;
        }
        public BuildNode XRSelectedTimingNode=>mode==SelectionMode.Edit&&selected&&(selected.ability==ModuleAbility.Separation||selected.ability==ModuleAbility.DelayValve)?owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey):null;
        public void XRSetQuantity(int value){count=Mathf.Clamp(value,1,4);if(mode==SelectionMode.Place&&selected)BuildSockets();UpdateGhost();Refresh();}
        public void XRSetTiming(float? delay=null,float? separation=null,bool? separate=null)
        {
            var n=XRSelectedTimingNode;if(n==null||!owner.CanAssemble)return;
            bool valve=owner.Build.Definition(n).ability==ModuleAbility.DelayValve;
            float d=delay??n.delay,at=separation??n.separation;
            if(!valve&&at<d+.2f){S.Notify("分离至少晚于启动 0.2 秒；设定未应用");return;}
            if(owner.Build.SetTiming(n.instanceId,d,at,!valve&&(separate??n.autoSeparate)))RefreshTiming();
        }
        public bool XRCanRotateSelected=>mode==SelectionMode.Edit&&nodeKey==null;
        public bool XRGraphSelected=>mode==SelectionMode.Edit&&nodeKey!=null;
        public void XRMovePartLateral(float amount){if(owner.CanAssemble&&XRGraphSelected)owner.Build.MoveNode(nodeKey,Vector3.right*amount);}
        public void XRMovePart(float amount){if(owner.CanAssemble&&mode==SelectionMode.Edit&&(category==PartKind.Fin||category==PartKind.Weight))MoveSelected(amount);}
        public void XRRotatePart(float amount){if(owner.CanAssemble&&mode==SelectionMode.Edit&&nodeKey==null&&(category==PartKind.Fin||category==PartKind.Weight))owner.RotateCore(category,amount);}
        public bool ActivateXRTarget(string key)
        {if(!XRTargets().Any(s=>s.key==key))return false;ChooseSocket(key);return mode==SelectionMode.None;}
        public void ConfigureXRWorkspace()
        {
            if(xrWorkspace)return;xrWorkspace=true;SetSpatialConsole(true);
            document.worldSpaceSize=new Vector2(1100,1000);settings.scale=1;
            root.AddToClassList("xr-workspace");root.styleSheets.Add(Resources.Load<StyleSheet>("HeightWorkshopXR"));
            xrReading=new ScrollView(ScrollViewMode.Vertical){name="xr-reading",horizontalScrollerVisibility=ScrollerVisibility.Hidden};hud.Insert(0,xrReading);
            foreach(var name in new[]{"top-bar","selection-panel","part-context","power-panel","workshop-tools","assembly-summary","preflight-checks","bottom","countdown-panel","flight-panel","result-panel"})
            {var e=root.Q(name);e.RemoveFromHierarchy();xrReading.Add(e);}
            var primaryShelf=root.Q("bottom");primaryShelf.RemoveFromHierarchy();hud.Insert(hud.IndexOf(root.Q("modal-layer")),primaryShelf);
            foreach(var name in new[]{"scene-shade","camera-fade","socket-layer","height-ruler","empty-bench","placement-prompt","object-name","spectator-controls","flight-lock","record-beat","help-nudge","tutorial-panel"})
            {var e=root.Q(name);if(e!=null)e.style.visibility=Visibility.Hidden;}
            RefreshXRWorkspace();
        }
        void RefreshXRWorkspace()
        {
            if(!xrWorkspace)return;
            hud.RemoveFromClassList("compact");hud.RemoveFromClassList("short");
            foreach(var name in new[]{"brand","tutorial-panel","placement-bar","scene-shade","camera-fade","socket-layer","empty-bench","placement-prompt","height-ruler","spectator-controls","flight-lock","record-beat","help-nudge"})
            {var e=root.Q(name);if(e!=null)e.style.display=DisplayStyle.None;}
            foreach(var icon in root.Query<HeightIcon>().ToList())icon.style.display=DisplayStyle.None;
            foreach(var button in root.Query<Button>().ToList()){button.style.fontSize=26;button.style.minHeight=64;}
            foreach(var name in new[]{"settings-open","friends-open"}){var b=root.Q<Button>(name);if(b!=null){b.style.width=130;b.style.minWidth=130;}}
            root.Q("bottom").style.display=modalOpen||CollectionOpen||S.phase==SessionPhase.Result?DisplayStyle.None:DisplayStyle.Flex;
            var goal=root.Q("goal-note");goal.style.position=Position.Relative;goal.style.left=StyleKeyword.Auto;goal.style.top=StyleKeyword.Auto;goal.style.width=Length.Percent(100);goal.style.height=StyleKeyword.Auto;
            ClubLocaleView.Set(root.Q<Button>("settings-open"),"设置");
            var friendsButton=root.Q<Button>("friends-open");if(friendsButton!=null)ClubLocaleView.Set(friendsButton,"朋友");

            foreach(var field in root.Query<TextField>().ToList())if(xrFields.Add(field))
            {
                field.RegisterCallback<FocusInEvent>(_=>{if(field.enabledInHierarchy&&Visible(field))XRTextRequested?.Invoke(field);});
                if(field.parent!=null)
                {
                    var tools=new VisualElement();tools.AddToClassList("row");field.parent.Insert(field.parent.IndexOf(field)+1,tools);
                    ActionButton(tools,"粘贴替换",()=>{var text=GUIUtility.systemCopyBuffer;if(!string.IsNullOrEmpty(text))field.value=text;S.Tabletop?.Workspace.SyncKeyboard(field);},"xr-paste-"+field.name);
                    ActionButton(tools,"清空输入",()=>{field.value="";S.Tabletop?.Workspace.SyncKeyboard(field);},"xr-clear-"+field.name);
                    ActionButton(tools,"完成输入",()=>{S.Tabletop?.Workspace.CloseKeyboard();field.Blur();},"xr-done-"+field.name);
                }
            }
            xrFields.RemoveWhere(f=>f.panel==null);
            string section=owner.Step+"|"+S.phase+"|"+mode+"|"+selected?.id+"|"+nodeKey;
            if(section!=xrSection)
            {
                xrSection=section;
                string focus=S.phase==SessionPhase.Result?"result-panel":owner.Step==HeightStep.Power?"power-panel":mode!=SelectionMode.None?"part-context":"selection-panel";
                root.schedule.Execute(()=>{var e=root.Q(focus);if(e!=null&&Visible(e)&&xrReading!=null)xrReading.ScrollTo(e);});
            }

            if(xrReading!=null)xrReading.style.display=CollectionOpen?DisplayStyle.None:DisplayStyle.Flex;
            // Large targets retain a stable physical size; preference enlarges the whole tablet.
            document.transform.localScale=Vector3.one*(.40f*Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f));
        }
        public void XRGuide()
        {
            var body=OpenModal("XR 围桌工坊 · 操作指南");
            Label(body,"① 在工作面板选择材料。点亮起的立体接口完成安装；点已装部件可调整、替换或拆下。兼容接口列表可处理密集结构。\n\n② 进入试飞准备，选择推进液、水量和压力。发射检查会说明缺件、质量和时序问题；危险压力仍需再次确认。\n\n③ 发射后留在桌边观察。高度尺和轨迹按固定比例显示，头显视角由你自己控制。倒数期间可以取消。\n\n④ 落地后查看实验结果、时间轴和放大结构，再保存蓝图、对比试飞或制作分享卡。\n\n抓住工作面板顶部的把手可移动它。近处按压，远处用射线选择；面板与键盘放下后固定在空间里。", "modal-copy");
            ModalAction("开始实验",CloseModal,"modal-close",true);
        }
        // Editor-only mouse bridge. Headsets use XRI's native world-space UI routing.
        void XRDesktopPointer(Vector2 point,bool pressed)
        {
            var all=root.Query<VisualElement>().ToList();
            bool Hit(VisualElement e)=>e.enabledInHierarchy&&Visible(e)&&WorkshopSpatialUI.ElementBounds(root,e).Contains(point);
            bool InScope(VisualElement e)=>!modalOpen||root.Q("modal-dialog").Contains(e);
            if(pressed)
            {
                var button=commands.Keys.LastOrDefault(b=>InScope(b)&&Hit(b));
                if(button!=null){commands[button]();Refresh();return;}
                var field=all.OfType<TextField>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(field!=null){field.Focus();XRTextRequested?.Invoke(field);return;}
                var toggle=all.OfType<Toggle>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(toggle!=null){toggle.value=!toggle.value;return;}
                var drop=all.OfType<DropdownField>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(drop!=null&&drop.choices.Count>0){drop.index=(drop.index+1)%drop.choices.Count;return;}
            }
            if(Mouse.current?.leftButton.isPressed==true)
            {
                var slider=all.OfType<Slider>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(slider!=null){var b=WorkshopSpatialUI.ElementBounds(root,slider.Q("unity-tracker")??slider);slider.value=Mathf.Lerp(slider.lowValue,slider.highValue,Mathf.InverseLerp(b.xMin,b.xMax,point.x));}
            }
            float scroll=Mouse.current?.scroll.ReadValue().y??0;
            if(Mathf.Abs(scroll)>.01f)
            {var view=all.OfType<ScrollView>().LastOrDefault(e=>InScope(e)&&Hit(e));if(view!=null)view.scrollOffset+=Vector2.down*(-scroll*.35f);}
        }
    }
}
