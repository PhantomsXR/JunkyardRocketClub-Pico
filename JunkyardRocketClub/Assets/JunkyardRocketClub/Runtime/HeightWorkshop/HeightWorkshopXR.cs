using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // A presentation adapter over the production UI: all transactions, validation,
    // blueprints, achievements, reports and network requests retain their original callbacks.
    public sealed partial class HeightWorkshopUI
    {
        bool xrWorkspace;
        bool xrMaterialPopover;
        int xrPopoverRevealUntil;
        int xrNativeBindAfter;
        VisualElement xrPopoverSource,xrModalSource;
        Rect xrModalAnchor;
        bool xrModalHasAnchor;
        XRSimpleInteractable xrDocumentTouch;
        readonly Dictionary<VisualElement,(Rect anchor,Rect viewport,Vector2 size,float scale)> xrPopoverPositions=new Dictionary<VisualElement,(Rect,Rect,Vector2,float)>();
        bool xrContextPositioned;
        VisualElement[] xrPopoverSurfaces;
        readonly HashSet<TextField> xrFields=new HashSet<TextField>();
        public Action<TextField> XRTextRequested;
        public bool XRWorkspaceEnabled=>xrWorkspace;
        public struct XRSocket {public string key,label;public Vector3 position;}
        public IEnumerable<XRSocket> XRTargets()
        {
            if(!xrWorkspace||mode!=SelectionMode.Place||!selected||!owner.CanAssemble||modalOpen||CollectionOpen||!S.progress.Owns(selected))yield break;
            if(S.Tabletop?.Spatial?.Materials&&(!S.Tabletop.Spatial.Held||S.Tabletop.Spatial.Held.Definition!=selected))yield break;
            foreach(var c in sockets){var point=S.bottle?S.bottle.transform.TransformPoint(LocalPosition(c.key)):S.buildPosition;yield return new XRSocket{key=c.key,label=c.label,position=S.Tabletop&&S.Tabletop.Assembly?S.Tabletop.Assembly.Map(point):point};}
        }
        public bool XRDialogOpen=>modalOpen;
        public bool XRHasConfirmation=>modalOpen&&root.Q<Button>("modal-confirm")!=null;
        public string XRConfirmationText=>root.Q<Label>("modal-title")?.text+"\n"+string.Join("\n",root.Q("modal-body").Query<Label>().ToList().Take(2).Select(l=>l.text));
        public bool XRSelectedWorld(out Vector3 point)
        {
            point=default;if(mode!=SelectionMode.Edit||!selected)return false;
            var part=nodeKey!=null?owner.Build.PartFor(nodeKey):S.parts.FirstOrDefault(p=>p.attached&&p.definition==selected);
            if(!part)return false;point=S.Tabletop&&S.Tabletop.Assembly?S.Tabletop.Assembly.Map(part.transform.position):part.transform.position;return true;
        }
        public BuildNode XRSelectedTimingNode=>mode==SelectionMode.Edit&&selected&&(selected.ability==ModuleAbility.Separation||selected.ability==ModuleAbility.DelayValve)?owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey):null;
        public void XRSetQuantity(int value){count=Mathf.Clamp(value,1,4);if(mode==SelectionMode.Place&&selected)BuildSockets();UpdateGhost();Refresh();}
        public void XRSetTiming(float? delay=null,float? separation=null,bool? separate=null)
        {
            var n=XRSelectedTimingNode;if(n==null||!owner.CanAssemble)return;
            bool valve=owner.Build.Definition(n).ability==ModuleAbility.DelayValve;
            float d=delay??n.delay,at=separation??n.separation;
            if(!valve&&at<d+.2f){S.Notify("分离至少晚于启动 0.2 秒；设定未应用");return;}
            if(owner.Build.SetTiming(n.instanceId,d,at,!valve&&(separate??n.autoSeparate)))RefreshTiming();
        }
        public bool XRCanRotateSelected=>mode==SelectionMode.Edit&&nodeKey==null;
        public bool XRGraphSelected=>mode==SelectionMode.Edit&&nodeKey!=null;
        public void XRMovePartLateral(float amount){if(owner.CanAssemble&&XRGraphSelected)owner.Build.MoveNode(nodeKey,Vector3.right*amount);}
        public void XRMovePart(float amount){if(owner.CanAssemble&&mode==SelectionMode.Edit&&(category==PartKind.Fin||category==PartKind.Weight))MoveSelected(amount);}
        public void XRRotatePart(float amount){if(owner.CanAssemble&&mode==SelectionMode.Edit&&nodeKey==null&&(category==PartKind.Fin||category==PartKind.Weight))owner.RotateCore(category,amount);}
        public bool ActivateXRTarget(string key)
        {if(!XRTargets().Any(s=>s.key==key))return false;ChooseSocket(key);return mode==SelectionMode.None;}
        public bool XRMobileMaterials=>xrWorkspace;
        public bool XRMaterialPopoverOpen=>xrWorkspace&&xrMaterialPopover&&mode==SelectionMode.Place&&selected;
        public int XRMaterialQuantity=>count;
        public bool XRRaisedPopoverOpen=>xrWorkspace&&(modalOpen||MobileCategoryOpen||XRMaterialPopoverOpen);
        public bool XRMaterialSelection=>xrWorkspace&&mode==SelectionMode.Place&&selected&&owner.CanAssemble&&!modalOpen&&!CollectionOpen&&!MobileCategoryOpen;
        public void ConfigureXRWorkspace()
        {
            if(xrWorkspace)return;
            CancelMaterialGesture();xrWorkspace=true;SetSpatialConsole(true);
            document.worldSpaceSize=new Vector2(1100,620);settings.scale=1;
            // In Unity 6000.6 this inspector setting is serialized, not public API.
            // Keep one explicit collider, including the space occupied by raised popovers.
            JsonUtility.FromJsonOverwrite("{\"m_ColliderUpdateMode\":1}",settings);
            xrNativeBindAfter=Time.frameCount+2;
            root.AddToClassList("xr-mobile-workspace");hud.AddToClassList("touch");
            root.styleSheets.Add(Resources.Load<StyleSheet>("HeightWorkshopXRMobile"));SetupXRContactFeedback();
            foreach(var command in commands)ConfigureXRClickable(command.Key,command.Value);
            // One native UI Toolkit interactable owns the document's collider.
            // Bind after the first layout so Unity can release any earlier automatic
            // collider; the XRI filter then follows the flat or raised surface touched.
            WorkshopControlSkin.Apply(root,true);SetupMobileHud();SetupMobileExperimentGoal();
            // Reorder the existing header controls into the lower-left utility row.
            var top=root.Q("top-bar");int index=0;
            foreach(var name in new[]{"points","ranking-open","collection-open","friends-open","settings-open","goal-mobile"})
            {var e=root.Q(name);if(e!=null)top.Insert(index++,e);}
            var layer=root.Q("modal-layer");layer.RegisterCallback<PointerDownEvent>(e=>{if(modalOpen&&e.target==layer){CloseModal();e.StopImmediatePropagation();}});
            // Keep quantity and Select reachable while long material information scrolls.
            // These are the existing nodes; the shared UXML stays unchanged.
            var context=root.Q("part-context");var quantities=root.Q("quantity-row");
            context.Insert(context.IndexOf(root.Q("install")),quantities);
            xrPopoverSurfaces=new[]{root.Q("modal-dialog"),mobileCategories,context};
            foreach(var popup in xrPopoverSurfaces)
            {
                // XRI applies press depth to the picked element. A raised root
                // must stay fixed; its zero-depth background catches empty hits.
                popup.pickingMode=PickingMode.Ignore;
                var hitSurface=new VisualElement{name="xr-popover-hit-surface"};hitSurface.style.position=Position.Absolute;hitSurface.style.left=hitSurface.style.right=hitSurface.style.top=hitSurface.style.bottom=0;popup.Insert(0,hitSurface);
                popup.RegisterCallback<GeometryChangedEvent>(_=>PositionXRPopovers());
            }
            materialBrowser.mode=ScrollViewMode.Horizontal;
            materialBrowser.horizontalScrollerVisibility=ScrollerVisibility.Auto;
            materialBrowser.verticalScrollerVisibility=ScrollerVisibility.Hidden;
            root.Q<ScrollView>("category-scroll").mode=ScrollViewMode.Horizontal;
            // Rebuild the existing tiles once so their gesture handlers use phone browsing,
            // rather than the desktop drag-to-install gesture. Native 3D grabbing is separate.
            builtCategory=null;BuildMaterials();Refresh();
        }
        public void XRBeginMaterialAssembly(RocketPartDefinition definition,int quantity)
        {count=Mathf.Clamp(quantity,1,4);SelectFromPalette(definition);xrMaterialPopover=false;Refresh();}
        void XRChooseDesktopMaterial()
        {
            if(!XRMaterialPopoverOpen||!selected||modalOpen)return;
            if(!S.progress.Owns(selected)){BuySelected();return;}
            if(S.Tabletop?.Spatial?.Materials?.Dispense(selected)==true)
            {xrMaterialPopover=false;ClearGhost();Refresh();}
        }
        void RefreshXRWorkspace()
        {
            if(!xrWorkspace)return;
            hud.EnableInClassList("xr-materials",owner.CanAssemble&&!CollectionOpen);
            bool holding=S.Tabletop?.Spatial?.Held;
            root.Q("selection-panel").SetEnabled(!holding);root.Q("placement-bar").SetEnabled(!holding);root.Q("workshop-tools").SetEnabled(!holding);mobileCategories?.SetEnabled(!holding);
            Show("placement-bar",false);
            if(owner.CanAssemble&&!CollectionOpen)
            {
                bool inspect=XRMaterialPopoverOpen&&!modalOpen;hud.EnableInClassList("xr-material-inspect",inspect);
                Show("part-context",!modalOpen&&(inspect||mode==SelectionMode.Edit));
                if(inspect)
                {
                    bool owned=S.progress.Owns(selected);Show("part-tradeoff",true);Text("part-data",XRMaterialCard.Parameters(selected));
                    Show("install",true);Show("socket-list",false);Show("part-actions",false);
                    Text("context-mode","材料信息");
                    Text("attachment-label",owned?"选择后放到桌面，再用手抓取装配":S.progress.PartAccessText(selected));
                    Button("install",owned?"选择材料":!S.progress.HasPartAccess(selected)?"查看解锁条件":"解锁 · "+S.progress.UnlockPrice(selected)+" 币",!holding);
                    Show("quantity-row",owned&&nodeKey==null&&(selected.kind==PartKind.Fin||selected.kind==PartKind.Weight&&targetKey=="root"));
                    Text("context-hint","蓝图可预装，缺少材料需补购");
                }
                else if(mode==SelectionMode.Edit)Text("context-hint","快拆后材料仍可重复使用");
                Show("bottom",!inspect&&!holding&&!modalOpen);
            }
            BindXRNativeSurface();
            foreach(var name in new[]{"scene-shade","camera-fade","socket-layer","empty-bench","placement-prompt","height-ruler","spectator-controls","flight-lock","record-beat","help-nudge","tutorial-panel","undo","redo","toast-undo","camera-reset"})
            {var e=root.Q(name);if(e!=null)e.style.display=DisplayStyle.None;}
            // Labels, icons, colours and context actions are the shipped mobile UI. The
            // dedicated stylesheet only supplies world-space geometry and hand target sizes.
            document.transform.localScale=Vector3.one*(.32f*Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f));
            foreach(var field in root.Query<TextField>().ToList())if(xrFields.Add(field))
            {
                // Focus can come from modal navigation or restoration. Only a
                // deliberate pointer activation requests the spatial keyboard.
                field.RegisterCallback<ClickEvent>(_=>XRRequestText(field));
                if(field.parent!=null)
                {
                    var tools=new VisualElement();tools.AddToClassList("row");field.parent.Insert(field.parent.IndexOf(field)+1,tools);
                    ActionButton(tools,"粘贴替换",()=>{var text=GUIUtility.systemCopyBuffer;if(!string.IsNullOrEmpty(text))field.value=text;S.Tabletop?.Workspace.SyncKeyboard(field);},"xr-paste-"+field.name);
                    ActionButton(tools,"清空输入",()=>{field.value="";S.Tabletop?.Workspace.SyncKeyboard(field);},"xr-clear-"+field.name);
                    ActionButton(tools,"完成输入",()=>{S.Tabletop?.Workspace.CloseKeyboard();field.Blur();},"xr-done-"+field.name);
                }
            }
            xrFields.RemoveWhere(f=>f.panel==null);
            RefreshXRStages();
        }
        void BindXRNativeSurface()
        {
            if(!xrWorkspace)return;
            if(!xrDocumentTouch&&Time.frameCount>=xrNativeBindAfter)
            {
                var hit=panelObject.GetComponent<BoxCollider>();if(!hit)hit=panelObject.AddComponent<BoxCollider>();
                hit.size=new Vector3(document.worldSpaceSize.x/500,document.worldSpaceSize.y/500,.01f);hit.isTrigger=true;
                xrDocumentTouch=panelObject.AddComponent<XRSimpleInteractable>();xrDocumentTouch.enabled=false;
                xrDocumentTouch.colliders.Clear();xrDocumentTouch.colliders.Add(hit);
                panelObject.AddComponent<XRAnchoredUIPokeFilter>().Setup(this,xrDocumentTouch,hit);xrDocumentTouch.enabled=true;
            }
        }
        void ConfigureXRClickable(Button button,Action action)
        {button.clickable=new XRNearClickable(()=>{if(!button.enabledInHierarchy)return;XRUITouchTrace.Write("command "+button.name);InvokeUIAction(action,button);Refresh();});}
        void XRRequestText(TextField field)
        {if(field==null||field.panel==null||!field.enabledInHierarchy||!Visible(field)||field.isReadOnly)return;field.Focus();XRTextRequested?.Invoke(field);}
        Vector3 XRRootPointToWorld(Vector3 point)
        {
            var size=document.worldSpaceSize;
            return document.transform.TransformPoint(new Vector3((point.x-size.x*.5f)/500,(size.y*.5f-point.y)/500,-point.z/500));
        }
        Vector3 XRWorldToRootPoint(Vector3 world)
        {var p=document.transform.InverseTransformPoint(world);var size=document.worldSpaceSize;return new Vector3(p.x*500+size.x*.5f,-p.y*500+size.y*.5f,-p.z*500);}
        Matrix4x4 XRLocalToRoot(VisualElement element)=>root.worldTransform.inverse*element.worldTransform;
        Vector3 XRButtonWorldPoint(VisualElement button)
            =>XRRootPointToWorld(XRLocalToRoot(button).MultiplyPoint3x4(new Vector3(button.layout.width*.5f,button.layout.height*.5f,0)));
        // Evaluate XRI against the real 3D surface, so the raised popover can be
        // touched where it is rendered while the material strip stays on the desk.
        bool XRPopoverRay(Ray ray,out Vector2 rootPoint,out float distance,out Vector3 origin,out Vector3 normal,out Vector3 up)
        {
            rootPoint=default;distance=0;origin=document.transform.position;normal=-document.transform.forward;up=document.transform.up;
            if(xrPopoverSurfaces==null)return false;
            foreach(var popup in xrPopoverSurfaces)
            {
                if(!Visible(popup)||popup.panel==null||popup.layout.width<=0||popup.layout.height<=0)continue;
                var matrix=XRLocalToRoot(popup);
                var a=XRRootPointToWorld(matrix.MultiplyPoint3x4(Vector3.zero));
                var right=(XRRootPointToWorld(matrix.MultiplyPoint3x4(Vector3.right))-a).normalized;
                var down=(XRRootPointToWorld(matrix.MultiplyPoint3x4(Vector3.up))-a).normalized;
                var n=Vector3.Cross(right,down).normalized;
                if(!new Plane(n,a).Raycast(ray,out float hit))continue;
                var uiPoint=XRWorldToRootPoint(ray.GetPoint(hit));var local=matrix.inverse.MultiplyPoint3x4(uiPoint);
                if(local.x<0||local.y<0||local.x>popup.layout.width||local.y>popup.layout.height)continue;
                rootPoint=new Vector2(uiPoint.x,uiPoint.y);distance=hit;origin=a;normal=n;up=-down;return true;
            }
            return false;
        }
        public void XRPokeSurface(Vector3 finger,out Vector3 point,out Vector3 normal,out Vector3 up)
            =>XRPopoverRay(new Ray(finger-document.transform.forward,document.transform.forward),out _,out _,out point,out normal,out up);
        void XRRememberPopoverSource(VisualElement source)
        {if(xrWorkspace&&source!=null)xrPopoverSource=source;}
        VisualElement XRMaterialAnchor=>selected&&tiles.TryGetValue(selected.id,out var tile)?tile:null;
        bool XRVisibleAnchor(VisualElement source,out Rect bounds)
        {
            bounds=default;if(source==null||source.panel==null||!Visible(source))return false;
            bounds=WorkshopSpatialUI.ElementBounds(root,source);
            for(var parent=source.parent;parent!=null&&parent!=root;parent=parent.parent)
            {
                if(!Visible(parent))return false;
                if(parent is ScrollView scroll)
                {
                    var clip=WorkshopSpatialUI.ElementBounds(root,scroll.contentViewport);
                    bounds=Rect.MinMaxRect(Mathf.Max(bounds.xMin,clip.xMin),Mathf.Max(bounds.yMin,clip.yMin),Mathf.Min(bounds.xMax,clip.xMax),Mathf.Min(bounds.yMax,clip.yMax));
                    if(bounds.width<=1||bounds.height<=1)return false;
                }
            }
            var viewport=WorkshopSpatialUI.ElementBounds(root,hud);
            bounds=Rect.MinMaxRect(Mathf.Max(bounds.xMin,viewport.xMin),Mathf.Max(bounds.yMin,viewport.yMin),Mathf.Min(bounds.xMax,viewport.xMax),Mathf.Min(bounds.yMax,viewport.yMax));
            return bounds.width>1&&bounds.height>1&&float.IsFinite(bounds.xMin)&&float.IsFinite(bounds.yMin);
        }
        void PrepareXRModalAnchor()
        {
            if(sharedWindowsOnly||!xrWorkspace||modalOpen)return;
            var source=xrPopoverSource;
            // Confirmation and nested pages retain the originating item. Anchoring
            // to the inspector's Select button would stack the next popup above itself.
            if(source==null||root.Q("part-context").Contains(source)||root.Q("modal-dialog").Contains(source))source=XRMaterialPopoverOpen?XRMaterialAnchor:null;
            if(!XRVisibleAnchor(source,out xrModalAnchor))
            {
                source=XRMaterialPopoverOpen?XRMaterialAnchor:root.Q("primary");
                if(!XRVisibleAnchor(source,out xrModalAnchor)){source=mobileCategoryButton;XRVisibleAnchor(source,out xrModalAnchor);}
            }
            xrModalSource=source;xrModalHasAnchor=xrModalAnchor.width>1&&xrModalAnchor.height>1;
        }
        void PlaceXRPopover(VisualElement popup,Rect anchor)
        {
            if(popup==null||popup.panel==null||!Visible(popup))return;
            const float inset=18,gap=20;
            var viewport=WorkshopSpatialUI.ElementBounds(root,hud);
            float width=popup.layout.width,height=popup.layout.height;
            if(!float.IsFinite(width)||!float.IsFinite(height)||width<=0||height<=0)return;
            float scale=document.transform.lossyScale.z;
            if(xrPopoverPositions.TryGetValue(popup,out var prior)&&prior.anchor==anchor&&prior.viewport==viewport&&prior.size==new Vector2(width,height)&&Mathf.Approximately(prior.scale,scale))return;
            xrPopoverPositions[popup]=(anchor,viewport,new Vector2(width,height),scale);
            var offset=popup.style.translate.value;
            popup.style.transformOrigin=new TransformOrigin(Length.Percent(50),Length.Percent(100),0);
            popup.style.rotate=new Rotate(new Angle(-55),Vector3.right);
            popup.style.translate=new Translate(offset.x,offset.y,.035f*500/Mathf.Max(.01f,document.transform.lossyScale.z));
            float left=Mathf.Clamp(anchor.center.x-width*.5f,viewport.xMin+inset,Mathf.Max(viewport.xMin+inset,viewport.xMax-inset-width));
            float top=anchor.yMin-gap-height;
            if(top<viewport.yMin+inset&&anchor.yMax+gap+height<=viewport.yMax-inset)top=anchor.yMax+gap;
            top=Mathf.Clamp(top,viewport.yMin+inset,Mathf.Max(viewport.yMin+inset,viewport.yMax-inset-height));
            var local=root.ChangeCoordinatesTo(popup.parent,new Vector2(left,top));
            popup.style.right=StyleKeyword.Auto;popup.style.bottom=StyleKeyword.Auto;
            if(!float.IsFinite(popup.resolvedStyle.left)||Mathf.Abs(popup.resolvedStyle.left-local.x)>.1f)popup.style.left=local.x;
            if(!float.IsFinite(popup.resolvedStyle.top)||Mathf.Abs(popup.resolvedStyle.top-local.y)>.1f)popup.style.top=local.y;
        }
        void PositionXRPopovers()
        {
            if(!xrWorkspace||root?.panel==null)return;
            var context=root.Q("part-context");
            if(!modalOpen)xrPopoverPositions.Remove(root.Q("modal-dialog"));if(!MobileCategoryOpen)xrPopoverPositions.Remove(mobileCategories);
            if(XRMaterialPopoverOpen&&!modalOpen)
            {
                var tile=XRMaterialAnchor;
                if(XRVisibleAnchor(tile,out var item)){xrContextPositioned=true;PlaceXRPopover(context,item);}
                else if(tile!=null&&Time.frameCount<=xrPopoverRevealUntil)materialBrowser.ScrollTo(tile);
                else if(Time.frameCount>xrPopoverRevealUntil)
                {xrMaterialPopover=false;Show("part-context",false);}
            }
            else if(!XRMaterialPopoverOpen&&xrContextPositioned)
            {xrContextPositioned=false;xrPopoverPositions.Remove(context);context.style.left=StyleKeyword.Null;context.style.top=StyleKeyword.Null;context.style.bottom=StyleKeyword.Null;context.style.right=StyleKeyword.Null;context.style.rotate=StyleKeyword.Null;context.style.transformOrigin=StyleKeyword.Null;var offset=context.style.translate.value;context.style.translate=new Translate(offset.x,offset.y,0);}
            if(MobileCategoryOpen&&XRVisibleAnchor(mobileCategoryButton,out var category))PlaceXRPopover(mobileCategories,category);
            if(modalOpen&&xrModalHasAnchor)
            {
                if(XRVisibleAnchor(xrModalSource,out var current))xrModalAnchor=current;
                PlaceXRPopover(root.Q("modal-dialog"),xrModalAnchor);
            }
        }
        public void XRGuide()
        {
            var body=OpenModal("XR 围桌工坊 · 操作指南");
            Label(body,"① 在靠近身体的桌面材料条浏览分类，点材料查看上方的信息卡。点“选择材料”后，实体零件会悬浮在身前；蓝图可预装，缺少材料需补购。\n\n② 用手捏取或抓住零件，靠近亮起的兼容接口后松手安装。松手未对准接口，零件会回到身前。捏住或抓住已装部件即可拆下。\n\n③ 完成装配后准备推进液、水量和压力，再到固定位置发射。危险压力需要确认；倒数期间可以取消。\n\n④ 在缩略场景观察飞行高度，落地后用时间轴复盘、保存蓝图或对比试飞。\n\n用食指近距离按压桌面按钮，用捏取或抓取移动材料；不使用远程射线。桌面界面位置固定；信息和确认在对应条目或按钮上方局部展开。", "modal-copy");
            ModalAction("开始实验",CloseModal,"modal-close",true);
        }
        // Editor-only mouse bridge. Headsets use XRI's native world-space UI routing.
        void XRDesktopPointer(Vector2 point,bool pressed)
        {
            var all=root.Query<VisualElement>().ToList();
            bool Hit(VisualElement e)=>e.enabledInHierarchy&&Visible(e)&&WorkshopSpatialUI.ElementContains(root,e,point);
            bool InScope(VisualElement e)=>modalOpen?root.Q("modal-dialog").Contains(e):!MobileCategoryOpen||root.Q("category-popover").Contains(e)||e==mobileCategoryButton;
            if(pressed)
            {
                var button=commands.Keys.LastOrDefault(b=>InScope(b)&&Hit(b));
                if(button!=null){XRRememberPopoverSource(button);commands[button]();Refresh();return;}
                var field=all.OfType<TextField>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(field!=null){XRRequestText(field);return;}
                var toggle=all.OfType<Toggle>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(toggle!=null){toggle.value=!toggle.value;return;}
                var drop=all.OfType<DropdownField>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(drop!=null&&drop.choices.Count>0){drop.index=(drop.index+1)%drop.choices.Count;return;}
            }
            if(Mouse.current?.leftButton.isPressed==true)
            {
                var slider=all.OfType<Slider>().LastOrDefault(e=>InScope(e)&&Hit(e));
                if(slider!=null){var b=WorkshopSpatialUI.ElementBounds(root,slider.Q("unity-tracker")??slider);slider.value=Mathf.Lerp(slider.lowValue,slider.highValue,Mathf.InverseLerp(b.xMin,b.xMax,point.x));}
            }
            float scroll=Mouse.current?.scroll.ReadValue().y??0;
            if(Mathf.Abs(scroll)>.01f)
            {var view=all.OfType<ScrollView>().LastOrDefault(e=>InScope(e)&&Hit(e));if(view!=null)view.scrollOffset+=(view.mode==ScrollViewMode.Horizontal?Vector2.right:Vector2.down)*(-scroll*.35f);}
        }
    }
}
