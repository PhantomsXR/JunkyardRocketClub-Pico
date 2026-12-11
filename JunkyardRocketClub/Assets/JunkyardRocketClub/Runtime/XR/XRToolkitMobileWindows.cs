using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        HeightWorkshopUI mobileUI;Surface mobileSurface;bool openingMobile;
        VisualElement mobileDialog;
        MeshRenderer friendsWindowDepth;
        Mesh friendsWindowDepthMesh;
        Material friendsWindowDepthMaterial;
        static readonly int FriendsWindowDepthRect=Shader.PropertyToID("_DialogRect");
        readonly HashSet<VisualElement> mobileAdopted=new();
        readonly Dictionary<VisualElement,int> mobileSelected=new();
        VisualElement choiceMenu;float mobileScale=1;bool? mobileTabletop;bool blueprintAlignmentQueued;
        public HeightWorkshopUI MobileWindows=>mobileUI;
        void OpenMobileWindow(string id)=>OpenMobileDialog(view=>view.OpenSharedWindow(id));
        void EnsureMobileSurface()
        {
            if(mobileSurface!=null)return;
            mobileSurface=NewSurface("mobile-windows",new Vector2(640,560));mobileSurface.Transform.localScale*=.82f;
            mobileUI=Club.gameObject.AddComponent<HeightWorkshopUI>();mobileUI.SetupSharedWindows(Club,mobileSurface.Document,mobileSurface.Root);
            mobileUI.NativeRoomPhases=true;mobileUI.SharedTreeChanged=SyncMobileTree;
            mobileUI.SharedPageChanging=()=>{mobileSurface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();CloseMobileChoices();};
            Show(mobileSurface,false);
        }
        void OpenMobileDialog(Action<HeightWorkshopUI> open)
        {
            ClosePopover();openingMobile=true;
            EnsureMobileSurface();
            var head=S.rig.view.transform;mobileSurface.Transform.SetPositionAndRotation(head.TransformPoint(Vector3.forward*.42f),WithoutRoll(head.rotation));
            mobileTabletop=null;Popup=mobileSurface;MaterialPopover=false;Show(mobileSurface,true);
            open(mobileUI);openingMobile=false;SyncMobileTree();SyncMobileVisibility();
        }
        void SyncMobileVisibility()
        {
            if(!mobileUI||openingMobile)return;
            bool shown=mobileUI.SharedWindowOpen;
            if(shown&&Popup==null)
            {
                var head=S.rig.view.transform;mobileSurface.Transform.SetPositionAndRotation(head.TransformPoint(Vector3.forward*.42f),WithoutRoll(head.rotation));mobileTabletop=null;Popup=mobileSurface;
            }
            if(Popup==mobileSurface&&!shown){Popup=null;ActiveInput=null;Table.Workspace.CloseKeyboard();}
            if(shown&&Popup==mobileSurface)PositionMobileWindow();
            Show(mobileSurface,shown&&Popup==mobileSurface);ArchiveOpen=mobileUI.CollectionOpen&&shown;
        }
        void PositionMobileWindow()
        {
            bool tabletop=RoomMode&&mobileUI.SharedTabletopWindow;
            float requestedScale=PresentationScale;bool opening=mobileTabletop!=tabletop;
            if(!opening&&Mathf.Approximately(mobileScale,requestedScale))return;
            mobileScale=requestedScale;
            mobileTabletop=tabletop;mobileSurface.TableAligned=tabletop;
            SetWindowGeometry(mobileSurface,new Vector2(640,tabletop?420:560),Vector3.one*.32f*.82f*mobileScale);
            if(opening){mobileSurface.WindowAnchored=false;if(tabletop)PlaceRoomPanel(mobileSurface);BeginWindowIntro(mobileSurface);}
            else PrepareWindowViewFit(mobileSurface);
        }
        // Use the local assembly station, never the shared launch landscape or
        // another player's seat. All room actions remain inside this one panel.
        void PlaceRoomPanel(Surface surface)
        {
            if(surface==mobileSurface){surface.ViewFitPending=false;surface.ViewFitSource=null;}else RestoreWindowGeometry(surface);
            var anchor=Table.Layout.assemblyAnchor;var rotation=Table.Layout.playSpaceAnchor.rotation;
            var point=anchor.position+rotation*(new Vector3(0,0,-.13f)*XRDisplayPolicy.WorkspaceScale);point.y=Table.Layout.materialAnchor.position.y+.006f;
            surface.Transform.SetPositionAndRotation(point,rotation*Quaternion.Euler(90,0,0));
        }
        void SyncMobileTree()
        {
            if(!mobileUI)return;var root=mobileUI.SharedRoot;
            // Remove dead references after a mobile page rebuild, keeping live tabs
            // and their gesture state in the same world document.
            foreach(var old in mobileAdopted.Where(e=>!root.Contains(e)).ToArray())
            {
                Forget(old);mobileAdopted.Remove(old);mobileSelected.Remove(old);
            }
            var areas=new[]{root.Q("modal-dialog"),root.Q("collection-panel"),root.Q("friends-layer")};
            foreach(var area in areas)
            {
                if(area==null)continue;
                foreach(var element in area.Query<VisualElement>().ToList())
                {
                    bool first=mobileAdopted.Add(element);
                    if(first)
                    {
                        SkinSpatialControl(element);
                        if(element.ClassListContains("blueprint-name"))
                        {element.RegisterCallback<GeometryChangedEvent>(_=>QueueBlueprintAlignment());QueueBlueprintAlignment();}
                        if(element is Button button)
                        {
                            // Production ActionButton already owns the transaction.
                            // Preserve its clicked subscribers and mobile class list.
                            // Custom production widgets retain their original Clickable.
                            Track(button);button.AddToClassList("mr-native-control");if(button.ClassListContains("more"))ClubLocaleView.Set(button,"…");
                            // A child, even an absolute decoration, disables TextElement's
                            // intrinsic text measurement. Paint feedback on the button itself.
                            button.RegisterCallback<PointerEnterEvent>(_=>PaintMobileFeedback(button,1));
                            button.RegisterCallback<PointerLeaveEvent>(_=>PaintMobileFeedback(button,0));
                            button.RegisterCallback<PointerDownEvent>(_=>PaintMobileFeedback(button,2));
                            button.RegisterCallback<PointerUpEvent>(_=>PaintMobileFeedback(button,1));
                            if(!string.IsNullOrEmpty(button.name))Buttons[button.name]=button;
                            button.clicked+=()=>{if(!string.IsNullOrEmpty(button.name))Clicks[button.name]=Clicks.GetValueOrDefault(button.name)+1;S.feedback.UIAudio(UICue(button.name??""));};
                        }
                        else if(element is ScrollView scroll)
                        {
                            scroll.contentViewport.style.overflow=Overflow.Hidden;scroll.style.overflow=Overflow.Hidden;
                            scroll.touchScrollBehavior=ScrollView.TouchScrollBehavior.Clamped;scroll.scrollDecelerationRate=0;Track(scroll);
                            scrollGestures.Add(new XRToolkitScrollGesture(scroll,mobileSurface.Root,mobileSurface.Transform,ResolvePointer,f=>S.rig.IsInteractorTracked(f.transform),()=>mobileSurface.Visible&&!mobileSurface.Closing));
                        }
                        else if(element is Toggle toggle)
                        {
                            var row=AncestorClass(toggle,"settings-option")??toggle;
                            Track(row);row.AddManipulator(new XRToolkitFieldTap(()=>{toggle.value=!toggle.value;S.feedback.UIAudio();SyncMobileTree();}));
                        }
                        else if(element is DropdownField dropdown)
                        {Track(dropdown);dropdown.AddManipulator(new XRToolkitFieldTap(()=>OpenMobileChoices(dropdown)));}
                        else if(element is TextField field)
                        {Track(field);if(!field.isReadOnly)field.AddManipulator(new XRToolkitFieldTap(()=>{ActiveInput=field;Table.Workspace.OpenKeyboard(field);}));}
                        else if(element is Slider slider&&slider.GetFirstAncestorOfType<Scroller>()==null)Track(slider);
                        else if(element is FlightComparisonPlot plot)plot.ApplyPalette(facade.ActivePalette,S.progress.data.uiHighContrast,S.progress.data.uiReduceTransparency);
                        if(element is Label||element is Button||element is TextField||element is DropdownField||element is Toggle||element is HeightIcon)
                            Theme(element,element.ClassListContains("settings-option-description")||element.ClassListContains("settings-section-caption")?XRUIColorRole.WindowMuted:XRUIColorRole.WindowText);
                        if(element.name=="modal-dialog"||element.name=="collection-panel"){Theme(element,XRUIColorRole.WindowSurface,1);Theme(element,XRUIColorRole.WindowRule,2);}
                        if(element.name=="friends-create-details")Theme(element,XRUIColorRole.WindowRule,2);
                        if(element.name=="modal-nav"){Theme(element,XRUIColorRole.WindowInput,1);}
                        if(element.ClassListContains("friend-sheet")||element.ClassListContains("friend-paper")){Theme(element,XRUIColorRole.WindowSurface,1);Theme(element,XRUIColorRole.WindowRule,2);}
                        else if(IsMobileCard(element)){Theme(element,XRUIColorRole.WindowSection,1);Theme(element,XRUIColorRole.WindowRule,2);}
                    }
                    if(element is Label||element is HeightIcon)
                    {
                        var role=MobileInkRole(element);int state=(int)role;
                        bool selectedRequirement=role==XRUIColorRole.PressureWarning&&element.parent is Button card&&IsMobileSelected(card);
                        if(selectedRequirement)state+=100;
                        if(first||!mobileSelected.TryGetValue(element,out int oldSelection)||oldSelection!=state)
                        {
                            mobileSelected[element]=state;
                            element.style.color=selectedRequirement?Color.Lerp(Colour(role),Colour(XRUIColorRole.SelectedText),.7f):Colour(role);
                        }
                    }
                    if(element is Button||element.ClassListContains("blueprint-card")||element.ClassListContains("friend-own")||element.ClassListContains("mine")||element.ClassListContains("settings-segments")||element.ClassListContains("unity-toggle__checkmark")||element.ClassListContains("unity-base-popup-field__input")||element.name=="unity-text-input")
                    {
                        bool selected=IsMobileSelected(element)||element.ClassListContains("is-on")||element.GetFirstAncestorOfType<Toggle>()?.value==true;
                        bool outline=element.ClassListContains("blueprint-card"),primary=IsMobilePrimary(element);int state=100+(selected?1:0)+(primary?2:0)+(outline?4:0);
                        if(first||!mobileSelected.TryGetValue(element,out int prior)||prior!=state)
                        {
                            mobileSelected[element]=state;
                            element.style.backgroundColor=Colour(selected&&!outline?XRUIColorRole.Selected:primary?XRUIColorRole.Action:element.name=="unity-text-input"||element.ClassListContains("unity-base-popup-field__input")?XRUIColorRole.WindowInput:XRUIColorRole.WindowSection);
                            element.style.color=Colour(selected&&!outline?XRUIColorRole.SelectedText:primary?XRUIColorRole.ActionText:XRUIColorRole.WindowText);
                            element.style.borderLeftColor=element.style.borderRightColor=element.style.borderTopColor=element.style.borderBottomColor=Colour(outline&&selected||primary?XRUIColorRole.Action:XRUIColorRole.WindowRule);
                        }
                    }

                }
                if(mobileAdopted.Add(area)){Theme(area,XRUIColorRole.WindowText);if(area.name!="friends-layer"){Theme(area,XRUIColorRole.WindowSurface,1);Theme(area,XRUIColorRole.WindowRule,2);}}
                if(area.name=="modal-dialog")
                {
                    mobileDialog=area;
                    var fill=Colour(XRUIColorRole.WindowSurface);
                    if(area.ClassListContains("friends-entry-dialog"))fill.a=1;
                    area.style.backgroundColor=fill;
                }
            }
            SyncMobileVisibility();
        }
        void UpdateFriendsWindowDepth()
        {
            // The world-space UI fill does not write depth. Give the opaque
            // friends dialog depth before the bottle's transparent passes.
            bool visible=mobileSurface!=null&&mobileSurface==Popup&&mobileSurface.Visible&&mobileSurface.IntroAt<0&&
                mobileDialog!=null&&mobileDialog.ClassListContains("friends-entry-dialog")&&
                mobileDialog.resolvedStyle.opacity>=.999f&&mobileDialog.resolvedStyle.display!=DisplayStyle.None;
            if(!visible)
            {
                if(friendsWindowDepth)friendsWindowDepth.enabled=false;
                return;
            }

            var root=mobileSurface.Root;
            var bounds=root.WorldToLocal(mobileDialog.worldBound);
            if(!(bounds.width>0&&bounds.height>0))
            {
                if(friendsWindowDepth)friendsWindowDepth.enabled=false;
                return;
            }
            if(!friendsWindowDepth)
            {
                var shader=Resources.Load<Shader>("XRUI/FriendsWindowDepth");
                if(!shader)return;
                var depth=new GameObject("Friends dialog depth"){layer=mobileSurface.Document.gameObject.layer};
                depth.transform.SetParent(mobileSurface.Transform,false);
                friendsWindowDepthMesh=new Mesh{name="Friends dialog depth quad"};
                friendsWindowDepthMesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
                friendsWindowDepthMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                friendsWindowDepthMesh.triangles=new[]{0,1,2,0,2,3};
                depth.AddComponent<MeshFilter>().sharedMesh=friendsWindowDepthMesh;
                friendsWindowDepth=depth.AddComponent<MeshRenderer>();
                friendsWindowDepth.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                friendsWindowDepth.receiveShadows=false;
                friendsWindowDepthMaterial=new Material(shader);
                friendsWindowDepth.sharedMaterial=friendsWindowDepthMaterial;
            }
            var center=bounds.center;
            var size=mobileSurface.Size;
            // Leave the UI plane in front of the mask, including on both XR eyes.
            friendsWindowDepth.transform.localPosition=new Vector3((center.x-size.x*.5f)/500,(size.y*.5f-center.y)/500,.001f);
            friendsWindowDepth.transform.localScale=new Vector3(bounds.width/500,bounds.height/500,1);
            friendsWindowDepthMaterial.SetVector(FriendsWindowDepthRect,new Vector4(bounds.width,bounds.height,
                mobileDialog.resolvedStyle.borderTopLeftRadius,0));
            friendsWindowDepth.enabled=true;
        }
        void QueueBlueprintAlignment()
        {
            if(blueprintAlignmentQueued)return;blueprintAlignmentQueued=true;
            mobileSurface.Root.schedule.Execute(()=>
            {
                blueprintAlignmentQueued=false;if(mobileSurface?.Root.panel==null)return;
                var names=mobileSurface.Root.Query<Label>(className:"blueprint-name").ToList();float height=40;
                foreach(var name in names)if(name.contentRect.width>1)
                {
                    float measured=name.MeasureTextSize(name.text,name.contentRect.width,VisualElement.MeasureMode.AtMost,0,VisualElement.MeasureMode.Undefined).y;
                    if(float.IsFinite(measured))height=Mathf.Max(height,Mathf.Ceil(measured));
                }
                // Use the real glyph metrics (including CJK line spacing), not
                // a guessed two-line height. Preserve all title text and columns.
                foreach(var name in names)if(!Mathf.Approximately(name.resolvedStyle.minHeight.value,height))name.style.minHeight=height;
            });
        }
        void PaintMobileFeedback(Button button,int state)
        {
            bool selected=IsMobileSelected(button);
            var fill=Colour(selected?XRUIColorRole.Selected:IsMobilePrimary(button)?XRUIColorRole.Action:XRUIColorRole.WindowSection);var shine=Colour(XRUIColorRole.WindowIcon);
            button.style.backgroundColor=Color.Lerp(fill,new Color(shine.r,shine.g,shine.b,Mathf.Max(fill.a,.65f)),state==2?.16f:state==1?.08f:0);
        }
        static bool IsMobileSelected(VisualElement e)=>e.ClassListContains("selected")||e.ClassListContains("friend-mode-selected")||e.ClassListContains("friend-selected")||e.ClassListContains("friend-confirmed")||e.ClassListContains("friend-own")||e.ClassListContains("mine");
        static bool IsMobilePrimary(VisualElement e)=>e.ClassListContains("primary")||e.ClassListContains("primary-action")||e.ClassListContains("friend-primary")||e.ClassListContains("settings-done")||e.ClassListContains("ink-button");
        static XRUIColorRole MobileInkRole(VisualElement e)
        {
            if(e.ClassListContains("goal-requirement-pending"))return XRUIColorRole.PressureWarning;
            if(e.ClassListContains("goal-requirement-met"))return XRUIColorRole.MemberReady;
            if(e.ClassListContains("goal-requirement-missed"))return XRUIColorRole.PressureDanger;
            bool muted=e.ClassListContains("settings-option-description")||e.ClassListContains("settings-section-caption")||e.ClassListContains("club-hero-meta")||e.ClassListContains("blueprint-meta");
            for(var p=e.parent;p!=null;p=p.parent)
            {
                // The mobile archive selects a card by its outline, not an inverse fill.
                if(p.ClassListContains("blueprint-card"))break;
                if(IsMobileSelected(p))return XRUIColorRole.SelectedText;
                if(IsMobilePrimary(p))return XRUIColorRole.ActionText;
                if(p is Button)break;
            }
            if(e.ClassListContains("settings-hero-action"))return XRUIColorRole.Action;
            return muted?XRUIColorRole.WindowMuted:XRUIColorRole.WindowText;
        }
        static VisualElement AncestorClass(VisualElement e,string name){for(var p=e.parent;p!=null;p=p.parent)if(p.ClassListContains(name))return p;return null;}
        static readonly string[] MobileCards={"settings-card","settings-hero","settings-hero-art","club-hero","club-stage","club-goal-card","club-achievement","blueprint-card","blueprint-thumb","archive-sidebar","friend-card","friend-create-preview","friend-mode-card","ranking-aside","ranking-banner","friend-panel","friend-sheet","friend-room-card","friend-discovery","friend-entry-intro","club-work","friend-player-ticket","friend-empty-seat","friend-result-hero","friend-score-row","friend-chip","friend-draft-turn","ranking-preview","ranking-self","ranking-avatar","ranking-mark","ranking-chip","ranking-medal"};
        static bool IsMobileCard(VisualElement e)=>MobileCards.Any(e.ClassListContains);
        void CloseMobileChoices()
        {if(choiceMenu==null)return;Forget(choiceMenu);choiceMenu.RemoveFromHierarchy();choiceMenu=null;}
        void OpenMobileChoices(DropdownField field)
        {
            CloseMobileChoices();
            choiceMenu=new VisualElement{name="mr-choice-menu"};choiceMenu.AddToClassList("mr-choice-menu");mobileSurface.Root.Add(choiceMenu);
            var menu=choiceMenu;Theme(menu,XRUIColorRole.WindowSurface,1);Theme(menu,XRUIColorRole.WindowRule,2);
            var p=mobileSurface.Root.WorldToLocal(field.LocalToWorld(new Vector2(0,field.layout.height)));
            menu.style.left=Mathf.Clamp(p.x,12,348);menu.style.top=Mathf.Clamp(p.y,12,220);menu.style.width=280;menu.style.maxHeight=320;
            var list=new ScrollView();menu.Add(list);Track(list);scrollGestures.Add(new XRToolkitScrollGesture(list,mobileSurface.Root,mobileSurface.Transform,ResolvePointer,f=>S.rig.IsInteractorTracked(f.transform),()=>mobileSurface.Visible&&menu.panel!=null));
            foreach(string choice in field.choices){string selected=choice;var b=Button(list,"choice-"+field.name+"-"+field.choices.IndexOf(choice),choice,()=>{CloseMobileChoices();field.value=selected;SyncMobileTree();});b.EnableInClassList("selected",choice==field.value);}
            Button(menu,"choice-close","返回",()=>{CloseMobileChoices();});
        }
    }
    // A native tracked tap over the original field/row. ScrollView owns the tap
    // candidate and cancels it when the same contact becomes a drag.
    sealed class XRToolkitFieldTap:PointerManipulator
    {
        readonly Action commit;int pointer=-1;
        public XRToolkitFieldTap(Action action){commit=action;}
        protected override void RegisterCallbacksOnTarget()
        {target.RegisterCallback<PointerDownEvent>(Down,TrickleDown.TrickleDown);target.RegisterCallback<PointerUpEvent>(Up,TrickleDown.TrickleDown);target.RegisterCallback<ClickEvent>(Click,TrickleDown.TrickleDown);}
        protected override void UnregisterCallbacksFromTarget()
        {target.UnregisterCallback<PointerDownEvent>(Down,TrickleDown.TrickleDown);target.UnregisterCallback<PointerUpEvent>(Up,TrickleDown.TrickleDown);target.UnregisterCallback<ClickEvent>(Click,TrickleDown.TrickleDown);}
        void Commit(){if(target.panel!=null&&target.enabledInHierarchy)commit();}
        void Down(PointerDownEvent e)
        {
            if(e.pointerId<PointerId.trackedPointerIdBase)return;e.StopImmediatePropagation();if(XRToolkitScrollGesture.BlockPress(e.pointerId))return;
            pointer=e.pointerId;target.CapturePointer(pointer);
            if(target.GetFirstAncestorOfType<ScrollView>()!=null)XRToolkitScrollGesture.TapCandidate(pointer,Commit,target);else Commit();
        }
        void Up(PointerUpEvent e)
        {
            if(e.pointerId!=pointer)return;e.StopImmediatePropagation();if(!XRToolkitScrollGesture.IsScrolling(pointer)&&target.GetFirstAncestorOfType<ScrollView>()!=null)XRToolkitScrollGesture.QueueTap(pointer,Commit,target);
            if(target.HasPointerCapture(pointer))target.ReleasePointer(pointer);pointer=-1;
        }
        static void Click(ClickEvent e){if(e.pointerId>=PointerId.trackedPointerIdBase)e.StopImmediatePropagation();}
    }
}
