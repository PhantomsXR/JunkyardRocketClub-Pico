using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        string draftSelection,draftFilter="all",draftPoolKey;int draftShownRound;
        Label draftTurnLabel,draftRouteLabel;VisualElement draftGrid;
        readonly Dictionary<string,Button> draftCards=new Dictionary<string,Button>();
        void BuildDraftView()
        {
            FriendSheet("废品争夺赛","轮流抢选共享材料 · 选完后各自造火箭");draftPoolKey=null;draftShownRound=0;draftFilter="all";draftSelection=null;
            FriendButton(friendHeader,"我的材料","Bottle",ShowDraftInventory,"friends-draft-inventory");
            var controls=FriendElement(friendPanel,"friends-draft-controls","friend-draft-controls");friendPanel.Insert(friendPanel.IndexOf(friendPanel.Q<ScrollView>("friends-body")),controls);
            var turn=FriendElement(controls,null,"friend-draft-turn");draftTurnLabel=FriendLabel(turn,"","friend-section-title","friends-draft-turn");draftRouteLabel=FriendLabel(turn,"","friend-caption","friends-draft-route");
            var filters=FriendElement(controls,"friends-draft-filters","friend-draft-filters");
            foreach(var option in new[]{("all","全部"),("bottle","瓶身"),("fin","尾翼"),("other","配件")})
            {string key=option.Item1;FriendButton(filters,option.Item2,null,()=>{draftFilter=key;RefreshDraftView();},"friends-draft-filter-"+key);}
            draftGrid=FriendElement(friendRows,"friends-draft-pool","friend-draft-grid");
        }
        void RefreshDraftView()
        {
            var state=friends.Network.State;var current=state.members.FirstOrDefault(m=>m.id==state.DraftTurn);bool mine=state.DraftTurn==friends.Network.ClientId;
            int round=HeightScrapDraft.PickRound(state);double remaining=Math.Max(0,state.deadline-friends.Network.ServerNow);
            if(draftShownRound!=round){draftShownRound=round;draftFilter="all";draftSelection=null;}
            var selected=state.draftPool.FirstOrDefault(p=>p.definitionId==draftSelection);
            if(selected!=null&&!HeightScrapDraft.Available(state,selected)){draftSelection=null;selected=null;}
            FriendText(draftTurnLabel,(mine?"轮到你选材":ClubLocale.Raw(current?.name??"朋友")+"正在选材")+" · "+Math.Ceiling(remaining)+" 秒");
            var route=(round%2==1?state.draftOrder:state.draftOrder.AsEnumerable().Reverse()).Select(id=>state.members.First(m=>m.id==id).name);
            FriendText(draftRouteLabel,"选材 "+round+" / "+HeightScrapDraft.Rounds+" · "+(round==1?"本轮选瓶身":round==2?"本轮选喷口":"本轮自由选择")+(Touch?"":"\n"+ClubLocale.Raw(string.Join(" → ",route))));
            Show("friends-draft-filters",round>=3);
            string key=state.draftStep+"/"+draftFilter;
            if(key!=draftPoolKey)
            {
                draftPoolKey=key;Clear(draftGrid);draftCards.Clear();
                foreach(var stock in state.draftPool)
                {
                    var part=S.shop.catalog.First(p=>p.id==stock.definitionId);
                    if(round==1&&part.kind!=PartKind.Bottle||round==2&&part.kind!=PartKind.Nozzle)continue;
                    if(round>=3&&(draftFilter=="bottle"&&part.kind!=PartKind.Bottle||draftFilter=="fin"&&part.kind!=PartKind.Fin||draftFilter=="other"&&(part.kind==PartKind.Bottle||part.kind==PartKind.Fin)))continue;
                    string id=stock.definitionId;var card=FriendButton(draftGrid,"",null,()=>{draftSelection=id;RefreshDraftView();},"friends-draft-pick-"+id,"friend-draft-card");
                    var image=new Image{image=PartImage(part),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};image.AddToClassList("friend-draft-art");card.Add(image);
                    var copy=FriendElement(card,null,"friend-grow");FriendLabel(copy,ShortName(part),"friend-draft-name");FriendLabel(copy,"剩余 "+stock.remaining+" 份 · 每份 "+stock.packSize+(part.kind==PartKind.Fin?" 片":" 件"),"friend-draft-stock");
                    card.tooltip=ClubText.Part(part)+"\n"+part.description;card.SetEnabled(HeightScrapDraft.Available(state,stock));draftCards.Add(id,card);
                }
                WorkshopControlSkin.Apply(draftGrid,Touch);
            }
            foreach(var card in draftCards)card.Value.EnableInClassList("friend-selected",card.Key==draftSelection);
            root.Q("friends-draft-filters").Query<Button>().ForEach(b=>b.EnableInClassList("friend-selected",b.name=="friends-draft-filter-"+draftFilter));
            FriendText(friendMain,friends.Network.CommandPending?"正在同步…":!mine?"等待轮到你":selected==null?"先选一份材料":"拿走 · "+ShortName(S.shop.catalog.First(p=>p.id==selected.definitionId)));
            friendMain.SetEnabled(mine&&selected!=null&&friends.Network.Connected&&!friends.Network.CommandPending);
            FriendText(friendReason,selected==null?"每手 15 秒，超时自动选材。尾翼一份三片。":"已选择 "+ClubText.Part(S.shop.catalog.First(p=>p.id==selected.definitionId))+" ×"+selected.packSize);
            string error=friends.BusyError??friends.Network.Failure;FriendText(friendStatus,error??"");friendStatus.style.display=string.IsNullOrEmpty(error)?DisplayStyle.None:DisplayStyle.Flex;
        }
        void ConfirmDraftPick()
        {var state=friends.Network.State;var stock=state.draftPool.FirstOrDefault(p=>p.definitionId==draftSelection);if(state.DraftTurn==friends.Network.ClientId&&HeightScrapDraft.Available(state,stock))friends.Action("draft-pick/"+draftSelection);}
        void ShowDraftInventory()
        {
            var body=OpenModal("我的选材");root.Q("modal-dialog").AddToClassList("friends-dialog");
            var counts=HeightScrapDraft.Counts(S.CaptureDesign());
            if(friends.Member.materials.Count==0)FriendLabel(body,"轮到你时，从共享材料池选择一份材料。","friend-copy");
            foreach(var m in friends.Member.materials)
            {var part=S.shop.catalog.First(p=>p.id==m.definitionId);int used=counts.TryGetValue(m.definitionId,out var n)?n:0;FriendLabel(body,ClubText.Part(part)+" ×"+m.quantity+(friends.Network.State.phase==HeightMatchPhase.Building?" · 已装 "+used:""),"friend-copy");}
            FriendLabel(body,"只可安装已选数量，拆下后可再次使用。","friend-caption");FriendButton(root.Q("modal-actions"),"返回","back",CloseModal,"modal-close");
        }
    }
}
