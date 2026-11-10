using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    // Compact world-space controls adapt existing commands. Full assembly and room tools remain available.
    public sealed class XRTabletopConsole:MonoBehaviour
    {
        XRTabletopWorkshop table;UIDocument document;PanelSettings settings;GameObject surface;
        VisualElement root,assembly,preparation,replay,peers;Label title,caption,notice;Button primary,power;
        Slider timeline;readonly Dictionary<Button,Action> commands=new Dictionary<Button,Action>();
        WorkshopSession S=>table.Session;HeightWorkshop Club=>S.heightWorkshop;
        public UIDocument Document=>document;
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;surface=new GameObject("Tabletop console · fixed in space");surface.transform.SetParent(transform,false);surface.SetActive(false);
            document=surface.AddComponent<UIDocument>();settings=Instantiate(Club.UI.Document.panelSettings);settings.name="Tabletop console settings";
            settings.renderMode=PanelRenderMode.WorldSpace;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;document.panelSettings=settings;
            document.worldSpaceSize=new Vector2(900,1100);surface.transform.SetPositionAndRotation(new Vector3(.80f,1.40f,.25f),Quaternion.Euler(0,-30,0));surface.transform.localScale=Vector3.one*.31f;surface.SetActive(true);
            root=document.rootVisualElement;root.style.width=900;root.style.height=1100;root.style.paddingLeft=root.style.paddingRight=22;root.style.paddingTop=root.style.paddingBottom=16;
            root.style.backgroundColor=new Color(.09f,.14f,.20f);root.style.color=new Color(.94f,.97f,1);root.style.fontSize=25;root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
            title=Label(root,"围桌立体赛场",34);caption=Label(root,"装配 → 发射 → 高度观赛 → 复盘",24);
            var nav=Row(root);Add(nav,"详细工具",()=>table.ToggleTools(),"tools");Add(nav,"附近房间",()=>table.ShowRoomBrowser(),"rooms");Add(nav,"创建高度赛",()=>table.HostRoom(),"host");
            var solo=Row(root);Add(solo,"完整工坊",()=>table.OpenWorkspace(),"solo-workshop");Add(solo,"蓝图库",()=>table.OpenWorkspace("collection-open"),"solo-library");Add(solo,"目标",()=>table.OpenWorkspace("goal-note"),"solo-goals");Add(solo,"俱乐部",()=>table.OpenWorkspace("ranking-open"),"solo-ranking");Add(solo,"设置 / 帮助",()=>table.OpenWorkspace("settings-open"),"solo-settings");Add(solo,"找回工作面板",()=>{table.OpenWorkspace();table.Workspace.Recenter();},"solo-recenter");
            assembly=Row(root);Add(assembly,"瓶体",()=>table.Install("B02"),"bottle");Add(assembly,"喷嘴",()=>table.Install("P02"),"nozzle");Add(assembly,"三片尾翼",()=>table.Install("F01"),"fins");Add(assembly,"撤销",()=>S.UndoDesign(),"undo");
            var extra=Row(assembly);extra.style.width=Length.Percent(100);Add(extra,"尾翼上移",()=>Club.MoveCore(PartKind.Fin,.02f),"fin-up");Add(extra,"尾翼下移",()=>Club.MoveCore(PartKind.Fin,-.02f),"fin-down");Add(extra,"拆下尾翼",()=>Club.RemoveCore(PartKind.Fin),"fin-remove");
            preparation=Row(root);Add(preparation,"水量 −10%",()=>table.SetFill(S.fill-.1f),"water-less");Add(preparation,"水量 +10%",()=>table.SetFill(S.fill+.1f),"water-more");power=Add(preparation,"自动充气",()=>{Club.SetPressure(Mathf.Min(48,Club.PressureLimit));Refresh();},"air");
            peers=Row(root);
            replay=new VisualElement();replay.style.flexShrink=0;root.Add(replay);var tools=Row(replay);Add(tools,"播放 / 暂停",()=>table.TogglePlayback(),"play");Add(tools,"−1 秒",()=>table.Seek(table.ReviewTime-1),"back");Add(tools,"+1 秒",()=>table.Seek(table.ReviewTime+1),"forward");Add(tools,"完整轨迹",()=>table.FitReplay(),"fit");
            timeline=new Slider(0,1){name="replay-time"};timeline.style.height=48;timeline.RegisterValueChangedCallback(e=>table.Seek(e.newValue));replay.Add(timeline);
            var inspect=Row(replay);Add(inspect,"放大观察",()=>table.ToggleDetail(),"inspect");Add(inspect,"旋转观察",()=>table.RotateDetail(),"rotate");
            primary=Add(root,"试飞准备",()=>table.Primary(),"primary");primary.style.backgroundColor=new Color(.22f,.44f,.84f);primary.style.height=62;primary.style.flexShrink=0;primary.style.flexGrow=0;
            notice=Label(root,"",22);notice.style.whiteSpace=WhiteSpace.Normal;notice.style.flexGrow=1;
            Refresh();
        }
        Label Label(VisualElement parent,string text,int size){var l=new Label(text);l.style.fontSize=size;l.style.marginBottom=6;parent.Add(l);return l;}
        static VisualElement Row(VisualElement parent){var r=new VisualElement();r.style.flexDirection=FlexDirection.Row;r.style.flexWrap=Wrap.Wrap;r.style.flexShrink=0;parent.Add(r);return r;}
        Button Add(VisualElement parent,string text,Action action,string name)
        {
            var b=new Button(action){text=text,name=name};b.style.fontSize=24;b.style.height=54;b.style.minWidth=140;b.style.flexGrow=1;b.style.marginRight=12;b.style.marginBottom=12;
            b.style.backgroundColor=new Color(.17f,.24f,.33f);b.style.color=Color.white;parent.Add(b);commands[b]=action;return b;
        }
        public bool Activate(string name)
        {var b=root?.Q<Button>(name);if(b==null||!b.enabledInHierarchy||!HeightWorkshopUI.Visible(b)||!commands.TryGetValue(b,out var a))return false;a();return true;}
        public bool RayInput(Ray ray,bool pressed,out float distance)
        {
            distance=0;if(root?.panel==null||!surface.activeInHierarchy)return false;
            var plane=new Plane(surface.transform.forward,surface.transform.position);if(!plane.Raycast(ray,out distance)||distance<0)return false;
            var p=surface.transform.InverseTransformPoint(ray.GetPoint(distance));var size=document.worldSpaceSize;var point=new Vector2(p.x*500+size.x*.5f,size.y*.5f-p.y*500);
            if(point.x<0||point.y<0||point.x>size.x||point.y>size.y)return false;
            if(pressed)
            {
                var b=commands.Keys.FirstOrDefault(x=>x.enabledInHierarchy&&HeightWorkshopUI.Visible(x)&&WorkshopSpatialUI.ElementBounds(root,x).Contains(point));
                if(b!=null){S.feedback.Play("tap",surface.transform.position);commands[b]();}
                else if(table.Reviewing){var bounds=WorkshopSpatialUI.ElementBounds(root,timeline);if(bounds.Contains(point))table.Seek(Mathf.InverseLerp(bounds.xMin,bounds.xMax,point.x)*table.Duration);}
            }
            return true;
        }
        string identity="";
        public void Refresh()
        {
            if(document&&!document.gameObject.activeInHierarchy)return;
            if(root==null||S.progress==null)return;var f=Club.Friends;var net=f.Network;var state=net?.State;
            bool editable=Club.CanAssemble,powerPhase=Club.CanAddPower,friendBuild=f.Active&&f.AssemblySurface;
            assembly.style.display=editable?DisplayStyle.Flex:DisplayStyle.None;
            preparation.style.display=powerPhase||friendBuild?DisplayStyle.Flex:DisplayStyle.None;power.style.display=!f.Active?DisplayStyle.Flex:DisplayStyle.None;
            replay.style.display=table.Reviewing?DisplayStyle.Flex:DisplayStyle.None;
            root.Q<Button>("host").SetEnabled(!f.Active&&editable);root.Q<Button>("undo").SetEnabled(S.CanUndo);
            timeline.highValue=Mathf.Max(.01f,table.Duration);timeline.SetValueWithoutNotify(table.ReviewTime);
            title.text=table.Reviewing?"轨迹复盘 · "+table.ReviewTime.ToString("F1")+" s":f.Active?"多人高度赛 · "+(state==null?"连接中":state.phase.ToString()):S.phase==SessionPhase.Flying?"高度观赛 · "+S.LiveHeight.ToString("F1")+" m":"围桌立体赛场";
            caption.text="水量 "+(S.fill*100).ToString("F0")+"% · "+(f.Active?"预算 "+f.Budget:"压力 "+Club.PreparedPressure.ToString("F0"))+" · "+table.Range.ToString("F0")+" m / 60 cm";
            if(f.Active)
            {
                bool lobby=state?.phase==HeightMatchPhase.Lobby,results=state?.phase==HeightMatchPhase.Results,complete=state?.phase==HeightMatchPhase.Complete;
                primary.text=lobby?(net.IsHost?"开始共同搭建":"准备") : results?"准备下一轮":complete?"返回房间":state?.phase==HeightMatchPhase.Closed?"房间关闭 · 返回单人":f.Member?.submitted==true?"已提交 · 等待朋友":"提交设计";
                primary.SetEnabled(net.Connected&&!net.CommandPending&&(lobby||results||complete||f.Editing||state?.phase==HeightMatchPhase.Closed));
                notice.text=table.LastError??f.BusyError??net.Failure??(lobby?"所有人准备后，由房主开始。":table.Reviewing?string.Join(" · ",table.Flights.OrderByDescending(a=>a.Clip.peak).Select(a=>a.Name+" "+a.Clip.peak.ToString("F1")+" m")):"统一时钟观赛 · 本机复盘不改变其他人的播放。");
            }
            else
            {
                primary.text=Club.PrimaryText;primary.SetEnabled(Club.PrimaryAvailable);
                notice.text=table.LastError??(table.Reviewing?(S.LastReport?.Advice(S.Mission)??"继续改装，比较下一次结果。"):S.Notice??Club.Hint);
                if(S.phase==SessionPhase.Countdown){primary.text="取消倒计时 · "+S.CountdownRemaining.ToString("F0");primary.SetEnabled(true);}
            }
            string key=string.Join("|",table.Flights.Select(a=>a.Id));
            if(identity!=key)
            {
                foreach(var b in peers.Query<Button>().ToList())commands.Remove(b);peers.Clear();identity=key;
                foreach(var a in table.Flights){string id=a.Id;Add(peers,a.Name,()=>table.SelectFlight(id),"player-"+id);}
            }
            peers.style.display=table.Flights.Count>0?DisplayStyle.Flex:DisplayStyle.None;
        }
        void OnDestroy(){if(surface)Destroy(surface);if(settings)Destroy(settings);}
    }
}
