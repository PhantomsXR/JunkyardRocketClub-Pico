#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class WindowPlacementEvidence{public Vector3 head,assembly,window,scale;public Vector2 size;}
        static async Task VerifyWindowViewFit(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            const string hKey="JRC.XR.FOVPreview.H",vKey="JRC.XR.FOVPreview.V";
            bool hadH=EditorPrefs.HasKey(hKey),hadV=EditorPrefs.HasKey(vKey);float oldH=EditorPrefs.GetFloat(hKey,90),oldV=EditorPrefs.GetFloat(vKey,70),oldScale=s.progress.data.uiScale;
            var head=s.rig.view;var pose=new Pose(head.transform.position,head.transform.rotation);var projection=head.projectionMatrix;
            var table=ui.Surfaces.Where(p=>p.TableAligned).ToDictionary(p=>p,p=>(p.Size,p.Offset,p.Transform.localScale));
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWindowFov"));Directory.CreateDirectory(folder);
            var views=new List<XRUIFieldOfView.View>();
            bool Inside(Vector2 size,Vector3 center,Vector3 right,Vector3 up,IEnumerable<XRUIFieldOfView.View> eyes)
            {
                foreach(var eye in eyes)foreach(float x in new[]{-.5f,.5f})foreach(float y in new[]{-.5f,.5f})
                {
                    var p=center+right*(size.x*x)+up*(size.y*y);var clip=eye.projection*eye.view*new Vector4(p.x,p.y,p.z,1);
                    if(clip.w<=0||Mathf.Abs(clip.x/clip.w)>XRUIFieldOfView.SafeViewport+.0001f||Mathf.Abs(clip.y/clip.w)>XRUIFieldOfView.SafeViewport+.0001f)return false;
                }
                return true;
            }
            bool WindowInside(XRToolkitWorkshopUI.Surface window)
            {return XRUIFieldOfView.TryRead(head,views,out _)&&Inside(window.Size,window.Transform.position,window.Transform.TransformVector(Vector3.right/500),window.Transform.TransformVector(Vector3.up/500),views);}
            bool nativeInputTested=false;
            async Task Activate(string id)
            {
                if(Application.isFocused){await tap(id);nativeInputTested=true;}
                else{Press(id);await Frames(8);}
            }
            void Press(string id)
            {var button=ui.Buttons[id];typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});}
            try
            {
                Matrix4x4 Eye(float x)=>Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(new Vector3(x,0,0),Quaternion.identity,Vector3.one).inverse;
                var left=Matrix4x4.Frustum(-.0190219f,.018282f,-.00654382f,.0167711f,.0508f,100);
                var right=Matrix4x4.Frustum(-.0193191f,.0180656f,-.00659096f,.0167745f,.0508f,100);
                var stereo=new[]{new XRUIFieldOfView.View(left,Eye(-.032f)),new XRUIFieldOfView.View(right,Eye(.032f))};
                foreach(var guideTarget in new[]{new Vector3(0,1,.5f),new Vector3(0,-1,.5f),new Vector3(1,0,.5f),new Vector3(-1,0,.5f),new Vector3(0,0,-1)})
                {
                    bool cue=XRUIFieldOfView.TryWindowGuide(stereo,Pose.identity,guideTarget,out var at,out var arrow);
                    check(cue&&Inside(new Vector2(144,112),at,Vector3.right*(.024f/44),Vector3.up*(.024f/44),stereo)&&arrow.sqrMagnitude>.99f,"Complete central arrow and caption fit BOTH asymmetric eyes for target "+guideTarget);
                }
                check(!XRUIFieldOfView.TryWindowGuide(stereo,Pose.identity,new Vector3(0,0,.5f),out _,out _),"A window already in view needs no extra guidance");
                check(!XRUIFieldOfView.TryWindowGuide(Array.Empty<XRUIFieldOfView.View>(),Pose.identity,Vector3.up,out _,out _),"Unavailable projection data cannot place a misleading edge cue");
                var symmetric=Matrix4x4.Perspective(70,1,.05f,100);
                var eyes=new[]{new XRUIFieldOfView.View(symmetric,Eye(-.032f)),new XRUIFieldOfView.View(symmetric,Eye(.032f))};
                var picoGuide=new XRCenteredWindowGuide();picoGuide.Reset();
                var offscreenTarget=new Vector3(-1,0,.65f);
                var leftArrow=picoGuide.UpdateAim(offscreenTarget,.01f);
                var transitionArrow=picoGuide.UpdateAim(new Vector3(1,0,.65f),.01f);
                check(XRCenteredWindowGuide.LocalPosition==Vector3.forward*.65f&&leftArrow.x<-.9f&&transitionArrow.x<0,
                    "Pico's cue uses a fixed headset-local center and smooths changes in direction");
                var nearEdge=new Vector3(.33f,0,.65f);
                check(!picoGuide.UpdateVisibility(eyes,offscreenTarget,1)&&!picoGuide.UpdateVisibility(eyes,nearEdge,1.08f)&&
                    !picoGuide.UpdateVisibility(eyes,offscreenTarget,1.13f)&&picoGuide.UpdateVisibility(eyes,offscreenTarget,1.26f)&&
                    picoGuide.UpdateVisibility(eyes,nearEdge,1.3f)&&picoGuide.UpdateVisibility(null,nearEdge,1.31f),
                    "A transient frustum crossing or missing stereo sample cannot flicker Pico's guide");
                var insideTarget=new Vector3(.26f,0,.65f);
                check(picoGuide.UpdateVisibility(eyes,insideTarget,1.36f)&&!picoGuide.UpdateVisibility(eyes,insideTarget,1.49f),
                    "Pico hides the guide when the anchored window is stably back in view");
                float pixel=.32f*.82f*.7f/500;var center=new Vector3(0,-.10f,.48f);var authored=new Vector2(640,560);
                var fit=XRUIFieldOfView.FitWindowPose(stereo,center,Vector3.right*pixel,Vector3.up*pixel,authored,.012f/(44*pixel),true);
                check(fit.inside&&Inside(authored,fit.center,Vector3.right*pixel*fit.scale,Vector3.up*pixel*fit.scale,stereo),"Measured asymmetric native frusta fit all four corners of the FULL document in BOTH eyes");
                check(fit.center.y>center.y&&44*pixel*fit.scale>=.01199f,"Position fitting raises the low window before uniform scaling and retains direct-touch target size");
                check(!XRUIFieldOfView.Valid(Matrix4x4.zero),"Unavailable or invalid projection data cannot be mistaken for a real headset FOV");
                var invalid=left;invalid.m02=float.NaN;check(!XRUIFieldOfView.Valid(invalid),"Nonfinite lens offsets are rejected while the XR provider initializes");
                var offscreen=XRUIFieldOfView.FitWindowPose(stereo,new Vector3(5,0,.42f),Vector3.right*pixel,Vector3.up*pixel,authored,.8f,false);
                check(!offscreen.inside&&offscreen.scale==1&&offscreen.center==new Vector3(5,0,.42f),"A fixed off-gaze window is never dragged toward a moving head or silently squeezed");
                EditorPrefs.SetFloat(hKey,100);EditorPrefs.SetFloat(vKey,90);s.progress.data.uiScale=1;
                ui.OpenUtility("settings-open");await Frames(20);var window=ui.Popup;
                check(window.ViewFitSource=="Editor FOV simulation"&&window.Size==new Vector2(640,560)&&Vector3.Distance(window.Transform.localScale,window.AuthoredScale)<.00001f,"Wide FOV keeps the authored window size and explicitly identifies simulated data");
                ui.ClosePopover();await Frames(5);EditorPrefs.SetFloat(hKey,40.4f);EditorPrefs.SetFloat(vKey,25.6f);
                ui.OpenUtility("settings-open");await Frames(20);window=ui.Popup;
                File.WriteAllText(Path.Combine(folder,"fit-debug.txt"),"head="+head.transform.position+" headRotation="+head.transform.eulerAngles+" assembly="+s.Tabletop.Layout.assemblyAnchor.position+" window="+window.Transform.position+" rotation="+window.Transform.eulerAngles+" scale="+window.Transform.lossyScale+" size="+window.Size+" source="+window.ViewFitSource+" inside="+window.ViewFitInside+" cornerInside="+WindowInside(window));
                check(!window.ViewFitPending&&window.ViewFitInside&&WindowInside(window)&&window.Size==window.AuthoredSize,"The complete shared help document fits narrow FOV without shrinking its logical viewport");
                var assembly=s.Tabletop.Layout.assemblyAnchor.position;var toUser=Vector3.ProjectOnPlane(head.transform.position-assembly,Vector3.up).normalized;
                File.WriteAllText(Path.Combine(folder,"placement.json"),JsonUtility.ToJson(new WindowPlacementEvidence{head=head.transform.position,assembly=assembly,window=window.Transform.position,size=window.Size,scale=window.Transform.lossyScale},true));
                check(Vector3.Dot(window.Transform.position-assembly,toUser)>.02f&&window.Transform.position.y>=assembly.y+.2399f,"The window opens above the station on the user side of the assembly disk");
                check(Vector3.Distance(head.transform.position,window.Transform.position)<.60f&&Mathf.Abs(Vector3.Dot(window.Transform.right,Vector3.up))<.0001f,"The raised window stays in direct-touch reach and has no roll");
                CaptureUsabilityDetail(s,"01-raised-help",window.Transform.position,-window.Transform.forward*.46f,folder,40);
                var openingHead=new Pose(head.transform.position,head.transform.rotation);var anchorBeforeGuide=new Pose(window.Transform.position,window.Transform.rotation);
                head.transform.rotation=openingHead.rotation*Quaternion.Euler(-65,0,0);
                await Until(()=>ui.WindowGuide?.Visible==true,"Offscreen window did not show its guide",2);
                var guide=ui.WindowGuide;
                check(guide!=null&&guide.Visible&&guide.Passive&&guide.Targets.Count==0&&guide.Root.Query<Label>().ToList().Count==1&&guide.Root.Q<Label>("window-direction-caption").text==ClubLocale.Translate("向下看窗口"),"Looking away shows one readable direction caption and a passive arrow");
                check(!guide.Document.GetComponent<BoxCollider>().enabled&&!guide.Document.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>().enabled,"Window guidance cannot take the hand's UI interaction hotspot");
                check(WindowInside(guide)&&window.Transform.position==anchorBeforeGuide.position&&window.Transform.rotation==anchorBeforeGuide.rotation,"The edge cue fits the narrow view while the original window stays anchored");
                XRUIFieldOfView.TryRead(head,views,out _);
                foreach(var eye in views){var p=guide.Transform.position;var clip=eye.projection*eye.view*new Vector4(p.x,p.y,p.z,1);check(Mathf.Abs(clip.y/clip.w)<.06f,"The requested arrow sits near the vertical center, not the optical edge");}
                CaptureRokidMenuProjection(s,views[0],Path.Combine(folder,"04-window-edge-guide.png"));
                head.transform.SetPositionAndRotation(openingHead.position,openingHead.rotation);
                await Until(()=>!guide.Visible,"Finding the window did not hide its guide",2);
                var frozen=new Pose(window.Transform.position,window.Transform.rotation);var size=window.Size;var scale=window.Transform.localScale;
                head.transform.SetPositionAndRotation(pose.position+new Vector3(.12f,.04f,0),pose.rotation*Quaternion.Euler(8,18,0));await Frames(12);
                check(window.Size==size&&window.Transform.localScale==scale&&window.Transform.position==frozen.position&&Quaternion.Angle(window.Transform.rotation,frozen.rotation)<.001f,"Head motion never makes an open window follow, resize, or zoom");
                head.transform.SetPositionAndRotation(pose.position,pose.rotation);s.progress.data.uiScale=1.5f;ui.Refresh();await Frames(12);
                check(WindowInside(window)&&window.Transform.position==frozen.position&&window.Size==window.AuthoredSize&&window.Transform.lossyScale.y*44/500>=.01199f,"Explicit accessibility enlargement is fitted again at the fixed anchor without making buttons too small");
                await Activate("settings-tab-1");await Frames(15);var scroll=window.Root.Q<ScrollView>("modal-body");
                check(scroll!=null&&scroll.contentViewport.layout.height>180&&scroll.contentContainer.layout.height>scroll.contentViewport.layout.height,"The existing settings scroll region retains a usable viewport and exposes overflow");
                var button=ui.Buttons["settings-scale-1"];var target=scroll.contentContainer.WorldToLocal(button.LocalToWorld(button.contentRect.center));
                scroll.scrollOffset=new Vector2(0,Mathf.Clamp(target.y-scroll.contentViewport.layout.height*.5f,0,scroll.contentContainer.layout.height-scroll.contentViewport.layout.height));await Frames(6);var picked=button.panel.Pick(button.worldBound.center);
                File.WriteAllText(Path.Combine(folder,"picking.txt"),"picked="+picked?.name+"/"+picked?.GetType().Name+"\nbutton="+button.worldBound+"\nviewport="+scroll.contentViewport.worldBound+"\ncontent="+scroll.contentContainer.worldBound+"\noffset="+scroll.scrollOffset+"\nwindow="+window.Size+"\ndialog="+window.Root.Q("modal-dialog").worldBound+"\nroot="+window.Root.worldBound);
                check(picked==button||button.Contains(picked),"Picking still reaches the original button after FOV fitting and scrolling");
                var collider=window.Document.GetComponent<BoxCollider>();Physics.SyncTransforms();
                check(Mathf.Abs(collider.size.x-window.Size.x/500)<.00001f&&Mathf.Abs(collider.size.y-window.Size.y/500)<.00001f&&collider.bounds.Contains(ui.ButtonWorldPoint("settings-scale-1")),"The world collider and hit coordinates match the fitted document");
                check((bool)typeof(XRToolkitWorkshopUI).GetMethod("HitSurface",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ui,new object[]{window,ui.ButtonWorldPoint("settings-scale-1")}),"The native hand hit filter accepts the fitted and scrolled button");
                float previous=s.progress.data.uiScale;await Activate("settings-scale-1");await Frames(8);
                check(s.progress.data.uiScale!=previous,"The original settings action still executes after automatic FOV adaptation");
                ui.ClosePopover();await Frames(8);s.progress.data.uiScale=1;
                var native=ui.Window("视野验证",540,480);await Frames(20);
                check(native.ViewFitInside&&WindowInside(native)&&native.InputReady,"Native confirmations use the same fitting path and complete their original entrance animation");
                ui.ClosePopover();await Frames(15);
                foreach(string id in new[]{"collection-open","goal-open","club-journey","ranking-open","friends-open"})
                {
                    ui.OpenUtility(id);await Frames(20);var page=ui.Popup;
                    check(page!=null&&page.ViewFitInside&&WindowInside(page)&&page.Size==new Vector2(640,560),"The complete existing page fits narrow FOV without content reflow: "+id);
                    var footerButtons=page.Root.Query<Button>().ToList().Where(b=>HeightWorkshopUI.Visible(b)&&b.GetFirstAncestorOfType<ScrollView>()==null);
                    foreach(var footer in footerButtons){var r=AuditRect(page.Root,footer);check(r.xMin>=-1&&r.yMin>=-1&&r.xMax<=page.Size.x+1&&r.yMax<=page.Size.y+1,"Unscrolled action remains fully inside the document: "+id+"/"+footer.name);}
                    if(id=="collection-open")CaptureUsabilityDetail(s,"02-raised-blueprints",page.Transform.position,-page.Transform.forward*.46f,folder,40);
                    if(id=="friends-open")
                    {
                        await Activate("friends-host");await Frames(20);var leftColumn=page.Root.Q("friends-create-modes");var rightColumn=page.Root.Q("friends-create-details");
                        check(leftColumn!=null&&rightColumn!=null&&leftColumn.worldBound.xMax<=rightColumn.worldBound.xMin+.001f,"Room creation retains its left/right layout inside the fitted frame");
                        var modes=page.Root.Q<ScrollView>("modal-body");var last=ui.Buttons["friends-mode-ClassicBudget"];var local=modes.contentContainer.WorldToLocal(last.LocalToWorld(last.contentRect.center));
                        modes.scrollOffset=new Vector2(0,Mathf.Clamp(local.y-modes.contentViewport.layout.height*.5f,0,Mathf.Max(0,modes.contentContainer.layout.height-modes.contentViewport.layout.height)));await Frames(6);
                        var hit=last.panel.Pick(last.worldBound.center);check(hit==last||last.Contains(hit),"The last room-mode button remains reachable by the original scroll region in narrow FOV");
                    }
                    ui.ClosePopover();await Frames(12);
                }
                var tag=ui.Window("tooltip fixture",180,276,true);await Frames(15);
                check(tag.ViewFitSource==null&&tag.Size==new Vector2(276,180),"Contextual material tooltips are excluded from window fitting");ui.ClosePopover();await Frames(12);
                check(table.All(p=>p.Key.Size==p.Value.Item1&&p.Key.Offset==p.Value.Item2&&p.Key.Transform.localScale==p.Value.Item3),"Tabletop buttons, row offsets and rotation controls retain their authored geometry");
                check(head.projectionMatrix==projection,"Automatic fitting never writes the camera projection");
                var reportBefore=s.CurrentReport;var phaseBefore=s.phase;
                try
                {
                    typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,new FlightReport{flightId="raised-window-fixture",completed=true,peak=28.6f,duration=4.2f,launchMass=.273f,design=s.CaptureDesign()});
                    s.phase=SessionPhase.Result;ui.Refresh();await Until(()=>ui.ResultWindowOpen,"Raised settlement did not open",6);await Frames(25);
                    var result=ui.Result;check(result.Size==new Vector2(600,520)&&result.ViewFitInside&&WindowInside(result),"Solo settlement retains the complete authored layout inside the narrow FOV");
                    check(ui.Buttons.ContainsKey("result-edit")&&ui.Buttons.ContainsKey("result-save")&&ui.ResultScroll.contentViewport.layout.height>100,"Settlement retains its two original footer actions and a usable expanded flight-detail viewport");
                    var last=result.Root.Q<Label>("result-next");ui.ResultScroll.scrollOffset=new Vector2(0,Mathf.Max(0,ui.ResultScroll.contentContainer.layout.height-ui.ResultScroll.contentViewport.layout.height));await Frames(8);
                    check(last.worldBound.Overlaps(ui.ResultScroll.contentViewport.worldBound),"The last settlement section remains reachable by the original scroll area");
                    CaptureUsabilityDetail(s,"03-raised-settlement",result.Transform.position,-result.Transform.forward*.46f,folder,40);
                    await Activate("result-save");check(ui.Popup!=null&&ui.Popup.Size==new Vector2(640,560),"The original settlement save action still opens its complete existing dialog");ui.ClosePopover();await Frames(12);
                }
                finally{ui.ClosePopover();typeof(WorkshopSession).GetProperty("CurrentReport").SetValue(s,reportBefore);s.phase=phaseBefore;ui.Refresh();}
                void RoomCheck(bool ok,string text)
                {
                    check(ok,text);
                    if(text.StartsWith("Native MR result owns input"))
                    {var room=ui.RoomPhaseWindow;check(room.Size==room.AuthoredSize&&room.ViewFitInside&&WindowInside(room),"Full multiplayer result fits both eyes without reflow: "+text);}
                    if(text.StartsWith("Rules use the native")||text.StartsWith("Match-data view uses native")||text.StartsWith("Leave confirmation uses native"))
                    {var dialog=ui.Popup;check(dialog.Size==dialog.AuthoredSize&&dialog.ViewFitInside&&WindowInside(dialog),"Native room dialog retains its full content frame: "+dialog.Root.name);}
                }
                await VerifyMRRoomPhases(s,ui,RoomCheck,Activate);
                File.WriteAllText(Path.Combine(folder,"input-scope.json"),"{\"nativeFingertipTested\":"+(nativeInputTested?"true":"false")+",\"scope\":\"Editor layout, scroll reachability, picking, world collider and native hit filter; native fingertip dispatch requires OS focus\"}");
                File.WriteAllText(Path.Combine(folder,"fitted-window.json"),JsonUtility.ToJson(new Vector3(window.Size.x,window.Size.y,window.Transform.localScale.x),true));
            }
            finally
            {
                ui.ClosePopover();s.progress.data.uiScale=oldScale;head.transform.SetPositionAndRotation(pose.position,pose.rotation);
                if(hadH)EditorPrefs.SetFloat(hKey,oldH);else EditorPrefs.DeleteKey(hKey);if(hadV)EditorPrefs.SetFloat(vKey,oldV);else EditorPrefs.DeleteKey(vKey);
            }
        }
    }
}
#endif
