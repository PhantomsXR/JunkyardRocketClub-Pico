using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        sealed class SocketChoice {public string key,label;public Vector3 position;public Button button;}
        readonly List<SocketChoice> sockets=new List<SocketChoice>();GameObject ghost;string ghostId="",socketSignature="";
        float suppressClickUntil;int dragPointer=-1;Vector2 dragStart;bool draggingMaterial;RocketPartDefinition dragPart;
        sealed class InstalledLocation {public string key,label;}
        string installedSignature="";
        public int InstalledCount(RocketPartDefinition definition)
        {
            int total=S.parts.Count(p=>p.attached&&!p.flightDetached&&p.definition==definition);
            if(definition.kind==PartKind.Tape&&S.reinforced&&S.tape==definition)total++;
            return total;
        }
        List<InstalledLocation> InstalledLocations(RocketPartDefinition definition)
        {
            var result=new List<InstalledLocation>();int core=S.parts.Count(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition==definition);
            if(definition.kind==PartKind.Tape&&S.reinforced&&S.tape==definition)core++;
            if(core>0)result.Add(new InstalledLocation{key="core",label="主瓶 · 已安装 "+core+(definition.kind==PartKind.Fin?" 片":" 件")});
            var graph=owner.Build.Nodes.Where(n=>n.definitionId==definition.id).ToArray();
            foreach(var group in graph.GroupBy(n=>definition.kind==PartKind.Fin?n.parentId:n.instanceId))
            {var n=group.First();result.Add(new InstalledLocation{key=n.instanceId,label=FriendlyNode(n)+" · 已安装"+(definition.kind==PartKind.Fin?" "+group.Count()+" 片":"")});}
            return result;
        }
        public void SelectFromPalette(RocketPartDefinition definition)
        {
            if(!owner.CanAssemble||!definition||S.Tabletop?.Spatial?.Held&&S.Tabletop.Spatial.Held.Definition!=definition)return;
            if(!choosingReplacement)nodeKey=null;
            Select(definition);
        }
        void FocusInstalled(RocketPartDefinition definition,string key)
        {
            ClearMobileWarning();
            choosingReplacement=false;selectionDetails=false;selected=definition;category=definition.kind;nodeKey=key=="core"?null:key;mode=SelectionMode.Edit;targetChosen=false;
            ClearGhost();BuildMaterials();RefreshTiming();Refresh();
        }
        void RefreshInstalledLocations()
        {
            var locations=InstalledLocations(selected);var host=root.Q("installed-locations");Show("installed-locations",selectionDetails&&mode==SelectionMode.Edit&&locations.Count>0);
            string signature=selected.id+"|"+mode+"|"+nodeKey+"|"+string.Join(";",locations.Select(l=>l.key+l.label))+"|"+S.reinforced+"|"+string.Join(",",S.parts.Where(p=>p.attached).Select(p=>p.definition.id));
            if(signature==installedSignature)return;installedSignature=signature;Clear(host);
            if(locations.Count==0)return;Label(host,"已装位置 · 点击编辑或拆下","installed-caption");
            foreach(var location in locations)
            {
                string key=location.key;var definition=selected;var b=ActionButton(host,location.label,()=>FocusInstalled(definition,key),"installed-"+key,"installed-choice");
                b.EnableInClassList("selected",mode==SelectionMode.Edit&&(nodeKey??"core")==key);
            }
            if(selected.kind==PartKind.Bottle&&nodeKey==null)
            {
                Label(host,"主瓶上的部件","installed-caption");
                foreach(var group in S.parts.Where(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind!=PartKind.Bottle).GroupBy(p=>p.definition.kind))
                {var d=group.First().definition;ActionButton(host,d.title+" · 编辑",()=>FocusInstalled(d,"core"),"core-edit-"+d.kind,"installed-choice");}
                if(S.reinforced&&S.tape){var d=S.tape;ActionButton(host,d.title+" · 编辑",()=>FocusInstalled(d,"core"),"core-edit-Tape","installed-choice");}
            }
        }
        public void SelectReinforcement(){if(owner.CanAssemble&&S.reinforced&&S.tape)FocusInstalled(S.tape,"core");}
        public void Select(RocketPartDefinition definition)
        {
            if(!definition||!owner.CanAssemble)return;
            if(xrWorkspace){xrMaterialPopover=true;xrPopoverRevealUntil=Time.frameCount+4;}
            ClearMobileWarning();
            CloseMobileCategories();
            bool keep=nodeKey!=null&&choosingReplacement&&selected&&selected.kind==definition.kind;
            selectionDetails=false;
            choosingReplacement=false;if(!keep)nodeKey=null;bool changed=category!=definition.kind;selected=definition;category=definition.kind;mode=SelectionMode.Place;targetKey="root";targetChosen=false;
            if(changed||tiles.Count==0)BuildMaterials();BuildSockets();if(S.progress.Owns(selected)&&sockets.Count==0)Toast(OccupiedHint(),important:true);Refresh();
        }
        public void SelectInstance(WorkshopPart part)
        {
            if(xrWorkspace)xrMaterialPopover=false;
            if(!part||!part.attached||!owner.CanAssemble||ModalOpen||CollectionOpen)return;
            ClearMobileWarning();
            CloseMobileCategories();
            selectionDetails=false;category=part.definition.kind;selected=part.definition;nodeKey=owner.Build.PartId(part);mode=SelectionMode.Edit;targetChosen=false;
            if(category==PartKind.Fin&&nodeKey==null)count=S.parts.Count(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin);
            BuildMaterials();BuildSockets();RefreshTiming();ClearGhost();Refresh();
        }
        public void ChooseCategory(PartKind kind)
        {if(S.Tabletop?.Spatial?.Held)return;ClearMobileWarning();CloseMobileCategories();selectionDetails=false;choosingReplacement=false;category=kind;selected=S.shop.catalog.FirstOrDefault(d=>d.kind==kind);mode=SelectionMode.None;nodeKey=null;targetChosen=false;BuildMaterials();ClearGhost();Refresh();}
        public void CancelSelection()=>CancelSelection(true);
        void CancelSelection(bool refresh){xrMaterialPopover=false;ClearMobileWarning();selectionDetails=false;choosingReplacement=false;mode=SelectionMode.None;nodeKey=null;targetChosen=false;socketSignature="";ClearGhost();if(refresh)Refresh();}
        void BuildMaterials()
        {
            if(builtCategory==category&&tiles.Count>0){RefreshMaterials();return;}
            RememberMaterialOffset();builtCategory=category;EndBrowserGesture();
            var host=root.Q("part-pages");Clear(host);tiles.Clear();
            foreach(var d in S.shop.catalog.Where(d=>d.kind==category&&(!owner.Rankings||owner.Rankings.Allows(d))&&(!owner.Friends||owner.Friends.Allows(d))))
            {
                var definition=d;var b=ActionButton(host,"",()=>{if(Time.unscaledTime>=suppressClickUntil)SelectFromPalette(definition);},"part-"+d.id,"part-tile");b.userData=d;
                var image=new Image{image=PartImage(d),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};image.AddToClassList("part-thumb");b.Add(image);
                var text=new VisualElement{pickingMode=PickingMode.Ignore};text.AddToClassList("tile-copy");b.Add(text);
                Label(text,ShortName(d),"tile-name");Label(text,"","tile-state","status-"+d.id);tiles.Add(d.id,b);SetupMaterialDrag(b,d);
            }
            RefreshMaterials();
            RestoreMaterialOffset(category);
            RevealCategory();
        }
        void RevealCategory()=>root.schedule.Execute(()=>{var button=root.Q<Button>("category-"+category);if(button!=null)root.Q<ScrollView>("category-scroll").ScrollTo(button);});
        static string ShortName(RocketPartDefinition d)
        {if(d.kind==PartKind.Bottle)return d.id=="B09"?"厚壁 1L":d.id=="B10"?"超轻 500":d.id=="B07"?"细长瓶":d.id=="B08"?"宽胖瓶":(d.capacity*1000).ToString("F0")+"ml 瓶";return d.title.Replace("小塑料尾翼","小塑料翼").Replace("大塑料尾翼","大塑料翼").Replace("小纸板尾翼","小纸板翼").Replace("大纸板尾翼","大纸板翼");}
        void RefreshMaterials()
        {
            if(S.progress==null)return;
            Text("category-title",CategoryName(category));Text("catalog-count",S.shop.catalog.Count(d=>d.kind==category&&(!owner.Friends||owner.Friends.Allows(d))&&(!owner.Rankings||owner.Rankings.Allows(d)))+" 种");
            foreach(var b in root.Q("categories").Children().OfType<Button>())
            {b.EnableInClassList("selected",(PartKind)b.userData==category);b.style.display=owner.Friends&&owner.Friends.Active&&!S.shop.catalog.Any(d=>d.kind==(PartKind)b.userData&&owner.Friends.Allows(d))?DisplayStyle.None:DisplayStyle.Flex;}
            foreach(var pair in tiles)
            {
                var d=(RocketPartDefinition)pair.Value.userData;bool own=S.progress.Owns(d),locked=!S.progress.HasPartAccess(d);
                pair.Value.EnableInClassList("selected",selected==d&&mode!=SelectionMode.None);pair.Value.EnableInClassList("locked",!own&&locked);
                int installed=InstalledCount(d);pair.Value.EnableInClassList("installed",installed>0);
                string status=installed>0?"已安装 ×"+installed:own?"可安装":locked?"待解锁 "+UnlockHeight(d).ToString("F0")+" m":S.progress.UnlockPrice(d)+" 币 / 件";
                if(S.progress.HasPermanentWallet)status="库 "+S.progress.StockCount(d.id)+" · 装 "+installed+" · "+d.price+" 币";
                if(owner.Friends&&owner.Friends.Active)status=installed>0?ClubLocale.Get("已装 ×{0}",installed):ClubLocale.Get("{0} 金币 / 件",d.buildCost);
                if(owner.Friends&&owner.Friends.LimitedMaterials)status=ClubLocale.Get("已装{0}/{1}",installed,owner.Friends.MaterialOwned(d));
                pair.Value.Q<Label>("status-"+d.id).text=status;pair.Value.tooltip=d.title+" · "+status+(owner.Friends&&owner.Friends.Active&&!owner.Friends.LimitedMaterials?" · "+ClubLocale.Get("{0} 金币 / 件",d.buildCost):"");pair.Value.SetEnabled(owner.CanAssemble);
            }
        }
        float UnlockHeight(RocketPartDefinition d)=>ClubProgress.PartUnlockHeight(d);
        void RefreshSelection()
        {
            if(!selected||mode==SelectionMode.None)return;
            bool place=mode==SelectionMode.Place,own=S.progress.Owns(selected),locked=!S.progress.HasPartAccess(selected);
            RefreshInstalledLocations();Show("add-another",!place&&selectionDetails&&selected.kind!=PartKind.Bottle);
            hud.EnableInClassList("details-open",selectionDetails&&!place);
            Show("part-tradeoff",selectionDetails||(!Touch||xrWorkspace)&&place);Show("edit-controls",!place&&selectionDetails);
            Show("selection-adjust",!place);Button("selection-adjust",selectionDetails?"收起调整":"调整",true);
            Show("replace-part",!place);Show("part-actions",!place);Button("replace-part","更换",true);
            Text("context-mode",place?(own?"准备安装":locked?"成长解锁":"购买材料实物"):"编辑已装部件");Text("part-name",selected.title);
            Text("part-tradeoff",selected.description);Text("part-data",(selected.ability==ModuleAbility.Spring?"留在发射架上":"单件质量 "+(selected.mass*1000).ToString("F0")+" g")+(!Touch||owner.Friends&&owner.Friends.Active?owner.Friends&&owner.Friends.LimitedMaterials?" · 已选 "+owner.Friends.MaterialOwned(selected)+" 件":" · 成本 "+selected.buildCost:""));
            Show("quantity-row",place&&nodeKey==null&&(category==PartKind.Fin||category==PartKind.Weight&&targetKey=="root"));
            foreach(var b in root.Q("quantities").Children().OfType<Button>()){int n=(int)b.userData;b.EnableInClassList("selected",n==count);ClubLocaleView.Set(b,n+(category==PartKind.Weight?" 件":" 片"));}
            Show("install",place&&(!own||xrWorkspace&&xrMaterialPopover));Show("attachment-label",place);Show("socket-list",place&&own);
            if(place)
            {
                // The removal actions are fixed footers, outside edit-controls.
                Show("remove-core",false);Show("remove-module",false);
                string signature=selected.id+"|"+nodeKey+"|"+(S.bottle?S.bottle.definition.id:"")+"|"+string.Join(";",owner.Build.Nodes.Select(n=>n.instanceId+":"+n.definitionId))+"|"+S.parts.Count(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==PartKind.Nose);
                if(signature!=socketSignature)BuildSockets();
                string attachment=own?(sockets.Count==0?OccupiedHint():targetChosen?sockets.FirstOrDefault(s=>s.key==targetKey)?.label:"先点作品上的高亮接口"):locked?S.progress.PartAccessText(selected):"购买材料；完整回收后继续使用";
                if(own&&category==PartKind.Nozzle)attachment+="\n串联储压瓶共用主喷口；并联 / 分离 / 延时瓶独立安装。";
                Text("attachment-label",attachment);
                string caption=own?(targetChosen?"装到高亮接口":"先选择一个接口"):locked?"查看解锁条件":S.progress.data.coins<S.progress.UnlockPrice(selected)?"还差 "+(S.progress.UnlockPrice(selected)-S.progress.data.coins)+" 金币":"购买材料 · "+S.progress.UnlockPrice(selected)+" 币";
                if(!xrWorkspace||!xrMaterialPopover)Button("install",caption,owner.CanAssemble&&(!own||targetChosen));
                Text("context-hint",category==PartKind.Nozzle?"串联储压瓶共用主瓶喷口；并联、分离、延时瓶体可安装独立喷嘴。":own?"Esc / 取消不会改变作品。安装后可撤销。":"发射收取运营费；损坏或丢失的材料需补购。");
            }
            else
            {
                var n=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey);bool graph=n!=null;
                Text("selection-description",graph?FriendlyNode(n)+(category==PartKind.Fin?" · "+owner.Build.EditGroup(n).Count()+" 片对称尾翼一起编辑":" · 拆卸会归还其子部件"):category==PartKind.Fin?"主瓶 · 对称尾翼组一起编辑":"主瓶上的 "+selected.title);
                bool move=category==PartKind.Fin||category==PartKind.Weight;
                Show("move-up",move);Show("move-down",move);Show("rotate-left",move&&!graph);Show("rotate-right",move&&!graph);Show("module-left",graph);Show("module-right",graph);
                Show("nozzle-mode",selected.id=="P04");Button("nozzle-mode","喷嘴工况 · "+new[]{"长喷射","均衡","高爆发"}[S.nozzleMode],true);
                Show("remove-core",!graph&&category!=PartKind.Bottle);Show("remove-module",graph);
                if(graph)Button("remove-module","拆下",true);
                else Button("remove-core","拆下",true);
                Show("timing-controls",graph&&(selected.ability==ModuleAbility.Separation||selected.ability==ModuleAbility.DelayValve));Text("context-hint","修改会自动保存。可撤销上一项操作。");
            }
        }
        void RemoveSelected()
        {
            if(!owner.CanAssemble)return;
            var node=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey);
            void Remove(){if(node!=null)owner.Build.Remove(node.instanceId);else owner.RemoveCore(category);CancelSelection();}
            if(node!=null&&category!=PartKind.Fin&&owner.Build.RemovalNodes(node.instanceId).Count()>3)Confirm("拆下这条分支？","会连带拆下 "+owner.Build.RemovalNodes(node.instanceId).Count()+(xrWorkspace?" 件材料。全部可再次使用。":" 件材料。全部可再次使用，也可以撤销。"),"拆下分支",Remove);else Remove();
        }
        public bool QuickDetachSelected()
        {
            if(!owner.CanAssemble||ModalOpen||CollectionOpen||mode!=SelectionMode.Edit||!selected)return false;
            if(category==PartKind.Bottle&&nodeKey==null)ConfirmClear();else RemoveSelected();return true;
        }
        string OccupiedHint()
        {
            if(selected&&selected.kind==PartKind.Nose&&owner.Build.Nodes.Any(n=>n.parentId=="root"&&n.socket=="top"))return "顶部被连接器占用。先选中连接器快拆，或选择上层瓶体。";
            if(selected&&selected.kind==PartKind.Connector&&S.parts.Any(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==PartKind.Nose))return "顶部已有头锥。先选中头锥快拆，再安装连接器。";
            return "位置已占用或不兼容。可点“更换”接口，或选中部件快拆。";
        }
        void MoveSelected(float amount)
        {if(nodeKey!=null)owner.Build.MoveNode(nodeKey,Vector3.up*amount);else owner.MoveCore(category,amount);}
        void Install()
        {
            if(!owner.CanAssemble||!selected)return;
            if(xrWorkspace&&xrMaterialPopover){XRChooseDesktopMaterial();return;}
            if(!S.progress.Owns(selected)){BuySelected();return;}
            if(!targetChosen||!sockets.Any(s=>s.key==targetKey)){Toast("先选择一个兼容接口。");return;}
            bool ok=targetKey.StartsWith("replace:")?owner.Build.ReplaceNode(targetKey.Substring(8),selected):targetKey=="root"&&selected.kind!=PartKind.Connector&&selected.kind!=PartKind.Utility?owner.Install(selected,count):owner.Build.Add(selected,targetKey,count);
            if(ok)
            {
                string target=targetKey;var definition=selected;
                string parent=target=="root"?"root":target.Contains("/")?target.Substring(0,target.LastIndexOf('/')):"root";
                nodeKey=target.StartsWith("replace:")?target.Substring(8):target=="root"&&category!=PartKind.Connector&&category!=PartKind.Utility?null:owner.Build.Nodes.LastOrDefault(n=>n.parentId==parent&&n.definitionId==definition.id)?.instanceId;
                // Finish the operation without leaving a permanent inspector over the workbench.
                mode=SelectionMode.None;selectionDetails=false;targetChosen=false;ClearGhost();RevealCategory();Toast("已安装 "+definition.title+(category==PartKind.Fin?" · 对称尾翼组":""));
            }
            else Toast(S.Notice??"安装失败，当前作品保持。",important:true);
        }
        void BuySelected()
        {
            var d=selected;int cost=S.progress.UnlockPrice(d);
            if(!S.progress.HasPartAccess(d)){Information("解锁 "+d.title,S.progress.PartAccessText(d)+"。\n当前纪录 "+S.progress.data.best.ToString("F1")+" m。已拥有的材料仍能继续实验。");return;}
            if(S.progress.data.coins<cost){Information("还差 "+(cost-S.progress.data.coins)+" 金币","完整回收的材料可继续使用，缺料需补购。完成实验委托获取金币。");return;}
            Confirm("购买材料 "+d.title,"花费 "+cost+" 金币购买一件材料。完整回收后可继续使用。\n钱包 "+S.progress.data.coins+" → "+(S.progress.data.coins-cost),"确认解锁",()=>{if(S.progress.Buy(d)){S.feedback.Play("record",S.buildPosition);Toast("已购买材料 "+d.title);BuildSockets();}});
        }
        List<SocketChoice> Choices()
        {
            var result=new List<SocketChoice>();if(!selected)return result;
            if(!S.bottle){if(selected.kind==PartKind.Bottle)result.Add(new SocketChoice{key="root",label="工作架 · 安装主瓶"});return result;}
            foreach(var target in owner.Build.Targets(selected))
            {
                bool valid=true;
                if(target.key=="root")
                {
                    if(selected.kind==PartKind.Nose&&owner.Build.Nodes.Any(n=>n.parentId=="root"&&n.socket=="top"))valid=false;
                    if(selected.kind==PartKind.Connector||selected.kind==PartKind.Utility)
                    {
                        var nodes=owner.Build.Capture();nodes.Add(new BuildNode{instanceId=Guid.NewGuid().ToString("N"),definitionId=selected.id,parentId="root",socket=selected.ability==ModuleAbility.Parallel||selected.kind==PartKind.Utility?"body":"top"});
                        valid=HeightBuildGraph.Validate(nodes,S.bottle.definition,S.shop.catalog,out _);
                        if(selected.kind==PartKind.Connector&&selected.ability!=ModuleAbility.Parallel&&S.parts.Any(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==PartKind.Nose))valid=false;
                    }
                }
                if(valid)result.Add(new SocketChoice{key=target.key,label=TargetLabel(target.key)});
            }
            // Occupied compatible sockets remain actionable. Preserve children and fin-group
            // symmetry; a failed graph validation must never remove an existing branch.
            foreach(var group in owner.Build.Nodes.Where(n=>owner.Build.Definition(n).kind==selected.kind).GroupBy(n=>selected.kind==PartKind.Fin?n.parentId:n.instanceId))
            {
                var occupied=group.First();var copy=owner.Build.Capture();
                foreach(var member in owner.Build.EditGroup(occupied))copy.First(n=>n.instanceId==member.instanceId).definitionId=selected.id;
                if(HeightBuildGraph.Validate(copy,S.bottle.definition,S.shop.catalog,out _))result.Add(new SocketChoice{key="replace:"+occupied.instanceId,label="更换 "+FriendlyNode(occupied)});
            }
            var current=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey);
            if(current!=null&&owner.Build.Definition(current).kind==selected.kind)
            {var copy=owner.Build.Capture();copy.First(n=>n.instanceId==nodeKey).definitionId=selected.id;result.Clear();if(HeightBuildGraph.Validate(copy,S.bottle.definition,S.shop.catalog,out _))result.Add(new SocketChoice{key="replace:"+nodeKey,label="更换 "+FriendlyNode(current)});}
            return result;
        }
        void BuildSockets()
        {
            Clear(root.Q("socket-layer"));sockets.Clear();sockets.AddRange(Choices());
            socketSignature=selected?selected.id+"|"+nodeKey+"|"+(S.bottle?S.bottle.definition.id:"")+"|"+string.Join(";",owner.Build.Nodes.Select(n=>n.instanceId+":"+n.definitionId))+"|"+S.parts.Count(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==PartKind.Nose):"";
            if(!sockets.Any(s=>s.key==targetKey))targetChosen=false;
            if(sockets.Count==1){targetKey=sockets[0].key;targetChosen=true;}
            for(int i=0;i<sockets.Count;i++)
            {
                var choice=sockets[i];choice.button=ActionButton(root.Q("socket-layer"),"+",()=>ChooseSocket(choice.key),"socket-"+i,"socket");
                var label=Label(choice.button,choice.label,"socket-label");label.pickingMode=PickingMode.Ignore;
            }
            UpdateGhost();
        }
        public bool SetAttachmentTarget(string key)
        {if(mode!=SelectionMode.Place)return false;BuildSockets();if(!sockets.Any(s=>s.key==key))return false;targetKey=key;targetChosen=true;UpdateGhost();Refresh();return true;}
        void SocketList(){var body=OpenModal("选择安装位置");foreach(var choice in sockets){string key=choice.key;ActionButton(body,choice.label,()=>{CloseModal();ChooseSocket(key);},"target-"+sockets.IndexOf(choice),"secondary-button");}ModalAction("返回",CloseModal,"modal-close");}
        void ChooseSocket(string key)
        {if(ModalOpen||!owner.CanAssemble)return;targetKey=key;targetChosen=true;UpdateGhost();Install();Refresh();}
        string FriendlyNode(BuildNode node)
        {
            var d=owner.Build.Definition(node);if(d.kind==PartKind.Bottle)return "第 "+(2+owner.Build.Nodes.Where(n=>owner.Build.Definition(n).kind==PartKind.Bottle).ToList().IndexOf(node))+" 瓶";
            var parent=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==node.parentId);return (parent!=null&&owner.Build.Definition(parent).kind==PartKind.Bottle?FriendlyNode(parent)+" · ":"")+d.title;
        }
        string TargetLabel(string key)
        {
            if(key=="root")
            {
                string label=category==PartKind.Bottle?"主瓶 · 更换瓶身":category==PartKind.Nozzle?"主瓶喷口":category==PartKind.Fin?"主瓶尾翼环":category==PartKind.Nose?"主瓶顶部":category==PartKind.Connector?"主瓶连接位":category==PartKind.Utility?"主瓶辅助位":"主瓶安装位";
                bool replaces=category!=PartKind.Bottle&&(S.parts.Any(p=>p.attached&&!owner.Build.OwnsPart(p)&&p.definition.kind==category)||category==PartKind.Tape&&S.reinforced);
                return label+(replaces?" · 更换":"");
            }
            int slash=key.LastIndexOf('/');var parent=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==key.Substring(0,slash));string socket=key.Substring(slash+1);
            return (parent==null?"主瓶":FriendlyNode(parent))+" · "+(socket=="left"?"左侧":socket=="right"?"右侧":socket=="upper"?"上接口":socket=="top"?"顶部":socket=="bottom"?"喷口":"侧面");
        }
        Vector3 LocalPosition(string key)
        {
            if(!S.bottle)return Vector3.zero;
            if(key.StartsWith("replace:")){var node=owner.Build.Nodes.First(n=>n.instanceId==key.Substring(8));return owner.Build.Position(node);}
            if(key=="root")
            {
                float h=S.bottle.definition.height;
                if(category==PartKind.Bottle)return Vector3.zero;if(category==PartKind.Nose)return Vector3.up*h*.5f;if(category==PartKind.Nozzle)return Vector3.down*(h*.5f+.03f);
                if(category==PartKind.Fin)return Vector3.down*h*.25f;if(category==PartKind.Weight)return new Vector3(0,h*.15f,-.067f);if(category==PartKind.Tape)return Vector3.down*.08f;
            }
            string parent="root",socket=selected.ability==ModuleAbility.Parallel||category==PartKind.Utility?"body":"top";
            if(key!="root"){int at=key.LastIndexOf('/');parent=key.Substring(0,at);socket=key.Substring(at+1);}
            return owner.Build.Position(new BuildNode{definitionId=selected.id,parentId=parent,socket=socket});
        }
        void RefreshSockets()
        {bool show=mode==SelectionMode.Place&&selected&&S.progress.Owns(selected);foreach(var s in sockets){s.button.style.display=show?DisplayStyle.Flex:DisplayStyle.None;s.button.EnableInClassList("chosen",targetChosen&&s.key==targetKey);}UpdateGhost();}
        void PositionSockets()
        {
            if(root?.panel==null||mode!=SelectionMode.Place||!owner.CanAssemble||!selected)return;var host=root.Q("socket-layer");var used=new List<Vector2>();
            foreach(var choice in sockets)
            {
                if(xrWorkspace)continue;
                var local=LocalPosition(choice.key);choice.position=S.bottle?S.bottle.transform.TransformPoint(local):S.buildPosition;
                var screen=S.rig.view.WorldToScreenPoint(choice.position);choice.button.style.visibility=screen.z>0?Visibility.Visible:Visibility.Hidden;if(screen.z<=0)continue;
                var point=host.WorldToLocal(ScreenPoint(screen));float d=Touch?48:54;
                point.x=Mathf.Clamp(point.x,d,hud.resolvedStyle.width-d);point.y=Mathf.Clamp(point.y,Touch?85:190,hud.resolvedStyle.height-(Touch?85:150));
                int attempts=0;while(used.Any(p=>Vector2.Distance(p,point)<d+15)&&attempts++<8)point.y+=d+20;
                if(point.y>hud.resolvedStyle.height-70)point.y-=attempts*(d+20)*2;
                used.Add(point);choice.button.style.left=point.x-d*.5f;choice.button.style.top=point.y-d*.5f;
            }
            if(ghost&&targetChosen)
            {
                var local=LocalPosition(targetKey);
                if(category==PartKind.Fin&&targetKey!="root")
                {var n=targetKey.StartsWith("replace:")?owner.Build.Nodes.First(x=>x.instanceId==targetKey.Substring(8)):null;float a=(n?.radialAngle??0)*Mathf.Deg2Rad;local-=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(WorkshopPolishedArt.BottleRadius(PreviewParent())+.004f);}
                var point=S.bottle?S.bottle.transform.TransformPoint(local):S.buildPosition;
                var display=S.Tabletop?S.Tabletop.Assembly:null;
                ghost.transform.position=display?display.Map(point):point;ghost.transform.localScale=Vector3.one*(display&&display.Active?display.Scale:1);ghost.transform.rotation=S.bottle?S.bottle.transform.rotation:Quaternion.identity;
            }
        }
        RocketPartDefinition PreviewParent()
        {
            string parent="root";
            if(targetKey.StartsWith("replace:"))parent=owner.Build.Nodes.First(n=>n.instanceId==targetKey.Substring(8)).parentId;
            else if(targetKey!="root")parent=targetKey.Substring(0,targetKey.LastIndexOf('/'));
            return parent=="root"?S.bottle.definition:owner.Build.Definition(owner.Build.Nodes.First(n=>n.instanceId==parent));
        }
        void UpdateGhost()
        {
            // XR now dispenses an opaque physical part only after explicit selection.
            if(xrWorkspace){ClearGhost();return;}
            if(mode!=SelectionMode.Place||!selected||!S.progress.Owns(selected)||!targetChosen||!sockets.Any(s=>s.key==targetKey)||CollectionOpen||ModalOpen){ClearGhost();return;}
            string id=selected.id+"|"+count+"|"+targetKey;if(ghost&&id==ghostId)return;ClearGhost();ghostId=id;ghost=new GameObject("Placement preview · no gameplay components");
            int number=category==PartKind.Fin?targetKey.StartsWith("replace:")?owner.Build.EditGroup(owner.Build.Nodes.First(n=>n.instanceId==targetKey.Substring(8))).Count():count:1;
            for(int i=0;i<number;i++)
            {
                var visual=category==PartKind.Tape?WorkshopPolishedArt.Reinforcement(PreviewParent(),ghost.transform):WorkshopArt.PartVisual(selected,ghost.transform);
                if(category==PartKind.Fin){float a=i*360f/number,r=targetKey=="root"?.067f:WorkshopPolishedArt.BottleRadius(PreviewParent())+.004f;visual.transform.localPosition=new Vector3(Mathf.Cos(a*Mathf.Deg2Rad)*r,0,Mathf.Sin(a*Mathf.Deg2Rad)*r);visual.transform.localRotation=Quaternion.Euler(0,-a,0);}
                foreach(var collider in visual.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                var finish=S.Tabletop&&S.Tabletop.Spatial?S.Tabletop.Spatial.Palette.LockedProjection:WorkshopAssets.Get<Material>("Materials/Ghost");
                foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))renderer.sharedMaterials=Enumerable.Repeat(finish,renderer.sharedMaterials.Length).ToArray();
            }
            PositionSockets();
        }
        void ClearGhost(){if(ghost){ghost.SetActive(false);Destroy(ghost);}ghost=null;ghostId="";}
        void HighlightSelection()
        {
            if(mode!=SelectionMode.Edit||!owner.CanAssemble||CollectionOpen||ModalOpen)return;
            var node=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey);var group=node==null?null:owner.Build.EditGroup(node).Select(n=>n.instanceId).ToHashSet();
            foreach(var p in S.parts)if(p.attached&&(group!=null?group.Contains(owner.Build.PartId(p)??""):!owner.Build.OwnsPart(p)&&p.definition.kind==category))p.PointerHover();
        }
        void SetupMaterialDrag(Button b,RocketPartDefinition definition)
        {
            if(Touch)RegisterBrowserPointerTracking(b);
            b.RegisterCallback<PointerDownEvent>(e=>{if(Touch||e.button!=0||!owner.CanAssemble||!S.progress.Owns(definition))return;dragPointer=e.pointerId;dragStart=e.position;dragPart=definition;draggingMaterial=false;suppressClickUntil=0;},TrickleDown.TrickleDown);
            b.RegisterCallback<PointerMoveEvent>(e=>{if(dragPointer!=e.pointerId||dragPart!=definition)return;if(!draggingMaterial&&Vector2.Distance(dragStart,e.position)>12){draggingMaterial=true;nodeKey=null;Select(definition);b.CapturePointer(e.pointerId);}if(draggingMaterial){var point=new Vector2(e.position.x,e.position.y);var nearest=sockets.OrderBy(s=>Vector2.Distance(s.button.worldBound.center,point)).FirstOrDefault();if(nearest!=null&&Vector2.Distance(nearest.button.worldBound.center,point)<90){targetKey=nearest.key;targetChosen=true;UpdateGhost();}}},TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(e=>{if(dragPointer!=e.pointerId)return;bool wasDragging=draggingMaterial;dragPart=null;if(wasDragging&&b.HasPointerCapture(e.pointerId))b.ReleasePointer(e.pointerId);dragPointer=-1;if(wasDragging){suppressClickUntil=Time.unscaledTime+.2f;var nearest=sockets.OrderBy(s=>Vector2.Distance(s.button.worldBound.center,e.position)).FirstOrDefault();if(nearest!=null&&Vector2.Distance(nearest.button.worldBound.center,e.position)<90){targetKey=nearest.key;targetChosen=true;Install();}e.StopImmediatePropagation();}dragPart=null;draggingMaterial=false;},TrickleDown.TrickleDown);
            b.RegisterCallback<PointerCancelEvent>(e=>{if(dragPointer!=e.pointerId)return;dragPointer=-1;dragPart=null;draggingMaterial=false;suppressClickUntil=Time.unscaledTime+.2f;if(b.HasPointerCapture(e.pointerId))b.ReleasePointer(e.pointerId);CancelSelection();},TrickleDown.TrickleDown);
            b.RegisterCallback<PointerCaptureOutEvent>(_=>{if(dragPart==definition){dragPointer=-1;dragPart=null;draggingMaterial=false;}});
        }
    }
}
