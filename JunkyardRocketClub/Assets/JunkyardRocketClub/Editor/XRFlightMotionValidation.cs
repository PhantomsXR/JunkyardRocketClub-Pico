#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyFlightMotion(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRFlightMotion"));Directory.CreateDirectory(folder);
            var shader=Shader.Find("JRC/XR/Flight Accent");check(shader&&!UnityEditor.ShaderUtil.ShaderHasError(shader),"Flight accent shader imports without shader errors");
            bool reduce=s.progress.data.uiReduceMotion;s.progress.data.uiReduceMotion=false;
            var clip=new HeightMatchReplay{duration=1.4f,peak=8,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B01"}}};
            for(int i=0;i<=14;i++){float t=i*.1f,y=8-8*(t-1)*(t-1);clip.frames.Add(new HeightMatchFrame{time=t,height=y,poses=new[]{new HeightMatchPose{position=new Vector3(t*.1f,y,0),rotation=Quaternion.identity}}});}
            clip.events.Add(new FlightEvent{kind="APOGEE",time=1,height=8});int apogees=s.Tabletop.Effects.ApogeeCount;
            try
            {
                using(var flight=new XRTabletopFlight(s,s.Tabletop.Board,"motion-probe","motion",clip,0,XRSharedArenaLayout.SeatColors[0]))
                {
                    flight.Render(0,50,true,true,s.rig.view,false);
                    check(flight.Airflow.VisibleWisps==0&&!flight.ApogeeLabel.Showing,"Idle and paused replays have no airflow or invented highest-point label: wisps="+flight.Airflow.VisibleWisps+" label="+flight.ApogeeLabel.Showing+" value="+flight.ApogeeLabel.Value);
                    float strongest=0;Vector3 peakPosition=default;
                    for(int i=0;i<=25;i++)
                    {
                        float t=i*.04f;flight.Render(t,50,true,true,s.rig.view,true);strongest=Mathf.Max(strongest,flight.Airflow.Strength);
                        if(i==10)CaptureUsabilityDetail(s,"01-ascent-airflow",flight.MarkerPosition,new Vector3(0,.02f,-.20f),folder,42);
                        if(i==25)peakPosition=flight.MarkerPosition;await Frames(1);
                    }
                    check(strongest>.05f&&flight.Airflow.VisibleWisps==0,"Physical ascent produces bounded airflow that ends at the measured apogee");
                    check(flight.ApogeeLabel.Showing&&flight.ApogeeLabel.Value==8f.ToString("F1")+" m"&&Vector3.Distance(flight.ApogeeLabel.PeakPosition,peakPosition)<.0001f,"Apogee label shows physical metres at the interpolated event position, independent of display scale");
                    check(s.Tabletop.Effects.ApogeeCount==apogees+1,"Adding height text preserves exactly one original highest-point particle burst");
                    await Frames(5);var label=flight.ApogeeLabel;var at=label.transform.position;var head=s.rig.view.transform;var pose=new Pose(head.position,head.rotation);
                    try
                    {
                        head.position+=new Vector3(.10f,.04f,.04f);head.rotation*=Quaternion.Euler(0,15,10);await Frames(4);
                        check(Vector3.Distance(at,label.transform.position)<.0001f&&Vector3.Dot(-label.transform.forward,(head.position-label.transform.position).normalized)>.999f&&Mathf.Abs(Vector3.Dot(label.transform.right,Vector3.up))<.001f,"Height label faces the viewer without following head position or acquiring roll");
                    }
                    finally{head.SetPositionAndRotation(pose.position,pose.rotation);}
                    CaptureUsabilityDetail(s,"02-apogee-label",label.transform.position,new Vector3(0,.01f,-.24f),folder,45);
                    var other=new GameObject("Second apogee validation").AddComponent<XRApogeeLabel>();other.transform.SetParent(flight.PresentationRoot,false);
                    try{other.Setup(s.Tabletop,s.rig.view,XRSharedArenaLayout.SeatColors[1]);other.Show(label.PeakPosition,8,false);check(Vector3.Distance(other.transform.position,label.transform.position)>.02f,"Simultaneous multiplayer height labels reserve separated world positions");}
                    finally{UnityEngine.Object.DestroyImmediate(other.gameObject);}
                    check(label.GetComponentsInChildren<Collider>().Length==0&&label.GetComponentsInChildren<UnityEngine.UI.GraphicRaycaster>().Length==0,"Highest-point labels cannot steal material or UI interaction");
                    await Until(()=>!label.Showing,"Height label did not retire after two seconds",4);check(label.Alpha==0,"Height text fades away instead of remaining as a permanent marker");
                    flight.Render(.4f,50,true,true,s.rig.view,false);flight.Render(1.1f,50,true,true,s.rig.view,false);
                    check(!label.Showing&&flight.Airflow.VisibleWisps==0&&s.Tabletop.Effects.ApogeeCount==apogees+1,"Paused scrubbing hides stale height text and never replays historical apogee effects");
                    s.progress.data.uiReduceMotion=true;flight.Render(.1f,50,true,true,s.rig.view,true);await Frames(2);flight.Render(.2f,50,true,true,s.rig.view,true);
                    check(flight.Airflow.VisibleWisps==0,"Reduced motion suppresses speed wisps while preserving physical flight");s.progress.data.uiReduceMotion=false;
                }
                // Live recordings render at the newest sample rather than between two samples.
                var liveClip=new HeightMatchReplay{duration=.1f,tracks=clip.tracks};liveClip.frames.Add(clip.frames[0]);liveClip.frames.Add(clip.frames[1]);
                using(var flight=new XRTabletopFlight(s,s.Tabletop.Board,"live-sample-probe","live",liveClip,0,Color.white))
                {for(int i=0;i<5;i++){flight.Render(.1f,50,true,true,s.rig.view,true);await Frames(1);}check(flight.Airflow.Strength>0,"Newest-sample solo presentation derives velocity from the previous physical sample");}

                ui.ClosePopover();var window=ui.Window("动效验证",280,400);var rootPose=new Pose(window.Transform.position,window.Transform.rotation);
                var create=typeof(XRToolkitWorkshopUI).GetMethod("Button",flags);int clicks=0;
                var b=(Button)create.Invoke(ui,new object[]{window.Root,"motion-check","测试",(Action)(()=>clicks++),true,null});
                var icon=new HeightIcon("launch");icon.style.width=icon.style.height=20;b.Add(icon);
                var heading=window.Root.Q(className:"heading");var body=new VisualElement();body.AddToClassList("body");window.Root.Add(body);
                typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);
                check(!window.InputReady&&window.Root.style.opacity.value<.01f,"Original window input gate still protects its invisible entrance");
                window.IntroAt=Time.unscaledTime-.06f;typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);
                check(heading.style.opacity.value>body.style.opacity.value,"Window title leads body content by a subtle opacity-only delay");
                await Until(()=>window.InputReady,"Motion window did not settle",4);await Frames(3);
                var bounds=b.worldBound;var before=b.layout;var pick=b.ContainsPoint(b.contentRect.center);
                typeof(Clickable).GetMethod("Invoke",flags).Invoke(b.clickable,new object[]{null});await Frames(2);
                check(clicks==1&&b.layout==before&&b.worldBound==bounds&&b.ContainsPoint(b.contentRect.center)==pick&&window.Transform.position==rootPose.position&&window.Transform.rotation==rootPose.rotation,"Click feedback executes once and preserves button hit bounds, layout and window pose");
                CaptureUsabilityDetail(s,"03-control-micro-motion",window.Transform.position,-window.Transform.forward*.42f,folder,55);
                ui.ClosePopover();await Frames(15);
                ui.OpenUtility("settings-open");await Frames(12);
                typeof(Clickable).GetMethod("Invoke",flags).Invoke(ui.Buttons["settings-tab-1"].clickable,new object[]{null});await Frames(8);
                var toggle=ui.Popup.Root.Q<Toggle>("settings-reduce-motion");var knob=toggle.Q(className:"settings-switch-knob");
                check(knob!=null&&knob.resolvedStyle.transitionProperty.Any(p=>p.ToString()=="left"),"Existing settings switches animate their original thumb instead of adding a new control");
                toggle.value=true;await Frames(4);check(ui.Popup.Root.ClassListContains("reduced-motion")&&knob.resolvedStyle.transitionDuration.All(d=>d.value==0),"Reduced motion immediately disables switch transitions in the existing world document");
                toggle.value=false;ui.ClosePopover();await Frames(12);

                var prior=s.CurrentReport;var phase=s.phase;
                try
                {
                    s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));
                    typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,new FlightReport{flightId="motion-result",completed=true,peak=28.6f,duration=4.2f});s.phase=SessionPhase.Result;ui.Refresh();
                    typeof(XRToolkitWorkshopUI).GetField("settlementArrivedAt",flags).SetValue(ui,Time.unscaledTime-3);ui.Refresh();
                    check(ui.Result.Root.Q<Label>("result-height").text==0f.ToString("F1")+" m"&&ui.DisplayedResult.peak==28.6f,"Result number starts its visual count without modifying the saved physical report");
                    await Until(()=>!ui.ResultCounting,"Result number did not settle",4);
                    check(ui.Result.Root.Q<Label>("result-height").text==28.6f.ToString("F1")+" m"&&ui.Buttons.ContainsKey("result-edit")&&ui.Buttons.ContainsKey("result-save"),"Result count finishes at exact measured height and retains both original actions");
                    s.progress.data.uiReduceMotion=true;typeof(XRToolkitWorkshopUI).GetMethod("BeginResultCounting",flags).Invoke(ui,new object[]{ui.Result.Root.Q<Label>("result-height"),ui.Result.Root.Q<Label>("result-record"),28.6f,28.6f.ToString("F1")+" m"});
                    await Frames(2);check(ui.Result.Root.Q<Label>("result-height").text==28.6f.ToString("F1")+" m"&&!ui.ResultCounting,"Reduced motion presents the exact final result immediately");
                }
                finally{typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,prior);s.phase=phase;}
            }
            finally{s.progress.data.uiReduceMotion=reduce;ui.ClosePopover();}
        }
    }
}
#endif
