using System.Linq;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        void InspectAvatarChoice(string id,string title,bool preset)
        {
            if(!AvatarEditing||RoomMode)return;var kind=avatarKind;string key=preset?"avatar-choice-"+id:"avatar-part-"+kind+"-"+id;
            if(!Buttons.TryGetValue(key,out var source)||!IsReady(source))return;
            var wallet=Club.PermanentProgress;var product=ClubEconomyRules.Active.shop.FirstOrDefault(item=>preset?item.kind=="preset"&&item.target==id:item.kind=="avatar"&&item.avatarKind==(int)kind&&item.target==id);
            bool owned=preset?wallet.OwnsPreset(id):wallet.OwnsAvatarPart(kind,id);int cost=product==null?0:wallet.StorePrice(product);
            var tag=ItemTag("avatar-item-tag",title,source,148);string status=owned?(product==null?"免费":"已拥有"):cost+" 金币";
            if(!owned&&product!=null&&!wallet.StoreAvailable(product))status=wallet.StoreRequirement(product);
            Text(tag.Root,"avatar-item-price",status,16,true).AddToClassList("tag-parameters");bool used=false;
            var select=Button(tag.Root,"avatar-select",owned?"使用":"确认购买",()=>
            {
                if(used||!AvatarEditing||RoomMode)return;
                if(!owned)
                {
                    if(product==null||!wallet.StoreAvailable(product)){Information("尚未获得",product==null?title:wallet.StoreRequirement(product));return;}
                    int price=wallet.StorePrice(product);if(wallet.data.coins<price){Information("金币不足","还差 "+(price-wallet.data.coins)+" 金币");return;}
                    if(!wallet.BuyStoreItem(product.id))return;
                }
                used=true;
                if(preset){avatarPreset=id;avatarStage.Preview(null,id);}
                else{WriteAvatarPart(kind,id);avatarPreset=null;avatarStage.Preview(avatarDraft,null);}
                ClosePopover();RefreshAvatarSelection();
            });
            select.AddToClassList("tag-take");MakePrimary(select);
        }
    }
}
