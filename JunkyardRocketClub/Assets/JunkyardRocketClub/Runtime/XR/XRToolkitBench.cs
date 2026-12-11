using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly List<Surface> dock=new(),row=new();Surface ringSurface,waterSurface,pressureSurface,countdown;
        XRToolkitArc waterArc,pressureArc;XRToolkitRing ring;VisualElement notice;string noticeText,rowMode="none",nextRow;float rowAt,dockAt;bool rowChanging,rowEntering,categories,dockEntering,dockWasVisible;const float Pixels=.00064f;
        Surface TableSurface(string id,Vector2 size,Vector3 offset)
        {var s=NewSurface(id,size);s.TableAligned=true;s.Offset=offset;s.Rotation=Quaternion.Euler(90,0,0);Place(s);return s;}
        void Place(Surface s)
        {
            float scale=PresentationScale;var p=DeskOffset(s);var position=Table.Layout.assemblyAnchor.position+Table.Layout.playSpaceAnchor.rotation*p;position.y=Table.Layout.materialAnchor.position.y;var rotation=Table.Layout.playSpaceAnchor.rotation*s.Rotation;var localScale=Vector3.one*.32f*scale;if(s.Transform.position!=position||s.Transform.rotation!=rotation)s.Transform.SetPositionAndRotation(position,rotation);if(s.Transform.localScale!=localScale)s.Transform.localScale=localScale;
        }
        Surface Tile(List<Surface> group,string id,string title,string icon,float radius,float degrees,Action action)
        {
            float a=degrees*Mathf.Deg2Rad;var s=TableSurface(id+"-plane",new Vector2(88,98),new Vector3(Mathf.Sin(a)*radius,-.012f,-Mathf.Cos(a)*radius));group.Add(s);
            var b=Button(s.Root,id,"",action);b.AddToClassList("tile");themed.RemoveAll(t=>t.element==b&&t.kind==1);b.style.backgroundColor=Color.clear;var image=new HeightIcon(icon);image.AddToClassList("tile-icon");b.Add(image);Theme(image,XRUIColorRole.Icon);
            var label=Text(s.Root,id+"-label",title,15);label.AddToClassList("tile-caption");return s;
        }
        void BuildBench()
        {
            RebuildModeDock();
            ringSurface=TableSurface("rotation-ring",new Vector2(550,550),Vector3.zero);ringSurface.Document.GetComponent<BoxCollider>().center=Vector3.back*(.025f/ringSurface.Transform.lossyScale.z);ring=new XRToolkitRing();
            ring.Paint=()=>Colour(XRUIColorRole.Icon);ring.Fill=()=>Colour(XRUIColorRole.AssemblyArea);ring.Rotate=delta=>{if(AvatarEditing)avatarStage.Rotate(delta);else Table.Assembly.RotateView(delta);};ring.Available=()=>AvatarEditing&&!PopoverOpen||Table.Assembly.Active&&(Club.CanAssemble||Club.CanAddPower)&&!S.IsTransferring&&!Table.Spatial.Held&&!Controller.InputBlocked;
            ringSurface.Root.Add(ring);Track(ring);notice=new VisualElement{pickingMode=PickingMode.Ignore};notice.style.position=Position.Absolute;notice.style.width=550;notice.style.height=550;ringSurface.Root.Add(notice);
            waterSurface=TableSurface("water-arc",new Vector2(760,760),new Vector3(0,-.012f,0));pressureSurface=TableSurface("pressure-arc",new Vector2(760,760),new Vector3(0,-.012f,0));
            waterArc=Arc(waterSurface,-1);pressureArc=Arc(pressureSurface,1);
            countdown=TableSurface("countdown",new Vector2(240,240),new Vector3(0,-.006f,0));var cancel=Button(countdown.Root,"countdown-cancel","",()=>Club.Advance());cancel.style.position=Position.Absolute;cancel.style.left=cancel.style.top=0;cancel.style.width=240;cancel.style.height=240;cancel.style.backgroundColor=Color.clear;cancel.style.borderLeftWidth=cancel.style.borderRightWidth=cancel.style.borderTopWidth=cancel.style.borderBottomWidth=0;cancel.RemoveFromClassList("control");var sheen=cancel.Q(className:"interaction-sheen");themed.RemoveAll(t=>t.element==cancel&&(t.kind==1||t.kind==2)||t.element==sheen);sheen?.RemoveFromHierarchy();
            var count=Text(cancel,"countdown","3",88);count.style.unityTextAlign=TextAnchor.MiddleCenter;count.style.marginTop=36;Text(cancel,"countdown-hint","轻触圆环取消",15).style.unityTextAlign=TextAnchor.MiddleCenter;
        }
        XRToolkitArc Arc(Surface s,int side)
        {
            // The visual planes stay coplanar. Offset only the broad-phase fronts:
            // Unity's world-document raycast assumes no two collider hits have the
            // exact same distance, even when their pickable shapes are disjoint.
            s.Document.GetComponent<BoxCollider>().center+=Vector3.back*((side<0?.008f:.012f)/s.Transform.lossyScale.z);
            var arc=new XRToolkitArc{StartAngle=side*60,EndAngle=side*120,Pressure=side>0};arc.name=side<0?"water-slider":"pressure-slider";arc.Begin=()=>S.BeginDesignEdit();arc.Commit=()=>S.SaveBlueprint();arc.Changed=v=>{if(!Club.CanAddPower)return;if(side<0)Club.SetFill(Mathf.Round(v*.85f*100)/100,false);else Club.SetPressure(Mathf.Round(v*Club.PressureLimit),false);};
            arc.Palette=()=>facade.ActivePalette;arc.HighContrast=()=>S.progress.data.uiHighContrast;s.Root.Add(arc);Track(arc);
            var p=arc.Point(0)+new Vector2(side*26,58);var caption=Text(s.Root,arc.name+"-title",side<0?"液体":"气体",15,true);Absolute(caption,p-new Vector2(90,0),new Vector2(180,28));caption.style.unityTextAlign=TextAnchor.MiddleCenter;
            var value=Text(s.Root,side<0?"water-value":"pressure-value","",21);Absolute(value,p+new Vector2(-90,30),new Vector2(180,32));value.style.unityTextAlign=TextAnchor.MiddleCenter;
            if(side>0){var risk=Text(s.Root,"pressure-risk","",13,true);Absolute(risk,p+new Vector2(-98,65),new Vector2(196,32));risk.style.unityTextAlign=TextAnchor.MiddleCenter;}return arc;
        }
        static void Absolute(VisualElement e,Vector2 p,Vector2 size){e.style.position=Position.Absolute;e.style.left=p.x;e.style.top=p.y;e.style.width=size.x;e.style.height=size.y;}
        public void ToggleMaterials(){if(AvatarEditing){ShowAvatarCategories();return;}if(!CanEditMaterials||Table.Spatial.Held)return;Controller.CancelSelection();QuickDetachMode=false;MaterialsExpanded=!MaterialsExpanded;MenuExpanded=false;RequestRow(MaterialsExpanded?"materials":"none");}
        public void EnsureMaterialsVisible(){MaterialsExpanded=true;MenuExpanded=false;QuickDetachMode=false;RequestRow("materials");}
        public void ShowMaterials(){categories=false;if(MaterialsExpanded)RequestRow("materials",true);}
        public void ShowCategories(){MaterialsExpanded=true;MenuExpanded=false;materialCategoryPage=Mathf.Max(0,Array.IndexOf(MaterialKinds,Controller.Category)/MaterialItemsPerPage);RequestRow("categories");}
        public void ToggleMenu(){if(AvatarEditing){EndAvatarEditing();return;}if(Table.Spatial.Held)return;Controller.CancelSelection();MenuExpanded=!MenuExpanded;if(MenuExpanded)menuPage=0;MaterialsExpanded=false;QuickDetachMode=false;RequestRow(MenuExpanded?"menu":!RoomMode&&Club.CanAddPower?"power":"none");}
        public void ToggleQuickDetach(){if(Club.CanAddPower){Club.Back();return;}if(!Club.CanAssemble)return;Controller.CancelSelection();QuickDetachMode=!QuickDetachMode;S.Notify(QuickDetachMode?"快拆自由模式 · 捏住部件拆下，松手归位":"已退出快拆");}
        public void ResetMaterialPage(){MaterialPage=0;}
        public void ChangeMaterialPage(int delta)=>SlideMaterialPage(delta);
        void RequestRow(string mode,bool force=false)
        {
            if(!force&&(nextRow??rowMode)==mode)return;FinishMaterialPage();nextRow=mode;rowEntering=false;rowChanging=true;rowAt=Time.unscaledTime;
            foreach(var s in row){s.ExitAlpha=s.Root.resolvedStyle.opacity;SetInputReady(s,false);}
        }
        void RevealTile(Surface s,float progress,bool outgoing=false)
        {
            float e=Ease(progress),radius=new Vector2(s.Offset.x,s.Offset.z).magnitude;
            float a=Mathf.Atan2(s.Offset.x,-s.Offset.z)+(outgoing?progress*progress*5:-(1-e)*7)*Mathf.Deg2Rad;
            radius*=outgoing?Mathf.Lerp(1,.985f,progress*progress):Mathf.Lerp(.975f,1,e);
            s.MotionOffset=new Vector3(Mathf.Sin(a)*radius-s.Offset.x,0,-Mathf.Cos(a)*radius-s.Offset.z);
            s.Root.style.opacity=outgoing?s.ExitAlpha*(1-Mathf.SmoothStep(0,1,progress)):Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.6f));Place(s);
        }
        void AnimateRow()
        {
            AnimateMaterialPage();AnimateMemberInvite();bool reduced=S.progress.data.uiReduceMotion;
            if(dockEntering)
            {
                bool done=true;for(int i=0;i<dock.Count;i++){float p=reduced?1:Mathf.Clamp01((Time.unscaledTime-dockAt-XRRadialReveal.DelayFor(i))/XRRadialReveal.TravelSeconds);RevealTile(dock[i],p);SetInputReady(dock[i],p>=1);done&=p>=1;}dockEntering=!done;
            }
            if(!rowChanging&&!rowEntering)return;
            if(rowEntering)
            {
                bool done=true;for(int i=0;i<row.Count;i++){float p=reduced?1:Mathf.Clamp01((Time.unscaledTime-rowAt-XRRadialReveal.DelayFor(i))/XRRadialReveal.TravelSeconds);RevealTile(row[i],p);SetInputReady(row[i],p>=1);done&=p>=1;}rowEntering=!done;return;
            }
            bool hidden=true;for(int i=0;i<row.Count;i++){float p=reduced?1:Mathf.Clamp01((Time.unscaledTime-rowAt-(row.Count-1-i)*.028f)/.14f);RevealTile(row[i],p,true);hidden&=p>=1;}
            if(!hidden)return;foreach(var s in row.ToArray())Remove(s);row.Clear();rowMode=nextRow;nextRow=null;rowChanging=false;categories=rowMode=="categories";BuildRow();
            rowAt=Time.unscaledTime;rowEntering=row.Count>0;foreach(var s in row){s.Root.style.opacity=0;SetInputReady(s,false);}
        }
        void BuildRow()
        {
            const float radius=XRAssemblySceneLayout.InteractionRowRadius;
            if(AvatarEditing){BuildAvatarRow(radius);return;}
            if(rowMode=="room-members"||rowMode=="room-teams"){BuildRoomMembers(radius,rowMode=="room-teams");}
            else if(rowMode=="menu")
            {
                BuildMenuRow(radius);
            }
            else if(rowMode=="categories")
            {
                BuildMaterialCategoryItems();BuildRowPager("material-category",materialCategoryPage,MaterialCategoryPages,ChangeMaterialCategoryPage);
            }
            else if(rowMode=="materials")
            {
                Tile(row,"category-menu",HeightWorkshopUI.CategoryName(Controller.Category),"grid",radius,-42,ShowCategories);BuildMaterialItems();if(TutorialPractice)return;
                BuildRowPager("material",MaterialPage,MaterialPages,ChangeMaterialPage);
            }
            else if(rowMode=="power")
            {Tile(row,"power-back","返回组装","back",radius,-14,()=>Club.Back());Tile(row,"liquid-options","液体类别","water",radius,0,()=>RequestRow("liquids"));Tile(row,"gas-options","气体类别","Utility",radius,14,()=>RequestRow("gases"));}
            else if(rowMode=="liquids"||rowMode=="gases")
            {
                int n=1+(rowMode=="liquids"?WorkshopAssets.Active.liquids.Length:RocketGasDefinition.All.Length),i=0;
                void Choice(string id,string title,string icon,Action a){Tile(row,id,title,icon,radius,(i++-(n-1)*.5f)*14,a);}
                Choice("propellant-back","返回动力","back",()=>RequestRow("power"));if(rowMode=="liquids")foreach(var liquid in WorkshopAssets.Active.liquids){var v=liquid;Choice("liquid-"+v.id,v.title,"water",()=>Propellant(v.title,v.description+"\n密度 "+v.density.ToString("F2")+" kg/L · 切换后泄压。",()=>{if(S.liquid!=v)S.SelectLiquid(v);}));}
                else foreach(var gas in RocketGasDefinition.All){var v=gas;Choice("gas-"+v.id,v.title,"Utility",()=>Propellant(v.title,v.description+"\n标准供气额度已含运营费（0.5 L、30% 水、64 格空气）；大装量、高压与特殊气体另计。切换后重新加压，起飞才扣费。",()=>Club.SelectGas(v.id)));}
            }
        }
        void Propellant(string title,string copy,Action change){var w=Window(title,300,360);Text(Body(w),"propellant-description",copy);var confirm=Button(w.Root,"propellant-confirm","确认切换",()=>{if(Club.CanAddPower)change();ClosePopover();RequestRow("power");});confirm.AddToClassList("footer");MakePrimary(confirm);}
        void RefreshBench()
        {
            SyncUIMode();RefreshAvatarEditing();
            RefreshRecycling();RefreshRoomMembers();
            string key=S.phase+"/"+Club.Step+"/"+FreeRoomActive+"/"+RoomMode+"/"+(RoomMode?Club.Friends.Network.State?.phase.ToString():"");if(state!=key){bool returnedToBuild=S.phase==SessionPhase.Build&&state!=null&&state.StartsWith("Result/",StringComparison.Ordinal);state=key;ClosePopover();if(S.phase!=SessionPhase.Result){if(Result!=null){Dismiss(Result);Result=null;}ResultScroll=null;DisplayedResult=null;resultSource=null;}
                MenuExpanded=false;MaterialsExpanded=false;if(!AvatarEditing)RequestRow(!RoomMode&&Club.CanAddPower?"power":"none");
                if(returnedToBuild&&!RoomMode&&!AvatarEditing&&Club.CanAssemble){Controller.ChooseCategory(!S.bottle?PartKind.Bottle:!S.HasCustomNozzle?PartKind.Nozzle:Controller.Category);MaterialsExpanded=true;RequestRow("materials",true);}}
            RestoreSoloNavigation();bool placed=Table.Layout.gameObject.activeInHierarchy;bool visible=placed&&DesktopUIVisible;if(visible&&!dockWasVisible){dockAt=Time.unscaledTime;dockEntering=true;foreach(var tile in dock){tile.Root.style.opacity=0;SetInputReady(tile,false);}}dockWasVisible=visible;foreach(var s in dock){Show(s,visible);Place(s);}foreach(var s in row){Show(s,visible&&(!RoomMode||rowMode=="menu"||rowMode=="room-members"||rowMode=="room-teams"||MaterialContextVisible));s.Root.SetEnabled(AvatarEditing||rowMode=="menu"||rowMode=="room-members"||rowMode=="room-teams"||!RoomMode||CanEditMaterials);Place(s);}
            Show(ringSurface,placed&&!CarryingRoomRocket&&!WindowFocused&&!ResultWindowOpen);Place(ringSurface);
            ring.SetPassthroughFill(ringSurface.Transform,XRDisplayPolicy.PicoDevice&&FreeRoomActive,ringSurface.Visible);
            ring.SetEnabled(ring.Available()||S.phase==SessionPhase.Countdown);SetInputReady(ringSurface,ring.enabledInHierarchy);
            SetNotice(CompactBenchHint());RefreshAssemblyGoal();
            foreach(var s in new[]{waterSurface,pressureSurface}){Show(s,visible&&!RoomMode&&!AvatarEditing&&Club.CanAddPower);Place(s);}waterArc.SetEnabled(!RoomMode&&!AvatarEditing&&Club.CanAddPower&&!Controller.InputBlocked);pressureArc.SetEnabled(!RoomMode&&!AvatarEditing&&Club.CanAddPower&&!Controller.InputBlocked&&S.fill>.01f);
            waterArc.RefreshValue(waterArc.Dragging?waterArc.Value:S.fill/.85f,waterArc.SafeEnd,waterArc.DangerStart);float safe=Club.WeakestBottle/Mathf.Max(1,Club.PressureLimit);pressureArc.RefreshValue(pressureArc.Dragging?pressureArc.Value:Club.PreparedPressure/Mathf.Max(1,Club.PressureLimit),safe,safe*1.23f);
            Set("water-value",Mathf.RoundToInt(S.fill*100)+" %");Set("pressure-value",Club.PreparedPressure.ToString("F0")+" 格");Set("pressure-risk",S.fill<=.01f?"先加水，再加压":Club.PressureRisk);Set("water-slider-title","液体 · "+(S.liquid?S.liquid.title:"水"));Set("pressure-slider-title","气体 · "+RocketGasDefinition.Get(S.gasId).title);
            if(walletSurface!=null){Show(walletSurface,(visible||WalletSpending&&placed)&&!RoomMode&&!TutorialActive);PositionWallet();}
            Set("primary-label",AvatarEditing?"应用":RoomMode?RoomPrimaryText():FreeRoomActive&&Club.CanAddPower?"放置火箭":Club.PrimaryText.Replace("→","").Trim());Buttons["primary"].SetEnabled(AvatarEditing?!PopoverOpen:(!RoomMode?Club.PrimaryAvailable:RoomPrimaryAvailable())&&!BenchInputBlocked&&!Table.Spatial.Held&&!PowerDragging);
            PaintLaunchAvailability(Buttons["primary"]);
            var materialTile=dock.FirstOrDefault(s=>s.Root.name=="dock-materials-plane");if(materialTile!=null){Show(materialTile,visible&&!AvatarEditing&&MaterialContextVisible);Buttons["dock-materials"].SetEnabled(AvatarEditing||CanEditMaterials);}
            Buttons["primary"].Q<HeightIcon>()?.SetSymbol(AvatarEditing||RoomMode?"check":"launch");Buttons["dock-menu"].Q<HeightIcon>()?.SetSymbol(AvatarEditing?"back":RoomMode?"users":"menu");
            if(AvatarEditing){Set("dock-menu-label","返回");}
            else {Set("dock-materials-label","材料");Set("dock-menu-label",RoomMode?"房间":"菜单");}
            foreach(var pair in Buttons)if(pair.Key.StartsWith("part-",StringComparison.Ordinal))pair.Value.EnableInClassList("selected",Controller.Selected&&pair.Key=="part-"+Controller.Selected.id);
            PaintTileSelection(Buttons["dock-materials"],AvatarEditing?avatarCategories:MaterialsExpanded);PaintTileSelection(Buttons["dock-menu"],MenuExpanded);
            RefreshRowPager("material",MaterialPage,MaterialPages);RefreshRowPager("material-category",materialCategoryPage,MaterialCategoryPages);RefreshRowPager("menu",menuPage,menuPages);if(AvatarEditing)RefreshRowPager("avatar",avatarCategories?avatarCategoryPage:avatarPage,AvatarPages);
            bool counting=placed&&(RoomMode?Club.Friends.Network.State?.phase==Multiplayer.HeightMatchPhase.Countdown:S.phase==SessionPhase.Countdown);Show(countdown,counting);Place(countdown);
            if(FreeRoomActive&&counting){var at=Table.FreeRoom.LaunchPoint+Vector3.up*(Table.FreeRoom.RocketHeight+.12f);countdown.Transform.SetPositionAndRotation(at,UserFacingRotation(at));}
            float remaining=counting?(RoomMode?(float)(Club.Friends.Network.State.deadline-Club.Friends.Network.ServerNow):S.CountdownRemaining):0;Set("countdown",Mathf.Max(1,Mathf.CeilToInt(remaining)).ToString());Buttons["countdown-cancel"].SetEnabled(!RoomMode);Set("countdown-hint",RoomMode||FreeRoomActive?"":"轻触圆环取消");
        }
        void SetNotice(string text)
        {
            text=ClubLocale.Translate(text);if(noticeText==text)return;noticeText=text;Forget(notice);notice.Clear();if(string.IsNullOrEmpty(text))return;
            var label=Text(notice,"ring-notice",text,16);Absolute(label,new Vector2(102,462),new Vector2(346,30));label.style.unityTextAlign=TextAnchor.MiddleCenter;label.style.whiteSpace=WhiteSpace.NoWrap;label.style.textOverflow=TextOverflow.Ellipsis;label.style.overflow=Overflow.Hidden;
        }
    }
    public sealed class XRToolkitArc:VisualElement
    {
        public int DrawCount {get;private set;}
        public float StartAngle,EndAngle,Radius=350,Value,SafeEnd=.77f,DangerStart=.95f;public bool Pressure;public bool Dragging {get;private set;}int pointer=-1;
        public Action Begin,Commit;public Action<float> Changed;public Func<XRUIColorPalette> Palette;public Func<bool> HighContrast;
        public Vector2 Point(float t){float a=Mathf.Lerp(StartAngle,EndAngle,t)*Mathf.Deg2Rad;return new Vector2(380+Mathf.Sin(a)*Radius,380+Mathf.Cos(a)*Radius);}
        float Read(Vector2 p)=>Mathf.Clamp01(Mathf.DeltaAngle(StartAngle,Mathf.Atan2(p.x-380,p.y-380)*Mathf.Rad2Deg)/(EndAngle-StartAngle));
        public override bool ContainsPoint(Vector2 p)=>Vector2.Distance(p,Point(Read(p)))<=22;
        public XRToolkitArc()
        {
            style.width=760;style.height=760;style.position=Position.Absolute;generateVisualContent+=Draw;
            RegisterCallback<PointerDownEvent>(e=>{if(!enabledInHierarchy||Dragging)return;pointer=e.pointerId;Dragging=true;Begin?.Invoke();this.CapturePointer(pointer);Set(e.localPosition);e.StopPropagation();});
            RegisterCallback<PointerMoveEvent>(e=>{if(Dragging&&pointer==e.pointerId){Set(e.localPosition);e.StopPropagation();}});RegisterCallback<PointerUpEvent>(e=>{if(pointer==e.pointerId)End();});RegisterCallback<PointerCancelEvent>(_=>End());RegisterCallback<DetachFromPanelEvent>(_=>End());RegisterCallback<PointerCaptureOutEvent>(_=>End());
        }
        public void RefreshValue(float value,float safe,float danger){if(Mathf.Approximately(Value,value)&&Mathf.Approximately(SafeEnd,safe)&&Mathf.Approximately(DangerStart,danger))return;Value=value;SafeEnd=safe;DangerStart=danger;MarkDirtyRepaint();}
        void Set(Vector2 p){if(!float.IsFinite(p.x)||!float.IsFinite(p.y)||p.x< -32||p.y< -32||p.x>792||p.y>792)return;Value=Read(p);Changed?.Invoke(Value);MarkDirtyRepaint();}
        public void CancelGesture(){if(!Dragging)return;Dragging=false;int id=pointer;pointer=-1;if(this.HasPointerCapture(id))this.ReleasePointer(id);}
        void End(){if(!Dragging)return;Dragging=false;int id=pointer;pointer=-1;if(this.HasPointerCapture(id))this.ReleasePointer(id);Commit?.Invoke();}
        Color At(float t)
        {
            var palette=Palette();Color c=palette.Resolve(Pressure?XRUIColorRole.PressureSafe:XRUIColorRole.Progress,HighContrast(),false);if(!Pressure)return c;
            var warning=palette.Resolve(XRUIColorRole.PressureWarning,HighContrast(),false);var danger=palette.Resolve(XRUIColorRole.PressureDanger,HighContrast(),false);
            c=Color.Lerp(c,warning,Mathf.SmoothStep(0,1,Mathf.InverseLerp(SafeEnd-.04f,SafeEnd+.04f,t)));return Color.Lerp(c,danger,Mathf.SmoothStep(0,1,Mathf.InverseLerp(DangerStart-.035f,DangerStart+.035f,t)));
        }
        void Draw(MeshGenerationContext context)
        {
            if(Palette==null)return;DrawCount++;var pen=context.painter2D;pen.lineCap=LineCap.Round;pen.lineWidth=12;
            for(int i=0;i<60;i++){float a=i/60f,b=(i+1)/60f;var c=At((a+b)*.5f);c.a*=b<=Value?1:.45f;pen.strokeColor=c;pen.BeginPath();pen.MoveTo(Point(a));pen.LineTo(Point(b));pen.Stroke();}
            pen.fillColor=Palette().Resolve(XRUIColorRole.Thumb,HighContrast(),false);pen.BeginPath();pen.Arc(Point(Value),14,0,360);pen.Fill();pen.fillColor=At(Value);pen.BeginPath();pen.Arc(Point(Value),8,0,360);pen.Fill();
        }
    }
    public sealed class XRToolkitRing:VisualElement
    {
        public const float VisualRadius=236,InteractionRadius=262;
        const float FillRadius=VisualRadius-2;
        static readonly Vector2 Centre=new(275,275);
        XRPicoAssemblyRingVisual worldVisual;
        bool usePassthroughFill;
        public static float TabletopRadius(float presentationScale)=>InteractionRadius*.00064f*Mathf.Max(0,presentationScale);
        public Action<float> Rotate;public Func<bool> Available;public Func<Color> Paint,Fill;int pointer=-1;Vector2 last;public bool Dragging=>pointer>=0;
        public XRToolkitRing()
        {
            style.width=550;style.height=550;style.position=Position.Absolute;
            generateVisualContent+=Draw;
            RegisterCallback<PointerDownEvent>(e=>
            {
                if(Available?.Invoke()!=true||Dragging)return;
                pointer=e.pointerId;
                last=e.localPosition;
                this.CapturePointer(pointer);
                RefreshAppearance();
            });
            RegisterCallback<PointerMoveEvent>(e=>
            {
                if(e.pointerId!=pointer)return;
                if(Available?.Invoke()!=true){Cancel();return;}
                var local=e.localPosition;
                if(!float.IsFinite(local.x)||!float.IsFinite(local.y)||local.x< -32||local.y< -32||local.x>582||local.y>582)return;
                var next=(Vector2)local;
                float delta=RotationDelta(last,next);
                last=next;
                if(Mathf.Abs(delta)<28)Rotate?.Invoke(-delta);
            });
            RegisterCallback<PointerUpEvent>(e=>{if(e.pointerId==pointer)Cancel();});
            RegisterCallback<PointerCancelEvent>(_=>Cancel());
            RegisterCallback<PointerCaptureOutEvent>(_=>Cancel());
            RegisterCallback<DetachFromPanelEvent>(_=>Cancel());
        }
        public static float RotationDelta(Vector2 previous,Vector2 next)
        {var movement=next-previous;var radial=(next+previous)*.5f-new Vector2(275,275);float radius=radial.magnitude;return radius>=32?(radial.y*movement.x-radial.x*movement.y)/(Mathf.Max(110,radius)*Mathf.Max(32,radius))*Mathf.Rad2Deg:movement.x*.22f;}
        static float Angle(Vector2 p)=>Mathf.Atan2(p.x-275,p.y-275)*Mathf.Rad2Deg;
        void Cancel(){int old=pointer;pointer=-1;if(old>=0){if(this.HasPointerCapture(old))this.ReleasePointer(old);RefreshAppearance();}}
        public override bool ContainsPoint(Vector2 p){return (p-new Vector2(275,275)).sqrMagnitude<=InteractionRadius*InteractionRadius;}
        Color FillColour()
        {
            var colour=Fill?.Invoke()??new Color(1,1,1,.02f);
            colour.a=Mathf.Clamp(colour.a,0,.02f);
            return colour;
        }
        Color StrokeColour()
        {
            var colour=Paint?.Invoke()??Color.white;
            colour.a*=Dragging?1:.68f;
            return colour;
        }
        internal void SetPassthroughFill(Transform parent,bool passthrough,bool visible)
        {
            if(passthrough&&!worldVisual)
            {
                var shader=Resources.Load<Shader>("XRShared/AssemblyRing");
                if(!shader)return;
                var graphic=new GameObject("Assembly ring fill");
                graphic.transform.SetParent(parent,false);
                worldVisual=graphic.AddComponent<XRPicoAssemblyRingVisual>();
                worldVisual.Setup(shader,FillRadius);
            }
            if(worldVisual)worldVisual.SetVisible(passthrough&&visible);
            if(usePassthroughFill==passthrough)return;
            usePassthroughFill=passthrough;
#if DEVELOPMENT_BUILD || JRC_PICO_DEVICE_TEST
            Debug.Log($"[PICO Ring] passthrough fill={usePassthroughFill}");
#endif
            RefreshAppearance();
        }
        internal void RefreshAppearance()
        {
            if(usePassthroughFill&&worldVisual)worldVisual.SetInk(FillColour());
            MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            if(!usePassthroughFill)
            {
                pen.fillColor=FillColour();pen.BeginPath();pen.Arc(Centre,FillRadius,0,360);pen.Fill();
            }
            DrawStroke(pen,StrokeColour());
        }
        static void DrawStroke(Painter2D pen,Color colour)
        {
            pen.strokeColor=colour;pen.lineWidth=1.7f;pen.lineCap=LineCap.Round;
            for(int i=0;i<64;i++){float angle=i*360f/64;pen.BeginPath();pen.Arc(Centre,VisualRadius,angle,angle+3.6f);pen.Stroke();}
        }
    }
}
