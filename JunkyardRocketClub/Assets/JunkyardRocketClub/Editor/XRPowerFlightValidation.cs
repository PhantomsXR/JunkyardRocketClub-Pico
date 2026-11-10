#if UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyPowerFlightReview(WorkshopSession s,XRDirectInteractor hand,XRPokeInteractor finger,Action<bool,string> check)
        {
            var table=s.Tabletop;var bench=table.Spatial;var club=s.heightWorkshop;var ui=club.UI;var root=ui.Document.rootVisualElement;
            var viewPosition=s.rig.view.transform.position;var viewRotation=s.rig.view.transform.rotation;var pad=table.Board.position;
            var homeHeader=WorkshopSpatialUI.ElementBounds(root,root.Q("top-bar"));
            var ids=s.parts.Where(p=>p.attached).Select(p=>p.definition.id).OrderBy(x=>x).ToArray();
            var cans=s.GetComponentsInChildren<WorkshopLiquidContainer>(true);var water=cans.First(c=>c.definition.id=="water");
            void Header(string phase)
            {var now=WorkshopSpatialUI.ElementBounds(root,root.Q("top-bar"));check(Vector2.Distance(now.position,homeHeader.position)<2&&Vector2.Distance(now.size,homeHeader.size)<2,"Utility row matches the home layout during "+phase);}
            async Task Grip(IXRSelectInteractable item)
            {
                hand.selectInput.QueueManualState(false,0);hand.transform.position=Vector3.down*5;await Frames(4);
                var collider=item.transform.GetComponentsInChildren<Collider>().First(c=>c.enabled&&c.gameObject.activeInHierarchy);
                hand.transform.SetPositionAndRotation(collider.bounds.center,Quaternion.identity);Physics.SyncTransforms();await Frames(8);
                hand.selectInput.QueueManualState(true,1);await Until(()=>hand.interactablesSelected.Contains(item),"Near grip could not select "+item.transform.name,5);await Frames(14);
            }
            async Task Release(){hand.selectInput.QueueManualState(false,0);await Until(()=>!hand.hasSelection,"Near grip did not release",5);hand.transform.position=Vector3.down*5;await Frames(5);}
            async Task Tap(string name)
            {
                var button=root.Q<Button>(name);await Until(()=>button!=null&&button.enabledInHierarchy&&HeightWorkshopUI.Visible(button),"Mobile command did not become available: "+name,3);check(button!=null&&button.enabledInHierarchy&&HeightWorkshopUI.Visible(button),"Mobile command is reachable: "+name);
                CaptureMobile(s,"current-ui-state");await Frames(3);
                var bounds=WorkshopSpatialUI.ElementBounds(root,button);check(WorkshopSpatialUI.ElementContains(root,button,bounds.center),"Mobile command fits its visible UI bounds: "+name);
                var trace=new System.Collections.Generic.List<string>();
                EventCallback<PointerDownEvent> down=e=>trace.Add("DOWN "+((VisualElement)e.target).name+" "+e.position);EventCallback<PointerUpEvent> up=e=>trace.Add("UP "+((VisualElement)e.target).name+" "+e.position);
                root.RegisterCallback(down,TrickleDown.TrickleDown);root.RegisterCallback(up,TrickleDown.TrickleDown);
                int clicks=0;float strength=0;int targets=0;Action counted=()=>clicks++;button.clicked+=counted;
                var point=ui.ButtonWorldPoint(name);var normal=ui.Document.transform.forward;finger.transform.SetPositionAndRotation(point-normal*.08f,ui.Document.transform.rotation);await Frames(5);
                try
                {
                    for(int n=0;n<=18;n++){finger.transform.position=point+normal*Mathf.Lerp(-.06f,-.001f,n/18f);Physics.SyncTransforms();await Frames(2);strength=Mathf.Max(strength,ui.Document.GetComponent<XRAnchoredUIPokeFilter>().pokeStateData.Value.interactionStrength);var hits=new System.Collections.Generic.List<IXRInteractable>();finger.GetValidTargets(hits);targets=Mathf.Max(targets,hits.Count);}
                    for(int n=0;n<=18;n++){finger.transform.position=point+normal*Mathf.Lerp(-.001f,-.08f,n/18f);Physics.SyncTransforms();await Frames(2);}
                    System.IO.File.WriteAllLines(System.IO.Path.Combine(MobileOutput,"tap-diagnostics.txt"),new[]{"Button "+name+" bounds "+bounds+" world "+point+" strength "+strength+" targets "+targets+" panelpick "+root.panel.Pick(bounds.center)?.name}.Concat(trace));
                    check(clicks==1,"Native fingertip activates the mobile command once: "+name+" ("+clicks+")");
                }
                finally{root.UnregisterCallback(down,TrickleDown.TrickleDown);root.UnregisterCallback(up,TrickleDown.TrickleDown);button.clicked-=counted;finger.transform.position=Vector3.down*10;Physics.SyncTransforms();await Frames(4);}
            }
            async Task Drag(string name,float from,float to)
            {
                var container=name=="xr-replay-time"?root.Q("result-panel"):root.Q("power-panel");await Until(()=>HeightWorkshopUI.Visible(container)&&container.resolvedStyle.opacity>.999f,"Spatial panel entry motion did not settle",4);
                CaptureMobile(s,"current-ui-state");var game=UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Focus();game.Repaint();await Frames(8);var slider=root.Q<Slider>(name);float before=slider.value;int changes=0;float maxStrength=0;int maxTargets=0;var dragTrace=new System.Collections.Generic.List<string>();EventCallback<PointerDownEvent> pressed=e=>dragTrace.Add("DOWN "+((VisualElement)e.target).name+" "+e.position);root.RegisterCallback(pressed,TrickleDown.TrickleDown);EventCallback<ChangeEvent<float>> changed=_=>changes++;slider.RegisterValueChangedCallback(changed);
                var normal=ui.Document.transform.forward;var point=ui.XRSurfacePoint(name,new Vector2(from,.5f));finger.transform.SetPositionAndRotation(point-normal*.08f,ui.Document.transform.rotation);await Frames(5);
                for(int n=0;n<=14;n++){finger.transform.position=point+normal*Mathf.Lerp(-.06f,-.001f,n/14f);Physics.SyncTransforms();await Frames(2);maxStrength=Mathf.Max(maxStrength,ui.Document.GetComponent<XRAnchoredUIPokeFilter>().pokeStateData.Value.interactionStrength);var hits=new System.Collections.Generic.List<IXRInteractable>();finger.GetValidTargets(hits);maxTargets=Mathf.Max(maxTargets,hits.Count);}
                for(int n=0;n<=14;n++){point=ui.XRSurfacePoint(name,new Vector2(Mathf.Lerp(from,to,n/14f),.5f));finger.transform.position=point-normal*.001f;Physics.SyncTransforms();await Frames(2);}
                for(int n=0;n<=18;n++){finger.transform.position=point+normal*Mathf.Lerp(-.001f,-.08f,n/18f);Physics.SyncTransforms();await Frames(2);}finger.transform.position=Vector3.down*10;Physics.SyncTransforms();await Frames(5);
                root.UnregisterCallback(pressed,TrickleDown.TrickleDown);slider.UnregisterValueChangedCallback(changed);System.IO.File.WriteAllText(System.IO.Path.Combine(MobileOutput,"drag-diagnostics.txt"),name+" before="+before+" after="+slider.value+" changes="+changes+" bounds="+WorkshopSpatialUI.ElementBounds(root,slider)+" time="+table.ReviewTime+" duration="+table.Duration+" playing="+table.Playing+" strength="+maxStrength+" hits="+maxTargets+" trace="+string.Join(";",dragTrace));
            }
            async Task PumpToReady()
            {
                var slider=bench.PressureSlider;await Grip(slider.Grab);var start=hand.transform.position;
                hand.transform.position=start+slider.transform.up*((36-club.PreparedPressure)/club.PressureLimit*slider.control.Travel);Physics.SyncTransforms();await Frames(10);
                await Release();check(club.PowerReady&&Mathf.Abs(club.PreparedPressure-36)<2&&bench.PressureSlider.control.transform.GetComponentsInChildren<MeshRenderer>().Length>0,"Native pinch dragging the mechanical 3D carriage sets actual pressure");
            }
            check(!table.Layout.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Refined oak worktable"||t.name=="Crafted workshop room"||t.name=="Work surface collider"),"Tabletop is a compact play space without a literal table or cabin");
            check(table.Layout.playSpaceAnchor&&table.Workspace.Tablet.IsChildOf(table.Layout.playSpaceAnchor)&&table.Board.IsChildOf(table.Layout.playSpaceAnchor),"Miniature and production UI share the content anchor, independent of the XR origin");
            check(!s.pump.gameObject.activeInHierarchy&&bench.PressureSlider,"Legacy full-size pump is replaced by the purpose-modeled 3D slider");
            await Frames(10);
            check(Mathf.Abs(table.Board.position.x-water.transform.position.x)>.18f,"The fixed flight column is separated from the persistent liquid dock");
            check(bench.PressureSlider.gameObject.activeInHierarchy&&cans.All(c=>c.gameObject.activeInHierarchy),"Pressure slider and every liquid are visible by default during assembly");
            check(!bench.PressureSlider.Grab.enabled&&cans.All(c=>!c.GetComponent<XRGrabInteractable>().enabled),"Visible tools explain availability without accepting preparation input in assembly");
            check(bench.LaunchHandle==null&&bench.Timeline==null&&!bench.Root.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.sharedMesh&&(m.sharedMesh.name=="Cube"||m.sharedMesh.name=="Capsule")),"No cube/capsule control pods or primitive interface buttons are instantiated");
            check(table.Layout.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Baked PBR · Fixture").localScale.x<.65f&&table.Layout.diorama.Root.localScale.x<.7f&&table.Assembly.Scale==1,"Fixture and landscape footprints are compact while the assembled rocket stays at real scale");
            await Tap("primary");await Until(()=>club.CanAddPower,"Mobile primary did not enter preparation",8);await Frames(12);Header("preparation");
            check(bench.PressureSlider.gameObject.activeInHierarchy&&cans.All(c=>c.gameObject.activeInHierarchy),"Preparation keeps the same persistent tools instead of spawning another control set");
            CaptureMobile(s,"05-life-size-preparation");await Tap("water-tab");await Tap("fill");float amount=s.fill;await Tap("more-water");check(s.fill>amount,"Shipped mobile water commands update the real liquid amount");
            await Drag("water-slider",.25f,.6f);check(Mathf.Abs(s.fill-.51f)<.06f,"Native fingertip dragging operates the production water slider");
            await Tap("pressure-tab");await Tap("pump");check(club.PreparedPressure>0,"The original mobile pump action remains functional");await Tap("vent");check(club.PreparedPressure==0,"The original mobile vent action releases pressure");
            club.SetFill(.12f);club.SetPressure(18);float beforePour=s.fill;var waterHome=water.transform.position;var waterHomeRotation=water.transform.rotation;await Grip(water.GetComponent<XRGrabInteractable>());
            hand.transform.position+=Vector3.up*.30f-Vector3.forward*.12f;Physics.SyncTransforms();await Frames(18);
            var tilt=Quaternion.Euler(0,0,115);var gripRotation=hand.transform.rotation;var tiltedGrip=tilt*Quaternion.Inverse(water.transform.rotation)*gripRotation;
            for(int n=1;n<=20;n++){hand.transform.rotation=Quaternion.Slerp(gripRotation,tiltedGrip,n/20f);Physics.SyncTransforms();await Frames(2);}await Frames(12);
            var opening=table.Assembly.Map(s.bottle.transform.position+Vector3.up*s.bottle.definition.height*.45f);hand.transform.position+=opening+Vector3.up*.08f-water.transform.TransformPoint(Vector3.up*.12f);Physics.SyncTransforms();
            try{await Until(()=>s.fill>beforePour+.03f,"Pour into the life-size bottle",8);}
            finally{System.IO.File.WriteAllText(System.IO.Path.Combine(MobileOutput,"pour-diagnostics.txt"),"hand="+hand.transform.position+" can="+water.transform.position+" up="+water.transform.up+" tip="+water.transform.TransformPoint(Vector3.up*.12f)+" opening="+opening+" fill="+s.fill+" selected="+water.GetComponent<XRGrabInteractable>().isSelected+" step="+club.Step+" edit="+s.CanEdit+" transferring="+s.IsTransferring);CaptureMobile(s,"pour-state");}await Release();await Frames(10);
            System.IO.File.AppendAllText(System.IO.Path.Combine(MobileOutput,"pour-diagnostics.txt"),"\nReleased="+water.transform.position+" rotation="+water.transform.rotation+" pressure="+club.PreparedPressure+" home="+waterHome+" homeRotation="+waterHomeRotation);
            check(club.PreparedPressure==0&&Quaternion.Angle(water.transform.rotation,waterHomeRotation)<1&&Vector3.Distance(water.transform.position,waterHome)<.005f,"Pouring works at the visible rocket and the released vessel returns upright to the tool dock");
            club.SetFill(0);await Frames(5);check(!bench.PressureSlider.Grab.enabled&&bench.PressureSlider.gameObject.activeInHierarchy,"Empty bottle disables the mechanical carriage while leaving the slider visible");
            club.SetFill(.35f);club.SetPressure(18);await Frames(6);await Grip(bench.PressureSlider.Grab);hand.transform.position+=bench.PressureSlider.transform.up*.06f;Physics.SyncTransforms();await Frames(8);
            check(club.PreparedPressure>18,"Pressure updates continuously while the native carriage is pinched");
            hand.interactionManager.CancelInteractableSelection((IXRSelectInteractable)bench.PressureSlider.Grab);hand.selectInput.QueueManualState(false,0);hand.transform.position=Vector3.down*5;await Frames(8);
            check(Mathf.Abs(club.PreparedPressure-18)<.01f,"Cancelled native pressure selection restores its starting pressure");
            await PumpToReady();ui.Information("准备说明","关闭后继续操作。");await Frames(12);
            check(bench.PressureSlider.gameObject.activeInHierarchy&&!bench.PressureSlider.Grab.enabled,"Popover blocks tool input while leaving the pressure slider visible");await Tap("modal-close");await Frames(10);
            CaptureMobile(s,"13-native-water-pressure-preparation");await Tap("primary");await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"UI mount did not finish",12);await Frames(10);Header("mounted launch");
            check(table.Assembly.Active&&table.Assembly.Scale==1&&bench.PressureSlider.gameObject.activeInHierarchy&&cans.All(c=>c.gameObject.activeInHierarchy),"Launch preparation preserves life-size assembly and the persistent tool display");
            CaptureMobile(s,"16-mobile-launch-ready");await Tap("primary");await Until(()=>s.phase==SessionPhase.Countdown,"UI ignition did not start",6);await Frames(4);Header("countdown");
            check(!table.Assembly.Active&&table.Flights.Count==1&&table.Flights[0].ModelDisplayScale<1&&Vector3.Distance(table.Board.position,pad)<.001f,"The mobile ignition command launches the actual miniature from one fixed pad");CaptureMobile(s,"06-miniature-at-launch");
            await Tap("countdown-cancel");await Until(()=>club.CanAddPower&&!s.IsTransferring,"UI cancel did not restore preparation",12);await Frames(10);
            check(table.Assembly.Active&&table.Flights.Count==0&&bench.PressureSlider.gameObject.activeInHierarchy,"Mobile countdown cancel restores full-size preparation without hiding the tool dock");
            await PumpToReady();await Tap("primary");await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"UI remount",12);await Frames(8);await Tap("primary");await Until(()=>s.phase==SessionPhase.Flying,"UI relaunch",12);await Frames(8);Header("flight");
            var flight=table.Flights.Single();check(ids.SequenceEqual(flight.Clip.tracks.Select(t=>t.definitionId).OrderBy(x=>x))&&!table.Assembly.Active,"Flight miniature preserves every real assembled part");CaptureMobile(s,"17-mobile-height-spectating");
            await Until(()=>s.phase==SessionPhase.Result&&table.Reviewing,"Real flight did not enter review",110);await Frames(12);Header("results");
            check(table.Duration>0&&Mathf.Abs(flight.Clip.peak-s.LastReport.peak)<.01f,"Mobile results and XR replay retain the actual peak height");
            await Drag("xr-replay-time",.2f,.45f);check(!table.Playing&&table.ReviewTime>0&&table.ReviewTime<table.Duration*.8f,"Replay uses a near-touch mobile-style slider instead of a capsule rail");
            await Tap("xr-replay-toggle");check(table.Playing,"Mobile playback starts replay");await Tap("xr-replay-toggle");check(!table.Playing,"Mobile playback pauses replay");
            await Tap("xr-replay-fit");check(table.Range>=flight.Clip.peak,"Mobile replay height fitting contains the peak");await Tap("xr-replay-detail");check(table.DetailVisible,"Mobile replay action opens read-only structure inspection");await Tap("xr-replay-detail");
            CaptureMobile(s,"14-mobile-landed-review");await Tap("result-details");await Frames(12);
            check(WorkshopSpatialUI.ElementBounds(root,root.Q("result-reading")).height>80&&new[]{"result-save","reward-details","result-library"}.All(n=>WorkshopSpatialUI.ElementContains(root,root.Q(n),WorkshopSpatialUI.ElementBounds(root,root.Q(n)).center)),"Expanded production results keep analysis scrolling and blueprint/reward/history actions reachable");CaptureMobile(s,"18-mobile-detailed-review");await Tap("result-details");await Frames(12);check(Vector3.Distance(viewPosition,s.rig.view.transform.position)<.001f&&Quaternion.Angle(viewRotation,s.rig.view.transform.rotation)<.02f,"Unified UI never takes over the tracked camera");
            int coins=s.progress.data.coins;await Tap("result-modify");await Until(()=>club.CanAssemble&&!s.IsTransferring,"Mobile retry did not restore assembly",12);await Frames(12);Header("returned assembly");
            check(table.Assembly.Active&&table.Flights.Count==0&&s.progress.data.coins==coins&&bench.PressureSlider.gameObject.activeInHierarchy&&cans.All(c=>c.gameObject.activeInHierarchy),"Retry restores the reusable design and leaves the full tool dock visible");CaptureMobile(s,"15-return-to-life-size-assembly");
        }
    }
}
#endif
