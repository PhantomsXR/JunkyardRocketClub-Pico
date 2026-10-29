using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class WorkshopAssemblyPanel:MonoBehaviour
    {
        public VisualTreeAsset layout;public StyleSheet styles;
        WorkshopAssemblyInspection owner;UIDocument document;VisualElement root,content,actions;
        Label title,state,details;Button confirm,undo;TextField search;ListView library;string query="";bool unlockedOnly;
        readonly Dictionary<Button,Action> commands=new Dictionary<Button,Action>();
        LineRenderer tether;bool positioned;ScrollView pressedScroll;VisualElement pressedElement;
        readonly WorkshopSpatialUI spatial=new WorkshopSpatialUI();
        public bool LayoutClear {get;private set;}
        public Vector2 WorldSize=>Vector2.Scale(document.worldSpaceSize,new Vector2(transform.lossyScale.x,transform.lossyScale.y))/500;
        public bool IsLayoutClear()=>spatial.IsClear(owner.session.rig.view,transform,WorldSize,owner.Selected?owner.Selected.transform:null);
        public string Text=>details?.text;
        public int FilteredCount {get;private set;}
        public void Setup(WorkshopAssemblyInspection controller)
        {
            owner=controller;document=GetComponent<UIDocument>();document.visualTreeAsset=layout;
            root=document.rootVisualElement;root.styleSheets.Add(styles);root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
            WorkshopControlSkin.Apply(root,owner.session.rig.touch);
            // All platforms share our scene-ray route. Prevent native Clickable from also firing.
            root.RegisterCallback<PointerDownEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
            tether=WorkshopArt.Line("Selected component leader",transform,new[]{Vector3.zero,Vector3.zero},new Color(.95f,.75f,.32f),.0018f);tether.useWorldSpace=true;
        }
        Button Button(VisualElement parent,string text,Action command,bool primary=false)
        {
            var b=new Button{ text=text };b.AddToClassList(primary?"primary":"tool");parent.Add(b);commands[b]=command;
            return b;
        }
        VisualElement Row(VisualElement parent){var r=new VisualElement();r.AddToClassList("row");parent.Add(r);return r;}
        void Label(string text,string style="note"){var l=new Label(text);l.AddToClassList(style);content.Add(l);}
        public void Refresh(bool rebuild=true)
        {
            if(!owner||!owner.Selected)return;
            if(rebuild||content==null)Build();UpdateDetails();
        }
        void Build()
        {
            var current=document.rootVisualElement;
            if(root!=current||!current.styleSheets.Contains(styles))
            {
                root=current;root.styleSheets.Add(styles);root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
                WorkshopControlSkin.Apply(root,owner.session.rig.touch);
                root.RegisterCallback<PointerDownEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(e=>e.StopImmediatePropagation(),TrickleDown.TrickleDown);
            }
            root.Clear();commands.Clear();search=null;library=null;undo=null;
            var card=new VisualElement();card.AddToClassList("assembly-card");root.Add(card);
            var header=Row(card);title=new Label();title.AddToClassList("heading");header.Add(title);
            if(WorkshopLooseLayout.UsesPointer(owner.session)){var list=Button(header,"组件",owner.ShowPartList);list.style.flexGrow=0;list.style.width=76;list.style.fontSize=19;}
            var close=Button(header,"合拢",()=>{owner.Close();var phone=owner.session.GetComponent<WorkshopMobileController>();if(phone)phone.SetView(PhoneView.Workbench);});close.style.flexGrow=0;close.style.width=76;close.style.fontSize=19;
            state=new Label();state.AddToClassList("state");card.Add(state);
            // Replacement owns one scrollable grid. Its comparison and actions never scroll.
            bool browse=owner.Mode==AssemblyInspectionMode.Replace||owner.Mode==AssemblyInspectionMode.SelectPart;
            bool editing=owner.IsAdjusting||owner.Mode==AssemblyInspectionMode.Loose;
            content=browse?new VisualElement():new ScrollView(ScrollViewMode.Vertical);content.AddToClassList("content");card.Add(content);
            if(content is ScrollView scroll){scroll.verticalScrollerVisibility=ScrollerVisibility.Auto;scroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;scroll.mode=ScrollViewMode.Vertical;}
            actions=Row(card);actions.AddToClassList("actions");
            bool longData=owner.Selected.definition.kind==PartKind.Bottle||owner.Selected.definition.kind==PartKind.Nozzle;
            bool repeat=WorkshopLooseLayout.UsesPointer(owner.session)&&owner.Selected.attached&&(owner.Selected.definition.kind==PartKind.Fin||owner.Selected.definition.kind==PartKind.Weight);
            document.worldSpaceSize=new Vector2(440,browse?620:editing?(owner.Precise?570:450):!owner.Selected.attached?355:longData?395:repeat?410:340);
            transform.localScale=Vector3.one*(owner.session.rig.touch?.95f:.75f);
            var p=owner.Selected;
            if(owner.Mode==AssemblyInspectionMode.SelectPart)
            {
                library=new ListView();library.name="instance-library";library.fixedItemHeight=80;library.selectionType=SelectionType.None;library.virtualizationMethod=CollectionVirtualizationMethod.FixedHeight;library.AddToClassList("library");content.Add(library);
                var instances=owner.session.parts.Where(part=>part.attached||part.workbenchLoose).OrderByDescending(part=>part.attached).ThenBy(part=>part.definition.kind).ThenBy(part=>part.instanceNumber).ToList();FilteredCount=instances.Count;
                library.makeItem=()=>{var tile=new Button();tile.AddToClassList("part-tile");tile.style.width=Length.Percent(100);tile.style.flexDirection=FlexDirection.Row;tile.style.minHeight=74;tile.style.height=74;return tile;};
                library.bindItem=(element,index)=>{var part=instances[index];element.Clear();element.userData=part;var image=new Image{image=part.definition.previewImage,scaleMode=ScaleMode.ScaleToFit};image.style.width=65;image.style.height=64;element.Add(image);element.Add(new Label(ClubText.Part(part.definition)+" #"+part.instanceNumber.ToString("D2")+"\n"+(part.attached?"已安装":"待装原件")));};library.itemsSource=instances;library.Rebuild();
                details=new Label("点选名称，模型同步高亮");details.AddToClassList("metrics");content.Add(details);Button(actions,"返回",owner.CancelOperation);
            }
            else if(browse)
            {
                var filter=Row(content);search=new TextField("搜索"){value=query};search.name="part-search";search.AddToClassList("search");search.labelElement.style.minWidth=44;filter.Add(search);
                search.RegisterValueChangedCallback(e=>{query=e.newValue;BuildLibrary();});
                Button(filter,unlockedOnly?"已解锁":"全部",()=>{unlockedOnly=!unlockedOnly;Refresh();});
                library=new ListView();library.name="part-library";library.fixedItemHeight=104;library.selectionType=SelectionType.None;library.virtualizationMethod=CollectionVirtualizationMethod.FixedHeight;
                library.AddToClassList("library");content.Add(library);BuildLibrary();
                details=new Label();details.AddToClassList("metrics");details.AddToClassList("comparison");content.Add(details);
                Button(actions,"取消",owner.CancelOperation);confirm=Button(actions,"确认更换",()=>owner.ConfirmReplacement(),true);
            }
            else if(editing)
            {
                {var modes=Row(content);Button(modes,"移动",()=>owner.SetTransformMode(false),!owner.Rotating);Button(modes,"旋转",()=>owner.SetTransformMode(true),owner.Rotating);}
                if(owner.Precise){var tools=Row(content);Button(tools,new[]{"火箭轴","部件局部轴","世界轴"}[owner.Axes],()=>{owner.Gizmo.CancelDrag();owner.Axes=(owner.Axes+1)%3;Refresh();});
                Button(tools,owner.Snap?"吸附：开":"吸附：关",()=>{owner.Snap=!owner.Snap;Refresh();});
                Button(tools,owner.RootPivot?"连接根部":"中心轴心",()=>{owner.Gizmo.CancelDrag();owner.RootPivot=!owner.RootPivot;Refresh();});
                foreach(var b in tools.Children().OfType<Button>()){b.style.fontSize=17;b.style.minHeight=45;b.style.paddingLeft=5;b.style.paddingRight=5;}
                }
                Label(owner.Rotating?"拖动圆球自由旋转 · 松手保存":"拖动部件调整位置 · 松手保存","adjust-hint");
                details=new Label();details.AddToClassList("metrics");details.AddToClassList("readout");content.Add(details);
                Button(content,owner.Precise?"收起精细调整":"精细调整",()=>{owner.Precise=!owner.Precise;Refresh();});
                if(owner.Precise){
                var precise=new Foldout{text="精确数值（cm / °）",value=false};precise.AddToClassList("precise");content.Add(precise);
                if(owner.Selected.attached)
                {
                    var at=p.assemblyPosition*100;var angle=p.assemblyRotation.eulerAngles;
                    var posRow=Row(precise);var rotRow=Row(precise);
                    for(int i=0;i<3;i++)
                    {
                        int axis=i;var field=new FloatField("XYZ"[i].ToString()){value=at[i]};field.AddToClassList("number");posRow.Add(field);
                        field.RegisterValueChangedCallback(e=>{if(!owner.EnsurePoseTransaction())return;var v=p.assemblyPosition;v[axis]=e.newValue/100;owner.session.PreviewAssemblyPose(v,p.assemblyRotation);UpdateDetails();});
                        var rotation=new FloatField("XYZ"[i].ToString()){value=Mathf.DeltaAngle(0,angle[i])};rotation.AddToClassList("number");rotRow.Add(rotation);
                        rotation.RegisterValueChangedCallback(e=>{if(!owner.EnsurePoseTransaction())return;var v=p.assemblyRotation.eulerAngles;v[axis]=e.newValue;owner.session.PreviewAssemblyPose(p.assemblyPosition,Quaternion.Euler(v));UpdateDetails();});
                    }
                }
                }
                if(owner.IsAdjusting)undo=Button(actions,"撤销",owner.UndoAdjustment);else Button(actions,"取消",owner.CancelOperation);
                confirm=Button(actions,"返回",()=>owner.Complete(),true);
            }
            else
            {
                details=new Label();details.AddToClassList("metrics");content.Add(details);
                if(repeat){var add=Button(content,"再装一件",owner.AddSamePart);add.SetEnabled(owner.session.parts.Count(part=>part.attached&&part.definition.kind==p.definition.kind)<WorkshopSession.MaxAccessoryCount);}
                if(p.attached)
                {Button(actions,"更换",owner.BeginReplace,true);if(p!=owner.session.bottle){Button(actions,"调整",()=>owner.BeginAdjust());Button(actions,"卸下",()=>owner.RemoveSelected());}}
                else
                {Button(actions,WorkshopLooseLayout.UsesPointer(owner.session)?"自由摆放":"拿起",owner.TakeLoose,true);Button(actions,owner.CanRestoreSelected?"装回原位":"装入火箭",()=>{if(owner.CanRestoreSelected)owner.RestoreSelected();else owner.InstallSelected();},true);Button(content,"收纳到材料架",owner.StoreSelected);}
            }
        }
        void BuildLibrary()
        {
            if(library==null)return;
            var items=owner.session.shop.catalog.Where(d=>d.kind==owner.Selected.definition.kind&&
                (string.IsNullOrWhiteSpace(query)||ClubText.Part(d).Contains(query,StringComparison.OrdinalIgnoreCase)||d.id.Contains(query,StringComparison.OrdinalIgnoreCase))&&
                (!unlockedOnly||owner.session.IsLoan(d)||owner.session.progress.data.goals>=d.unlockGoal)).ToArray();FilteredCount=items.Length;
            var rows=new List<RocketPartDefinition[]>();for(int i=0;i<items.Length;i+=2)rows.Add(items.Skip(i).Take(2).ToArray());
            library.makeItem=()=>{var row=new VisualElement();row.AddToClassList("row");return row;};
            library.bindItem=(element,index)=>
            {
                element.Clear();foreach(var d in rows[index])
                {
                    var tile=new Button(()=>owner.PreviewReplacement(d));tile.AddToClassList("part-tile");tile.userData=d;
                    if(d==owner.Candidate)tile.AddToClassList("chosen");
                    var image=new Image{image=d.previewImage,scaleMode=ScaleMode.ScaleToFit};image.AddToClassList("thumbnail");tile.Add(image);
                    tile.Add(new Label(ClubText.Part(d)));
                    if(owner.session.progress.data.goals<d.unlockGoal&&!owner.session.IsLoan(d))tile.Add(new Label("锁定 · "+ClubProgress.Targets[Mathf.Clamp(d.unlockGoal-1,0,7)]+" m"));
                    tile.clicked+=()=>{};element.Add(tile);
                }
            };
            library.itemsSource=rows;library.Rebuild();
        }
        void UpdateDetails()
        {
            var p=owner.Selected;var d=p.definition;var c=owner.Candidate;
            if(owner.Mode==AssemblyInspectionMode.SelectPart){ClubLocaleView.Set(title,"选择组件");ClubLocaleView.Set(state,FilteredCount+" 个实例 · 名称 / 编号 / 状态");ClubLocaleView.Set(details,"列表选择与模型选择相同\n不改变镜头或安装位置");return;}
            ClubLocaleView.Set(title,owner.Mode==AssemblyInspectionMode.Replace?"更换"+WorkshopShop.CategoryName(d.kind):owner.IsAdjusting?"调整 · "+ClubText.Part(d):ClubText.Part(d));
            ClubLocaleView.Set(state,(p.attached?"已安装":"散件 · 未安装")+"  /  #"+p.instanceNumber.ToString("D2")+(owner.Mode==AssemblyInspectionMode.Replace?"  /  "+FilteredCount+" 款 · 向下滚动":""));
            if(owner.Mode==AssemblyInspectionMode.Replace&&c)
            {
                ClubLocaleView.Set(details,ClubText.Part(c)+" · 预览\n质量 "+(d.mass*1000).ToString("F0")+" → "+(c.mass*1000).ToString("F0")+" g\n"+
                    (d.kind==PartKind.Fin?"面积 "+(d.finArea*10000).ToString("F0")+" → "+(c.finArea*10000).ToString("F0")+" cm²\n":"")+
                    "强度 "+d.strength.ToString("F0")+" → "+c.strength.ToString("F0")+"   阻力 "+d.drag.ToString("F2")+" → "+c.drag.ToString("F2"));
                bool locked=owner.session.progress.data.goals<c.unlockGoal&&!owner.session.IsLoan(c),owned=owner.session.progress.Owns(c)||owner.session.IsLoan(c);
                ClubLocaleView.Set(confirm,locked?"达到 "+ClubProgress.Targets[Mathf.Clamp(c.unlockGoal-1,0,7)]+" m 解锁":owned?"确认更换":"购买并更换 · "+c.price);
                confirm.SetEnabled(!locked&&(owned||owner.session.progress.data.coins>=c.price));
                foreach(var tile in library.Query<Button>(className:"part-tile").ToList())tile.EnableInClassList("chosen",ReferenceEquals(tile.userData,c));
            }
            else if(owner.IsAdjusting)
            {
                bool valid=owner.session.ValidAssemblyPose(p);ClubLocaleView.Set(details,(owner.Readout??"任意角度 · 可撤销")+"  /  "+(valid?"连接有效":"连接无效"));confirm.SetEnabled(valid);
                if(undo!=null){ClubLocaleView.Set(undo,owner.session.EditingAssemblyPose?"取消输入":"撤销");undo.SetEnabled(owner.session.EditingAssemblyPose||owner.AdjustmentUndoCount>0&&owner.session.CanUndo);}
                ClubLocaleView.Set(confirm,owner.session.EditingAssemblyPose?"保存并返回":"返回");
            }
            else if(owner.Mode==AssemblyInspectionMode.Loose)ClubLocaleView.Set(details,"拖动散件，完成后放在工作台\n"+(owner.Readout??""));
            else ClubLocaleView.Set(details,WorkshopShop.PartData(d)+"\n材料用量 "+d.buildCost);
        }
        Rect Bounds(VisualElement e)=>WorkshopSpatialUI.ElementBounds(root,e);
        bool PlanePoint(Ray ray,out Vector2 point,out float t,bool clip=true)
        {
            point=default;t=0;if(!gameObject.activeInHierarchy||!LayoutClear||owner.Gizmo.Dragging)return false;var plane=new Plane(transform.forward,transform.position);
            if(!plane.Raycast(ray,out t)||t<0||Vector3.Dot(ray.direction,transform.forward)<.05f)return false;var local=transform.InverseTransformPoint(ray.GetPoint(t));var size=document.worldSpaceSize;
            point=new Vector2(local.x*500+size.x*.5f,-local.y*500+size.y*.5f);
            if(!clip)return true;
            if(!new Rect(Vector2.zero,size).Contains(point))return false;
            var corner=Vector2.Max(new Vector2(Mathf.Abs(point.x-size.x*.5f),Mathf.Abs(point.y-size.y*.5f))-(size*.5f-Vector2.one*18),Vector2.zero);
            return corner.sqrMagnitude<=18*18;
        }
        public bool TryRayPoint(Ray ray,out Vector2 point)=>PlanePoint(ray,out point,out float distance)&&spatial.Visible(owner.session.rig.view,ray,distance,transform);
        public bool CapturedPoint(Ray ray,out Vector2 point)=>PlanePoint(ray,out point,out _,false);
        VisualElement ControlAt(Vector2 p)
        {
            if(library!=null)foreach(var b in library.Query<Button>(className:"part-tile").ToList())if(WorkshopSpatialUI.ElementContains(root,b,p))return b;
            foreach(var pair in commands)if(WorkshopSpatialUI.ElementContains(root,pair.Key,p))return pair.Key;
            if(WorkshopSpatialUI.ElementContains(root,search,p))return search;
            foreach(var f in root.Query<FloatField>().ToList())if(WorkshopSpatialUI.ElementContains(root,f,p))return f;
            foreach(var f in root.Query<Foldout>().ToList())if(WorkshopSpatialUI.ElementContains(root,f.Q<Toggle>(),p))return f.Q<Toggle>();
            return null;
        }
        ScrollView ScrollAt(Vector2 p)
        {
            if(library!=null&&WorkshopSpatialUI.ElementContains(root,library,p))return library.Q<ScrollView>();
            if(content is ScrollView scroll&&WorkshopSpatialUI.ElementContains(root,scroll,p)&&scroll.verticalScroller.highValue>0)return scroll;
            return null;
        }
        public bool CanReceive(Ray ray)=>TryRayPoint(ray,out var p)&&(ControlAt(p)!=null||ScrollAt(p)!=null);
        public bool Press(Ray ray,out Vector2 p)
        {if(!TryRayPoint(ray,out p))return false;pressedElement=ControlAt(p);pressedScroll=ScrollAt(p);return true;}
        public void DragPointer(Ray ray,Vector2 previous,out Vector2 p)
        {p=previous;if(CapturedPoint(ray,out var at)){p=at;if(pressedScroll!=null)pressedScroll.scrollOffset+=new Vector2(0,previous.y-at.y);}}
        public void Release(Ray ray,bool moved)
        {
            var pressed=pressedElement;pressedElement=null;pressedScroll=null;
            if(!moved&&pressed!=null&&TryRayPoint(ray,out var at)&&ControlAt(at)==pressed)ActivateAt(at);
        }
        public void CancelPress(){pressedElement=null;pressedScroll=null;}
        public void ScrollAtRay(Ray ray,Vector2 delta)
        {if(TryRayPoint(ray,out var p)){var scroll=ScrollAt(p);if(scroll!=null)scroll.scrollOffset+=delta;}}
        public void ActivateAt(Vector2 point)
        {
            // Virtualized catalogue buttons are picked from the current rows, not a stale binding.
            if(library!=null)foreach(var b in library.Query<Button>(className:"part-tile").ToList())
                if(WorkshopSpatialUI.ElementContains(root,b,point)){if(b.userData is WorkshopPart part)owner.Select(part);else owner.PreviewReplacement((RocketPartDefinition)b.userData);return;}
            foreach(var pair in commands.ToArray())if(WorkshopSpatialUI.ElementContains(root,pair.Key,point)){pair.Value();return;}
            if(WorkshopSpatialUI.ElementContains(root,search,point))search.Focus();
            foreach(var f in root.Query<Foldout>().ToList())if(WorkshopSpatialUI.ElementContains(root,f.Q<Toggle>(),point)){f.value=!f.value;return;}
            foreach(var f in root.Query<FloatField>().ToList())if(WorkshopSpatialUI.ElementContains(root,f,point)){f.Focus();return;}
        }
        public void Scroll(Vector2 delta)
        {var scroll=library?.Q<ScrollView>()??content as ScrollView;if(scroll!=null)scroll.scrollOffset+=delta;}
        public float LibraryScrollOffset=>library?.Q<ScrollView>()?.scrollOffset.y??0;
        public Vector3 LibraryPoint
        {
            get{var p=Bounds(library).center;var size=document.worldSpaceSize;return transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));}
        }
        public Vector3 ActionPoint(string text)
        {
            var b=commands.Keys.FirstOrDefault(x=>x.text==text);if(b==null)return transform.position;var p=Bounds(b).center;var size=document.worldSpaceSize;
            return transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));
        }
        public bool ActionFullyVisible(string text)
        {
            var button=commands.Keys.FirstOrDefault(x=>x.text==text);if(button==null)return false;var b=Bounds(button);
            return new[]{new Vector2(b.xMin+1,b.yMin+1),new Vector2(b.xMax-1,b.yMin+1),new Vector2(b.xMin+1,b.yMax-1),new Vector2(b.xMax-1,b.yMax-1)}.All(p=>WorkshopSpatialUI.ElementContains(root,button,p));
        }
        public bool DetailsFullyVisible
        {
            get{var b=Bounds(details);return new[]{new Vector2(b.xMin+1,b.yMin+1),new Vector2(b.xMax-1,b.yMax-1)}.All(p=>WorkshopSpatialUI.ElementContains(root,details,p));}
        }
        public void RefreshPose()
        {
            if(!owner.Selected)return;
            // No billboard rotation or position changes under a held pointer.
            if(!owner.HasPointerCapture)
            {
                var camera=owner.session.rig.view;
                LayoutClear=positioned&&Quaternion.Angle(transform.rotation,camera.transform.rotation)<4&&IsLayoutClear();
                if(!LayoutClear)
                {
                    transform.localScale=Vector3.one*(owner.session.rig.touch?.95f:.75f);
                    LayoutClear=spatial.Place(camera,transform,WorldSize,owner.Selected.transform,owner.PresentationBounds,false,out var at,out var rotation,out float ratio);
                    if(LayoutClear){transform.localScale*=ratio;transform.SetPositionAndRotation(at,rotation);positioned=true;}
                }
            }
            bool show=LayoutClear&&!owner.Gizmo.Dragging;
            root.style.visibility=show?Visibility.Visible:Visibility.Hidden;tether.enabled=show;
            var anchor=owner.Selected.GetComponent<Collider>().bounds.center;int side=Vector3.Dot(transform.position-anchor,transform.right)>0?1:-1;
            var edge=transform.position-transform.right*side*WorldSize.x*.47f;
            tether.SetPosition(0,anchor);tether.SetPosition(1,edge);
        }
        void OnDestroy(){if(tether&&tether.sharedMaterial)Destroy(tether.sharedMaterial);}
        public Vector3 InstancePoint(WorkshopPart part)
        {
            var b=library?.Query<Button>(className:"part-tile").ToList().FirstOrDefault(x=>ReferenceEquals(x.userData,part));if(b==null)return Vector3.positiveInfinity;
            var p=Bounds(b).center;var size=document.worldSpaceSize;return transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));
        }
        public Vector3 CandidatePoint(RocketPartDefinition definition)
        {
            var b=library?.Query<Button>(className:"part-tile").ToList().FirstOrDefault(x=>ReferenceEquals(x.userData,definition));if(b==null)return Vector3.positiveInfinity;
            var p=Bounds(b).center;var size=document.worldSpaceSize;return transform.TransformPoint(new Vector3((p.x-size.x*.5f)/500,(size.y*.5f-p.y)/500,0));
        }
    }
}
