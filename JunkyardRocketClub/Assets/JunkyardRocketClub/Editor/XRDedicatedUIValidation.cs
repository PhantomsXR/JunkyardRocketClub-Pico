#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string DedicatedArmed="JRC.XR.DedicatedUIValidation";
        [InitializeOnLoadMethod]static void RegisterDedicatedUIValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(DedicatedArmed,false)){SessionState.SetBool(DedicatedArmed,false);EditorApplication.delayCall+=RunDedicatedUIValidation;}};}
        static void ValidateDedicatedUI(string id)=>ValidateToolkitUI(id);
        static async void RunDedicatedUIValidation()
        {
            var report=new CameraReport();WorkshopSession s=null;ClubProgress original=null;string originalData=null,save=null;bool existed=false,startupOnly=SessionState.GetBool("JRC.XR.StartupProfileOnly",false);
            string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityDedicatedXRUI"));Directory.CreateDirectory(output);
            void Save()=>File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);Save();}
            Application.LogCallback log=(m,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Workspace?.UI!=null&&UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial!=null,"Independent XR UI did not initialize",15);await Frames(15);
                s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var table=s.Tabletop;var club=s.heightWorkshop;var ui=table.Workspace.UI;var controller=table.Workspace.Controller;var rig=s.rig;
                await VerifyStartupProfile(s,Check);
                if(SessionState.GetBool("JRC.XR.StartupProfileOnly",false)){Check(report.errors.Count==0,"No runtime errors during staged MR startup");SessionState.SetBool("JRC.XR.StartupProfileOnly",false);report.passed=true;return;}
                original=s.progress;originalData=JsonUtility.ToJson(original.data);existed=File.Exists(original.SavePath);if(existed)save=File.ReadAllText(original.SavePath);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"dedicated-xr-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.progress.data.coins=500;s.progress.data.best=100;s.progress.data.goals=HeightCareerRules.Active.milestones.Count(m=>m.height<=100);
                s.ClearAssembly();controller.ChooseCategory(PartKind.Bottle);ui.RefreshNow();await Frames(8);
                if(SessionState.GetBool(SceneScaleSocketsValidation,false))await VerifySceneScalePhysics(s,Check);
                Check(club.UI==null&&!UnityEngine.Object.FindAnyObjectByType<HeightWorkshopUI>(),"Native XR boot never creates the mobile UI component or its UXML document");
                Check(UnityEngine.Object.FindObjectsByType<UIDocument>().All(d=>!d.gameObject.activeInHierarchy),"No active UI Toolkit document remains to intercept XR input");
                Check(ui.Surface.renderMode==RenderMode.WorldSpace&&ui.Surface.GetComponent<TrackedDeviceGraphicRaycaster>(),"Independent world-space uGUI uses the native tracked-device graphic raycaster");
                Check(!ui.Surface.GetComponentsInChildren<Collider>(true).Any()&&!UnityEngine.Object.FindAnyObjectByType<XRAnchoredUIPokeFilter>(),"The independent UI needs neither document colliders nor the previous custom poke filter");
                Check(EventSystem.current.currentInputModule is XRUIInputModule,"The active EventSystem uses Unity's native XR UI input module");
                Check(table.Layout.playSpaceAnchor&&table.Workspace.Tablet.IsChildOf(table.Layout.playSpaceAnchor),"UI follows the three-second palm placement anchor without moving the camera");
                await VerifyPaletteEditing(s,Check);
                if(SessionState.GetBool(WindowPolishValidation,false))await VerifyWindowFamily(s,Check);
                CheckSpatialSkin(s,Check);
                var modality=rig.NativeOrigin.GetComponent<XRInputModalityManager>();if(modality)modality.enabled=false;
                rig.NativeLeftHand.gameObject.SetActive(true);rig.NativeRightHand.gameObject.SetActive(false);if(rig.NativeLeft)rig.NativeLeft.gameObject.SetActive(false);if(rig.NativeRight)rig.NativeRight.gameObject.SetActive(false);
                foreach(var driver in rig.NativeOrigin.GetComponentsInChildren<TrackedPoseDriver>(true))driver.enabled=false;
                var tracking=new TrackingFixture{state=new XRLocalTrackingState{focused=true,leftHand=true}};rig.NativePresentation.TrackingSource=tracking;rig.NativePresentation.RefreshNow();
                var poke=rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();var near=rig.NativeLeftHand.GetComponentsInChildren<NearFarInteractor>(true).First();
                near.selectInput.inputSourceMode=XRInputButtonReader.InputSourceMode.ManualValue;near.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;near.selectInput.QueueManualState(false,0);
                rig.view.transform.SetPositionAndRotation(table.Layout.playSpaceAnchor.position+new Vector3(0,.55f,-.70f),Quaternion.LookRotation(new Vector3(0,-.55f,.70f)));
                Check(poke.enableUIInteraction&&!near.enableUIInteraction&&!near.enableFarCasting&&near.enableNearCasting,"Native index poke owns UI; near pinch owns objects; far casting remains disabled");
                if(SessionState.GetBool(MobileParityValidation,false))await VerifyMobileWindowEntries(s,Check);
                tracking.state=new XRLocalTrackingState{focused=false,leftHand=true};rig.NativePresentation.RefreshNow();await Frames(4);Check(!poke.enabled&&!near.enabled,"Tracking/focus loss disables native UI and object input");tracking.state=new XRLocalTrackingState{focused=true,leftHand=true};rig.NativePresentation.RefreshNow();await Frames(5);Check(poke.isActiveAndEnabled&&near.isActiveAndEnabled&&!near.enableFarCasting,"Tracking recovery restores only native near interaction");
                void MoveTip(Vector3 at){rig.NativeLeftHand.position+=at-poke.GetAttachTransform(null).position;Physics.SyncTransforms();}
                void Away(){MoveTip(Vector3.down*3);}
                async Task Tap(string id,bool fast=false)
                {
                    await Until(()=>ui.Buttons.TryGetValue(id,out var control)&&control&&control.gameObject.activeInHierarchy&&control.IsInteractable(),"XR button unavailable: "+id,6);
                    var button=ui.Buttons[id];var point=button.transform.position;var normal=-button.GetComponentInParent<Canvas>().transform.forward;int clicks=0;UnityAction counted=()=>clicks++;button.onClick.AddListener(counted);var trace=button.gameObject.AddComponent<XRDedicatedPointerTrace>();
                    // Let native XRI's 20-frame velocity history settle after
                    // the fixture teleports from its out-of-reach parking pose.
                    MoveTip(point+normal*.075f);Canvas.ForceUpdateCanvases();await Frames(24);
                    try
                    {
                        int count=fast?8:18;for(int i=0;i<=count;i++){MoveTip(point+normal*Mathf.Lerp(.06f,-.011f,i/(float)count));await Frames(fast?1:2);trace.Events.Add("step "+i+" distance="+Vector3.Dot(poke.GetAttachTransform(null).position-point,normal)+" strength="+poke.pokeStateData.Value.interactionStrength+" normal="+poke.pokeStateData.Value.axisNormal+" velocity="+poke.GetAttachPointVelocity()+" selecting="+TrackedDeviceGraphicRaycaster.IsPokeSelectingWithUI(poke));}
                        for(int i=1;i<=count;i++){MoveTip(point+normal*Mathf.Lerp(-.011f,.075f,i/(float)count));await Frames(fast?1:2);}await Frames(5);
                        File.WriteAllText(Path.Combine(output,"last-tap.txt"),id+" clicks="+clicks+" focus="+Application.isFocused+" pokeState="+poke.pokeStateData.Value.interactionStrength+" hover="+poke.isHoverActive+"\n"+string.Join("\n",trace.Events));
                        Check(clicks==1,"Native prefab fingertip activates "+id+" exactly once"+(fast?" while continuously moving":""));
                    }
                    finally{if(button)button.onClick.RemoveListener(counted);Away();await Frames(5);}
                }
                async Task Drag(string id,float from,float to)
                {
                    await Until(()=>ui.Sliders.TryGetValue(id,out var found)&&found&&found.gameObject.activeInHierarchy&&found.IsInteractable(),"XR slider unavailable: "+id,6);
                    var slider=ui.Sliders[id];var arc=slider as XRArcSlider;var area=arc?null:(RectTransform)slider.handleRect.parent;var normal=-slider.GetComponentInParent<Canvas>().transform.forward;
                    Vector3 At(float v)=>arc?arc.WorldPoint(v):area.TransformPoint(new Vector3(Mathf.Lerp(area.rect.xMin,area.rect.xMax,v),0,0));
                    MoveTip(At(from)+normal*.06f);await Frames(24);for(int i=0;i<=15;i++){MoveTip(At(from)+normal*Mathf.Lerp(.04f,-.004f,i/15f));await Frames(2);}
                    for(int i=0;i<=30;i++){MoveTip(At(Mathf.Lerp(from,to,i/30f))-normal*.004f);await Frames(2);}for(int i=0;i<=10;i++){MoveTip(At(to)+normal*Mathf.Lerp(-.004f,.06f,i/10f));await Frames(2);}Away();await Frames(6);
                    Check(Mathf.Abs(slider.value-to)<.10f,"Native fingertip drag updates "+id+" through uGUI pointer capture");
                }
                async Task GrabInstall(string id)
                {
                    var definition=s.shop.catalog.First(d=>d.id==id);controller.Inspect(definition);await Frames(5);await Tap("material-select");var token=table.Spatial.Materials.Tokens.Last();
                    void MoveNear(Vector3 p){rig.NativeLeftHand.position+=p-near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();}
                    MoveNear(token.GetComponent<BoxCollider>().bounds.center);await Frames(10);near.selectInput.QueueManualState(true,1);
                    await Until(()=>token.Grab.isSelected,"Native pinch did not grab "+id,6);Check(table.Spatial.Held==token,"Native near hand grabs the real "+id+" material");await Frames(8);
                    var target=controller.Targets().First(t=>t.key=="root");MoveNear(near.nearInteractionCaster.effectiveCastOrigin.position+target.position+table.Layout.playSpaceAnchor.right*.11f-token.transform.position);await Frames(18);
                    Check(!table.Spatial.SocketReady&&token.Grab.isSelected&&!token.ReleasedForSocket,"A held part outside the capture radius is guided without being installed: "+id);
                    MoveNear(near.nearInteractionCaster.effectiveCastOrigin.position+target.position+table.Layout.playSpaceAnchor.right*.045f-token.transform.position);await Frames(18);
                    Check(table.Spatial.SocketReady&&table.Spatial.Sockets.Any(p=>p.GetComponent<XRAssemblySocketCue>().Ready&&p.GetComponent<XRAssemblySocketCue>().GhostVisible),"A 4.5 cm approach shows a ready socket and matching part preview before release: "+id);
                    Check(table.Spatial.Sockets.All(p=>!p.CanSelect((IXRSelectInteractable)token.Grab))&&token.Grab.isSelected,"Native sockets do not take the aligned part from a hand that is still pinching: "+id);
                    if(SessionState.GetBool(SceneScaleSocketsValidation,false)){CaptureUsabilityDetail(s,"socket-ready-"+id,target.position,new Vector3(.25f,.22f,-.35f),ScaleSocketOutput,55);}
                    near.selectInput.QueueManualState(false,0);
                    await Until(()=>!table.Spatial.Materials.Tokens.Contains(token),"Released material did not install at its native socket: "+id,8);Away();await Frames(8);Check(s.parts.Any(p=>p.attached&&p.definition==definition),"Released "+id+" installs through the production assembly rules");
                }
                if(SessionState.GetBool(InteractionFixesValidation,false))
                {await VerifyInteractionFixes(s,Check,MoveTip,Away,(id,fast)=>Tap(id,fast),Drag,GrabInstall);Check(report.errors.Count==0,"No runtime errors across UI arbitration, exclusive rows, scaled native assembly and flight/replay");report.passed=true;return;}
                if(SessionState.GetBool(ParkSizeValidation,false))
                {await VerifyParkSize(s,Check,(id,fast)=>Tap(id,fast),Drag);Check(report.errors.Count==0,"No runtime errors during arena sizing and native near-hand validation");report.passed=true;return;}
                if(SessionState.GetBool(SpatialControlsValidation,false))
                {if(SessionState.GetBool(LaunchParkValidation,false))VerifyLaunchPark(s,Check);await VerifySpatialControls(s,Check,(id,fast)=>Tap(id,fast),Drag,MoveTip,Away);if(SessionState.GetBool(LaunchParkValidation,false))await VerifySharedPark(s,Check,(id,fast)=>Tap(id,fast));Check(report.errors.Count==0,"No runtime errors across the spatial controls flow");report.passed=true;return;}
                if(SessionState.GetBool("JRC.XR.DetachOnly",false))
                {s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(20);await VerifyNativeDockDetach(s,Check,(id,fast)=>Tap(id,fast),Away);Check(report.errors.Count==0,"No runtime errors during native quick detach");report.passed=true;return;}
                if(SessionState.GetBool("JRC.XR.UsabilityOnly",false))
                {await VerifyLooseMaterials(s,Check,Away,(id,fast)=>Tap(id,fast));Check(report.errors.Count==0,"No runtime errors during loose material physics and rearrangement");report.passed=true;return;}
                if(SessionState.GetBool("JRC.XR.CountdownOnly",false))
                {
                    controller.Inspect(s.shop.catalog.First(d=>d.id=="B01"));await Frames(6);var card=(RectTransform)ui.Popover.transform;
                    CaptureUsabilityDetail(s,"material-card-detail",card.TransformPoint(new Vector3(0,card.rect.height*.5f,0)),-card.forward*.32f+Vector3.up*.05f);controller.CancelSelection();
                    s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(20);controller.Primary();await Until(()=>club.CanAddPower,"Countdown fixture preparation",6);club.SetFill(.30f);club.SetPressure(32);await Frames(8);
                    controller.Primary();await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Countdown fixture mount",12);await Frames(8);controller.Primary();await Until(()=>s.phase==SessionPhase.Countdown&&table.Flights.Count>0,"Countdown fixture start",6);await Frames(5);
                    VerifyCountdownRing(s,Check);await Tap("countdown-cancel",true);await Until(()=>club.CanAddPower&&!s.IsTransferring,"Ring cancel did not restore preparation",12);Check(report.errors.Count==0,"No runtime errors during countdown ring visibility and native cancel");report.passed=true;return;
                }
                Away();await Frames(10);await VerifyRadialBefore(s,Check,MoveTip,Away,(id,fast)=>Tap(id,fast));
                if(SessionState.GetBool("JRC.XR.RadialLayoutOnly",false))
                {s.RestoreDesign(JunkyardRocketClub.Multiplayer.HeightMatchRules.Starter(s.shop.catalog));await Frames(20);await CaptureRadialEntrances(s,Check);Check(report.errors.Count==0,"No runtime errors across native radial layout, paging and animation transitions");report.passed=true;return;}
                CaptureDedicatedUI(s,"dedicated-xr-01-home");
                await Tap("dock-menu");await Tap("settings-open");Check(ui.PopoverOpen&&ui.Popover.transform.rotation!=ui.Surface.transform.rotation,"Utility popover has its own tilted canvas and matching native interaction plane");await Tap("popover-close");
                await Tap("dock-materials");await Tap("category-menu");await Tap("category-Bottle");await Tap("part-B01");Check(ui.MaterialPopover&&table.Spatial.Materials.Tokens.Count==0,"Material inspection opens a local card without spawning or installing");CaptureDedicatedUI(s,"dedicated-xr-03-material-popover");await Tap("material-select");Check(table.Spatial.Materials.Tokens.Count==1,"The explicit native Select action dispenses one real material");
                controller.Inspect(s.shop.catalog.First(d=>d.id=="F01"));await Frames(5);await Tap("quantity-2",true);await Tap("material-select");
                Check(table.Spatial.Materials.Tokens.Count==2&&table.Spatial.Materials.Tokens[1].AssemblyQuantity==2,"Multiple real-scale materials coexist and retain independent quantities");table.Spatial.Materials.Clear();controller.CancelSelection();
                var purchase=s.shop.catalog.First(d=>!d.starter&&s.progress.HasPartAccess(d)&&s.progress.UnlockPrice(d)<=s.progress.data.coins&&!s.progress.Owns(d));int coins=s.progress.data.coins;controller.Inspect(purchase);await Frames(5);await Tap("material-select");Check(s.progress.data.coins==coins&&table.Spatial.Materials.Tokens.Count==0,"An unowned material opens a finite purchase confirmation without spending or dispensing");await Tap("confirm");Check(s.progress.Owns(purchase)&&s.progress.data.coins==coins-s.progress.UnlockPrice(purchase),"Native XR purchase uses the existing permanent unlock economy");ui.ClosePopover();
                await VerifyLooseMaterials(s,Check,Away,(id,fast)=>Tap(id,fast));
                await GrabInstall("B01");await GrabInstall("P01");await GrabInstall("F01");if(SessionState.GetBool(UsabilityValidation,false)){await GrabInstall("N01");await Frames(8);VerifyAssemblySeams(s,Check);}Check(table.Assembly.Scale<=table.Layout.assemblyDisplayScale&&club.AssemblyReady,"The independent XR controller completes assembly within the configured display scale");await VerifyRadialAfter(s,Check,MoveTip,Away,tracking);
                await VerifyNativeDockDetach(s,Check,(id,fast)=>Tap(id,fast),Away);await GrabInstall("F01");
                var utilityPosition=ui.ButtonWorldPoint("settings-open");await Tap("primary");await Until(()=>club.CanAddPower,"Preparation did not open",6);await Frames(8);
                Check(Vector3.Distance(utilityPosition,ui.ButtonWorldPoint("settings-open"))<.001f,"The utility row stays aligned with home during preparation");
                if(SessionState.GetBool(SpatialValidation,false))
                {
                    Check(ui.Buttons.ContainsKey("pump")&&ui.Buttons.ContainsKey("vent")&&ui.Buttons.ContainsKey("gas-options"),"Power phase retains pumping, venting and gas experiments");
                    var thumb=ui.Sliders["water-slider"].handleRect.rect;Check(Mathf.Abs(thumb.width-thumb.height)<.5f,"Slider thumb stays circular after native cross-axis anchor stretching");
                }
                await Tap("fill");await Drag("water-slider",.3f/.85f,.55f);await Drag("pressure-slider",0,.60f);Check(club.PowerReady,"Native water and pressure sliders update the real preparation model");
                if(SessionState.GetBool(SpatialValidation,false)){Away();await Frames(8);CaptureDedicatedUI(s,"04-power");}
                await Tap("primary");await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Rocket did not reach the shared launch position",12);await Frames(8);await Tap("primary");await Until(()=>s.phase==SessionPhase.Countdown,"Countdown did not start",6);
                VerifyCountdownRing(s,Check);await Tap("countdown-cancel",true);await Until(()=>club.CanAddPower&&!s.IsTransferring,"Countdown cancel did not restore preparation",12);await Frames(8);
                club.SetFill(.30f);club.SetPressure(32);await Frames(8);await Tap("primary");await Until(()=>club.Step==HeightStep.Launch&&!s.IsTransferring,"Remount failed",12);await Frames(8);await Tap("primary");await Until(()=>s.phase==SessionPhase.Flying,"Flight did not start",8);
                await Until(()=>s.phase==SessionPhase.Result&&club.FlightCamera.ResultsReady&&table.Reviewing,"Flight did not reach review",55);await Frames(10);
                Check(table.Flights.Count>0&&s.LastReport!=null,"Miniature flight and production report remain available for review");await Tap("replay-toggle");Check(table.Playing,"XR playback uses the actual recorded flight");await Tap("replay-toggle");await Drag("replay-time",.2f,.7f);
                if(SessionState.GetBool(SpatialValidation,false)){Away();await Frames(8);CaptureDedicatedUI(s,"05-replay");}
                await Tap("result-save");Check(!table.Workspace.Keyboard.isOpen,"Opening a naming popover does not automatically focus or open the keyboard");
                var input=ui.Popover.GetComponentInChildren<TMPro.TMP_InputField>();var inputPoint=input.transform.position;var inputNormal=-ui.Popover.transform.forward;MoveTip(inputPoint+inputNormal*.075f);await Frames(24);for(int i=0;i<=18;i++){MoveTip(inputPoint+inputNormal*Mathf.Lerp(.06f,-.011f,i/18f));await Frames(2);}for(int i=1;i<=18;i++){MoveTip(inputPoint+inputNormal*Mathf.Lerp(-.011f,.075f,i/18f));await Frames(2);}Away();await Frames(5);Check(table.Workspace.Keyboard.isOpen,"Only an explicit native fingertip click opens the official XRI spatial keyboard");table.Workspace.ApplyKeyboardText("XR 近手蓝图");Check(input.text=="XR 近手蓝图","The native spatial keyboard writes to the independent TMP input field");table.Workspace.CloseKeyboard();
                await Tap("save-blueprint");Check(club.Library.Designs.Count==1&&club.Library.Designs[0].name=="XR 近手蓝图","The XR-only blueprint panel saves through the shared library service");await Tap("popover-close");
                await Tap("primary");await Until(()=>club.CanAssemble,"Result primary did not return to assembly",12);await Frames(8);Check(s.bottle&&table.Assembly.Scale<=table.Layout.assemblyDisplayScale,"Retry restores the reusable design within the configured display scale");
                CaptureDedicatedUI(s,"dedicated-xr-02-restored");
                if(SessionState.GetBool(SpatialValidation,false))
                {
                    var point=ui.ButtonWorldPoint("settings-open");await Tap("dock-menu");await Tap("settings-open");await Tap("transparency-toggle");
                    Check(s.progress.data.uiReduceTransparency&&ui.Surface.GetComponentsInChildren<XRSpatialUISurface>(true).Where(g=>g.name=="XR materials"||g.name=="XR utility dock").All(g=>g.color.a>.99f),"Reduce transparency switches shared surfaces to solid readable backplates");
                    await Tap("motion-toggle");Check(s.progress.data.uiReduceMotion,"Reduce motion is available and persisted through the existing save model");
                    await Tap("contrast-toggle");Check(s.progress.data.uiHighContrast,"High contrast remains available on the new skin");
                    await Tap("popover-close");Check(Vector3.Distance(point,ui.ButtonWorldPoint("settings-open"))<.001f,"Visual feedback and accessibility do not move the interaction plane");
                    CaptureDedicatedUI(s,"06-high-contrast");
                }
                Check(report.errors.Count==0,"No runtime errors across XR-only materials, near grabbing, preparation, launch, replay and blueprints");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                SessionState.SetBool("JRC.XR.StartupProfileOnly",false);
                if(s&&original!=null){s.progress=original;original.data=JsonUtility.FromJson<ClubSave>(originalData);if(existed)File.WriteAllText(original.SavePath,save);else if(File.Exists(original.SavePath))File.Delete(original.SavePath);}
                Application.logMessageReceived-=log;Save();
                if(SessionState.GetBool(MobileParityValidation,false)){Directory.CreateDirectory(MobileParityOutput);File.WriteAllText(Path.Combine(MobileParityOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(MobileParityValidation,false);}
                if(SessionState.GetBool(WindowPolishValidation,false)){Directory.CreateDirectory(WindowPolishOutput);File.WriteAllText(Path.Combine(WindowPolishOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(WindowPolishValidation,false);}
                if(SessionState.GetBool(SceneScaleSocketsValidation,false)){Directory.CreateDirectory(ScaleSocketOutput);File.WriteAllText(Path.Combine(ScaleSocketOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(SceneScaleSocketsValidation,false);}
                if(SessionState.GetBool(AdaptiveValidation,false)){Directory.CreateDirectory(AdaptiveOutput);File.WriteAllText(Path.Combine(AdaptiveOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(AdaptiveValidation,false);}
                if(SessionState.GetBool(InteractionFixesValidation,false)){Directory.CreateDirectory(InteractionFixesOutput);File.WriteAllText(Path.Combine(InteractionFixesOutput,"acceptance.json"),JsonUtility.ToJson(report,true));Directory.CreateDirectory(PresentationOutput);File.WriteAllText(Path.Combine(PresentationOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(InteractionFixesValidation,false);}
                if(!startupOnly){Directory.CreateDirectory(WorkflowOutput);File.WriteAllText(Path.Combine(WorkflowOutput,"acceptance.json"),JsonUtility.ToJson(report,true));if(Directory.Exists(SettlementOutput))File.WriteAllText(Path.Combine(SettlementOutput,"acceptance.json"),JsonUtility.ToJson(report,true));}
                else{var profileOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRStartupPerformance"));Directory.CreateDirectory(profileOutput);File.WriteAllText(Path.Combine(profileOutput,"acceptance.json"),JsonUtility.ToJson(report,true));}
                SessionState.SetBool("JRC.XR.DetachOnly",false);
                SessionState.SetBool("JRC.XR.UsabilityOnly",false);
                SessionState.SetBool("JRC.XR.CountdownOnly",false);
                SessionState.SetBool("JRC.XR.RadialLayoutOnly",false);
                if(SessionState.GetBool(SpatialControlsValidation,false)){Directory.CreateDirectory(SpatialControlsOutput);File.WriteAllText(Path.Combine(SpatialControlsOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(SpatialControlsValidation,false);}
                if(SessionState.GetBool(ParkSizeValidation,false)){Directory.CreateDirectory(ParkSizeOutput);File.WriteAllText(Path.Combine(ParkSizeOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(ParkSizeValidation,false);}
                SessionState.SetBool(LaunchParkValidation,false);
                SavePaletteRegression(report);
                SaveRadialRegression(report);
                if(SessionState.GetBool(UsabilityValidation,false)){Directory.CreateDirectory(UsabilityOutput);File.WriteAllText(Path.Combine(UsabilityOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(UsabilityValidation,false);}
                if(SessionState.GetBool(SpatialValidation,false)){Directory.CreateDirectory(SpatialOutput);File.WriteAllText(Path.Combine(SpatialOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(SpatialValidation,false);}
                busy=false;Write(new Job{id=SessionState.GetString(DedicatedArmed+".id","menu"),command="validate-xr-ui"},report.passed,report.failure??string.Join("\n",report.checks));EditorApplication.isPlaying=false;
            }
        }
    }
    public sealed class XRDedicatedPointerTrace:MonoBehaviour,IPointerEnterHandler,IPointerDownHandler,IPointerUpHandler,IPointerClickHandler
    {public readonly List<string> Events=new List<string>();public void OnPointerEnter(PointerEventData e)=>Events.Add("enter "+e.pointerId+" "+e.position);public void OnPointerDown(PointerEventData e)=>Events.Add("down "+e.pointerId+" "+e.position);public void OnPointerUp(PointerEventData e)=>Events.Add("up "+e.pointerId+" "+e.position);public void OnPointerClick(PointerEventData e)=>Events.Add("click "+e.pointerId+" "+e.position);}
}
#endif
