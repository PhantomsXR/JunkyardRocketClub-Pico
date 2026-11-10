#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string MobileArmed="JRC.XR.MobileMaterialValidation";
        static readonly string MobileOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityCleanWorkshop"));
        [Serializable]sealed class MobileReport
        {public bool passed,buildRun,headsetValidated;public string scene,failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        [InitializeOnLoadMethod]static void RegisterMobileMaterialValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(MobileArmed,false)){SessionState.SetBool(MobileArmed,false);EditorApplication.delayCall+=RunMobileMaterialValidation;}};}
        [MenuItem("Junkyard Rocket Club/XR Hologram/Validate reused mobile materials (no build)")]
        public static void ValidateMobileMenu()=>ValidateMobileUI("menu");
        static void ValidateMobileUI(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before isolated UI verification.");
            OpenAssemblyScene();SessionState.SetString("JRC.XR.MobileMaterialRunId",id);
            // Fixture fingertips/grips drive native interactors directly. Do not
            // run the mouse-driven simulator alongside them as a second user.
            SessionState.SetBool("JRC.XR.IsolatedNearValidation",true);
            SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);
            SessionState.SetBool(MobileArmed,true);EditorApplication.isPlaying=true;
        }
        static void CaptureMobile(WorkshopSession session,string name)
        {
            var go=new GameObject("Material UI evidence camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(session.rig.view);
            camera.stereoTargetEye=StereoTargetEyeMask.None;camera.enabled=false;var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            camera.transform.SetPositionAndRotation(new Vector3(0,1.60f,-.70f),Quaternion.LookRotation(new Vector3(0,-.48f,.75f)));
            var texture=new RenderTexture(1600,1100,24);camera.targetTexture=texture;var previous=RenderTexture.active;
            var renderers=session.rig.NativeOrigin.GetComponentsInChildren<Renderer>(true);var hidden=renderers.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in renderers)r.forceRenderingOff=true;
            try{camera.Render();RenderTexture.active=texture;var image=new Texture2D(1600,1100,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1100),0,0);image.Apply();File.WriteAllBytes(Path.Combine(MobileOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
            finally{for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=hidden[i];RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.Destroy(texture);UnityEngine.Object.Destroy(go);}
        }
        static async void RunMobileMaterialValidation()
        {
            busy=true;Directory.CreateDirectory(MobileOutput);var report=new MobileReport{scene=AssemblyScene};WorkshopSession s=null;ClubProgress original=null;string originalJson=null,originalSave=null;bool existed=false;XRDirectInteractor hand=null;GameObject uiFinger=null;IXRLocalTrackingSource nativeTracking=null;
            void Save()=>File.WriteAllText(Path.Combine(MobileOutput,"acceptance.json"),JsonUtility.ToJson(report,true));
            void Assert(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.checks.Add(message);Save();}
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);};Application.logMessageReceived+=log;
            try
            {
                var gameView=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));gameView.Focus();
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial?.Materials!=null,"XR material UI did not boot");
                s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();await Frames(12);var club=s.heightWorkshop;var ui=club.UI;var table=s.Tabletop;var root=ui.Document.rootVisualElement;var bench=table.Spatial;var dispenser=bench.Materials;
                original=s.progress;originalJson=JsonUtility.ToJson(original.data);existed=File.Exists(original.SavePath);if(existed)originalSave=File.ReadAllText(original.SavePath);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"xr-mobile-"+Guid.NewGuid().ToString("N")+".json"),true);
                s.progress.data.coins=50;s.progress.data.goals=2;s.progress.data.best=25;s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                var driver=s.rig.view.GetComponent<TrackedPoseDriver>();if(driver)driver.enabled=false;
                s.rig.view.transform.SetPositionAndRotation(new Vector3(0,1.68f,-.88f),Quaternion.LookRotation(new Vector3(0,-.40f,.88f)));
                await VerifyHandPresentation(s,Assert);
                nativeTracking=s.rig.NativePresentation.TrackingSource;
                s.rig.NativePresentation.TrackingSource=new TrackingFixture{state=new XRLocalTrackingState{focused=true}};s.rig.NativePresentation.RefreshNow();
                s.ClearAssembly();ui.CancelSelection();ui.ChooseCategory(PartKind.Bottle);await Frames(15);
                Assert(ui.Touch&&ui.XRMobileMaterials&&ui.Document.panelSettings.renderMode==PanelRenderMode.WorldSpace,"Production mobile presentation runs in the native world-space UIDocument");
                Assert(root==ui.Document.rootVisualElement,"Runtime callbacks and the rendered UI share the same live visual tree");
                Assert(ui.Document.visualTreeAsset==Resources.Load<VisualTreeAsset>("HeightWorkshop")&&root.styleSheets.Contains(Resources.Load<StyleSheet>("HeightWorkshopStyles")),"Actual shipped UXML and visual skin are reused");
                Assert(root.Q("category-menu")!=null&&root.Q<ScrollView>("part-browser").mode==ScrollViewMode.Horizontal&&root.Q("xr-reading")==null,"Phone category selector and horizontal browser replace the legacy long reading panel");
                Assert(root.Query<HeightIcon>().ToList().Any(i=>HeightWorkshopUI.Visible(i)),"Production icons remain visible");
                Assert(root.Q("goal-mobile")!=null&&HeightWorkshopUI.Visible(root.Q("goal-mobile")),"Late XR adaptation retains the phone experiment goal and status entry");
                Assert(!bench.Palette&&!bench.AssemblyControls&&!UnityEngine.Object.FindAnyObjectByType<XRHologramAppearance>(),"Runtime has no hologram palette, projection materials or duplicate assembly buttons");
                Assert(!table.Layout.projector&&!table.Layout.editPreview,"Authored stage has no hologram projector or preview objects");
                Assert(Vector3.Dot(ui.Document.transform.forward,Vector3.down)>.999f,"Production UI lies flat on the desk rather than facing the player as a floating panel");
                var materialBounds=WorkshopSpatialUI.ElementBounds(root,root.Q("selection-panel"));var utilityBounds=WorkshopSpatialUI.ElementBounds(root,root.Q("top-bar"));
                File.WriteAllText(Path.Combine(MobileOutput,"layout.txt"),"Materials "+materialBounds+"\nUtilities "+utilityBounds+"\n"+string.Join("\n",new[]{"points","ranking-open","collection-open","friends-open","settings-open","goal-mobile","part-context","modal-dialog"}.Select(n=>n+" "+WorkshopSpatialUI.ElementBounds(root,root.Q(n)))));
                Assert(utilityBounds.yMin>=materialBounds.yMax&&Mathf.Abs(utilityBounds.xMin-materialBounds.xMin)<1,"Existing utility row sits below materials and starts at their left edge");
                var nav=new[]{"points","ranking-open","collection-open","friends-open","settings-open"}.Select(n=>WorkshopSpatialUI.ElementBounds(root,root.Q(n))).ToArray();
                Assert(nav.All(b=>b.width>0)&&nav.Zip(nav.Skip(1),(a,b)=>a.xMax<=b.xMin).All(v=>v),"Coins, club, blueprints, friends and help retain order without overlapping");
                Assert(!HeightWorkshopUI.Visible(root.Q("undo"))&&!HeightWorkshopUI.Visible(root.Q("redo"))&&!ui.ActivateCommand("undo"),"XR exposes quick detach without undo or redo commands");
                // Rendering evidence uses an offscreen camera. Restore Game View focus
                // before sending native input, as required by the Unity input system.
                CaptureMobile(s,"00-layout");
                gameView.Focus();await Frames(6);
                // Exercise the native UIToolkit poke handler, not a Button callback proxy.
                var finger=uiFinger=new GameObject("Validation · UI Toolkit fingertip");var pokePoint=ui.ButtonWorldPoint("category-menu");var forward=ui.Document.transform.forward;
                var picked=root.panel.Pick(WorkshopSpatialUI.ElementBounds(root,root.Q("category-menu")).center);
                int down=0,up=0,clicked=0,hover=0;bool opened=false;
                var nativeTrace=new List<string>();
                root.RegisterCallback<PointerDownEvent>(e=>nativeTrace.Add("DOWN "+((VisualElement)e.target).name+" "+e.position+" type="+e.pointerType+" id="+e.pointerId+" frame="+Time.frameCount),TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(e=>nativeTrace.Add("UP "+((VisualElement)e.target).name+" "+e.position),TrickleDown.TrickleDown);
                root.RegisterCallback<ClickEvent>(e=>nativeTrace.Add("CLICK "+((VisualElement)e.target).name+" "+e.position+" type="+e.pointerType+" id="+e.pointerId+" frame="+Time.frameCount),TrickleDown.TrickleDown);
                root.Q<Button>("category-menu").RegisterCallback<PointerDownEvent>(_=>down++);root.Q<Button>("category-menu").RegisterCallback<PointerUpEvent>(_=>up++);root.Q<Button>("category-menu").clicked+=()=>clicked++;
                ui.Document.GetComponent<XRSimpleInteractable>().hoverEntered.AddListener(_=>hover++);
                finger.transform.SetPositionAndRotation(pokePoint-forward*.08f,ui.Document.transform.rotation);var poke=finger.AddComponent<XRPokeInteractor>();await Frames(6);var hits=new List<IXRInteractable>();int maxHits=0;float maxStrength=0;
                try{for(int n=0;n<=18;n++){finger.transform.position=pokePoint+forward*Mathf.Lerp(-.06f,-.001f,n/18f);Physics.SyncTransforms();await Frames(2);opened|=ui.MobileCategoryOpen;poke.GetValidTargets(hits);maxHits=Mathf.Max(maxHits,hits.Count);maxStrength=Mathf.Max(maxStrength,ui.Document.GetComponent<XRAnchoredUIPokeFilter>().pokeStateData.Value.interactionStrength);}await Frames(6);for(int n=0;n<=18;n++){finger.transform.position=pokePoint+forward*Mathf.Lerp(-.001f,-.06f,n/18f);Physics.SyncTransforms();await Frames(2);opened|=ui.MobileCategoryOpen;}await Frames(5);}
                finally{finger.transform.position=Vector3.down*10;Physics.SyncTransforms();}
                File.WriteAllLines(Path.Combine(MobileOutput,"native-poke-diagnostics.txt"),new[]{"Panel pick: "+picked?.name+" "+picked?.GetType().Name,"Pointer down/up/clicked: "+down+"/"+up+"/"+clicked,"Document hover: "+hover,"Opened during gesture: "+opened,"Focused window: "+EditorWindow.focusedWindow?.GetType().Name,"Document components: "+string.Join(",",ui.Document.GetComponents<Component>().Select(c=>c.GetType().Name)),"Doc transform: "+ui.Document.transform.position+" / "+ui.Document.transform.lossyScale,"Poke point: "+pokePoint,"Document colliders: "+string.Join(",",ui.Document.GetComponents<Collider>().Select(c=>c.bounds+" enabled="+c.enabled)),"Panel settings: "+EditorJsonUtility.ToJson(ui.Document.panelSettings),"Document settings: "+EditorJsonUtility.ToJson(ui.Document)});
                File.AppendAllLines(Path.Combine(MobileOutput,"native-poke-diagnostics.txt"),new[]{"Trace: "+string.Join("; ",nativeTrace),"Max poke strength: "+maxStrength,"Application focused: "+Application.isFocused,"Max valid targets: "+maxHits,"Attach point: "+poke.GetAttachTransform(null).position,"Overlap: "+string.Join(",",Physics.OverlapSphere(pokePoint,.04f,~0,QueryTriggerInteraction.Collide).Select(c=>c.name+" registered="+poke.interactionManager.TryGetInteractableForCollider(c,out _)))});
                CaptureMobile(s,"00-layout");Assert(ui.MobileCategoryOpen,"Native XRI fingertip poke activates the original UI Toolkit category button");
                Assert(ui.MobileCategoryOpen&&HeightWorkshopUI.Visible(root.Q("category-popover")),"Actual mobile category popover opens in the material surface");
                Assert(root.Q("categories").Query<Button>().ToList().All(b=>WorkshopSpatialUI.ElementContains(root,b,WorkshopSpatialUI.ElementBounds(root,b).center)),"All eight category targets fit the unclipped popover");
                ui.ActivateCommand("category-Bottle");await Frames(4);
                Assert(!ui.MobileCategoryOpen,"Choosing a category closes its shared popover");
                var bottle=s.shop.catalog.First(p=>p.id=="B02");int coins=s.progress.data.coins;
                var point=ui.ButtonWorldPoint("part-B02");var normal=ui.Document.transform.forward;
                ui.RayInput(new Ray(point-normal*.25f,normal),true,out _);await Frames(8);
                Assert(ui.Selected==bottle&&s.progress.data.coins==coins,"World-space pointer selects the real mobile material tile without a transaction");
                Assert(ui.XRMaterialPopoverOpen&&HeightWorkshopUI.Visible(root.Q("part-context"))&&!HeightWorkshopUI.Visible(root.Q("placement-bar")),"A material tap opens its local information popover instead of the mobile placement action bar");
                Assert(dispenser.Tokens.Count==0&&!s.bottle&&!ui.XRTargets().Any(),"Inspecting a material neither spawns nor installs it and exposes no assembly sockets");
                var infoBounds=WorkshopSpatialUI.ElementBounds(root,root.Q("part-context"));
                Assert(infoBounds.yMax<materialBounds.yMin&&infoBounds.width<materialBounds.width*.6f,"Material popover occupies a local area above the material row");
                await Frames(20);Assert(root.Q("part-context").resolvedStyle.opacity>.99f&&root.Q("part-tradeoff").resolvedStyle.opacity>.99f,"Information popover remains fully opaque across repeated workshop refreshes");CaptureMobile(s,"01-material-information-popover");
                bool AboveOwner(string popupName,string sourceName)
                {
                    var popup=WorkshopSpatialUI.ElementBounds(root,root.Q(popupName));var source=WorkshopSpatialUI.ElementBounds(root,root.Q(sourceName));var viewport=WorkshopSpatialUI.ElementBounds(root,root.Q("height-hud"));
                    float expected=Mathf.Clamp(source.center.x-popup.width*.5f,viewport.xMin+18,viewport.xMax-18-popup.width);
                    return Mathf.Abs(popup.xMin-expected)<2&&Mathf.Abs(popup.yMax-(source.yMin-20))<2&&popup.xMin>=viewport.xMin+17&&popup.xMax<=viewport.xMax-17&&popup.yMin>=viewport.yMin+17;
                }
                ui.ActivateCommand("part-B01");await Frames(20);
                Assert(AboveOwner("part-context","part-B01"),"Left-edge material popover anchors above its item while staying inside the table UI");
                float leftPopoverX=WorkshopSpatialUI.ElementBounds(root,root.Q("part-context")).xMin;
                ui.ActivateCommand("part-B04");await Frames(20);
                Assert(AboveOwner("part-context","part-B04"),"Right-side material popover anchors above the clicked item with edge clamping");
                float rightPopoverX=WorkshopSpatialUI.ElementBounds(root,root.Q("part-context")).xMin;
                Assert(rightPopoverX>leftPopoverX+200&&s.progress.data.coins==coins&&dispenser.Tokens.Count==0,"Switching material items moves the single popover without buying or dispensing anything");
                CaptureMobile(s,"08-right-item-popover");
                var raisedAction=ui.ButtonWorldPoint("install");
                ui.RayInput(new Ray(s.rig.view.transform.position,(raisedAction-s.rig.view.transform.position).normalized),true,out _);await Frames(20);
                Assert(ui.XRDialogOpen&&!ui.XRHasConfirmation&&s.progress.data.coins==coins&&AboveOwner("modal-dialog","part-B04"),"Editor camera ray hits the raised action at its rendered location and retains the material anchor");
                ui.CloseModal();await Frames(20);
                var anchorBrowser=root.Q<ScrollView>("part-browser");anchorBrowser.scrollOffset=new Vector2(100,0);await Frames(20);
                Assert(AboveOwner("part-context","part-B04")&&WorkshopSpatialUI.ElementBounds(root,root.Q("part-context")).xMin<rightPopoverX-10,"Open material popover follows its item as the horizontal list scrolls");
                ui.ActivateCommand("part-B03");await Frames(20);
                anchorBrowser.scrollOffset=new Vector2(anchorBrowser.horizontalScroller.highValue,0);await Frames(20);
                Assert(!ui.XRMaterialPopoverOpen&&!HeightWorkshopUI.Visible(root.Q("part-context")),"Scrolling the originating item completely out of view dismisses its orphaned popover");
                anchorBrowser.scrollOffset=Vector2.zero;ui.SelectFromPalette(bottle);await Frames(20);
                Assert(AboveOwner("part-context","part-B02")&&root.Query<VisualElement>("part-context").ToList().Count==1,"Reopening another item reuses one popover at that item's current location");
                CaptureMobile(s,"09-centre-item-popover");
                // Use a real native fingertip for the explicit selection action as well.
                gameView.Focus();await Frames(6);var chooseFinger=finger;point=ui.ButtonWorldPoint("install");normal=ui.Document.transform.forward;
                var selectTrace=new List<string>();root.Q<Button>("install").RegisterCallback<PointerDownEvent>(e=>selectTrace.Add("DOWN "+e.position));root.Q<Button>("install").RegisterCallback<ClickEvent>(e=>selectTrace.Add("CLICK "+e.position));
                Assert(point.y>ui.Document.transform.position.y+.035f,"Popover button hit point follows the raised 3D card instead of remaining on the desk");
                chooseFinger.transform.SetPositionAndRotation(point-normal*.08f,ui.Document.transform.rotation);await Frames(6);
                try{for(int n=0;n<=18;n++){chooseFinger.transform.position=point+normal*Mathf.Lerp(-.06f,-.001f,n/18f);Physics.SyncTransforms();await Frames(2);}await Frames(6);for(int n=0;n<=18;n++){chooseFinger.transform.position=point+normal*Mathf.Lerp(-.001f,-.06f,n/18f);Physics.SyncTransforms();await Frames(2);}await Frames(5);}
                finally{chooseFinger.transform.position=Vector3.down*10;Physics.SyncTransforms();}
                File.WriteAllLines(Path.Combine(MobileOutput,"native-select-diagnostics.txt"),new[]{"Point: "+point,"Tokens: "+dispenser.Tokens.Count,"Popover open: "+ui.XRMaterialPopoverOpen,"Selected: "+ui.Selected?.id,"Focus: "+EditorWindow.focusedWindow?.GetType().Name,"Trace: "+string.Join("; ",selectTrace),"Full pointer trace: "+string.Join("; ",nativeTrace)});
                Assert(dispenser.Tokens.Count==1&&!ui.XRMaterialPopoverOpen&&!s.bottle,"Native fingertip Select spawns exactly one desk material without installing it");
                Assert(ui.Document.GetComponent<BoxCollider>().bounds.size.y<.03f,"Closing the popover collapses its input volume so it cannot obstruct material grabbing");
                var token=dispenser.Tokens.Single();
                Assert(token.Definition==bottle&&!token.Projected&&!token.GetComponent<XRHologramAppearance>()&&token.Grab.enabled,"Selected material is a real original-material native XRI grab object");
                var pickupBounds=WorkshopArt.VisibleModelBounds(token.gameObject);var pickupSize=pickupBounds.size;
                Assert(Vector3.Distance(new Vector3(pickupBounds.center.x,pickupBounds.min.y,pickupBounds.center.z),dispenser.PickupPoint)<.005f,"Life-size material rests on the fixed desk pickup area");
                Assert(pickupBounds.size.y>.30f&&Mathf.Abs(pickupBounds.size.y-bottle.height)<.03f,"Bottle pickup uses the production metre dimensions instead of a 7.5 cm sample");
                Assert(token.GetComponent<BoxCollider>().bounds.Contains(pickupBounds.min)&&token.GetComponent<BoxCollider>().bounds.Contains(pickupBounds.max),"Pickup grab collider covers the full-size visual");
                await Frames(20);CaptureMobile(s,"02-physical-material-on-desk");
                hand=await VerifyAutomaticNearPickup(s,token,Assert);await Frames(8);
                Assert(bench.Held==token&&ui.XRTargets().Any(),"Native grabbing opens compatible 3D assembly sockets");
                var target=ui.XRTargets().First();hand.transform.position+=target.position-token.transform.position;Physics.SyncTransforms();await Frames(18);hand.selectInput.QueueManualState(false,0);
                await Until(()=>s.bottle&&s.bottle.definition==bottle,"Native socket release did not install the main bottle",8);await Frames(15);
                Assert(s.bottle&&dispenser.Tokens.Count==0&&!bench.Held,"Socket release installs the production bottle and consumes the temporary pickup object");
                var installedCopy=table.Assembly.DisplayRoot.Find("Assembly display · "+bottle.id);
                var installedBounds=WorkshopArt.VisibleModelBounds(installedCopy.gameObject);
                Assert(Vector3.Distance(installedBounds.size,pickupSize)<.005f,"Native installation keeps the exact pickup size without a scale jump");
                Assert(Vector3.Distance(installedCopy.position,target.position)<.005f,"Main bottle retains its real assembly origin at the released socket without jumping upward");
                Assert(Vector3.Distance(installedBounds.size,WorkshopArt.VisibleModelBounds(s.bottle.Visual.gameObject).size)<.005f,"Workbench assembly matches the production rocket at 1:1");
                var rootPosition=s.bottle.transform.position;
                Assert(Mathf.Abs(Vector3.Distance(table.Assembly.Map(rootPosition),table.Assembly.Map(rootPosition+Vector3.up)) - 1)<.001f,"Assembly socket mapping preserves a one metre offset at one metre");
                Assert(installedCopy.GetComponent<BoxCollider>().bounds.Contains(installedBounds.center),"Installed-part picking collider follows the life-size body");
                ui.SelectFromPalette(s.shop.catalog.First(p=>p.id=="B03"));await Frames(6);ui.ActivateCommand("install");await Frames(5);
                Assert(ui.XRHasConfirmation&&s.progress.data.coins==coins&&!s.progress.Owns(ui.Selected),"Unlock requires the existing permanent-purchase confirmation before any debit");
                var dialogBounds=WorkshopSpatialUI.ElementBounds(root,root.Q("modal-dialog"));
                Assert(dialogBounds.yMax<materialBounds.yMin&&dialogBounds.width<materialBounds.width*.6f&&root.Q("modal-layer").resolvedStyle.backgroundColor.a==0,"Purchase confirmation is a compact local popover above materials with no fullscreen shade");
                Assert(table.Assembly.DisplayRoot.gameObject.activeSelf&&dispenser.Tokens.Count==0,"Local purchase popover leaves the rocket visible and does not dispense a material");
                await Frames(20);Assert(AboveOwner("modal-dialog","part-B03"),"Purchase confirmation stays above its original material rather than above the inspector's unlock button");
                await Frames(20);CaptureMobile(s,"03-local-purchase-popover");
                ui.ActivateCommand("modal-confirm");await Frames(8);
                Assert(s.progress.Owns(ui.Selected)&&s.progress.data.coins==coins-35&&dispenser.Tokens.Count==0,"Purchase debits actual price once, grants permanent ownership and waits for explicit Select");
                Assert(!ui.ActivateCommand("modal-confirm")&&s.progress.data.coins==coins-35,"Closed confirmation cannot charge twice");
                ui.SelectFromPalette(s.shop.catalog.First(p=>p.id=="B04"));ui.ActivateCommand("install");await Frames(5);
                Assert(ui.XRDialogOpen&&!ui.XRHasConfirmation&&s.progress.data.coins==coins-35,"Insufficient funds uses the original information state without spending");ui.CloseModal();
                ui.SelectFromPalette(s.shop.catalog.First(p=>p.id=="B06"));ui.ActivateCommand("install");await Frames(5);
                Assert(ui.XRDialogOpen&&!ui.XRHasConfirmation&&s.progress.data.coins==coins-35,"Milestone lock explains the existing access rule without spending");ui.CloseModal();
                ui.ChooseCategory(PartKind.Fin);await Frames(7);var browser=root.Q<ScrollView>("part-browser");browser.scrollOffset=new Vector2(100,0);await Frames(3);float offset=browser.scrollOffset.x;
                ui.ChooseCategory(PartKind.Bottle);await Frames(5);ui.ChooseCategory(PartKind.Fin);await Frames(8);
                Assert(offset>0&&Mathf.Abs(browser.scrollOffset.x-offset)<2,"Horizontal material browser retains category scroll positions");
                var fin=s.shop.catalog.First(p=>p.id=="F01");ui.SelectFromPalette(fin);await Frames(5);ui.ActivateCommand("quantity-2");await Frames(4);ui.ActivateCommand("install");await Frames(8);
                token=dispenser.Tokens.Single();Assert(token.AssemblyQuantity==2&&!ui.XRDialogOpen,"Popover quantity controls preserve a two-fin assembly selection");
                hand.transform.position=token.transform.position;hand.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(8);
                Assert(bench.Held==token,"Native direct grab takes the actual selected fin pickup");
                ui.SelectFromPalette(bottle);ui.ChooseCategory(PartKind.Bottle);
                Assert(ui.Selected==fin,"Holding a material cannot silently switch its definition through the catalog");
                target=ui.XRTargets().First();bench.PreviewSocket(target.key);hand.transform.position=target.position;token.transform.position=target.position;Physics.SyncTransforms();await Frames(10);hand.EndManualInteraction();
                await Until(()=>s.parts.Count(p=>p.attached&&p.definition==fin)==2,"Native release did not install the selected two-fin group",8);await Frames(15);
                Assert(s.parts.Count(p=>p.attached&&p.definition==fin)==2&&dispenser.Tokens.Count==0,"Grab and socket installation preserve the selected symmetry count without auto-respawning a sample");
                ui.SelectInstance(s.parts.First(p=>p.attached&&p.definition==fin));await Frames(5);Assert(ui.QuickDetachSelected(),"Existing quick-detach action accepts the installed fin group");await Frames(8);
                Assert(s.parts.All(p=>!p.attached||p.definition!=fin)&&s.bottle&&s.progress.Owns(fin),"Quick detach removes the group while preserving the bottle and reusable ownership");
                ui.ChooseCategory(PartKind.Fin);ui.SelectFromPalette(fin);await Frames(5);ui.ActivateCommand("install");await Frames(8);
                Assert(dispenser.Tokens.Count==1&&s.progress.data.coins==coins-35,"Permanently owned material can be dispensed again without another charge");
                token=dispenser.Tokens.Single();hand.transform.position=token.transform.position;hand.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(6);hand.transform.position=new Vector3(-.50f,1.35f,-.2f);await Frames(6);hand.EndManualInteraction();
                await Until(()=>!bench.Held,"Invalid release did not return the pickup",8);
                var returnedBounds=WorkshopArt.VisibleModelBounds(token.gameObject);
                Assert(Vector3.Distance(new Vector3(returnedBounds.center.x,returnedBounds.min.y,returnedBounds.center.z),dispenser.PickupPoint)<.005f&&s.parts.All(p=>!p.attached||p.definition!=fin),"Releasing away from sockets rests the unchanged full-size material on the desk without installing it");
                ui.ActivateCommand("settings-open");await Frames(8);
                Assert(ui.XRDialogOpen&&dispenser.Tokens.All(t=>!t.gameObject.activeInHierarchy),"Help/settings open as a local popover and suspend pickup interaction");await Frames(20);
                Assert(AboveOwner("modal-dialog","settings-open"),"Utility popover opens above the utility button that was clicked");
                CaptureMobile(s,"10-utility-button-popover");
                ui.Information("Nested help page","The same utility origin is retained.");await Frames(20);
                Assert(AboveOwner("modal-dialog","settings-open"),"Nested popup content retains its original trigger instead of drifting toward internal buttons");
                ui.CloseModal();await Frames(8);
                Assert(token.gameObject.activeInHierarchy&&token.Grab.enabled,"Closing the local popover restores the unconsumed pickup");
                ui.SelectFromPalette(fin);await Frames(8);browser.scrollOffset=Vector2.zero;await Frames(3);await Frames(20);Assert(root.Q("quantities").Query<Button>().ToList().All(b=>WorkshopSpatialUI.ElementContains(root,b,WorkshopSpatialUI.ElementBounds(root,b).center)),"All symmetry quantities remain reachable outside the scrolling information body");CaptureMobile(s,"04-fin-quantity-popover");
                // Multiple explicit choices coexist, including repeated definitions with separate quantities.
                ui.CancelSelection();dispenser.Clear();await Frames(4);
                var multiple=new List<XRSpatialPartToken>();var homes=new List<Vector3>();int multiCoins=s.progress.data.coins;
                foreach(var choice in new[]{("B02",1),("F01",2),("P01",1),("F01",3)})
                {
                    var definition=s.shop.catalog.First(d=>d.id==choice.Item1);ui.ChooseCategory(definition.kind);ui.SelectFromPalette(definition);ui.XRSetQuantity(choice.Item2);await Frames(4);
                    Assert(dispenser.Tokens.Count==multiple.Count,"Inspecting the next material preserves every earlier desk pickup: "+choice.Item1);
                    ui.ActivateCommand("install");await Frames(10);
                    Assert(dispenser.Tokens.Count==multiple.Count+1&&multiple.All(t=>t&&dispenser.Tokens.Contains(t)),"Selecting appends a separate pickup without replacing earlier ones: "+choice.Item1);
                    var added=dispenser.Tokens.Last();multiple.Add(added);homes.Add(added.transform.position);
                }
                Assert(multiple[1]!=multiple[3]&&multiple[1].Definition==multiple[3].Definition&&multiple[1].AssemblyQuantity==2&&multiple[3].AssemblyQuantity==3,"Repeated fin choices keep independent two-fin and three-fin quantities");
                Assert(multiple.All(t=>t.gameObject.activeInHierarchy&&t.Grab.enabled)&&s.progress.data.coins==multiCoins,"All four owned materials coexist as grabbable objects without additional payment");
                Rect Footprint(XRSpatialPartToken item){var b=item.GetComponent<BoxCollider>().bounds;return Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z);}
                bool DeskClear()
                {
                    var items=dispenser.Tokens.ToArray();var area=dispenser.PickupArea;
                    for(int i=0;i<items.Length;i++)
                    {
                        var a=Footprint(items[i]);if(a.xMin<area.xMin-.001f||a.xMax>area.xMax+.001f||a.yMin<area.yMin-.001f||a.yMax>area.yMax+.001f)return false;
                        for(int j=i+1;j<items.Length;j++)if(a.Overlaps(Footprint(items[j])))return false;
                    }
                    return true;
                }
                Assert(DeskClear()&&multiple.Select((t,i)=>Vector3.Distance(t.transform.position,homes[i])<.001f).All(v=>v),"Life-size pickups occupy non-overlapping desk footprints without moving earlier objects");
                CaptureMobile(s,"07-multiple-materials-on-desk");
                token=multiple[1];hand.transform.position=token.transform.position;hand.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(10);
                Assert(bench.Held==token&&ui.Selected==token.Definition&&ui.XRMaterialQuantity==2,"Grabbing an earlier pickup restores its own material and quantity instead of the last catalog choice");
                await Until(()=>multiple.Where(t=>t!=token).All(t=>!t.Grab.enabled),"Another pickup stayed selectable while the assembly hand was occupied");
                Assert(multiple.Where(t=>t!=token).All(t=>t.gameObject.activeInHierarchy),"Other prepared materials stay visible while one is being assembled");
                target=ui.XRTargets().First();bench.PreviewSocket(target.key);hand.transform.position=target.position;token.transform.position=target.position;Physics.SyncTransforms();await Frames(10);hand.EndManualInteraction();
                await Until(()=>s.parts.Count(p=>p.attached&&p.definition==fin)==2&&dispenser.Tokens.Count==3,"Installing an earlier pickup did not preserve the other prepared materials",8);await Frames(12);
                Assert(multiple.Where(t=>t!=multiple[1]).All(t=>t&&dispenser.Tokens.Contains(t)&&t.gameObject.activeInHierarchy&&t.Grab.enabled),"Native socket installation consumes only the held pickup and keeps the other three ready");
                Assert(new[]{0,2,3}.All(i=>Vector3.Distance(multiple[i].transform.position,homes[i])<.001f),"Installing one material leaves every other material at its original desk position");
                ui.SelectFromPalette(fin);ui.XRSetQuantity(1);ui.ActivateCommand("install");await Frames(10);
                Assert(dispenser.Tokens.Count==4&&DeskClear(),"Freed desk space can accept another material without overlap");
                var nozzle=s.shop.catalog.First(d=>d.id=="P01");int attempts=0;
                while(attempts++<80&&dispenser.Dispense(nozzle)){}
                await Frames(10);var full=dispenser.Tokens.ToArray();var fullPositions=full.Select(t=>t.transform.position).ToArray();
                Assert(attempts<80&&DeskClear(),"Finite desk capacity stops adding full-size objects before they overlap or leave the work area");
                Assert(!dispenser.Dispense(nozzle)&&dispenser.Tokens.Count==full.Length&&full.All(t=>t&&dispenser.Tokens.Contains(t))&&s.progress.data.coins==multiCoins,"A full desk rejects only the new pickup, preserving every existing object and coin balance");
                Assert(full.Select((t,i)=>Vector3.Distance(t.transform.position,fullPositions[i])<.001f).All(v=>v),"A failed additional choice never reflows or replaces existing pickups");
                dispenser.Consume(full.Last());await Frames(4);Assert(dispenser.Dispense(nozzle),"Consuming one pickup releases its reserved desk space for reuse");await Frames(8);Assert(DeskClear(),"Reused desk space remains non-overlapping");
                // Small and large materials retain their own dimensions rather than sharing a normalized size.
                ui.CancelSelection();dispenser.Clear();
                foreach(var id in new[]{"B06","F02","P01"})
                {
                    var definition=s.shop.catalog.First(d=>d.id==id);var reference=new GameObject("Production dimension reference");
                    var expected=WorkshopArt.PartVisual(definition,reference.transform);var expectedSize=WorkshopArt.VisibleModelBounds(expected).size;
                    var checkObject=new GameObject("Full-size pickup check");var checkToken=checkObject.AddComponent<XRSpatialPartToken>();checkToken.Setup(bench,definition,dispenser.PickupPoint);
                    Assert(Vector3.Distance(WorkshopArt.VisibleModelBounds(checkObject).size,expectedSize)<.001f,"Pickup preserves original physical dimensions: "+id);
                    UnityEngine.Object.Destroy(checkObject);UnityEngine.Object.Destroy(reference);await Frames(3);
                }
                Assert(table.Assembly.Scale==1f,"Adding and removing parts never auto-fits the assembly to a miniature display volume");
                var bottleBeforeAddition=installedCopy.position;
                Assert(club.Install(s.shop.catalog.First(d=>d.id=="P01"),1),"Production nozzle installs for preparation and launch scale checks");await Frames(8);
                Assert(Vector3.Distance(installedCopy.position,bottleBeforeAddition)<.005f,"Adding a nozzle preserves the existing main-bottle position and scale");
                await VerifyPowerFlightReview(s,hand,uiFinger.GetComponent<XRPokeInteractor>(),Assert);
                Assert(report.errors.Count==0,"No runtime errors in material selection, life-size assembly, preparation and miniature launch");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();Debug.LogException(e);}
            finally
            {
                if(hand)UnityEngine.Object.Destroy(hand.gameObject);
                if(uiFinger)UnityEngine.Object.Destroy(uiFinger);
                if(s&&nativeTracking!=null){s.rig.NativePresentation.TrackingSource=nativeTracking;s.rig.NativePresentation.RefreshNow();}
                if(s&&original!=null){s.progress=original;original.data=JsonUtility.FromJson<ClubSave>(originalJson);if(existed)File.WriteAllText(original.SavePath,originalSave);else if(File.Exists(original.SavePath))File.Delete(original.SavePath);}
                Application.logMessageReceived-=log;Save();busy=false;
                Write(new Job{id=SessionState.GetString("JRC.XR.MobileMaterialRunId","menu"),command="validate-mobile-ui"},report.passed,report.failure??string.Join("\n",report.checks));
                EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
