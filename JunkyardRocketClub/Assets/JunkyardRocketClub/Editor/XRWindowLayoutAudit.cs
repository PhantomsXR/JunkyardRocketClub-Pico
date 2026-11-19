using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class WindowLayoutAudit
        {public List<WindowLayoutPage> pages=new();public List<string> findings=new();}
        [Serializable]sealed class WindowLayoutPage
        {public string id;public float scale;public int buttons;public List<string> findings=new();}
        static readonly string WindowAuditOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLayoutReview"));
        static Rect AuditRect(VisualElement root,VisualElement e)
        {
            var m=root.worldTransform.inverse*e.worldTransform;var a=m.MultiplyPoint3x4(Vector3.zero);var b=m.MultiplyPoint3x4(new Vector3(e.layout.width,e.layout.height));
            return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
        }
        static Rect Intersection(Rect a,Rect b)=>Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.xMax,b.xMax),Mathf.Min(a.yMax,b.yMax));
        static bool AuditVisible(VisualElement root,VisualElement e,out Rect rect)
        {
            rect=AuditRect(root,e);if(!HeightWorkshopUI.Visible(e)||rect.width<1||rect.height<1)return false;
            for(var at=e.parent;at!=null&&at!=root;at=at.parent)if(at is ScrollView||at.style.overflow.value==Overflow.Hidden||at.ClassListContains("unity-scroll-view__content-viewport"))rect=Intersection(rect,AuditRect(root,at));
            rect=Intersection(rect,new Rect(0,0,root.layout.width,root.layout.height));return rect.width>1&&rect.height>1;
        }
        static async Task AuditToolkitWindows(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            Directory.CreateDirectory(WindowAuditOutput);var audit=new WindowLayoutAudit();var club=s.heightWorkshop;int index=0;
            void Save()=>File.WriteAllText(Path.Combine(WindowAuditOutput,"layout-audit.json"),JsonUtility.ToJson(audit,true));
            async Task Snapshot(string id)
            {
                ui.MobileWindows?.Refresh();ui.Refresh();await Frames(15);var surface=ui.Popup??ui.RoomPhaseWindow??ui.Result;if(surface==null)throw new InvalidOperationException("Audit has no surface: "+id);
                var root=surface.Root;var page=new WindowLayoutPage{id=id,scale=s.progress.data.uiScale};audit.pages.Add(page);
                var controls=root.Query<Button>().ToList().Where(b=>AuditVisible(root,b,out _)).ToArray();page.buttons=controls.Length;
                foreach(var b in controls)
                {
                    AuditVisible(root,b,out var r);var full=AuditRect(root,b);
                    if(b.GetFirstAncestorOfType<ScrollView>()==null&&(full.xMin< -1||full.yMin< -1||full.xMax>root.layout.width+1||full.yMax>root.layout.height+1))page.findings.Add("outside-window: "+b.name+" "+full);
                    if(!string.IsNullOrWhiteSpace(b.text)&&b.contentRect.width>0)
                    {var measured=b.MeasureTextSize(b.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined);if(measured.x>b.contentRect.width+3&&b.resolvedStyle.whiteSpace==WhiteSpace.NoWrap)page.findings.Add("button-text-clipped: "+b.name+" text="+b.text+" needs="+measured.x.ToString("F1")+" has="+b.contentRect.width.ToString("F1"));}
                    float radius=b.ClassListContains("xr-list-card")||b.parent?.ClassListContains("xr-list-card")==true?12:Mathf.Min(full.width,full.height)*.5f;
                    if(Mathf.Abs(b.resolvedStyle.borderTopLeftRadius-radius)>1)page.findings.Add("incorrect-control-corner: "+b.name);
                    if(full.width<20||full.height<18)page.findings.Add("small-visible-control: "+b.name+" "+r);
                }
                if(Mathf.Abs(Mathf.DeltaAngle(surface.Transform.eulerAngles.z,0))>.1f)page.findings.Add("window-roll: "+surface.Transform.eulerAngles.z);
                foreach(var field in root.Query<VisualElement>(name:"unity-text-input").ToList())if(AuditVisible(root,field,out _)&&Mathf.Abs(field.resolvedStyle.borderTopLeftRadius-Mathf.Min(field.layout.width,field.layout.height)*.5f)>1)page.findings.Add("non-capsule-input: "+field.name);
                foreach(var scroll in root.Query<ScrollView>().ToList())
                {
                    var rail=scroll.verticalScroller.slider.Q(className:"unity-base-slider__tracker");var thumb=scroll.verticalScroller.slider.Q("xr-scroll-thumb-ink");
                    if(rail!=null&&AuditVisible(root,rail,out _)&&(rail.layout.width>2.1f||thumb==null||thumb.layout.width>4.1f))page.findings.Add("wide-scrollbar: "+scroll.name);
                }
                for(int i=0;i<controls.Length;i++)for(int j=i+1;j<controls.Length;j++)
                {
                    var a=controls[i];var b=controls[j];if(a.Contains(b)||b.Contains(a))continue;AuditVisible(root,a,out var ar);AuditVisible(root,b,out var br);var hit=Intersection(ar,br);
                    if(hit.width>3&&hit.height>3)page.findings.Add("overlap: "+a.name+" / "+b.name+" "+hit);
                }
                foreach(var text in root.Query<Label>().ToList())
                {
                    if(!AuditVisible(root,text,out var r)||string.IsNullOrWhiteSpace(text.text)||text.contentRect.width<2)continue;
                    float h=text.MeasureTextSize(text.text,text.contentRect.width,VisualElement.MeasureMode.AtMost,0,VisualElement.MeasureMode.Undefined).y;
                    if(h>text.contentRect.height+3&&r.height>=text.layout.height-1)page.findings.Add("label-height-clipped: "+text.name+" text="+text.text.Substring(0,Math.Min(36,text.text.Length))+" needs="+h.ToString("F1")+" has="+text.contentRect.height.ToString("F1"));
                }
                var blueprintCards=root.Query<VisualElement>(className:"blueprint-card").ToList();
                for(int i=0;i<blueprintCards.Count;i++)for(int j=i+1;j<blueprintCards.Count;j++)
                {
                    var a=blueprintCards[i];var b=blueprintCards[j];if(Mathf.Abs(AuditRect(root,a).yMin-AuditRect(root,b).yMin)>2)continue;
                    foreach(string part in new[]{"blueprint-height","blueprint-actions"})
                    {
                        var x=a.Q(className:part);var y=b.Q(className:part);
                        if(x!=null&&y!=null&&Mathf.Abs(AuditRect(root,x).yMin-AuditRect(root,y).yMin)>2)page.findings.Add("unaligned-blueprint-row: "+part);
                    }
                }
                var heading=root.Q(className:"heading");var title=heading?.Q<Label>();var close=heading?.Q<Button>();
                if(title!=null&&close!=null&&Mathf.Abs(AuditRect(root,title).center.y-AuditRect(root,close).center.y)>1)page.findings.Add("unaligned-heading-controls");
                string stem=(++index).ToString("D2")+"-"+id;CaptureUsabilityDetail(s,stem,surface.Transform.position,-surface.Transform.forward*.46f,WindowAuditOutput,60);
                foreach(string finding in page.findings)audit.findings.Add(id+": "+finding);Save();
            }
            async Task Command(string id){if(!ui.MobileWindows.ActivateCommand(id))throw new InvalidOperationException("Audit command missing: "+id);ui.MobileWindows.Refresh();await Frames(4);}
            s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(12);
            club.Library.SaveAs("长名称蓝图 · 多瓶稳定性对照方案一");club.Library.SaveAs("短喷嘴对照方案二");
            foreach(float scale in new[]{1f,1.25f,1.5f})
            {
                s.progress.data.uiScale=scale;
                ui.OpenUtility("settings-open");for(int tab=0;tab<4;tab++){await Command("settings-tab-"+tab);await Snapshot("settings-"+tab+"-"+scale.ToString("F2"));}ui.ClosePopover();
                ui.OpenUtility("collection-open");await Snapshot("blueprints-"+scale.ToString("F2"));ui.ClosePopover();
                ui.OpenUtility("friends-open");await Snapshot("friends-"+scale.ToString("F2"));ui.ClosePopover();
                ui.OpenUtility("ranking-open");await Snapshot("ranking-"+scale.ToString("F2"));ui.ClosePopover();
                ui.OpenUtility("goal-open");for(int tab=0;tab<3;tab++){await Command("club-tab-"+tab);await Snapshot("progression-"+tab+"-"+scale.ToString("F2"));}ui.ClosePopover();
            }
            s.progress.data.uiScale=1;
            ui.OpenUtility("settings-open");await Command("settings-guide");await Snapshot("guide");ui.ClosePopover();
            ui.OpenUtility("settings-open");await Command("help-open");await Snapshot("principles");await Command("principles-sources");await Snapshot("sources");ui.ClosePopover();
            ui.OpenUtility("collection-open");await Command("library-more");await Snapshot("blueprint-actions");await Command("library-rename");await Snapshot("blueprint-rename");ui.ClosePopover();
            ui.OpenUtility("collection-open");await Command("library-new");await Snapshot("blueprint-save");ui.ClosePopover();
            ui.OpenUtility("collection-open");await Command("library-share");await Snapshot("blueprint-import-export");ui.ClosePopover();
            ui.OpenUtility("collection-open");await Command("library-compare");await Snapshot("blueprint-compare");ui.ClosePopover();
            ui.OpenUtility("collection-open");await Command("library-logs");await Snapshot("flight-archive");ui.ClosePopover();
            ui.OpenUtility("friends-open");await Command("friends-host");foreach(var mode in HeightMatchModes.Choices){await Command("friends-mode-"+mode);await Snapshot("friend-create-"+mode);}ui.ClosePopover();
            ui.OpenUtility("friends-open");await Command("friends-manual");await Snapshot("friend-join");ui.ClosePopover();
            ui.OpenUtility("ranking-open");await Command("ranking-account");await Snapshot("ranking-account");ui.ClosePopover();
            ui.Information("说明信息","这是一个较长的说明，用于检查正文的自动换行与滚动区域。保留桌面上的工作场景，窗口打开后固定在空间中。");await Snapshot("information");ui.ClosePopover();
            ui.Confirm("危险确认","当前压力超过结构极限，可能爆裂。失败不会消耗已拥有的材料。",()=>{});await Snapshot("danger-confirmation");ui.ClosePopover();
            foreach(var p in s.parts.Where(p=>p&&p.attached).ToArray()){ui.Installed(p);await Snapshot("installed-"+p.definition.id);ui.ClosePopover();}
            var timingDesign=s.CaptureDesign();club.RemoveCore(PartKind.Nose);
            foreach(var ability in new[]{ModuleAbility.DelayValve,ModuleAbility.Separation})
            {
                var definition=s.shop.catalog.First(d=>d.ability==ability);if(!s.progress.data.owned.Contains(definition.id))s.progress.data.owned.Add(definition.id);
                club.Build.Clear();club.Build.Add(definition,"root");var node=club.Build.Nodes.First();ui.Installed(club.Build.PartFor(node.instanceId));await Frames(12);InvokeAuditButton(ui.Buttons["part-timing"]);await Snapshot("timing-"+ability);ui.ClosePopover();
            }
            s.RestoreDesign(timingDesign);await Frames(8);
            // Render real populated ranking pages, without contacting the online service.
            var fixtureType=typeof(HeightWorkshopUI).Assembly.GetType("JunkyardRocketClub.HeightRankingFixture");
            var source=(IHeightRankingSource)Activator.CreateInstance(fixtureType,true);fixtureType.GetField("design").SetValue(source,s.CaptureDesign());
            ui.MobileWindows.SetRankingSource(source);ui.OpenUtility("ranking-open");await Snapshot("ranking-ready");
            await Command("ranking-entry-0");await Snapshot("ranking-entry-details");await Command("ranking-back");await Command("ranking-rules");await Snapshot("ranking-rules");ui.ClosePopover();
            // Read-only match snapshots. No host, socket connection, discovery,
            // credentials, or network messages are created by these layout fixtures.
            var friends=club.Friends;bool wasEnabled=friends.enabled;var presence=s.Tabletop.GetComponent<XRTabletopPresence>();bool presenceWasEnabled=presence&&presence.enabled;if(presence)presence.enabled=false;var net=club.gameObject.AddComponent<HeightLanSession>();net.enabled=false;friends.enabled=false;
            void Set(object target,string name,object value)=>target.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(target,value);
            var transport=(ObserverTlsConnection)FormatterServices.GetUninitializedObject(typeof(ObserverTlsConnection));
            var channelType=typeof(HeightLanSession).Assembly.GetType("JunkyardRocketClub.Multiplayer.HeightTlsRoomChannel");
            var channel=Activator.CreateInstance(channelType,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{transport},null);
            typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(net,channel);
            typeof(HeightLanSession).GetField("hadWelcome",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(net,true);Set(net,"ClientId","audit-1");Set(friends,"Network",net);
            var state=new HeightMatchSnapshot{roomId="layout-only",hostId="audit-1",phase=HeightMatchPhase.Lobby,mode=HeightMatchMode.ClassicBudget,round=1,rosterSize=4,deadline=10000};
            for(int i=1;i<=4;i++)state.members.Add(new HeightMatchMember{id="audit-"+i,name=i==1?"本地研究员 · 长名称":i==2?"认真改装的火箭搭子":i==3?"第三位研究员":"第四位研究员",seat=i,team=i<=2?1:2,connected=true,totalPoints=i*5,totalHeight=i*231,bestHeight=i*120,roundScore=i*120,goldUsed=30});
            state.teams.Add(new HeightMatchTeam{number=1,editorId="audit-1"});state.teams.Add(new HeightMatchTeam{number=2,editorId="audit-3"});Set(net,"State",state);
            async Task ViewCall(string name){typeof(HeightWorkshopUI).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui.MobileWindows,null);ui.MobileWindows.Refresh();await Frames(3);}
            try
            {
                foreach(int count in new[]{2,3,4})
                {
                    var members=state.members;state.members=members.Take(count).ToList();state.rosterSize=count;ui.ShowRoomMembers();await Frames(35);ui.Refresh();
                    check(ui.Popup==null&&!ui.MobileWindows.SharedModalOpen&&ui.Surfaces.Count(p=>p.Visible&&p.Root.name.StartsWith("room-player-")&&p.Root.name.EndsWith("-plane"))==count,"Native member tiles replace the retired member window for "+count+" players");state.members=members;
                }
                state.rosterSize=4;await ViewCall("ShowFriendRules");await Snapshot("friend-rules");ui.ClosePopover();
                state.phase=HeightMatchPhase.Results;ui.MobileWindows.Refresh();await Snapshot("friend-round-results");
                state.phase=HeightMatchPhase.Complete;ui.MobileWindows.Refresh();await Snapshot("friend-final-results");
                state.phase=HeightMatchPhase.Closed;state.reason="房主已结束本次实验，单人工坊的作品和材料均保留。";ui.MobileWindows.Refresh();await Snapshot("friend-closed");
            }
            finally
            {
                Set(friends,"Network",null);friends.enabled=wasEnabled;if(presence)presence.enabled=presenceWasEnabled;typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(net,null);UnityEngine.Object.Destroy(net);ui.MobileWindows.Refresh();ui.ClosePopover();
            }
            Save();check(audit.findings.Count==0,"Captured and measured "+audit.pages.Count+" production window states at 100%, 125% and 150% UI scales with zero layout findings");
        }
    }
}
#endif
