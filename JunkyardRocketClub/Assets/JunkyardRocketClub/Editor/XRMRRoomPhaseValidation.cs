#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyMRRoomPhases(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMRRoomPhases"));Directory.CreateDirectory(folder);
            VerifyTabletopComfortMath(check);
            var friends=s.heightWorkshop.Friends;HeightMatchSnapshot original=null;HeightLanSession net=null;
            var stateProperty=typeof(HeightLanSession).GetProperty("State");var head=s.rig.view.transform;var originalHead=new Pose(head.position,head.rotation);
            var presence=s.Tabletop.GetComponent<XRTabletopPresence>();bool presenceEnabled=presence&&presence.enabled;
            try
            {
                await friends.Enter(true,null,"阶段回归",null,HeightMatchMode.HeightChallenge);net=friends.Network;
                await Until(()=>net.Connected&&!ui.RoomConnectionShowing,"Native phase host did not connect",12);ui.ShowRoomMembers();await Frames(20);
                // A frozen network snapshot cannot drain pose packets. Pause the
                // real presence producer too, so slow native UI taps do not fill
                // the real transport's bounded queue during a presentation test.
                original=net.State;if(presence)presence.enabled=false;net.enabled=false;
                var match=JsonUtility.FromJson<HeightMatchSnapshot>(JsonUtility.ToJson(original));match.round=2;match.runId="native-ui-fixture";match.deadline=net.ServerNow+60;
                match.members=new List<HeightMatchMember>();
                for(int i=0;i<4;i++)match.members.Add(new HeightMatchMember{id=i==0?net.ClientId:"phase-peer-"+i,name="玩家 "+(i+1),seat=i+1,team=i<2?1:2,submitted=true,roundScore=123+i*45,goldUsed=30+i*5,roundPoints=5-i,totalPoints=12-i,bestHeight=250+i*10,materials=new List<HeightDraftMaterial>{new HeightDraftMaterial{quantity=3+i}}});
                void Phase(HeightMatchPhase phase){match.phase=phase;match.revision++;stateProperty.SetValue(net,match);ui.Refresh();}
                foreach(var phase in new[]{HeightMatchPhase.Computing,HeightMatchPhase.Buffering,HeightMatchPhase.Countdown,HeightMatchPhase.Flying})
                {
                    Phase(phase);await Frames(12);ui.Refresh();
                    check(!ui.MobileWindows.SharedWindowOpen&&ui.Popup==null&&!ui.WindowFocused,"No legacy phase page or focus blocker in "+phase);
                    check(ui.Surfaces.Single(p=>p.Root.name=="rotation-ring").Visible,"Assembly disk remains visible in "+phase);
                    check(!ui.DesktopUIVisible,"Workshop buttons stay hidden during "+phase);
                    if(phase==HeightMatchPhase.Computing||phase==HeightMatchPhase.Buffering)check(ui.Surfaces.Single(p=>p.Root.name=="rotation-ring").Root.Q<Label>("ring-notice")?.text=="正在准备共同发射","Synchronization uses the existing ring notice");
                    if(phase==HeightMatchPhase.Countdown)
                    {
                        var count=ui.Surfaces.Single(p=>p.Root.name=="countdown");check(count.Visible&&count.TableAligned&&!ui.Buttons["countdown-cancel"].enabledInHierarchy,"Multiplayer countdown retains its native horizontal presentation without a cancel action");
                        check(ui.Buttons["countdown-cancel"].style.backgroundColor.value.a==0,"Countdown retains no rectangular background");
                    }
                }
                foreach(var mode in UnityEditor.SessionState.GetBool("JRC.XR.CaptureMRRoomPhasesOnly",false)?new[]{HeightMatchMode.ClassicBudget}:HeightMatchModes.Choices)
                foreach(var phase in UnityEditor.SessionState.GetBool("JRC.XR.CaptureMRRoomPhasesOnly",false)?new[]{HeightMatchPhase.Complete}:new[]{HeightMatchPhase.Results,HeightMatchPhase.Complete})
                {
                    // Each mode/phase is a new match fixture; an actual match's mode is immutable.
                    match.matchIndex++;match.mode=mode;Phase(phase);var w=ui.RoomPhaseWindow;await Frames(35);
                    check(w!=null&&w.Visible&&!w.TableAligned&&w.InputReady&&!ui.MobileWindows.SharedWindowOpen,"Native MR result owns input for "+mode+"/"+phase);
                    var rows=w.Root.Query<VisualElement>().ToList().Where(e=>e.name!=null&&e.name.StartsWith("room-score-row-")&&e.name!="room-score-row-head").ToArray();
                    check(rows.Length==(mode==HeightMatchMode.TeamCoop?2:4),"Complete competitor ranking retained for "+mode+"/"+phase);
                    check(w.Root.Q<Label>("room-result-metric").text==HeightMatchResultCopy.Metric(match,friends.Member)+(mode==HeightMatchMode.Efficiency?" m/金币":""),"Own score matches shared mobile formatting for "+mode+"/"+phase);
                    int i=0;foreach(var player in HeightMatchModes.Competitors(match).OrderBy(p=>p,Comparer<HeightMatchMember>.Create((a,b)=>HeightMatchModes.Compare(match,a,b,phase==HeightMatchPhase.Complete))))
                    {
                        check(w.Root.Q<Label>("room-score-metric-"+i).text==HeightMatchResultCopy.RowMetric(match,player)&&w.Root.Q<Label>("room-score-secondary-"+i).text==HeightMatchResultCopy.RowSecondary(match,player),"Ranked metric and mode-specific secondary value retained: "+mode+"/"+phase+"/"+i);i++;
                    }
                    check((w.Root.Q<Label>("room-score-total-0")!=null)==(mode==HeightMatchMode.ClassicBudget&&phase==HeightMatchPhase.Results),"Classic cumulative score column has the original phase semantics");
                    if(mode==HeightMatchMode.ClassicBudget&&phase==HeightMatchPhase.Results)
                    {
                        var size=w.Size;var geometry=typeof(XRToolkitWorkshopUI).GetMethod("SetWindowGeometry",BindingFlags.Instance|BindingFlags.NonPublic);
                        geometry.Invoke(ui,new object[]{w,new Vector2(360,size.y),w.Transform.localScale});await Frames(5);
                        check(w.Root.Q<Label>("room-score-name-0").layout.width>60&&w.Root.Q<Label>("room-score-metric-0").layout.width>60&&w.Root.Q<Label>("room-score-total-0").layout.width>30,"All four scoring columns remain legible in the narrowest MR result frame");
                        geometry.Invoke(ui,new object[]{w,size,w.Transform.localScale});await Frames(4);
                    }
                    var pose=new Pose(w.Transform.position,w.Transform.rotation);head.position+=new Vector3(.025f,.015f,0);head.rotation*=Quaternion.Euler(0,7,8);await Frames(8);
                    check(Vector3.Distance(w.Transform.position,pose.position)<.00001f&&Quaternion.Angle(w.Transform.rotation,pose.rotation)<.001f&&Mathf.Abs(Vector3.Dot(w.Transform.right,Vector3.up))<.0001f,"Result stays world-fixed at the local station and has no roll");head.SetPositionAndRotation(originalHead.position,originalHead.rotation);
                    check(ui.Buttons["room-phase-primary"].enabledInHierarchy,"Existing round/return action is available before readiness");
                    if(phase==HeightMatchPhase.Results){friends.Member.nextReady=true;ui.Refresh();check(!ui.Buttons["room-phase-primary"].enabledInHierarchy,"Next-round readiness cannot be sent twice");friends.Member.nextReady=false;}
                }
                await tap("room-phase-more");await Until(()=>ui.Popup!=null&&ui.Popup.Visible,"Native result menu did not open",5);
                check(!ui.RoomPhaseWindow.Visible&&!ui.MobileWindows.SharedModalOpen&&ui.Popup.Root.name=="room-match-menu"&&ui.Popup.TableAligned,"Result more-actions use the native MR tabletop window without a phone modal");
                check(Vector3.Dot(ui.Popup.Transform.up,s.Tabletop.Layout.playSpaceAnchor.forward)>.999f,"Native tabletop menu preserves its authored readable yaw without a roll-removal flip");
                check(!ui.Buttons.ContainsKey("popover-close"),"Native room dialogs do not introduce a second close entry");
                if(UnityEditor.SessionState.GetBool("JRC.XR.CaptureMRRoomPhasesOnly",false))
                {
                    UnityEditor.SessionState.SetBool("JRC.XR.CaptureMRRoomPhasesOnly",false);await Frames(20);
                    CaptureUsabilityDetail(s,"03-tabletop-match-actions",ui.Popup.Transform.position,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.025f,.38f,-.42f),folder,25);
                    ui.ClosePopover();await Frames(20);
                    CaptureUsabilityDetail(s,"01-native-room-result",ui.RoomPhaseWindow.Transform.position,new Vector3(0,.1f,-.6f),folder,55);return;
                }
                await tap("friends-menu-rules");
                check(ui.Popup.Root.name=="room-match-rules"&&!ui.Popup.TableAligned&&!ui.MobileWindows.SharedModalOpen&&ui.Popup.Root.Q("modal-dialog")==null,"Rules use the native MR view rather than embedding the mobile dialog tree");
                check(ui.Popup.Root.Q<Label>("room-rules-description").text==HeightMatchModes.Description(match.mode),"Native rule text retains the authoritative mode rules");
                await tap("modal-close");await Frames(12);check(ui.RoomPhaseWindow.Visible&&ui.Popup==null,"Closing native rules restores the fixed MR result");
                await tap("room-phase-more");await tap("friends-match-data");
                check(ui.Popup.Root.name=="room-match-data"&&!ui.MobileWindows.SharedModalOpen&&ui.Popup.Root.Q<Label>("room-data-height-total-value").text==(friends.Member.totalHeight*.1f).ToString("F1")+" m"&&ui.Popup.Root.Q<Label>("room-data-points-value").text==friends.Member.totalPoints.ToString(),"Match-data view uses native MR data rows and retains confirmed totals");
                await tap("modal-close");await tap("room-phase-more");await tap("friends-menu-leave");
                check(ui.Popup.Root.name=="room-match-leave"&&!ui.MobileWindows.SharedModalOpen&&ui.Buttons.ContainsKey("modal-confirm"),"Leave confirmation uses native MR controls with the original confirm/cancel actions");
                await tap("modal-close");await Frames(12);check(ui.RoomPhaseWindow.Visible&&ui.Popup==null&&friends.Active,"Canceling native leave returns to results and retains the room");
                ui.ShowRoomMembers();await Frames(25);check(ui.RoomPhaseWindow==null&&!ui.WindowFocused,"Existing member action dismisses results and shows native member tiles");
                var welcome=typeof(HeightLanSession).GetField("hadWelcome",BindingFlags.Instance|BindingFlags.NonPublic);welcome.SetValue(net,false);ui.Refresh();await Frames(30);
                check(ui.RoomPhaseWindow!=null&&ui.RoomPhaseWindow.Root.Q<Label>("room-phase-title").text=="连接中断"&&!ui.MobileWindows.SharedWindowOpen,"Reconnect uses a centered native MR window without a legacy overlay");
                await tap("room-phase-primary");check(!ui.MobileWindows.SharedModalOpen&&ui.Popup?.Root.name=="room-match-leave","Native reconnect opens the native leave confirmation without a phone modal");ui.ClosePopover();welcome.SetValue(net,true);ui.Refresh();await Frames(20);
                match.matchIndex++;Phase(HeightMatchPhase.Closed);await Frames(30);check(ui.RoomPhaseWindow!=null&&ui.RoomPhaseWindow.Root.Q<Label>("room-phase-title").text=="这场比赛已结束"&&!ui.MobileWindows.SharedWindowOpen,"Closed state uses the native MR shell and existing return action");
                Phase(HeightMatchPhase.Lobby);await Frames(20);
                File.WriteAllText(Path.Combine(folder,"lobby-focus-diagnostics.json"),"{\"phase\":\""+net.State?.phase+"\",\"connected\":"+net.Connected.ToString().ToLowerInvariant()+",\"sessionPhase\":\""+s.phase+"\",\"popup\":\""+ui.Popup?.Root.name+"\",\"phaseWindow\":\""+ui.RoomPhaseWindow?.Root.name+"\",\"connectionShowing\":"+ui.RoomConnectionShowing.ToString().ToLowerInvariant()+",\"resultShowing\":"+ui.ResultWindowOpen.ToString().ToLowerInvariant()+",\"sharedModal\":"+ui.MobileWindows.SharedModalOpen.ToString().ToLowerInvariant()+"}");
                check(ui.RoomPhaseWindow==null&&!ui.WindowFocused,"Returning to the lobby releases phase UI focus");
                // The real network is restored before disconnect testing/cleanup.
                stateProperty.SetValue(net,original);net.enabled=true;
            }
            finally{if(net&&original!=null){stateProperty.SetValue(net,original);net.enabled=true;}if(friends.Active)friends.Leave();if(presence)presence.enabled=presenceEnabled;head.SetPositionAndRotation(originalHead.position,originalHead.rotation);ui.Refresh();}
            await Frames(20);check(!ui.RoomMode&&ui.RoomPhaseWindow==null&&!ui.WindowFocused,"Leaving multiplayer restores the existing solo workshop UI");
        }
        static void VerifyTabletopComfortMath(Action<bool,string> check)
        {
            var corners=new List<Vector3>();foreach(float x in new[]{-.07f,.07f})for(int i=0;i<4;i++)corners.Add(new Vector3(x+((i&1)==0?-.025f:.025f),-.25f,.38f+((i&2)==0?-.025f:.025f)));
            var views=new List<XRUIFieldOfView.View>();foreach(float side in new[]{-1f,1f})views.Add(new XRUIFieldOfView.View(Matrix4x4.Perspective(90,1.6f,.03f,20),Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(new Vector3(side*.032f,0,0),Quaternion.Euler(25,0,0),Vector3.one).inverse));
            var fit=XRTabletopComfortFit.Fit(views,corners,Vector3.right,Vector3.forward,new Rect(-.04f,0,.08f,.24f),null);
            check(fit.inside&&fit.comfortable&&fit.nearest>=XRTabletopComfortFit.MinimumEyeDistance-.0001f&&fit.farthest<=XRTabletopComfortFit.MaximumEyeReach+.0001f,"Both-eye comfort solver protects full button rectangles and preserves near-touch reach");
            check(fit.shift.y>.10f,"Opening-time placement improves a too-near menu instead of just fitting its FOV");
            check(InMenuViews(corners.Select(p=>p+Vector3.right*fit.shift.x+Vector3.forward*fit.shift.y),views),"Comfort placement also fits both eye projections");
            var impossible=XRTabletopComfortFit.Fit(views,corners,Vector3.right,Vector3.forward,new Rect(-.001f,-.001f,.002f,.002f),new[]{new Vector3(0,-1,.001f)});
            check(!impossible.comfortable&&impossible.shift.sqrMagnitude<.00001f,"Infeasible comfort constraints retain a safe fixed FOV-only fallback");
            check(!XRTabletopComfortFit.Fit(Array.Empty<XRUIFieldOfView.View>(),corners,Vector3.right,Vector3.forward,new Rect(-.04f,-.04f,.08f,.08f),null).inside,"Unavailable projections cannot claim a comfort fit");
        }
    }
}
#endif
