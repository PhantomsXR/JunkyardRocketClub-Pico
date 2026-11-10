#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string SpatialControlsValidation="JRC.XR.SpatialControlsValidation";
        static string SpatialControlsOutput=>SessionState.GetBool(LaunchParkValidation,false)?LaunchParkOutput:Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLessIsMore/SpatialControls"));
        static void ValidateSpatialControls(string id,bool detailOnly=false)
        {
            foreach(var flag in FreePlayValidationFlags)SessionState.SetBool(flag,false);
            SessionState.SetBool(SpatialControlsValidation,true);SessionState.SetBool(SpatialControlsValidation+".DetailOnly",detailOnly);ValidateDedicatedUI(id);
        }
        static async Task VerifySpatialControls(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap,Func<string,float,float,Task> drag,Action<Vector3> move,Action away)
        {
            Directory.CreateDirectory(SpatialControlsOutput);var table=s.Tabletop;var ui=table.Workspace.UI;var c=ui.Controller;var club=s.heightWorkshop;var frame=table.Layout.playSpaceAnchor;
            bool Live(string id)=>ui.Buttons.TryGetValue(id,out var b)&&b&&b.gameObject.activeInHierarchy&&b.IsInteractable();
            bool DockGone()=>!new[]{"primary","dock-detach","dock-materials","dock-menu"}.Any(Live);
            async Task Settle(){away();await Frames(40);}
            void Shot(string name)=>CaptureDedicatedUI(s,name,SpatialControlsOutput);
            await Settle();await tap("dock-materials",false);await Settle();
            var source=ui.Buttons["part-B01"];var normal=-source.GetComponentInParent<Canvas>().transform.forward;
            move(source.transform.position+normal*.075f);await Frames(24);move(source.transform.position+normal*.025f);await Frames(40);
            check(!ui.PopoverOpen,"Hover only highlights a material; the information tag requires an explicit native click");away();await Frames(8);
            int coins=s.progress.data.coins;await tap("part-B01",false);await Frames(5);
            var tether=ui.Popover.GetComponent<XRTagTether>();var tag=ui.Popover.GetComponentInChildren<XRPriceTagGraphic>();
            check(tether&&tag&&tether.Source==source.transform&&tether.Rope.positionCount==25,"Material click opens a price tag tethered to that exact item by a sampled curved line");
            var rope=tether.Rope;var midpoint=rope.GetPosition(12);check(midpoint.y<Vector3.Lerp(rope.GetPosition(0),rope.GetPosition(24),.5f).y-.007f,"The thin tether has a subtle rope-like sag without continuous decorative motion");
            check(((RectTransform)ui.Popover.transform).rect.width==276&&!ui.Popover.GetComponentInChildren<RawImage>()&&!ui.Popover.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="material-description"),"Quick material tag keeps only name, key metrics, info and take action");
            check(ui.DesktopUIVisible&&!c.InputBlocked&&table.Spatial.Materials.Tokens.Count==0&&coins==s.progress.data.coins,"Reading a tag leaves the source controls and physical assembly available without spending or dispensing");
            Shot("01-material-tag");var card=(RectTransform)ui.Popover.transform;CaptureUsabilityDetail(s,"01-material-tag-detail",card.position,-card.forward*.32f+Vector3.up*.05f,SpatialControlsOutput);
            await tap("part-B01",false);check(!ui.PopoverOpen,"Clicking the same source item closes its persistent tag");await Frames(12);
            await tap("part-B01",false);await tap("material-info",false);check(ui.Popover.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="material-description"),"Extended material text remains available through the explicit info action");
            await tap("material-info-back",false);await tap("material-select",false);check(table.Spatial.Materials.Tokens.Count==1,"Taking a material spawns the real physical part through the existing shared service");table.Spatial.Materials.Clear();
            c.Inspect(s.shop.catalog.First(d=>d.id=="F01"));await Settle();await tap("quantity-2",false);check(c.Quantity==2,"The compact tag's native quantity circles update the shared symmetry quantity");Shot("01-quantity-tag");await tap("material-select",false);check(table.Spatial.Materials.Tokens.Count==1&&table.Spatial.Materials.Tokens[0].AssemblyQuantity==2,"Taking from a quantity tag preserves its physical assembly count");table.Spatial.Materials.Clear();
            var purchase=s.shop.catalog.First(d=>!d.starter&&s.progress.HasPartAccess(d)&&s.progress.UnlockPrice(d)<=s.progress.data.coins&&!s.progress.Owns(d));coins=s.progress.data.coins;c.Inspect(purchase);await Settle();await tap("material-select",false);check(s.progress.data.coins==coins&&table.Spatial.Materials.Tokens.Count==0,"The new tag routes unowned materials to confirmation without premature spending or spawning");await tap("confirm",false);check(s.progress.Owns(purchase)&&s.progress.data.coins==coins-s.progress.UnlockPrice(purchase),"Native tag purchase retains the existing permanent material unlock economy");ui.ClosePopover();c.CancelSelection();
            if(!SessionState.GetBool(SpatialControlsValidation+".DetailOnly",false))
            {
            c.ChooseCategory(PartKind.Fin);await Settle();check(ui.MaterialPages>1,"Paging fixture uses the real multi-page material catalog");
            async Task Page(int direction)
            {
                string id=direction>0?"material-next":"material-previous",name=direction>0?"page-next":"page-previous";Task capture=null;var category=ui.Buttons["category-menu"].transform.position;var pager=ui.Buttons[id];
                async Task Record()
                {
                    var items=ui.Surface.GetComponentsInChildren<XRRadialReveal>().Where(r=>r.Paging).ToArray();var incoming=items.FirstOrDefault(r=>r.PageAppearing);var outgoing=items.FirstOrDefault(r=>!r.PageAppearing);
                    check(incoming&&outgoing&&items.All(r=>r.PageDirection==direction),"Native "+name+" starts paired incoming and inert outgoing item animations");
                    float initial=Vector3.Dot(incoming.transform.position-incoming.TargetPosition,frame.forward);
                    check(initial*direction<-.04f,"New items begin on the opposite side of the "+name+" travel direction");
                    var trace=new List<string>{"frame,incomingOffset,outgoingOffset,incomingAlpha,outgoingAlpha"};int n=0;bool oldMoved=false;string dir=Path.Combine(SpatialControlsOutput,name);Directory.CreateDirectory(dir);
                    while(incoming&&incoming.Paging||outgoing&&outgoing.Paging)
                    {
                        float old=outgoing?Vector3.Dot(outgoing.transform.position-outgoing.TargetPosition,frame.forward):0;oldMoved|=old*direction>.005f;
                        trace.Add(n+","+(incoming?Vector3.Dot(incoming.transform.position-incoming.TargetPosition,frame.forward):0)+","+old+","+(incoming?incoming.GetComponent<CanvasGroup>().alpha:0)+","+(outgoing?outgoing.GetComponent<CanvasGroup>().alpha:0));
                        if(n%4==0)CaptureDedicatedUI(s,"frame-"+n.ToString("D3"),dir,960,694);n++;await Frames(1);if(n>80)throw new Exception("Paging did not settle");
                    }
                    File.WriteAllLines(Path.Combine(dir,"motion.csv"),trace);check(oldMoved,"Old items travel in the requested "+name+" direction while fading out");
                    check(Vector3.Distance(category,ui.Buttons["category-menu"].transform.position)<.0001f&&ui.Buttons["category-menu"].GetComponentInParent<XRRadialReveal>().Ready,"Paging preserves the first category entry without replaying its entrance");
                }
                UnityAction record=()=>capture=Record();pager.onClick.AddListener(record);try{await tap(id,false);if(capture!=null)await capture;else throw new Exception("No native page click");}finally{if(pager)pager.onClick.RemoveListener(record);}await Settle();
            }
            await Page(1);check(ui.MaterialPage==1,"Native next page advances the current material page");await Page(-1);check(ui.MaterialPage==0,"Native previous page returns the material page");
            await tap("dock-menu",false);await Settle();await tap("settings-open",false);await Settle();
            check(ui.PopoverOpen&&!ui.DesktopUIVisible&&DockGone()&&!Live("category-menu"),"A functional popover animates the desktop dock and material ring away");Shot("02-functional-popover");
            await tap("popover-close",false);await Settle();check(ui.MaterialsExpanded&&ui.MenuExpanded&&Live("category-menu")&&Live("settings-open")&&Live("dock-menu"),"Closing a functional popover restores the previous material and menu layers");
            }
            s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Settle();await tap("primary",false);await Until(()=>club.CanAddPower,"Arc preparation stage unavailable",6);await Settle();
            var water=ui.Sliders["water-slider"] as XRArcSlider;var pressure=ui.Sliders["pressure-slider"] as XRArcSlider;
            check(water&&pressure&&!ui.PopoverOpen&&!ui.Buttons.ContainsKey("fill")&&!ui.Buttons.ContainsKey("pump")&&!ui.Buttons.ContainsKey("vent")&&!table.Spatial.PressureSlider,"Preparation uses two native arc sliders without a preparation popup or increment buttons");
            var center=table.Layout.assemblyAnchor.position;check(Vector3.Dot(water.WorldPoint(.5f)-center,frame.right)<-.18f&&Vector3.Dot(pressure.WorldPoint(.5f)-center,frame.right)>.18f&&Vector3.Dot(-water.transform.forward,frame.up)>.999f&&Vector3.Dot(-pressure.transform.forward,frame.up)>.999f,"Water arc lies flat on the assembly ring's left and pressure arc flat on its right");
            check(water.Radius*water.transform.lossyScale.x>.19f&&44*water.transform.lossyScale.x>=.028f,"Arc target bands retain at least 28 mm physical width for index interaction");
            await drag("water-slider",water.value,.36f);await drag("pressure-slider",pressure.value,.60f);check(club.PowerReady&&Mathf.Abs(s.fill-.306f)<.085f&&club.PreparedPressure>0,"Native curved index drags update real water and pressure continuously");Shot("03-flat-power-arcs");
            CaptureUsabilityDetail(s,"03-flat-arcs-detail",center,frame.rotation*new Vector3(0,.50f,-.10f),SpatialControlsOutput);
            if(SessionState.GetBool(SpatialControlsValidation+".DetailOnly",false))
            {
                var graphic=water.Arc;var arcView=s.rig.view;
                check(graphic.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(arcView,water.WorldPoint(.5f)),arcView)&&!graphic.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(arcView,center),arcView)&&!graphic.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(arcView,pressure.WorldPoint(.5f)),arcView),"Only the visible water arc band accepts input; its center and opposite pressure arc pass through");
                club.SetPressure(club.PressureLimit);await Frames(8);check(ui.Surface.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.name=="pressure-slider-title"&&t.text.Contains("危险")),"The minimal pressure readout preserves structural danger feedback");return;
            }
            await tap("dock-menu",false);await Settle();await tap("goal-open",false);check(ui.PopoverOpen&&ui.Buttons.Keys.Any(k=>k.StartsWith("gas-")),"Existing gas experiments remain reachable through the preparation menu");await tap("popover-close",false);await Settle();
            await tap("primary",false);await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Launch mounting failed",12);await Settle();
            await tap("primary",true);await Until(()=>s.phase==SessionPhase.Countdown,"Countdown failed",6);await Frames(10);
            var cancel=ui.Buttons["countdown-cancel"];var countdown=cancel.GetComponentInParent<Canvas>();
            check(!ui.DesktopUIVisible&&DockGone()&&!water.gameObject.activeInHierarchy&&!pressure.gameObject.activeInHierarchy,"Countdown animates all desktop buttons and both power arcs away");
            check(Vector3.ProjectOnPlane(countdown.transform.position-center,frame.up).magnitude<.002f&&Vector3.Dot(-countdown.transform.forward,frame.up)>.999f,"Countdown is inside the horizontal assembly ring, not the miniature launch pad");
            check(cancel.targetGraphic.color.a==0&&ui.Surface.GetComponentInChildren<XRRocketTurntable>().gameObject.activeInHierarchy,"The existing assembly ring holds the digits and an invisible native cancel target");
            Shot("04-countdown-assembly-ring");CaptureUsabilityDetail(s,"04-countdown-detail",countdown.transform.position,frame.rotation*new Vector3(0,.25f,-.32f),SpatialControlsOutput);
            await tap("countdown-cancel",true);await Until(()=>club.CanAddPower&&!s.IsTransferring,"Countdown cancel failed",12);await Settle();check(water.gameObject.activeInHierarchy&&Live("dock-menu"),"Cancelling countdown restores preparation controls");
            club.SetFill(.30f);club.SetPressure(32);await Frames(8);await tap("primary",false);await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Remount failed",12);await Settle();await tap("primary",true);
            await Until(()=>s.phase==SessionPhase.Flying,"Flight failed",8);check(!ui.DesktopUIVisible&&DockGone()&&!water.gameObject.activeInHierarchy,"Flight keeps all desktop action controls hidden");
            await Until(()=>s.phase==SessionPhase.Result&&club.FlightCamera.ResultsReady&&table.Reviewing,"Result review failed",55);await Settle();
            check(ui.ResultWindowOpen&&DockGone()&&Live("result-close"),"Flight result opens with the desktop dock hidden");Shot("05-compact-flight-result");if(SessionState.GetBool(LaunchParkValidation,false))ParkReplayFixture=table.Flights.First().Clip;
            await tap("replay-toggle",false);check(table.Playing,"Native result playback uses the recorded flight");await tap("replay-toggle",false);await drag("replay-time",.2f,.7f);
            await tap("result-close",false);await Settle();check(!ui.ResultWindowOpen&&Live("primary"),"Closing the result restores the desktop dock");await tap("primary",false);await Settle();check(ui.ResultWindowOpen&&DockGone(),"Desktop result action reopens the result and hides the dock again");
            await tap("result-save",false);check(!table.Workspace.Keyboard.isOpen&&DockGone(),"Blueprint naming preserves explicit focus and hides the desktop controls");await tap("popover-close",false);await Settle();check(ui.ResultWindowOpen&&Live("result-edit")&&DockGone(),"Closing a result child popover restores its result window, without exposing desktop controls");
            await tap("result-edit",false);await Until(()=>club.CanAssemble,"Return to assembly failed",12);await Settle();check(Live("dock-menu")&&s.bottle&&table.Assembly.Scale<=table.Layout.assemblyDisplayScale,"Return to edit restores fitted assembly and its desktop dock");
            var preview=XRFovPreviewWindow.Open();float h=preview.Horizontal,v=preview.Vertical;var camera=s.rig.view;var position=camera.transform.position;var rotation=camera.transform.rotation;float fov=camera.fieldOfView;var projection=camera.projectionMatrix;
            try
            {
                foreach(var angles in new[]{new Vector2(45,30),new Vector2(100,90)})
                {
                    preview.SetAngles(angles.x,angles.y);var rt=preview.PreviewFor(camera);var matrix=preview.PreviewProjection;
                    float measuredH=2*Mathf.Atan(1/matrix.m00)*Mathf.Rad2Deg,measuredV=2*Mathf.Atan(1/matrix.m11)*Mathf.Rad2Deg;
                    check(Mathf.Abs(measuredH-angles.x)<.01f&&Mathf.Abs(measuredV-angles.y)<.01f,"Editor observer projection matches independent horizontal/vertical FOV "+angles);
                    var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(SpatialControlsOutput,"fov-"+angles.x+"x"+angles.y+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=previous;
                }
                check(camera.transform.position==position&&camera.transform.rotation==rotation&&camera.fieldOfView==fov&&camera.projectionMatrix==projection,"Editor FOV simulation leaves the tracked camera's pose, FOV and projection unchanged");
            }
            finally{preview.SetAngles(h,v);preview.Close();}
        }
    }
}
#endif
