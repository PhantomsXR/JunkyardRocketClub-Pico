#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string RadialValidation="JRC.XR.RadialUIValidation";
        static readonly string RadialOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLessIsMore/UnityValidation"));
        static void ValidateRadialUI(string id)
        {SessionState.SetBool(SpatialValidation,false);SessionState.SetBool(PaletteValidation,false);SessionState.SetBool(RadialValidation,true);ValidateDedicatedUI(id);}
        static async Task VerifyRadialBefore(WorkshopSession s,Action<bool,string> check,Action<Vector3> move,Action away,Func<string,bool,Task> tap)
        {
            if(!SessionState.GetBool(RadialValidation,false))return;Directory.CreateDirectory(RadialOutput);var ui=s.Tabletop.Workspace.UI;var c=ui.Controller;
            check(!ui.MaterialsExpanded&&!ui.MenuExpanded&&!ui.Buttons["part-B01"].gameObject.activeInHierarchy&&!ui.Buttons["settings-open"].gameObject.activeInHierarchy,"Materials and outer menu are hidden by default, leaving only the assembly dock");
            await WaitForRadialEntrance(ui);
            var frame=s.Tabletop.Layout.playSpaceAnchor;var anchor=s.Tabletop.Layout.assemblyAnchor.position;
            var dock=new[]{"dock-detach","primary","dock-materials","dock-menu"}.Select(id=>Quaternion.Inverse(frame.rotation)*(ui.Buttons[id].transform.position-anchor)).ToArray();
            check(dock.All(p=>Mathf.Abs(new Vector2(p.x,p.z).magnitude-.205f)<.002f)&&dock.Zip(dock.Skip(1),(a,b)=>b.x>a.x).All(inOrder=>inOrder)&&dock[0].z-dock[1].z>.03f&&dock[3].z-dock[2].z>.03f,"The four dock controls wrap the rocket on a compact 72-degree, 20.5 cm fan instead of a straight row");
            CaptureDedicatedUI(s,"00-default-compact-dock",RadialOutput);
            var toggle=ui.Buttons["dock-materials"];var face=toggle.GetComponent<XRSpatialUISurface>();var toggleNormal=-toggle.GetComponentInParent<Canvas>().transform.forward;var transform=toggle.transform;
            var startScale=transform.localScale;var startPosition=transform.position;var camera=s.rig.view;
            var corner=((RectTransform)transform).TransformPoint(new Vector3(34,34,0));
            check(face.Circular&&!face.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(camera,corner),camera),"Circular buttons reject empty square corners instead of using oversized invisible hit boxes");
            move(transform.position+toggleNormal*.075f);await Frames(24);move(transform.position+toggleNormal*.03f);await Frames(16);
            check(face.Hover>.85f&&face.Press<.05f&&!ui.MaterialsExpanded,"Native fingertip hover highlights the circle without opening the material panel");CaptureDedicatedUI(s,"01-dock-hover-solid",RadialOutput);
            for(int i=0;i<=15;i++){move(transform.position+toggleNormal*Mathf.Lerp(.03f,-.008f,i/15f));await Frames(2);}await Frames(8);
            check(face.Press>.85f&&transform.localScale==startScale&&Vector3.Distance(transform.position,startPosition)<.0001f,"A native press drives shrink and wireframe feedback while the physical hit plane stays fixed");CaptureDedicatedUI(s,"02-dock-pressed-wire",RadialOutput);
            for(int i=0;i<=15;i++){move(transform.position+toggleNormal*Mathf.Lerp(-.008f,.075f,i/15f));await Frames(2);}away();await Frames(8);
            check(ui.MaterialsExpanded&&!ui.MenuExpanded,"Releasing one native press opens only the material ring");
            await WaitForRadialEntrance(ui);
            var parts=ui.Buttons.Where(p=>p.Key.StartsWith("part-",StringComparison.Ordinal)).Select(p=>p.Value).ToArray();
            check(parts.Length>0&&parts.Length<=5&&parts.All(p=>p.GetComponent<XRSpatialUISurface>().WhiteOutline&&p.GetComponentInChildren<XRSpatialUIIcon>()),"Material browsing shows at most five white-outline icon targets, with no long catalog cards");
            check(parts.All(p=>Mathf.Abs(Vector3.ProjectOnPlane(p.transform.position-s.Tabletop.Layout.assemblyAnchor.position,s.Tabletop.Layout.playSpaceAnchor.up).magnitude-.295f)<.002f),"Material icon planes form a 29.5 cm arc, separated from the dock by a 9 cm radial pitch");
            var controls=ui.Buttons.Values.Where(p=>p&&p.gameObject.activeInHierarchy&&p.GetComponent<XRSpatialUISurface>().Circular).ToArray();
            float Diameter(Button p)=>Mathf.Min(((RectTransform)p.transform).rect.width,((RectTransform)p.transform).rect.height)*p.transform.lossyScale.x;
            float minGap=float.PositiveInfinity;for(int i=0;i<controls.Length;i++)for(int j=i+1;j<controls.Length;j++)minGap=Mathf.Min(minGap,Vector3.Distance(controls[i].transform.position,controls[j].transform.position)-(Diameter(controls[i])+Diameter(controls[j]))*.5f);
            check(minGap>.012f&&controls.All(p=>Diameter(p)>=.022f),"Compact dock, category, materials and paging targets exceed 22 mm and retain at least 12 mm spacing for native touch");
            check(controls.All(p=>Vector3.Dot(-p.GetComponentInParent<Canvas>().transform.forward,frame.up)>.999f),"All visible radial button faces are horizontal and parallel to the placed work surface");
            var up=ui.Buttons["material-previous"];var down=ui.Buttons["material-next"];
            check(up.GetComponent<XRSpatialUISurface>().HalfCircle==1&&down.GetComponent<XRSpatialUISurface>().HalfCircle==-1&&up.GetComponentInChildren<XRSpatialUIIcon>().Symbol=="arrow-up"&&down.GetComponentInChildren<XRSpatialUIIcon>().Symbol=="arrow-down"&&up.transform.localPosition.y>down.transform.localPosition.y,"Paging uses upper and lower semicircles with matching up and down arrows");
            var upFace=up.GetComponent<XRSpatialUISurface>();var upRect=(RectTransform)up.transform;
            check(!upFace.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(camera,upRect.TransformPoint(new Vector3(34,16,0))),camera)&&upFace.IsRaycastLocationValid(RectTransformUtility.WorldToScreenPoint(camera,up.transform.position),camera),"Semicircle hit tests reject curved empty corners and retain the central fingertip target");
            var button=ui.Buttons["part-B01"];var normal=-button.GetComponentInParent<Canvas>().transform.forward;int coins=s.progress.data.coins;
            var trace=button.gameObject.AddComponent<XRDedicatedPointerTrace>();move(button.transform.position+normal*.04f);
            try{await Until(()=>ui.HoverPreviewOpen,"Native near hover did not open material details",4);}
            finally{File.WriteAllText(Path.Combine(RadialOutput,"hover-trace.txt"),"depth="+button.GetComponent<Image>().depth+" cull="+button.GetComponent<CanvasRenderer>().cull+" point="+button.transform.position+" normal="+normal+"\n"+string.Join("\n",trace.Events));}
            check(ui.MaterialPopover&&s.Tabletop.Spatial.Materials.Tokens.Count==0&&s.progress.data.coins==coins,"Hovering with a real native fingertip opens information without buying, spawning or installing");
            check(Vector3.Dot(ui.Popover.transform.position-button.transform.position,s.Tabletop.Layout.playSpaceAnchor.up)>.05f,"Material information appears above its own icon instead of at a fixed screen location");
            var select=ui.Buttons["material-select"];move(select.transform.position-select.GetComponentInParent<Canvas>().transform.forward*.04f);await Frames(30);
            check(ui.HoverPreviewOpen,"The hover popover stays open while the finger travels into its detail controls");away();await Until(()=>!ui.PopoverOpen,"Unattended hover preview did not close",4);
            check(!ui.PopoverOpen,"Leaving both the icon and popover dismisses the hover preview after its travel grace period");
            var original=s.shop.catalog;var copies=new System.Collections.Generic.List<RocketPartDefinition>();
            try
            {
                for(int i=0;i<108;i++){var d=UnityEngine.Object.Instantiate(original.First(p=>p.kind==PartKind.Bottle));d.id="RADIAL-"+i;copies.Add(d);}s.shop.catalog=original.Concat(copies).ToArray();c.ChooseCategory(PartKind.Bottle);await Frames(5);
                await WaitForRadialEntrance(ui);check(ui.MaterialPages>20&&ui.Buttons.Keys.Count(id=>id.StartsWith("part-",StringComparison.Ordinal))==5,"A catalog over 100 materials keeps live targets bounded to five");
                await tap("material-next",false);check(ui.MaterialPage==1,"Native index poke advances the icon arc to the next catalog page");
                check(ui.Buttons["category-menu"].GetComponentInParent<XRRadialReveal>().Ready,"Changing material pages keeps the first category entry visible and stationary");
                await tap("material-previous",false);check(ui.MaterialPage==0,"Native index poke on the upper semicircle returns to the previous material page");
                c.Inspect(copies.Last());await Frames(5);check(ui.MaterialPage==ui.MaterialPages-1&&ui.Buttons.ContainsKey("part-"+copies.Last().id),"Inspecting a distant catalog item resolves its actual page and local popover anchor");
            }
            finally{ui.ClosePopover();s.shop.catalog=original;foreach(var d in copies)UnityEngine.Object.Destroy(d);c.ChooseCategory(PartKind.Bottle);await Frames(5);}
            await tap("dock-menu",false);await WaitForRadialEntrance(ui);check(ui.MenuExpanded&&ui.MaterialsExpanded,"Opening the menu preserves the visible material layer and adds the next occupied layer");
            var menu=new[]{"points","ranking-open","collection-open","friends-open","settings-open","goal-open"}.Select(id=>ui.Buttons[id]).ToArray();
            check(menu.All(p=>Mathf.Abs(Vector3.ProjectOnPlane(p.transform.position-anchor,frame.up).magnitude-.385f)<.002f&&Vector3.Dot(-p.GetComponentInParent<Canvas>().transform.forward,frame.up)>.999f),"The outer menu uses the same horizontal surface orientation and a 38.5 cm radius, preserving 9 cm radial layer spacing");CaptureDedicatedUI(s,"03-menu-expanded",RadialOutput);
            await tap("dock-menu",false);check(!ui.MenuExpanded&&ui.MaterialsExpanded,"Closing the menu preserves the material layer");
            await tap("dock-materials",false);await tap("dock-menu",false);await WaitForRadialEntrance(ui);
            bool MenuAt(float radius)=>menu.All(p=>Mathf.Abs(Vector3.ProjectOnPlane(p.transform.position-anchor,frame.up).magnitude-radius)<.002f);
            check(ui.MenuExpanded&&!ui.MaterialsExpanded&&MenuAt(.295f),"When materials are hidden the menu occupies the vacant material layer instead of leaving an empty ring");CaptureDedicatedUI(s,"03-menu-nearest-free-layer",RadialOutput);
            await tap("dock-materials",false);await WaitForRadialEntrance(ui);
            check(ui.MenuExpanded&&ui.MaterialsExpanded&&MenuAt(.385f),"Opening materials while the menu is visible moves the menu outward by one layer");
            await tap("dock-materials",false);await WaitForRadialEntrance(ui);
            check(ui.MenuExpanded&&!ui.MaterialsExpanded&&MenuAt(.295f),"Closing materials smoothly reclaims the empty layer for the still-visible menu");
            await tap("dock-menu",false);check(!ui.MenuExpanded&&!ui.MaterialsExpanded,"Closing both toggles returns to the compact assembly dock");CaptureDedicatedUI(s,"01-empty-workspace",RadialOutput);
        }
        static async Task VerifyRadialAfter(WorkshopSession s,Action<bool,string> check,Action<Vector3> move,Action away,TrackingFixture tracking)
        {
            if(!SessionState.GetBool(RadialValidation,false))return;var table=s.Tabletop;var ui=table.Workspace.UI;var ring=ui.Turntable;
            var graphic=ring.GetComponent<XRTurntableGraphic>();var camera=s.rig.view;var camPosition=camera.transform.position;var camRotation=camera.transform.rotation;
            var originPosition=s.rig.NativeOrigin.transform.position;var originalRotation=s.bottle.transform.rotation;var originalPosition=s.bottle.transform.position;
            var screen=RectTransformUtility.WorldToScreenPoint(camera,graphic.transform.position);
            check(!graphic.IsRaycastLocationValid(screen,camera),"The ring centre is a real UI raycast hole, leaving the rocket free for near grabbing");
            var normal=-ring.GetComponentInParent<Canvas>().transform.forward;float before=table.Assembly.ViewYaw;
            move(ring.WorldPoint(180)+normal*.075f);await Frames(24);for(int i=0;i<=15;i++){move(ring.WorldPoint(180)+normal*Mathf.Lerp(.04f,-.004f,i/15f));await Frames(2);}
            check(ring.IsDragging,"A native index press captures the annular rotation control");
            for(int i=0;i<=36;i++){move(ring.WorldPoint(Mathf.Lerp(180,120,i/36f))-normal*.004f);await Frames(2);}
            for(int i=0;i<=10;i++){move(ring.WorldPoint(120)+normal*Mathf.Lerp(-.004f,.06f,i/10f));await Frames(2);}away();await Frames(6);
            float yaw=table.Assembly.ViewYaw;check(Mathf.Abs(Mathf.DeltaAngle(before,yaw)+60)<7,"Sliding the native fingertip through a 60-degree arc rotates the displayed rocket on its local Y axis");
            await Frames(20);check(!ring.IsDragging&&Mathf.Abs(Mathf.DeltaAngle(yaw,table.Assembly.ViewYaw))<.01f,"Lifting the finger releases capture and stops rotation without inertia");
            check(Vector3.Distance(originalPosition,s.bottle.transform.position)<.0001f&&Quaternion.Angle(originalRotation,s.bottle.transform.rotation)<.01f,"Turntable rotation changes presentation only; simulation pose and build parameters remain untouched");
            check(Vector3.Distance(camPosition,camera.transform.position)<.0001f&&Quaternion.Angle(camRotation,camera.transform.rotation)<.01f&&Vector3.Distance(originPosition,s.rig.NativeOrigin.transform.position)<.0001f,"The arc and turntable never move the tracked camera or XR Origin");
            var source=s.bottle.transform.position+Vector3.right*.1f;var mapped=table.Assembly.Map(source)-table.Assembly.Map(s.bottle.transform.position);
            check(Vector3.Distance(mapped,table.Assembly.Rotation*Vector3.right*.1f*table.Assembly.Scale)<.0001f,"Assembly socket mapping uses the same yaw and scale as the displayed rocket");
            move(ring.WorldPoint(180)+normal*.075f);await Frames(24);for(int i=0;i<=15;i++){move(ring.WorldPoint(180)+normal*Mathf.Lerp(.04f,-.004f,i/15f));await Frames(2);}check(ring.IsDragging,"A second native press can reacquire the ring");
            tracking.state=new XRLocalTrackingState{focused=false,leftHand=true};s.rig.NativePresentation.RefreshNow();await Frames(5);check(!ring.IsDragging,"Tracking or focus loss cancels an active rotation gesture");
            tracking.state=new XRLocalTrackingState{focused=true,leftHand=true};s.rig.NativePresentation.RefreshNow();away();await Frames(8);
            if(ui.MaterialsExpanded)ui.ToggleMaterials();await WaitForRadialEntrance(ui);CaptureDedicatedUI(s,"04-assembled-compact-dock",RadialOutput);
            ui.ToggleMaterials();await WaitForRadialEntrance(ui);
            CaptureDedicatedUI(s,"02-assembled-rocket",RadialOutput);
            ui.Controller.ChooseCategory(PartKind.Weight);check(ui.Buttons["category-menu"].GetComponentInParent<XRRadialReveal>().Ready&&ui.Buttons.Where(p=>p.Key.StartsWith("part-",StringComparison.Ordinal)).Any(p=>p.Value.GetComponentInParent<XRRadialReveal>().Playing),"Changing categories keeps the first entry fixed while new material options animate in");await WaitForRadialEntrance(ui);CaptureDedicatedUI(s,"04-two-materials-centered",RadialOutput);
            ui.Controller.ChooseCategory(PartKind.Nozzle);await WaitForRadialEntrance(ui);CaptureDedicatedUI(s,"05-four-materials-centered",RadialOutput);
            ui.Controller.ChooseCategory(PartKind.Fin);await WaitForRadialEntrance(ui);
            var icon=ui.Buttons["part-F01"];move(icon.transform.position-icon.GetComponentInParent<Canvas>().transform.forward*.04f);await Until(()=>ui.HoverPreviewOpen,"Assembled material hover preview did not open",4);CaptureDedicatedUI(s,"03-material-hover",RadialOutput);away();await Until(()=>!ui.PopoverOpen,"Hover preview did not release the assembled workspace",4);
            await CaptureRadialEntrances(s,check);
        }
        static Task WaitForRadialEntrance(XRWorkshopUI ui)=>Until(()=>ui.Surface.GetComponentsInChildren<XRRadialReveal>().All(r=>r.Ready),"Radial entrance did not settle",5);
        [Serializable]sealed class RevealFrame {public string file;public float time;public int visible,interactive;}
        [Serializable]sealed class RevealMovie {public RevealFrame[] frames;public float[] firstVisible;public float settledAt;}
        static async Task CaptureRadialEntrances(WorkshopSession s,Action<bool,string> check)
        {
            var ui=s.Tabletop.Workspace.UI;
            async Task Record(string name,string first,bool fixedFirst=false)
            {
                string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLessIsMore/Reveal/"+name));Directory.CreateDirectory(output);
                var root=ui.Buttons[first].GetComponentInParent<XRRadialReveal>().transform.parent;var items=root.GetComponentsInChildren<XRRadialReveal>();
                var frames=new System.Collections.Generic.List<RevealFrame>();float start=Time.unscaledTime,settled=-1;var firstVisible=Enumerable.Repeat(-1f,items.Length).ToArray();var fixedPosition=items[0].transform.position;bool stayedFixed=true;
                do
                {
                    string file="frame-"+frames.Count.ToString("D3");float time=Time.unscaledTime-start;
                    CaptureDedicatedUI(s,file,output,900,650);frames.Add(new RevealFrame{file=file+".png",time=time,visible=items.Count(r=>r.GetComponent<CanvasGroup>().alpha>.05f),interactive=items.Count(r=>r.Ready)});
                    for(int i=0;i<items.Length;i++)if(firstVisible[i]<0&&items[i].GetComponent<CanvasGroup>().alpha>.05f)firstVisible[i]=time;
                    if(settled<0&&items.All(r=>r.Ready))settled=time;
                    stayedFixed&=items[0].Ready&&Vector3.Distance(fixedPosition,items[0].transform.position)<.0001f;
                    await Frames(1);
                }while(Time.unscaledTime-start<1f);
                await WaitForRadialEntrance(ui);CaptureDedicatedUI(s,"settled",output,900,650);
                check(firstVisible.All(t=>t>=0)&&firstVisible.Zip(firstVisible.Skip(1),(a,b)=>b>a).All(v=>v)&&settled>0&&settled<.85f&&frames.Max(f=>f.visible-f.interactive)>1,"The "+name+" fan enters in a left-to-right cascade with overlapping soft arrivals and settles within 850 ms");
                if(fixedFirst)check(stayedFixed,"The first category entry stays fully visible and stationary throughout "+name+" while material options retain their animation");
                File.WriteAllText(Path.Combine(output,"frames.json"),JsonUtility.ToJson(new RevealMovie{frames=frames.ToArray(),firstVisible=firstVisible,settledAt=settled},true));
            }
            async Task RecordExit(string name,string first,Action close)
            {
                string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLessIsMore/Reveal/"+name));Directory.CreateDirectory(output);
                var root=ui.Buttons[first].GetComponentInParent<XRRadialReveal>().transform.parent;var items=root.GetComponentsInChildren<XRRadialReveal>();var frames=new System.Collections.Generic.List<RevealFrame>();
                close();check(root.gameObject.activeInHierarchy&&items.All(r=>!r.GetComponent<CanvasGroup>().blocksRaycasts),"Closing "+name+" immediately disables interaction while preserving the visible exit animation");
                float start=Time.unscaledTime,settled=-1;bool faded=false;
                do
                {
                    string file="frame-"+frames.Count.ToString("D3");float time=Time.unscaledTime-start;
                    CaptureDedicatedUI(s,file,output,900,650);frames.Add(new RevealFrame{file=file+".png",time=time,visible=items.Count(r=>r.GetComponent<CanvasGroup>().alpha>.05f),interactive=items.Count(r=>r.Ready)});
                    faded|=items.Any(r=>r.GetComponent<CanvasGroup>().alpha>0&&r.GetComponent<CanvasGroup>().alpha<1);
                    if(settled<0&&items.All(r=>r.Hidden))settled=time;
                    await Frames(1);
                }while(Time.unscaledTime-start<.5f);
                check(faded&&!root.gameObject.activeInHierarchy&&settled>0&&settled<.4f,"The "+name+" layer fades and slides out before deactivation, finishing in under 400 ms");
                File.WriteAllText(Path.Combine(output,"frames.json"),JsonUtility.ToJson(new RevealMovie{frames=frames.ToArray(),firstVisible=Array.Empty<float>(),settledAt=settled},true));CaptureDedicatedUI(s,"settled",output,900,650);
            }
            if(ui.MaterialsExpanded)ui.ToggleMaterials();await WaitForRadialEntrance(ui);ui.ToggleMaterials();await Record("materials","category-menu");
            ui.Controller.ChooseCategory(PartKind.Fin);await WaitForRadialEntrance(ui);ui.ChangeMaterialPage(1);await Record("material-page","category-menu",true);
            ui.Controller.ChooseCategory(PartKind.Nozzle);await Record("material-category","category-menu",true);ui.Controller.ChooseCategory(PartKind.Fin);await WaitForRadialEntrance(ui);
            await RecordExit("materials-exit","category-menu",ui.ToggleMaterials);ui.ToggleMaterials();await WaitForRadialEntrance(ui);
            ui.ToggleMenu();await Record("menu","points");await RecordExit("menu-exit","points",ui.ToggleMenu);ui.ToggleMaterials();await WaitForRadialEntrance(ui);
            ui.ToggleMenu();await Record("menu-inner","points");await RecordExit("menu-inner-exit","points",ui.ToggleMenu);
            ui.ToggleMenu();await WaitForRadialEntrance(ui);ui.ToggleMenu();await Frames(3);ui.ToggleMenu();await WaitForRadialEntrance(ui);
            check(ui.MenuExpanded&&ui.Surface.GetComponentsInChildren<XRRadialReveal>().All(r=>r.Ready),"Reopening during an exit resumes smoothly and restores every hit target");ui.ToggleMenu();await WaitForRadialEntrance(ui);
        }
        static void SaveRadialRegression(CameraReport report)
        {if(!SessionState.GetBool(RadialValidation,false))return;Directory.CreateDirectory(RadialOutput);File.WriteAllText(Path.Combine(RadialOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(RadialValidation,false);}
        static async Task VerifyNativeDockDetach(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap,Action away)
        {
            Directory.CreateDirectory(RadialOutput);var table=s.Tabletop;var ui=table.Workspace.UI;var near=s.rig.NativeLeftHand.GetComponentsInChildren<NearFarInteractor>(true).First();
            near.selectInput.QueueManualState(false,0);away();await Frames(8);await tap("dock-detach",false);check(ui.QuickDetachMode,"The assembly dock enters explicit quick-detach mode");
            var fin=table.Assembly.DisplayRoot.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>().First(p=>p.name=="Assembly display · F01");
            var collider=fin.GetComponent<BoxCollider>();var point=collider.bounds.center;
            s.rig.NativeLeftHand.position+=point-near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();await Frames(12);
            string Snapshot()
            {
                var targets=new System.Collections.Generic.List<UnityEngine.XR.Interaction.Toolkit.Interactables.IXRInteractable>();near.GetValidTargets(targets);
                var poke=s.rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();poke.TryGetUIModel(out var model);
                return "mode="+ui.QuickDetachMode+" blocked="+ui.Controller.InputBlocked+" groupBlocked="+near.IsBlockedByInteractionWithinGroup()+" select="+near.isSelectActive+" inputMode="+near.selectInput.inputSourceMode+" inputValue="+near.selectInput.ReadIsPerformed()+" tracked="+s.rig.IsInteractorTracked(near.transform)+" nearEnabled="+near.isActiveAndEnabled+" origin="+near.nearInteractionCaster.effectiveCastOrigin.position+" target="+point+"\nUI="+model.currentRaycast.gameObject+" pokeHover="+poke.hasHover+"\nvalid="+string.Join(",",targets.Select(t=>t.transform.name))+"\nhover="+string.Join(",",near.interactablesHovered.Select(t=>t.transform.name))+"\nselected="+string.Join(",",near.interactablesSelected.Select(t=>t.transform.name))+"\nparts="+string.Join(",",s.parts.Where(p=>p.attached).Select(p=>p.definition.id))+"\nfin="+(fin?(fin.interactionManager.GetEntityId()+" layer="+fin.interactionLayers.value+" collider="+collider.enabled+" canHover="+((IXRHoverInteractor)near).CanHover(fin)+" canSelect="+((IXRSelectInteractor)near).CanSelect(fin)+" "+collider.bounds):"destroyed")+" nearManager="+near.interactionManager.GetEntityId()+" nearLayers="+near.interactionLayers.value;
            }
            string before=Snapshot();near.selectInput.QueueManualState(true,1);await Frames(15);string after=Snapshot();
            try{await Until(()=>!s.parts.Any(p=>p.attached&&p.definition.id=="F01"),"Native near pinch did not quick-detach the selected fin group",4);}
            finally{File.WriteAllText(Path.Combine(RadialOutput,"detach-input-diagnostics.txt"),before+"\nAFTER\n"+after+"\nFINAL\n"+Snapshot());near.selectInput.QueueManualState(false,0);away();await Frames(8);}
            check(!s.parts.Any(p=>p.attached&&p.definition.id=="F01"),"Native dock quick detach removes the pinched fin group without exposing undo or clearing the bottle");check(s.bottle,"Quick detach preserves unrelated installed parts");
        }
    }
}
#endif
