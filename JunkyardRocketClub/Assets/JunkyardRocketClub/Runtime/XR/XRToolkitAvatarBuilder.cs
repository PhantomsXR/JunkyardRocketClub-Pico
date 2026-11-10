using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        XRAvatarTabletopPreview avatarStage;XRAvatarRecipe avatarDraft;XRAvatarParts.Kind avatarKind;
        bool avatarCategories,avatarPresets;int avatarPage,avatarCategoryPage;string avatarPreset;
        int AvatarPages=>avatarCategories?2:Mathf.Max(1,Mathf.CeilToInt((avatarPresets?XRAvatarCatalog.Active.entries.Count(e=>e!=null&&e.prefab):XRAvatarParts.Active.Choices(avatarKind).Length)/4f));
        ClubStoreItem pendingAvatarPreview;
        string savedAvatarRow;bool savedAvatarMaterials,savedAvatarMenu;int savedAvatarPage;
        public XRAvatarTabletopPreview AvatarStage=>avatarStage;
        public void OpenAvatarBuilder()=>OpenAvatarBuilder(null);
        public void OpenAvatarBuilder(ClubStoreItem preview)
        {
            if(RoomMode||!Club.CanAssemble||Table.Spatial.Held)return;
            var library=XRAvatarParts.Active;if(!library){Information("形象","形象资源尚未准备完成。");return;}
            if(AvatarEditing)EndAvatarEditing();
            savedAvatarRow=nextRow??rowMode;savedAvatarMaterials=MaterialsExpanded;savedAvatarMenu=MenuExpanded;savedAvatarPage=MaterialPage;
            Controller.CancelSelection();ClearPartApproach();avatarDraft=library.Normalize(XRAvatarSelection.Recipe);avatarPreset=XRAvatarSelection.Recipe==null?XRAvatarSelection.Id:null;
            avatarKind=XRAvatarParts.Kind.Head;avatarCategories=true;avatarPresets=false;avatarPage=avatarCategoryPage=0;
            avatarStage=new GameObject("Local tabletop avatar editor").AddComponent<XRAvatarTabletopPreview>();
            avatarStage.Setup(Table,avatarDraft,avatarPreset);Table.Spatial.Materials.PresentationSuspended=true;
            pendingAvatarPreview=null;
            if(preview!=null&&(preview.kind=="avatar"||preview.kind=="preset"))
            {
                pendingAvatarPreview=preview;avatarCategories=false;avatarPresets=preview.kind=="preset";
                if(avatarPresets)avatarPage=Mathf.Max(0,Array.FindIndex(XRAvatarCatalog.Active.entries.Where(e=>e!=null&&e.prefab).ToArray(),e=>e.id==preview.target)/4);
                else {avatarKind=(XRAvatarParts.Kind)preview.avatarKind;avatarPage=Mathf.Max(0,Array.FindIndex(library.Choices(avatarKind),p=>p.id==preview.target)/4);}
            }
            MenuExpanded=false;MaterialsExpanded=false;RequestRow("avatar",true);
        }
        public void EndAvatarEditing(bool restore=true)
        {
            pendingAvatarPreview=null;if(!avatarStage)return;var stage=avatarStage;avatarStage=null;if(restore)stage.Dismiss();else{stage.gameObject.SetActive(false);Destroy(stage.gameObject);}
            if(facade&&Controller&&Table&&Table.Spatial)Table.Spatial.Materials.PresentationSuspended=false;
            if(!restore)return;ClosePopover();MenuExpanded=savedAvatarMenu;MaterialsExpanded=savedAvatarMaterials;MaterialPage=savedAvatarPage;
            RequestRow(savedAvatarRow??"none",true);avatarDraft=null;avatarPreset=null;
        }
        void RefreshAvatarEditing()
        {
            if(AvatarEditing&&(RoomMode||!Club.CanAssemble||!Table.Layout.gameObject.activeInHierarchy))EndAvatarEditing();
            if(!AvatarEditing||pendingAvatarPreview==null)return;
            var item=pendingAvatarPreview;string key=avatarPresets?"avatar-choice-"+item.target:"avatar-part-"+avatarKind+"-"+item.target;
            if(Buttons.TryGetValue(key,out var source)&&IsReady(source)){pendingAvatarPreview=null;InspectAvatarChoice(item.target,item.title,avatarPresets);}
        }
        void ShowAvatarCategories(){ClosePopover();avatarCategories=!avatarCategories;RequestRow("avatar",true);}
        string ReadAvatarPart(XRAvatarParts.Kind kind)=>kind switch{XRAvatarParts.Kind.Head=>avatarDraft.head,XRAvatarParts.Kind.Hair=>avatarDraft.hair,XRAvatarParts.Kind.Beard=>avatarDraft.beard,XRAvatarParts.Kind.Outfit=>avatarDraft.outfit,XRAvatarParts.Kind.Gloves=>avatarDraft.gloves,XRAvatarParts.Kind.Accessory=>avatarDraft.accessory,_=>avatarDraft.palette};
        void WriteAvatarPart(XRAvatarParts.Kind kind,string id)
        {switch(kind){case XRAvatarParts.Kind.Head:avatarDraft.head=id;break;case XRAvatarParts.Kind.Hair:avatarDraft.hair=id;break;case XRAvatarParts.Kind.Beard:avatarDraft.beard=id;break;case XRAvatarParts.Kind.Outfit:avatarDraft.outfit=id;break;case XRAvatarParts.Kind.Gloves:avatarDraft.gloves=id;break;case XRAvatarParts.Kind.Accessory:avatarDraft.accessory=id;break;default:avatarDraft.palette=id;break;}}
        void BuildAvatarRow(float radius)
        {
            var titles=new[]{"头型","发型","胡须","服装","手套","头饰","配色"};
            if(avatarCategories)
            {
                int start=avatarCategoryPage*4;
                for(int i=0;i<4;i++)
                {
                    int choice=start+i;
                    if(choice==0)Tile(row,"avatar-presets","预设","account",radius,(i-1.5f)*14,()=>{avatarPresets=true;avatarCategories=false;avatarPage=0;RequestRow("avatar",true);});
                    else {var kind=(XRAvatarParts.Kind)(choice-1);Tile(row,"avatar-tab-"+kind,titles[(int)kind],"account",radius,(i-1.5f)*14,()=>{avatarKind=kind;avatarPresets=false;avatarCategories=false;avatarPage=0;RequestRow("avatar",true);});}
                }
                BuildRowPager("avatar",avatarCategoryPage,AvatarPages,ChangeAvatarPage);return;
            }
            Tile(row,"avatar-category",avatarPresets?"预设":titles[(int)avatarKind],"grid",radius,-42,ShowAvatarCategories);
            BuildAvatarItems(radius);BuildRowPager("avatar",avatarPage,AvatarPages,ChangeAvatarPage);RefreshAvatarSelection();
        }
        void BuildAvatarItems(float radius)
        {
            if(avatarPresets)
            {
                var page=XRAvatarCatalog.Active.entries.Where(e=>e!=null&&e.prefab).Skip(avatarPage*4).Take(4).ToArray();
                for(int i=0;i<page.Length;i++){var entry=page[i];Tile(row,"avatar-choice-"+entry.id,entry.title,"account",radius,(i-(page.Length-1)*.5f)*14,()=>InspectAvatarChoice(entry.id,entry.title,true));var picture=new Image{image=entry.thumbnail?entry.thumbnail:entry.portrait,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};picture.AddToClassList("tile-icon");Buttons["avatar-choice-"+entry.id].Q<HeightIcon>()?.RemoveFromHierarchy();Buttons["avatar-choice-"+entry.id].Add(picture);}
            }
            else
            {
                var parts=XRAvatarParts.Active.Choices(avatarKind).Skip(avatarPage*4).Take(4).ToArray();
                for(int i=0;i<parts.Length;i++)
                {
                    var part=parts[i];Tile(row,"avatar-part-"+avatarKind+"-"+part.id,part.title,"account",radius,(i-(parts.Length-1)*.5f)*14,()=>InspectAvatarChoice(part.id,part.title,false));
                    if(avatarKind==XRAvatarParts.Kind.Palette){var button=Buttons["avatar-part-"+avatarKind+"-"+part.id];button.Q<HeightIcon>()?.RemoveFromHierarchy();var swatch=new VisualElement{pickingMode=PickingMode.Ignore};swatch.AddToClassList("avatar-colour-swatch");swatch.style.backgroundColor=part.colour;button.Add(swatch);}
                }
            }
        }
        void RefreshAvatarSelection()
        {foreach(var pair in Buttons.Where(p=>p.Key.StartsWith("avatar-choice-",StringComparison.Ordinal)||p.Key.StartsWith("avatar-part-",StringComparison.Ordinal)))PaintTileSelection(pair.Value,avatarPreset!=null?pair.Key=="avatar-choice-"+avatarPreset:pair.Key=="avatar-part-"+avatarKind+"-"+ReadAvatarPart(avatarKind));}
        void ChangeAvatarPage(int delta)
        {
            if(!AvatarEditing||rowEntering||rowChanging||pageSliding)return;
            if(avatarCategories){int categoryPage=Mathf.Clamp(avatarCategoryPage+delta,0,AvatarPages-1);if(categoryPage!=avatarCategoryPage){ClosePopover();avatarCategoryPage=categoryPage;RequestRow("avatar",true);}return;}
            int pages=AvatarPages;
            int page=Mathf.Clamp(avatarPage+delta,0,pages-1);if(page==avatarPage)return;
            ClosePopover();pageDirection=delta>0?1:-1;pageAt=Time.unscaledTime;pageReadyAt=pageAt+.22f;pageSliding=true;
            foreach(var s in row.ToArray())
            {
                if(s.Root.name.StartsWith("avatar-part-",StringComparison.Ordinal)||s.Root.name.StartsWith("avatar-choice-",StringComparison.Ordinal)){Forget(s.Root);SetInputReady(s,false);row.Remove(s);outgoingPage.Add(s);}
                else {SetInputReady(s,false);s.Document.GetComponent<XRToolkitDocumentFilter>().ResetContacts();}
            }
            avatarPage=page;var stable=row.ToArray();BuildAvatarItems(XRAssemblySceneLayout.InteractionRowRadius);
            incomingPage.AddRange(row.Except(stable));foreach(var s in incomingPage){SetInputReady(s,false);s.Root.style.opacity=0;s.MotionOffset=Vector3.back*(.02f*pageDirection);Place(s);}
            RefreshRowPager("avatar",page,pages);Set("avatar-page",(page+1)+" / "+pages);RefreshAvatarSelection();
        }
        void ApplyAvatarDraft()
        {
            if(!AvatarEditing||RoomMode||PopoverOpen)return;var wallet=Club.PermanentProgress;
            if(avatarPreset!=null)
            {
                string selected=avatarPreset;
                void SavePreset(){if(!RoomMode&&XRAvatarSelection.Select(selected)){EndAvatarEditing();S.Notify("形象已保存");}}
                if(wallet.OwnsPreset(selected)){SavePreset();return;}
                var item=ClubEconomyRules.Active.shop.FirstOrDefault(i=>i.kind=="preset"&&i.target==selected);if(item==null)return;
                int cost=wallet.StorePrice(item);if(wallet.data.coins<cost){Information("金币不足","还差 "+(cost-wallet.data.coins)+" 金币");return;}
                Confirm("购买形象",item.title+" · "+cost+" 金币",()=>{if(!RoomMode&&wallet.BuyStoreItem(item.id))SavePreset();},"购买并使用");return;
            }
            var chosen=avatarDraft.Copy();var missing=wallet.MissingAvatarItems(chosen);
            void Apply(){if(!RoomMode&&XRAvatarSelection.Save(chosen)){EndAvatarEditing();S.Notify("搭配已保存");}}
            if(missing.Length==0){Apply();return;}
            if(missing.Any(i=>!wallet.StoreAvailable(i))){Information("尚未获得",string.Join("\n",missing.Where(i=>!wallet.StoreAvailable(i)).Select(wallet.StoreRequirement).Distinct()));return;}
            int price=missing.Sum(i=>i.price);if(wallet.data.coins<price){Information("金币不足","还差 "+(price-wallet.data.coins)+" 金币");return;}
            Confirm("购买搭配",string.Join("、",missing.Select(i=>i.title))+"\n"+price+" 金币 · "+wallet.data.coins+" → "+(wallet.data.coins-price),()=>{if(!RoomMode&&wallet.BuyAvatarRecipe(chosen))Apply();},"购买并使用");
        }
    }
}
