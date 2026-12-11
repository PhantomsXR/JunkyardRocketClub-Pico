using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    // Desktop, phone, and MR use the same retained-mode store and commission board.
    public sealed partial class HeightWorkshopUI
    {
        XRAvatarBuilderPreview economyAvatarPreview;
        void ReleaseEconomyPreview(){if(economyAvatarPreview)Destroy(economyAvatarPreview);economyAvatarPreview=null;}
        public void OpenEconomy(int tab=0)
        {
            var wallet=owner.PermanentProgress;
            if(wallet==null||!wallet.HasPermanentWallet){Information("金币与收藏","请先返回自由工坊。");return;}
            var body=OpenModal("金币与收藏");root.Q("modal-dialog").AddToClassList("settings-dialog");
            Show("modal-dismiss",true);Show("modal-nav",true);
            string[] names={"实验委托","材料","形象","场景"};
            for(int i=0;i<names.Length;i++){int index=i;var button=ActionButton(root.Q("modal-nav"),names[i],()=>OpenEconomy(index),"economy-tab-"+i,"settings-tab");button.EnableInClassList("selected",i==tab);}
            Label(body,"金币 "+wallet.data.coins,"settings-section-title","economy-balance");
            if(!string.IsNullOrEmpty(wallet.data.inventoryNotice))Label(body,wallet.data.inventoryNotice,"settings-section-caption");
            if(!string.IsNullOrEmpty(wallet.data.wishedItem))
            {
                var wish=ClubEconomyRules.Active.Item(wallet.data.wishedItem);var material=S.shop.catalog.FirstOrDefault(p=>"material:"+p.id==wallet.data.wishedItem);
                if(wish!=null||material){int cost=wish!=null?wallet.StorePrice(wish):wallet.UnlockPrice(material);Label(body,"心愿 · "+(wish?.title??material.title)+" · 还差 "+Mathf.Max(0,cost-wallet.data.coins)+" 金币","settings-section-caption","economy-wish");}
            }
            if(tab==0)
            {
                Label(body,"选择一个委托。首次完成奖励较高，再次完成领取常规报酬。失败保留进度；损坏、丢失的部件需要补购。","settings-section-caption");
                if(wallet==S.progress&&wallet.SupportActive)
                {
                    Label(body,"支援任务 · 固定借用套件飞过 5 m，每次合格 +4。目标 "+wallet.SupportTarget+" 金币：补齐基础回收材料并预留两次运营费。套件不进入个人库存。","settings-section-caption","support-status");
                    ActionButton(body,"归还支援套件，恢复原蓝图",()=>{if(owner.EndSupportTask())CloseModal();},"support-end","secondary-button");
                }
                else if(wallet==S.progress&&wallet.CanStartSupport)
                    ActionButton(body,"领取社团支援任务 · 合格 +4",()=>{if(owner.StartSupportTask())CloseModal();else Information("支援任务","请先回到装配台，再领取借用套件。");},"support-start","secondary-button");
                if(S.progress!=wallet)Label(body,"好友赛提交作品并飞过 5 m，回合结算 +8 金币，第一名另加 4。个人委托在自由工坊结算。","settings-section-caption");
                foreach(var state in wallet.data.contracts)
                {
                    var value=state;var rule=ClubEconomyRules.Active.Contract(state.kind);
                    var card=ActionButton(body,"",()=>{wallet.SelectContract(value.id);OpenEconomy(0);},"contract-select-"+state.id,"experiment-goal-card");
                    card.EnableInClassList("selected",state.id==wallet.data.activeContract);
                    Label(card,(state.id==wallet.data.activeContract?"当前 · ":"")+rule.title,"experiment-goal-name");
                    Label(card,rule.RequiredConditions,"experiment-goal-condition").AddToClassList("goal-requirement-pending");
                    Label(card,"进度 "+state.progress+" / "+rule.flights+" · "+wallet.ContractPayDescription(rule),"experiment-goal-reward");
                    if(state.progress>0&&(state.kind=="repeat"||state.kind=="water"))
                        ActionButton(body,"重新建立「"+rule.title+"」的基准",()=>Confirm("重新建立基准","保留金币，清除这一委托的实验进度。下次有效试飞将作为新基准。","重新建立",()=>{wallet.RestartContract(value.id);OpenEconomy();}),"contract-restart-"+state.id,"secondary-button");
                }
                if(!wallet.SupportActive)
                {
                    var refresh=ActionButton(body,"更换未开始的委托 · 已有进度保留",()=>{if(wallet.RefreshContracts())OpenEconomy();},"contract-refresh","secondary-button");
                    refresh.SetEnabled((wallet!=S.progress||S.CanEdit)&&wallet.data.contracts.Any(c=>c.progress==0));
                }
                if(wallet==S.progress&&!wallet.SupportActive)
                {
                    var streamer=S.shop.catalog.First(p=>p.id=="U06");bool known=wallet.Owns(streamer);int purchase=known?0:wallet.UnlockPrice(streamer);
                    Label(body,"基础回收材料还需 "+wallet.RecoveryStarterCost+" 金币 · 两次运营费另留 2 金币。","settings-section-caption","recovery-starter-cost");
                    ActionButton(body,known?"装配基础回收方案":"购买彩带并装配基础回收方案 · "+purchase+" 金币",()=>Confirm("基础回收方案",
                        (purchase>0?"先购买彩带一件 · "+purchase+" 金币。\n":"使用已知材料，不因读取蓝图扣费。\n")+"读取固定基础方案并选择基础委托；其他缺料在发射前确认补购，原设计可撤销读取。","装配方案",()=>
                        {if(owner.LoadRecoveryStarter())CloseModal();else Information("基础回收方案","请回到装配台，并确认有足够金币购买彩带。");}),"recovery-starter","secondary-button");
                }
                ActionButton(body,"研究基础工具与高度成就",()=>OpenClubProgression(1),"economy-research","secondary-button");
            }
            else if(tab==1)
            {
                Label(body,"按件购买材料，发射前确认缺料。耐用品完整回收后复用；一次性加固带起飞后消耗，缓冲垫在陆地冲击触发后消耗。","settings-section-caption");
                Label(body,"补给 · 水与标准供气额度已含运营费（0.5 L、30% 水、64 格空气）；多瓶、大装量、高压和特殊气体在起飞前报价。","settings-section-caption","economy-supplies");
                foreach(var material in S.shop.catalog.OrderBy(p=>p.kind).ThenBy(p=>p.price))
                {
                    var value=material;bool owned=wallet.Owns(material);
                    ActionButton(body,material.title+(material.consumable?" · 耗材":"")+" · 库存 "+wallet.StockCount(material.id)+" · "+wallet.UnlockPrice(material)+" 金币 / 件",()=>OpenMaterialPurchase(value),"economy-material-"+material.id,"installed-choice");
                }
            }
            else
            {
                if(tab==2&&owner.XRUI?.Toolkit)
                {
                    ActionButton(body,"预览完整形象",()=>{CloseModal();owner.XRUI.Toolkit.OpenAvatars();},"economy-avatar-preview","secondary-button");
                    ActionButton(body,"试穿与自由搭配",()=>{CloseModal();owner.XRUI.Toolkit.OpenAvatarBuilder();},"economy-avatar-builder","secondary-button");
                }
                if(tab==3)ActionButton(body,"使用默认湖畔日光 · 免费",()=>{wallet.EquipTheme("daylight");OpenEconomy(3);},"economy-scene-default","secondary-button");
                foreach(var item in ClubEconomyRules.Active.shop.Where(i=>tab==2?i.kind=="avatar"||i.kind=="preset":i.kind=="scene"))
                {
                    var value=item;var card=ActionButton(body,"",()=>OpenStoreProduct(value,tab),"economy-item-"+item.id,"experiment-goal-card");
                    Label(card,item.title,"experiment-goal-name");Label(card,item.description,"experiment-goal-condition");
                    string status=wallet.OwnsStoreItem(item.id)?"已永久拥有":!wallet.StoreAvailable(item)?wallet.StoreRequirement(item):wallet.StorePrice(item)+" 金币";
                    Label(card,status,"experiment-goal-reward");
                }
            }
            ModalAction("回到工坊",CloseModal,"modal-close");
        }
        void OpenMaterialPurchase(RocketPartDefinition material)
        {
            var wallet=owner.PermanentProgress;var body=OpenModal(material.title);
            Label(body,material.description+"\n\n"+WorkshopShop.PartData(material),"modal-copy");
            int price=wallet.UnlockPrice(material);Label(body,"库存 "+wallet.StockCount(material.id)+" 件 · 单价 "+price+" 金币\n当前余额 "+wallet.data.coins,"modal-copy","material-stock");
            var research=HeightCareerRules.Active.research.FirstOrDefault(r=>r.rewardPart==material.id||ClubEconomyRules.Active.tools.Any(t=>t.research==r.id&&t.part==material.id));
            if(research!=null)Label(body,"研究「"+HeightExperimentGoals.Research(research).title+"」会赠送 "+ClubMaterialCatalog.ResearchQuantity(material.id)+" 件基础材料，每种研究赠品领取一次。","modal-copy");
            ModalAction("返回材料",()=>OpenEconomy(1),"modal-close");
            if(!wallet.SupportActive)
            {
                ModalAction("加入心愿",()=>{wallet.SetWishlist("material:"+material.id);OpenEconomy(1);},"economy-wish-add");
                if(wallet.data.coins>=price)ModalAction("购买 1 件 · "+price,()=>Confirm("购买材料",material.title+" ×1\n余额 "+wallet.data.coins+" → "+(wallet.data.coins-price),"确认购买",()=>{if(wallet.Buy(material))OpenEconomy(1);}),"economy-buy",true);
                if(material.kind==PartKind.Fin&&wallet.data.coins>=price*3)ModalAction("购买 3 片 · "+price*3,()=>Confirm("购买尾翼组",material.title+" ×3\n共 "+price*3+" 金币","确认购买",()=>{if(wallet.BuyMaterial(material.id,3))OpenEconomy(1);}),"economy-buy-three");
            }
        }
        void OpenStoreProduct(ClubStoreItem item,int tab)
        {
            var wallet=owner.PermanentProgress;var body=OpenModal(item.title);
            XRAvatarRecipe draft=null;
            if(item.kind=="avatar"&&XRAvatarParts.Active)
            {
                draft=XRAvatarParts.Active.Normalize(XRAvatarSelection.Recipe);
                switch((XRAvatarParts.Kind)item.avatarKind)
                {
                    case XRAvatarParts.Kind.Head:draft.head=item.target;break;case XRAvatarParts.Kind.Hair:draft.hair=item.target;break;
                    case XRAvatarParts.Kind.Beard:draft.beard=item.target;break;case XRAvatarParts.Kind.Outfit:draft.outfit=item.target;break;
                    case XRAvatarParts.Kind.Gloves:draft.gloves=item.target;break;case XRAvatarParts.Kind.Accessory:draft.accessory=item.target;break;
                    case XRAvatarParts.Kind.Palette:draft.palette=item.target;break;
                }
                economyAvatarPreview=gameObject.AddComponent<XRAvatarBuilderPreview>();economyAvatarPreview.Setup();economyAvatarPreview.Render(draft);
                var preview=new Image{name="economy-avatar-image",image=economyAvatarPreview.Image,scaleMode=ScaleMode.ScaleToFit};preview.style.height=180;preview.style.flexShrink=0;body.Add(preview);
            }
            else if(item.kind=="preset")
            {
                var entry=XRAvatarCatalog.Active?.Resolve(item.target);
                if(entry!=null){var preview=new Image{name="economy-avatar-image",image=entry.portrait,scaleMode=ScaleMode.ScaleToFit};preview.style.height=180;preview.style.flexShrink=0;body.Add(preview);}
            }
            int price=wallet.StorePrice(item);Label(body,item.description+"\n\n永久购买 · "+price+" 金币\n当前余额 "+wallet.data.coins,"modal-copy");
            if(item.kind=="scene")
            {
                Label(body,"光照场景主题只改变呈现。好友房使用房主选择的主题，无需每人购买。","modal-copy");
                ActionButton(body,"预览场景主题",()=>owner.GetComponent<ClubSceneAppearance>()?.Preview(item.target),"economy-preview-scene","secondary-button");
            }
            else if(item.kind=="avatar"&&owner.XRUI?.Toolkit)
                ActionButton(body,"试穿此配件",()=>{CloseModal();owner.XRUI.Toolkit.OpenAvatarBuilder(item);},"economy-preview-avatar","secondary-button");
            else if(item.kind=="preset"&&owner.XRUI?.Toolkit)
                ActionButton(body,"预览形象",()=>{CloseModal();owner.XRUI.Toolkit.OpenAvatars();},"economy-preview-preset","secondary-button");
            ModalAction("返回",()=>OpenEconomy(tab),"modal-close");
            ModalAction("加入心愿",()=>{wallet.SetWishlist(item.id);OpenEconomy(tab);},"economy-wish-add");
            if(wallet.OwnsStoreItem(item.id))
            {
                if(item.kind=="scene")ModalAction("使用此场景",()=>{wallet.EquipTheme(item.target);OpenEconomy(tab);},"economy-equip",true);
                else if(item.kind=="preset")ModalAction("使用此形象",()=>{if(XRAvatarSelection.Select(item.target))OpenEconomy(tab);},"economy-equip",true);
                else if(draft!=null){var chosen=draft;ModalAction("使用此配件",()=>{if(XRAvatarSelection.Save(chosen))OpenEconomy(tab);},"economy-equip",true);}
                return;
            }
            if(!wallet.StoreAvailable(item)){Label(body,wallet.StoreRequirement(item),"modal-copy");return;}
            if(wallet.data.coins<price){Label(body,"还差 "+(price-wallet.data.coins)+" 金币 · 完成实验委托继续积累。","modal-copy");return;}
            ModalAction("购买 · "+price,()=>Confirm("永久购买",item.title+"\n余额 "+wallet.data.coins+" → "+(wallet.data.coins-price),"确认购买",()=>
            {if(wallet.BuyStoreItem(item.id)){if(item.kind=="scene")wallet.EquipTheme(item.target);OpenEconomy(tab);}}),"economy-buy",true);
        }
    }
}
