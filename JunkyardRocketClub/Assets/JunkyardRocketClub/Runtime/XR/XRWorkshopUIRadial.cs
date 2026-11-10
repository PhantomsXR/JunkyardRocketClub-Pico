using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        public XRRocketTurntable Turntable {get;private set;}
        public bool HoverPreviewOpen=>hoverPreview&&MaterialPopover;
        bool legacyMaterialsExpanded;public bool MaterialsExpanded {get=>Toolkit?Toolkit.MaterialsExpanded:legacyMaterialsExpanded;private set=>legacyMaterialsExpanded=value;}
        bool legacyMenuExpanded;public bool MenuExpanded {get=>Toolkit?Toolkit.MenuExpanded:legacyMenuExpanded;private set=>legacyMenuExpanded=value;}
        bool legacyQuickDetachMode;public bool QuickDetachMode {get=>Toolkit?Toolkit.QuickDetachMode:legacyQuickDetachMode;private set=>legacyQuickDetachMode=value;}
        public int MaterialPage=>Toolkit?Toolkit.MaterialPage:materialPage;
        public int MaterialPages=>Toolkit?Toolkit.MaterialPages:Mathf.Max(1,Mathf.CeilToInt(S.shop.catalog.Count(d=>d.kind==Controller.Category)/(float)XRToolkitWorkshopUI.MaterialItemsPerPage));
        readonly Dictionary<Transform,Pose> radialPlanes=new Dictionary<Transform,Pose>();
        readonly HashSet<Transform> closingRadialGroups=new HashSet<Transform>();
        readonly HashSet<int> previewPointers=new HashSet<int>();
        RocketPartDefinition hoverCandidate;RectTransform hoverAnchor;float hoverAt,previewExitAt,lastRadialScale=-1;
        bool hoverPreview;int materialPage;PartKind pageCategory;float pageReadyAt;
        Button detachButton,materialsButton,menuButton;
        Canvas countdownRing;
        RectTransform assemblyDock;bool resultDismissed;
        public bool ResultPresentationReady=>Toolkit?Toolkit.ResultReady:Club.FlightCamera.ResultsReady&&(!Table.Effects||Time.unscaledTime>=Table.Effects.BurstHoldUntil);
        public bool ResultWindowOpen=>Toolkit?Toolkit.ResultWindowOpen:S.phase==SessionPhase.Result&&ResultPresentationReady&&resultPositioned&&!resultDismissed;
        public bool DesktopUIVisible=>Toolkit?Toolkit.DesktopUIVisible:S.phase!=SessionPhase.Countdown&&S.phase!=SessionPhase.Flying&&!(S.phase==SessionPhase.Result&&!ResultPresentationReady)&&!ResultWindowOpen&&!(PopoverOpen&&!MaterialPopover&&!categoryOpen);
        Quaternion RadialFrame=>Table.Layout.playSpaceAnchor.rotation;
        Vector3 RocketCenter=>Table.Layout.assemblyAnchor.position;
        const float SlotStart=-42,SlotStep=14,TileSize=56,CaptionBaseline=-32,TablePlaneOffset=-.012f;
        const float DockRadius=.205f,MaterialRadius=XRAssemblySceneLayout.InteractionRowRadius;
        static float SlotAngle(int slot)=>SlotStart+slot*SlotStep;
        Color MinimalColor(XRUIColorRole role)
        {
            switch(role)
            {
                case XRUIColorRole.Surface:return new Color(.035f,.045f,.055f,.92f);
                case XRUIColorRole.Input:return new Color(.07f,.085f,.10f,.96f);
                case XRUIColorRole.SecondaryText:return new Color(1,1,1,.65f);
                case XRUIColorRole.Dock:return new Color(1,1,1,.62f);
                case XRUIColorRole.Control:return new Color(1,1,1,.80f);
                case XRUIColorRole.Track:case XRUIColorRole.ChartGrid:return new Color(1,1,1,.20f);
                case XRUIColorRole.ChartPrevious:return new Color(1,1,1,.45f);
                case XRUIColorRole.TextSelection:return new Color(1,1,1,.22f);
                default:return new Color(1,1,1,.96f);
            }
        }
        Canvas RadialPlane(Transform parent,string name,Vector2 size,Vector3 offset,Quaternion rotation,int revealIndex=-1)
        {
            var canvas=CreateCanvas(name,parent,size);canvas.transform.localScale=Vector3.one;
            radialPlanes[canvas.transform]=new Pose(offset,rotation);PlaceRadialPlane(canvas.transform,radialPlanes[canvas.transform]);
            if(revealIndex>=0)
            {
                float scale=Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f);var target=offset;target.x*=scale;target.z*=scale;
                canvas.gameObject.AddComponent<XRRadialReveal>().Setup(this,Table.Layout.playSpaceAnchor,Table.Layout.assemblyAnchor,target,rotation,revealIndex);
            }
            return canvas;
        }
        void PlaceRadialPlane(Transform plane,Pose pose)
        {
            float scale=Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f);var offset=pose.position;offset.x*=scale;offset.z*=scale;
            var reveal=plane.GetComponent<XRRadialReveal>();if(reveal)reveal.Place(offset,pose.rotation);else plane.SetPositionAndRotation(RocketCenter+RadialFrame*offset,RadialFrame*pose.rotation);
        }
        Canvas FanPlane(Transform parent,string name,float radius,float degrees,Vector2 size,float tilt=90,int revealIndex=-1)
        {float a=degrees*Mathf.Deg2Rad;return RadialPlane(parent,name,size,new Vector3(Mathf.Sin(a)*radius,TablePlaneOffset,-Mathf.Cos(a)*radius),Quaternion.Euler(tilt,0,0),revealIndex);}
        void BuildRadialLayout()
        {
            foreach(Transform child in Table.Layout.playSpaceAnchor)if(child.name=="Baked PBR · Fixture"||child.name=="Fixture")child.gameObject.SetActive(false);
            materials=Rect(Surface.transform,"XR material fan",Vector2.zero,Vector2.zero);
            utilityDock=Rect(Surface.transform,"XR utility arc",Vector2.zero,Vector2.zero);
            var phase=RadialPlane(Surface.transform,"XR phase plane",new Vector2(560,420),new Vector3(0,.004f,0),Quaternion.Euler(90,0,0));
            radialPlanes.Remove(phase.transform);ResultCanvas=phase;
            resultFollow=phase.gameObject.AddComponent<XRHeadFollowPanel>();resultFollow.Head=S.rig.view.transform;resultFollow.enabled=false;
            phasePanel=Box(phase.transform,"XR phase content",Vector2.zero,new Vector2(560,420),Glass,false);phasePanel.gameObject.SetActive(false);
            int i=0;foreach(var item in new[]{("ranking-open","俱乐部","users"),("collection-open","蓝图","book"),("friends-open","好友","account"),("settings-open","帮助","help"),("goal-open","目标","target")})
            {
                string id=item.Item1;int index=i++;var plane=FanPlane(utilityDock,id+" plane",MaterialRadius,Mathf.Lerp(-28,28,index/4f),Vector2.one*TileSize,revealIndex:index);
                var button=MakeButton(plane.transform,id,item.Item2,()=>{if(id=="goal-open")ShowGoals();else OpenUtility(id);},Vector2.zero,Vector2.one*TileSize);
                AddCircleIcon(button,item.Item3);if(id=="points")wallet=button.GetComponentInChildren<TMP_Text>();if(id=="goal-open")status=button.GetComponentInChildren<TMP_Text>();
            }
            assemblyDock=Rect(Surface.transform,"XR assembly dock",Vector2.zero,Vector2.zero);BuildAssemblyDock();BuildArcPowerControls();materials.gameObject.SetActive(false);utilityDock.gameObject.SetActive(false);
            var ringPlane=RadialPlane(Surface.transform,"XR rocket turntable plane",new Vector2(550,550),new Vector3(0,-.007f,0),Quaternion.Euler(90,0,0));ringPlane.sortingOrder=26;
            var ringRect=Rect(ringPlane.transform,"Rocket rotation ring",Vector2.zero,new Vector2(550,550));
            var ring=ringRect.gameObject.AddComponent<XRTurntableGraphic>();Turntable=ringRect.gameObject.AddComponent<XRRocketTurntable>();Turntable.Setup(Table,ring);
            var hint=MakeText(ringPlane.transform,"notice","按住圆环 · 滑动旋转",Vector2.zero,new Vector2(550,24),14,XRUIColorRole.Text);hint.alignment=TextAlignmentOptions.Center;hint.textWrappingMode=TextWrappingModes.NoWrap;hint.overflowMode=hint.font&&hint.font.HasCharacter('…')?TextOverflowModes.Ellipsis:TextOverflowModes.Truncate;hint.margin=Vector4.zero;
            hint.gameObject.AddComponent<XRRingNotice>().Setup(hint);
            countdownRing=CreateCanvas("XR launch countdown · inside base ring",Surface.transform.parent,new Vector2(240,240));
            countdownRing.transform.rotation=RadialFrame*Quaternion.Euler(90,0,0);
            MakeText(countdownRing.transform,"countdown","3",new Vector2(0,4),new Vector2(200,140),92,XRUIColorRole.Text).alignment=TextAlignmentOptions.Center;
            MakeText(countdownRing.transform,"countdown-hint","轻触圆环取消",new Vector2(0,-72),new Vector2(230,32),16,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
            var cancel=Rect(countdownRing.transform,"countdown-cancel",Vector2.zero,new Vector2(230,230));var hit=cancel.gameObject.AddComponent<Image>();hit.color=Color.clear;var cancelButton=cancel.gameObject.AddComponent<Button>();cancelButton.targetGraphic=hit;cancelButton.transition=Selectable.Transition.None;cancelButton.navigation=new Navigation{mode=Navigation.Mode.None};cancelButton.onClick.AddListener(()=>Club.Advance());buttons["countdown-cancel"]=cancelButton;countdownRing.gameObject.SetActive(false);
        }
        void BuildAssemblyDock()
        {
            const float diameter=56;
            Button Dock(int index,string id,string title,string icon,UnityEngine.Events.UnityAction action)
            {
                // Keep the fan centred on the rocket while limiting reach and visual spread.
                var plane=FanPlane(assemblyDock,id+" plane",DockRadius,Mathf.Lerp(-40,40,index/4f),new Vector2(88,100),revealIndex:index);
                var button=MakeButton(plane.transform,id,title,()=>action(),Vector2.zero,Vector2.one*diameter);AddCircleIcon(button,icon);return button;
            }
            detachButton=Dock(0,"dock-detach","快拆","detach",()=>{if(Club.CanAssemble)ToggleQuickDetach();else Club.Back();});
            primary=Dock(1,"primary","组装完成","launch",()=>Controller.Primary());
            materialsButton=Dock(2,"dock-materials","材料","grid",ToggleMaterials);
            menuButton=Dock(3,"dock-menu","菜单","menu",ToggleMenu);
            wallet=Dock(4,"points","金币","coin",()=>OpenUtility("points")).GetComponentInChildren<TMP_Text>();
        }
        void AddCircleIcon(Button button,string symbol)
        {
            var surface=button.GetComponent<XRSpatialUISurface>();surface.Circular=true;surface.WhiteOutline=true;surface.QuietOutline=false;surface.SetVerticesDirty();
            AddMinimalIcon(button,symbol);var size=((RectTransform)button.transform).rect.size;
            var icon=button.GetComponentInChildren<XRSpatialUIIcon>();icon.rectTransform.anchoredPosition=Vector2.zero;
            icon.rectTransform.sizeDelta=new Vector2(28,28);
            var label=button.GetComponentInChildren<TMP_Text>();AlignTileCaption(label,78);label.rectTransform.anchoredPosition=new Vector2(0,-Mathf.Min(size.x,size.y)*.5f-16);
        }
        public void ToggleMaterials()
        {if(Toolkit){Toolkit.ToggleMaterials();return;}
            if(!Club.CanAssemble||Table.Spatial.Held)return;Controller.CancelSelection();hoverCandidate=null;hoverAnchor=null;QuickDetachMode=false;MaterialsExpanded=!MaterialsExpanded;
            MenuExpanded=false;SetRadialGroupVisible(utilityDock,false);
            SetRadialGroupVisible(materials,MaterialsExpanded&&!utilityDock.gameObject.activeSelf);PlaceUtilityLayer(false);
        }
        public void ToggleMenu()
        {if(Toolkit){Toolkit.ToggleMenu();return;}
            if(Table.Spatial.Held)return;Controller.CancelSelection();hoverCandidate=null;hoverAnchor=null;QuickDetachMode=false;MenuExpanded=!MenuExpanded;
            MaterialsExpanded=false;SetRadialGroupVisible(materials,false);
            SetRadialGroupVisible(preparationOptions,false);
            PlaceUtilityLayer(false);SetRadialGroupVisible(utilityDock,MenuExpanded&&!materials.gameObject.activeSelf&&!preparationOptions.gameObject.activeSelf);
        }
        void SetRadialGroupVisible(Transform root,bool visible)
        {
            if(visible)
            {
                if(closingRadialGroups.Remove(root))foreach(var item in root.GetComponentsInChildren<XRRadialReveal>())item.Resume();
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                return;
            }
            if(!root.gameObject.activeSelf)return;
            var items=root.GetComponentsInChildren<XRRadialReveal>();
            if(closingRadialGroups.Add(root))for(int i=0;i<items.Length;i++)items[i].Dismiss((items.Length-1-i)*.028f);
            if(items.All(r=>r.Hidden)){root.gameObject.SetActive(false);closingRadialGroups.Remove(root);}
        }
        void PlaceUtilityLayer(bool animate)
        {
            float radius=MaterialRadius;
            float scale=Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f);
            foreach(var plane in radialPlanes.Keys.Where(p=>p&&p.IsChildOf(utilityDock)).ToArray())
            {
                var pose=radialPlanes[plane];var direction=new Vector2(pose.position.x,pose.position.z).normalized;
                var offset=new Vector3(direction.x*radius,pose.position.y,direction.y*radius);
                if((pose.position-offset).sqrMagnitude<.000001f)continue;
                pose.position=offset;radialPlanes[plane]=pose;
                var reveal=plane.GetComponent<XRRadialReveal>();offset.x*=scale;offset.z*=scale;
                if(animate&&MenuExpanded&&reveal&&reveal.isActiveAndEnabled)reveal.Relocate(offset,pose.rotation);
                else PlaceRadialPlane(plane,pose);
            }
        }
        public void ToggleQuickDetach()
        {if(Toolkit){Toolkit.ToggleQuickDetach();return;}
            if(!Club.CanAssemble||!S.bottle||Table.Spatial.Held)return;Controller.CancelSelection();hoverCandidate=null;hoverAnchor=null;MaterialsExpanded=MenuExpanded=false;SetRadialGroupVisible(materials,false);SetRadialGroupVisible(utilityDock,false);
            QuickDetachMode=!QuickDetachMode;S.Notify(QuickDetachMode?"快拆模式 · 捏选已装部件即可拆下":"已退出快拆模式");
        }
        public void EnsureMaterialsVisible()
        {if(Toolkit){Toolkit.EnsureMaterialsVisible();return;}QuickDetachMode=false;bool changed=!MaterialsExpanded;MaterialsExpanded=true;MenuExpanded=false;SetRadialGroupVisible(utilityDock,false);if(Club.CanAssemble)SetRadialGroupVisible(materials,!utilityDock.gameObject.activeSelf);if(changed)PlaceUtilityLayer(false);}
        void ResetDockExpansion()
        {MaterialsExpanded=MenuExpanded=QuickDetachMode=false;SetRadialGroupVisible(materials,false);SetRadialGroupVisible(utilityDock,false);hoverCandidate=null;hoverAnchor=null;}
        void AddMinimalIcon(Button button,string symbol)
        {
            var label=button.GetComponentInChildren<TMP_Text>();AlignTileCaption(label,((RectTransform)button.transform).rect.width-12);
            var icon=Rect(button.transform,"White line icon",new Vector2(0,10),new Vector2(36,36)).gameObject.AddComponent<XRSpatialUIIcon>();icon.Symbol=symbol;icon.color=Color.white;icon.raycastTarget=false;
        }
        void AlignTileCaption(TMP_Text label,float width)
        {label.rectTransform.anchoredPosition=new Vector2(0,CaptionBaseline);label.rectTransform.sizeDelta=new Vector2(width,32);label.fontSize=16;label.alignment=TextAlignmentOptions.Baseline;label.textWrappingMode=TextWrappingModes.NoWrap;label.maxVisibleLines=1;label.overflowMode=label.font&&label.font.HasCharacter('…')?TextOverflowModes.Ellipsis:TextOverflowModes.Truncate;}
        void RebuildMaterialFan(int pageDirection=0)
        {
            bool alreadyVisible=MaterialsExpanded&&materials.gameObject.activeInHierarchy;
            foreach(var plane in radialPlanes.Keys.Where(p=>!p||p.IsChildOf(materials)).ToArray())radialPlanes.Remove(plane);
            hoverCandidate=null;hoverAnchor=null;Clear(materials);
            if(materialCategories){BuildCategoryRow();return;}
            if(pageCategory!=Controller.Category){pageCategory=Controller.Category;materialPage=0;}materialPage=Mathf.Clamp(materialPage,0,MaterialPages-1);
            var categoryPlane=FanPlane(materials,"Material category plane",MaterialRadius,SlotAngle(0),Vector2.one*TileSize,revealIndex:0);
            var category=MakeButton(categoryPlane.transform,"category-menu",WorkshopShop.CategoryName(Controller.Category),ShowCategories,Vector2.zero,Vector2.one*TileSize);AddCircleIcon(category,"grid");
            var parts=S.shop.catalog.Where(d=>d.kind==Controller.Category).Skip(materialPage*XRToolkitWorkshopUI.MaterialItemsPerPage).Take(XRToolkitWorkshopUI.MaterialItemsPerPage).ToArray();
            for(int i=0;i<parts.Length;i++)
            {
                var definition=parts[i];float angle=(i-(parts.Length-1)*.5f)*SlotStep;
                var plane=FanPlane(materials,"Material plane · "+definition.id,MaterialRadius,angle,Vector2.one*TileSize,revealIndex:i+1);RectTransform card=null;
                string caption=ShortMaterialName(definition);
                var button=MakeButton(plane.transform,"part-"+definition.id,caption,()=>PinMaterialPreview(definition,card),Vector2.zero,Vector2.one*TileSize);card=(RectTransform)button.transform;
                AddCircleIcon(button,definition.kind.ToString().ToLowerInvariant());button.GetComponentInChildren<XRSpatialUIIcon>().Definition=definition;
                var hover=button.gameObject.AddComponent<XRMaterialHoverPreview>();hover.Setup(this,definition,card);StyleButton(button,Controller.Selected==definition);
            }
            var navigation=FanPlane(materials,"Material page plane",MaterialRadius,SlotAngle(6),Vector2.one*TileSize,revealIndex:parts.Length+1);
            var tile=Rect(navigation.transform,"Material paging controls",Vector2.zero,Vector2.one*TileSize);
            Button PageButton(string id,int direction)
            {
                var button=MakeButton(tile,id,"",()=>ChangeMaterialPage(direction),new Vector2(0,direction<0?28:-28),new Vector2(72,36));
                var face=button.GetComponent<XRSpatialUISurface>();face.Circular=true;face.WhiteOutline=true;face.HalfCircle=direction<0?1:-1;face.SetVerticesDirty();
                AddMinimalIcon(button,direction<0?"arrow-up":"arrow-down");var icon=button.GetComponentInChildren<XRSpatialUIIcon>();icon.rectTransform.anchoredPosition=Vector2.zero;icon.rectTransform.sizeDelta=new Vector2(24,24);return button;
            }
            var previous=PageButton("material-previous",-1);previous.interactable=materialPage>0;
            var next=PageButton("material-next",1);next.interactable=materialPage<MaterialPages-1;
            var page=MakeText(tile,"material-page",(materialPage+1)+" / "+MaterialPages,Vector2.zero,new Vector2(88,32),16,XRUIColorRole.SecondaryText);AlignTileCaption(page,88);page.rectTransform.anchoredPosition=new Vector2(0,-68);
            foreach(var item in materials.GetComponentsInChildren<XRRadialReveal>())
            {
                if(pageDirection!=0){item.Complete();if(item.name.StartsWith("Material plane · "))item.SlidePage(pageDirection,true);}
                else if(alreadyVisible){if(item.name=="Material category plane")item.Complete();}
                else if(materials.gameObject.activeInHierarchy){item.Dismiss(0);closingRadialGroups.Add(materials);}
            }
        }
        public void ChangeMaterialPage(int delta)
        {if(Toolkit){Toolkit.ChangeMaterialPage(delta);return;}
            if(Time.unscaledTime<pageReadyAt)return;int page=Mathf.Clamp(materialPage+delta,0,MaterialPages-1);if(page==materialPage)return;
            ClosePopover();int direction=page>materialPage?1:-1;
            foreach(var plane in radialPlanes.Keys.Where(p=>p&&p.IsChildOf(materials)&&p.name.StartsWith("Material plane · ")).ToArray())
            {
                var ghost=Instantiate(plane.gameObject,Surface.transform);ghost.name="Outgoing material · "+plane.name;
                foreach(var behaviour in ghost.GetComponentsInChildren<MonoBehaviour>())if(behaviour is not Graphic&&behaviour is not XRRadialReveal)behaviour.enabled=false;
                var pose=radialPlanes[plane];float scale=Mathf.Clamp(S.progress?.data.uiScale??1,1,1.5f);var offset=pose.position;offset.x*=scale;offset.z*=scale;
                var reveal=ghost.GetComponent<XRRadialReveal>();reveal.Setup(this,Table.Layout.playSpaceAnchor,Table.Layout.assemblyAnchor,offset,pose.rotation,0);reveal.Complete();reveal.SlidePage(direction,false,true);
            }
            materialPage=page;pageReadyAt=Time.unscaledTime+.30f;RebuildMaterialFan(direction);
        }
        public void ResetMaterialPage(){if(Toolkit){Toolkit.ResetMaterialPage();return;}materialPage=0;}
        string ShortMaterialName(RocketPartDefinition definition)
        {
            if(definition.kind==PartKind.Bottle)return Mathf.RoundToInt(definition.capacity*1000)+" mL";
            if(definition.kind==PartKind.Fin)return definition.title.Replace("尾翼","");
            if(definition.kind==PartKind.Nozzle)return definition.title.Replace("喷嘴","");
            switch(definition.ability){case ModuleAbility.Spring:return "弹簧";case ModuleAbility.Balloon:return "气球";case ModuleAbility.FinExtension:return "延长座";case ModuleAbility.Fairing:return "整流套";case ModuleAbility.DelayValve:return "延时阀";case ModuleAbility.Parallel:return "并联架";case ModuleAbility.Separation:return "快拆";case ModuleAbility.Serial:return definition.title.Replace("连接器","接头");}
            return definition.title;
        }
        public RectTransform FindMaterialAnchor(RocketPartDefinition definition)
        {
            var parts=S.shop.catalog.Where(d=>d.kind==definition.kind).ToArray();int index=System.Array.IndexOf(parts,definition);
            if(index>=0&&index/5!=materialPage){materialPage=index/5;RebuildMaterialFan();}
            if(!buttons.TryGetValue("part-"+definition.id,out var button))return null;
            button.GetComponentInParent<XRRadialReveal>()?.Complete();return (RectTransform)button.transform;
        }
        void PositionLocalPopover(RectTransform root,RectTransform anchor)
        {
            var point=anchor?anchor.position:RocketCenter+RadialFrame*new Vector3(0,0,-.31f);
            root.SetPositionAndRotation(point+RadialFrame*new Vector3(0,.065f,.045f),RadialFrame*Quaternion.Euler(25,0,0));
            popupHoverGuardPending=true;
        }
        bool popupHoverGuardPending;
        public void MaterialHover(RocketPartDefinition definition,RectTransform anchor,bool entered)
        {
            if(entered){hoverCandidate=definition;hoverAnchor=anchor;hoverAt=Time.unscaledTime;previewExitAt=-1;}
            else if(hoverCandidate==definition){hoverCandidate=null;hoverAnchor=null;previewExitAt=Time.unscaledTime;}
        }
        void PinMaterialPreview(RocketPartDefinition definition,RectTransform anchor)
        {if(MaterialPopover&&Controller.Selected==definition){Controller.CancelSelection();return;}Controller.Inspect(definition,anchor);hoverPreview=false;}
        void ResetHoverPreview(){hoverPreview=false;previewPointers.Clear();previewExitAt=-1;}
        public void PreviewPointer(int pointer,bool entered)
        {if(entered){previewPointers.Add(pointer);previewExitAt=-1;}else{previewPointers.Remove(pointer);if(previewPointers.Count==0)previewExitAt=Time.unscaledTime;}}
        void UpdateMaterialPreview()
        {
            // Material tags open on explicit native clicks and stay tethered until dismissed.
        }
        public void DismissHoverPreview(){if(Toolkit){return;}if(HoverPreviewOpen)ClosePopover();}
        void UpdateRadialVisibility()
        {
            bool counting=S.phase==SessionPhase.Countdown;countdownRing.gameObject.SetActive(counting);
            if(counting)
            {
                countdownRing.transform.SetPositionAndRotation(RocketCenter+RadialFrame*new Vector3(0,.004f,0),RadialFrame*Quaternion.Euler(90,0,0));
            }
            bool desktop=DesktopUIVisible;
            SetRadialGroupVisible(assemblyDock,desktop);
            SetRadialGroupVisible(materials,desktop&&Club.CanAssemble&&MaterialsExpanded&&!materialSwap&&!utilityDock.gameObject.activeSelf);
            SetRadialGroupVisible(preparationOptions,desktop&&Club.CanAddPower&&!MenuExpanded&&!powerSwap&&!utilityDock.gameObject.activeSelf);
            SetRadialGroupVisible(utilityDock,desktop&&MenuExpanded&&!materials.gameObject.activeSelf&&!preparationOptions.gameObject.activeSelf);
            SetRadialGroupVisible(powerControls,desktop&&Club.CanAddPower);
            if(S.phase==SessionPhase.Result)phasePanel.gameObject.SetActive(ResultWindowOpen&&!PopoverOpen);
            RefreshArcPower();
            bool free=Table.Spatial==null||!Table.Spatial.Held&&!Table.Spatial.PreparationHeld;
            detachButton.interactable=(Club.CanAssemble&&S.bottle||Club.CanAddPower||Club.Step==HeightStep.Launch)&&free;materialsButton.interactable=Club.CanAssemble&&free;menuButton.interactable=free;
            if(QuickDetachMode&&!detachButton.interactable)QuickDetachMode=false;
            StyleDockState(detachButton,QuickDetachMode);StyleDockState(materialsButton,MaterialsExpanded);StyleDockState(menuButton,MenuExpanded);
            SetText("dock-detach-label",QuickDetachMode?"结束快拆":Club.CanAddPower?"返回装配":Club.Step==HeightStep.Launch?"返回准备":"快拆");
            if(Turntable)Turntable.transform.parent.gameObject.SetActive(counting||(!PopoverOpen||MaterialPopover)&&desktop);
            if(labels.TryGetValue("rotation-hint",out var rotationHint))rotationHint.gameObject.SetActive(!counting);
            if(buttons.TryGetValue("material-previous",out var previous))previous.interactable=materialPage>0&&Time.unscaledTime>=pageReadyAt;
            if(buttons.TryGetValue("material-next",out var nextPage))nextPage.interactable=materialPage<MaterialPages-1&&Time.unscaledTime>=pageReadyAt;
            if(!Mathf.Approximately(lastRadialScale,Surface.transform.localScale.x))
            {
                lastRadialScale=Surface.transform.localScale.x;
                foreach(var dead in radialPlanes.Keys.Where(p=>!p).ToArray())radialPlanes.Remove(dead);
                foreach(var plane in radialPlanes)if(plane.Key.gameObject.activeInHierarchy)PlaceRadialPlane(plane.Key,plane.Value);
            }
        }
        public bool ReopenResult()
        {if(Toolkit){return Toolkit.ReopenResult();}if(S.phase!=SessionPhase.Result||!resultDismissed)return false;resultDismissed=false;phasePanel.gameObject.SetActive(true);return true;}
        void StyleDockState(Button button,bool active)
        {var feedback=button.GetComponent<XRUGUIButtonFeedback>();if(feedback.Selected!=active)StyleButton(button,active);}
    }
    public sealed class XRMaterialHoverPreview:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        XRWorkshopUI owner;RocketPartDefinition definition;RectTransform anchor;
        public void Setup(XRWorkshopUI ui,RocketPartDefinition part,RectTransform rect){owner=ui;definition=part;anchor=rect;}
        public void OnPointerEnter(PointerEventData e)=>owner.MaterialHover(definition,anchor,true);
        public void OnPointerExit(PointerEventData e)=>owner.MaterialHover(definition,anchor,false);
    }
    public sealed class XRPopoverHoverGuard:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        public XRWorkshopUI Owner;
        public void OnPointerEnter(PointerEventData e)=>Owner.PreviewPointer(e.pointerId,true);
        public void OnPointerExit(PointerEventData e)=>Owner.PreviewPointer(e.pointerId,false);
    }
}
