#if UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyXRUIOverlappingEntry(WorkshopSession s,Action<bool,string> check)
        {
            var ui=s.heightWorkshop.UI;var rig=s.rig;var policy=rig.NativePresentation;
            var tracking=(TrackingFixture)policy.TrackingSource;
            var hand=rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();
            ui.CancelSelection();ui.CloseMobileCategories();ui.ChooseCategory(PartKind.Bottle);await Frames(10);
            var root=ui.Document.rootVisualElement;var button=root.Q<Button>("category-menu");
            var point=ui.ButtonWorldPoint("category-menu");var normal=-ui.Document.transform.forward;
            void Move(Vector3 at){rig.NativeLeftHand.position+=at-hand.GetAttachTransform(null).position;Physics.SyncTransforms();}
            var trace=new System.Collections.Generic.List<string>();
            var filter=ui.Document.GetComponent<XRAnchoredUIPokeFilter>();
            root.RegisterCallback<PointerDownEvent>(e=>trace.Add("DOWN "+((VisualElement)e.target).name+" "+e.pointerId),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>trace.Add("UP "+((VisualElement)e.target).name+" "+e.pointerId),TrickleDown.TrickleDown);
            void State(string stage)
            {
                var contacts=(System.Collections.IDictionary)typeof(XRAnchoredUIPokeFilter).GetField("contacts",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(filter);
                var c=contacts[hand];string value="none";
                if(c!=null){var t=c.GetType();var plane=(Transform)t.GetField("plane").GetValue(c);value="armed="+t.GetField("armed").GetValue(c)+" pressed="+t.GetField("pressed").GetValue(c)+" distance="+Vector3.Dot(hand.GetAttachTransform(null).position-plane.position,-plane.forward)+" native="+((UnityEngine.XR.Interaction.Toolkit.Filtering.XRPokeFilter)t.GetField("native").GetValue(c)).pokeStateData.Value.interactionStrength;}
                trace.Add(stage+" focused="+Application.isFocused+" "+value);
            }
            foreach(var document in UnityEngine.Object.FindObjectsByType<UIDocument>())
                trace.Add("DOCUMENT "+document.name+" mode="+document.panelSettings.renderMode+" order="+document.sortingOrder+" visible="+HeightWorkshopUI.Visible(document.rootVisualElement));
            foreach(var name in new[]{"category-menu","part-B01","ranking-open","collection-open","friends-open","settings-open","primary"})
            {
                var control=root.Q(name);if(control==null||!HeightWorkshopUI.Visible(control))continue;
                var p=ui.ButtonWorldPoint(name);var ray=new Ray(p+normal*.5f,-normal);
                var picked=root.panel.Pick(WorkshopSpatialUI.ElementBounds(root,control).center);
                var colliders=Physics.RaycastAll(ray,.7f,~0,QueryTriggerInteraction.Collide).OrderBy(h=>h.distance).Select(h=>h.collider.name+"/"+h.collider.GetType().Name+"@"+h.distance.ToString("F3"));
                trace.Add(name+" pick="+picked?.name+" enabled="+control.enabledInHierarchy+" colliders="+string.Join(",",colliders));
            }
            tracking.state=new XRLocalTrackingState{focused=false,leftHand=true};policy.RefreshNow();
            Move(point+normal*.004f);await Frames(4);
            tracking.state=new XRLocalTrackingState{focused=true,leftHand=true};policy.RefreshNow();await Frames(8);
            State("overlap entry");
            check(!ui.MobileCategoryOpen,"Tracking recovery over an already touched UI does not activate an unintended button");
            Move(point+normal*.025f);await Frames(8);
            State("lifted");
            trace.Add("hover feedback="+button.ClassListContains("xr-touch-hover")+" hovered="+string.Join(",",hand.interactablesHovered.Select(i=>i.transform.name)));
            for(int i=0;i<=12;i++){Move(point+normal*Mathf.Lerp(.025f,.004f,i/12f));await Frames(2);}State("pressed");
            for(int i=0;i<=12;i++){Move(point+normal*Mathf.Lerp(.004f,.025f,i/12f));await Frames(2);}
            trace.Add("category opened="+ui.MobileCategoryOpen);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(MobileOutput,"ui-occlusion-diagnostics.txt"),trace);
            check(ui.MobileCategoryOpen,"Lifting and retouching rearms a finger that first entered inside the document, without leaving the whole UI collider");
            check(!HeightWorkshopUI.Visible(root.Q("mobile-menu-dismiss")),"XR category popovers do not leave a full-document transparent input blocker");
            Move(Vector3.down*3);await Frames(5);
            var help=root.Q<Button>("settings-open");int helpClicks=0;Action helpClicked=()=>helpClicks++;help.clicked+=helpClicked;
            point=ui.ButtonWorldPoint("settings-open");
            try
            {
                Move(point+normal*.065f);await Frames(5);Move(point+normal*.025f);await Frames(5);
                check(help.ClassListContains("xr-touch-hover"),"Utility buttons highlight under the native fingertip while a category popover is open");
                for(int i=0;i<=12;i++){Move(point+normal*Mathf.Lerp(.025f,.004f,i/12f));await Frames(2);}
                for(int i=0;i<=12;i++){Move(point+normal*Mathf.Lerp(.004f,.025f,i/12f));await Frames(2);}
                check(helpClicks==1&&ui.XRDialogOpen,"Native fingertip activates a utility button through the former transparent category-dismiss layer");
            }
            finally{help.clicked-=helpClicked;Move(Vector3.down*3);await Frames(5);ui.CloseModal();ui.CloseMobileCategories();}
        }
        static async Task VerifyXRUIResponse(WorkshopSession s,Action<bool,string> check)
        {
            var ui=s.heightWorkshop.UI;var root=ui.Document.rootVisualElement;var rig=s.rig;
            var tracking=(TrackingFixture)rig.NativePresentation.TrackingSource;tracking.state=new XRLocalTrackingState{focused=true,leftHand=true,rightHand=true};rig.NativeRightHand.gameObject.SetActive(true);rig.NativePresentation.RefreshNow();
            foreach(var driver in rig.NativeRightHand.GetComponentsInChildren<TrackedPoseDriver>(true))driver.enabled=false;
            var left=rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();var right=rig.NativeRightHand.GetComponentsInChildren<XRPokeInteractor>(true).First();
            var surface=ui.Document.GetComponent<XRSimpleInteractable>();var filter=surface.GetComponent<XRAnchoredUIPokeFilter>();
            void Move(Transform group,XRPokeInteractor hand,Vector3 point){group.position+=point-hand.GetAttachTransform(null).position;Physics.SyncTransforms();}
            void Left(Vector3 p)=>Move(rig.NativeLeftHand,left,p);void Right(Vector3 p)=>Move(rig.NativeRightHand,right,p);
            ui.ChooseCategory(PartKind.Fin);ui.SelectFromPalette(s.shop.catalog.First(p=>p.id=="F01"));await Frames(22);CaptureMobile(s,"20-responsive-local-popover");await Frames(5);
            var button=root.Q<Button>("quantity-2");check(button!=null&&HeightWorkshopUI.Visible(button),"Raised quantity controls remain reachable for near-touch response testing");
            var point=ui.ButtonWorldPoint("quantity-2");ui.XRPokeSurface(point,out _,out var normal,out _);var before=point;
            int downs=0,clicks=0;var events=new System.Collections.Generic.List<string>();EventCallback<PointerUpEvent> released=e=>events.Add("up "+e.pointerId+" local="+e.localPosition+" pos="+e.position+" inside="+button.ContainsPoint(e.localPosition)+" "+e.target);button.RegisterCallback(released,TrickleDown.TrickleDown);EventCallback<PointerDownEvent> pressed=e=>{downs++;events.Add("down "+e.pointerId+" local="+e.localPosition+" pos="+e.position+" inside="+button.ContainsPoint(e.localPosition)+" "+e.target);};Action clicked=()=>clicks++;button.RegisterCallback(pressed,TrickleDown.TrickleDown);button.clicked+=clicked;
            try
            {
                Left(point+normal*.065f);Right(Vector3.down*3);await Frames(6);
                for(int i=0;i<=12;i++){Left(point+normal*Mathf.Lerp(.04f,.004f,i/12f));await Frames(2);}
                check(filter.Process((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)left,surface),"A shallow fingertip contact presses the raised native UI surface");
                int afterContact=downs;var rightPoint=ui.ButtonWorldPoint("part-F01");var flatNormal=-ui.Document.transform.forward;
                for(int i=0;i<28;i++){Left(point+normal*(.005f+Mathf.Sin(i*.9f)*.0015f));Right(rightPoint+flatNormal*.023f);await Frames(1);}
                check(filter.Process((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)left,surface)&&downs==afterContact&&downs==1,"Small fingertip tremor and a second hand on another plane do not release or repeat the first press");
                check(Vector3.Distance(before,ui.ButtonWorldPoint("quantity-2"))<.001f,"The raised button stays fixed while its press feedback is active");
                for(int i=0;i<=10;i++){Left(point+normal*Mathf.Lerp(.005f,.025f,i/10f));await Frames(2);}System.IO.File.WriteAllText(System.IO.Path.Combine(MobileOutput,"response-poke-diagnostics.txt"),"downs="+downs+" clicks="+clicks+" quantity="+ui.XRMaterialQuantity+" pressed="+filter.HasContact+" focused="+Application.isFocused+"\n"+string.Join("\n",events));await Until(()=>clicks==1,"Lifting after the held press did not click once",5);
                check(ui.XRMaterialQuantity==2&&clicks==1,"A deliberate lift completes one native quantity selection");
                Right(Vector3.down*3);await Frames(4);
                for(int press=0;press<3;press++)
                {
                    Left(point+normal*.035f);await Frames(3);
                    for(int i=0;i<7;i++){Left(point+normal*Mathf.Lerp(.035f,.004f,i/6f));await Frames(1);}
                    await Frames(2);for(int i=0;i<7;i++){Left(point+normal*Mathf.Lerp(.004f,.025f,i/6f));await Frames(1);}await Frames(3);
                }
                check(downs==4&&clicks==4,"Three quick successive near pokes produce three additional clicks without a global cooldown or missed taps");
                Left(point+normal*.065f);await Frames(5);
                for(int i=0;i<=6;i++){Left(point+normal*Mathf.Lerp(.065f,-.007f,i/6f));await Frames(1);}
                for(int i=1;i<=6;i++){Left(point+normal*Mathf.Lerp(-.007f,.065f,i/6f));await Frames(1);}
                await Frames(6);
                System.IO.File.WriteAllText(System.IO.Path.Combine(MobileOutput,"fast-poke-diagnostics.txt"),"downs="+downs+" clicks="+clicks+" focused="+Application.isFocused+"\n"+string.Join("\n",events));
                check(downs==5&&clicks==5,"A continuously moving fast fingertip completes one click without stationary fixture frames");
            }
            finally{button.UnregisterCallback(pressed,TrickleDown.TrickleDown);button.UnregisterCallback(released,TrickleDown.TrickleDown);button.clicked-=clicked;Left(Vector3.down*3);Right(Vector3.down*3);Physics.SyncTransforms();}
            ui.CancelSelection();s.Tabletop.Spatial.Materials.Clear();check(s.heightWorkshop.Install(s.shop.catalog.First(p=>p.id=="B01"),1)&&s.heightWorkshop.Install(s.shop.catalog.First(p=>p.id=="P01"),1),"Production assembly remains usable after repeated UI pokes");
            await Frames(3);check(ui.ActivateCommand("primary"),"Preparation command is enabled after assembly state propagation");await Until(()=>s.heightWorkshop.CanAddPower,"Preparation did not open",8);await Frames(8);
            s.heightWorkshop.SetFill(.46f,false);s.heightWorkshop.SetPressure(24,false);await Frames(2);
            check(root.Q<Label>("power-readout").text.Contains("24")&&root.Q<Label>("fill-readout").text.Contains("46"),"Programmatic water and pressure changes reach the UI within two frames instead of the old 100 ms poll");
        }
    }
}
#endif
