using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    [Serializable]public sealed class HeightDraftMaterial {public string definitionId;public int quantity;}
    [Serializable]public sealed class HeightDraftStock {public string definitionId;public int remaining,initial,packSize=1;}
    public static class HeightScrapDraft
    {
        public const int Rounds=6,TurnSeconds=15;
        public static int PickRound(HeightMatchSnapshot s)=>s.draftOrder.Count==0?0:s.draftStep/s.draftOrder.Count+1;
        public static string Turn(HeightMatchSnapshot s)
        {
            int count=s.draftOrder.Count;if(count==0||s.draftStep>=count*Rounds)return null;
            int index=s.draftStep%count;return s.draftOrder[s.draftStep/count%2==0?index:count-1-index];
        }
        public static bool Available(HeightMatchSnapshot s,HeightDraftStock stock)
        {
            int round=PickRound(s);return stock!=null&&stock.remaining>0&&round>=1&&round<=Rounds&&(round==1?stock.definitionId.StartsWith("B",StringComparison.Ordinal):round==2?stock.definitionId.StartsWith("P",StringComparison.Ordinal):true);
        }
        public static int Owned(HeightMatchMember member,string id)=>member?.materials?.Where(m=>m.definitionId==id).Sum(m=>m.quantity)??0;
        public static Dictionary<string,int> Counts(SavedDesign d)
        {
            var result=new Dictionary<string,int>();void Add(string id){if(string.IsNullOrEmpty(id))return;result[id]=result.TryGetValue(id,out var n)?n+1:1;}
            if(d?.pieces!=null)foreach(var p in d.pieces)if(p!=null)Add(p.id);
            if(d?.nodes!=null)foreach(var n in d.nodes)if(n!=null)Add(n.definitionId);Add(d?.tape);return result;
        }
        public static bool ValidateInventory(SavedDesign d,HeightMatchMember member,out string error,RocketPartDefinition[] catalog=null)
        {
            error="";if(member==null){error="尚未收到个人材料清单";return false;}
            foreach(var item in Counts(d))if(item.Value>Owned(member,item.Key)){var part=catalog?.FirstOrDefault(p=>p.id==item.Key);error="已选材料数量不足："+(part?ClubText.Part(part):item.Key)+" · 需要 "+item.Value+" / 已选 "+Owned(member,item.Key);return false;}return true;
        }
        public static void Populate(HeightMatchSnapshot s)
        {
            int n=s.members.Count,half=(n+1)/2;s.draftPool.Clear();s.draftStep=0;
            void Add(string id,int count,int pack=1)=>s.draftPool.Add(new HeightDraftStock{definitionId=id,remaining=count,initial=count,packSize=pack});
            Add("B01",n);Add("B02",half);Add("B03",1);Add("B07",1);
            Add("P01",n);Add("P02",half);Add("P03",1);
            Add("F01",n,3);Add("F02",half,3);Add("F03",half,3);Add("F05",1,3);
            Add("N01",half);Add("N02",1);Add("R01",n);Add("R02",1);
            Add("J01",n);Add("J02",1);Add("J03",1);Add("U03",1);Add("U04",1);
            // Random once on the authority; every client then uses this same public snake order.
            s.draftOrder=s.members.OrderBy(_=>Guid.NewGuid()).Select(p=>p.id).ToList();foreach(var p in s.members)p.materials.Clear();
        }
        public static string AutoPick(HeightMatchSnapshot s,HeightMatchMember member)
        {
            string[] priority=PickRound(s)==1?new[]{"B02","B01","B03","B07"}:PickRound(s)==2?new[]{"P02","P01","P03"}:
                !member.materials.Any(m=>m.definitionId.StartsWith("F",StringComparison.Ordinal))?new[]{"F01","F03","F02","F05","N01","R01"}:
                !member.materials.Any(m=>m.definitionId.StartsWith("N",StringComparison.Ordinal))?new[]{"N01","N02","R01","R02"}:
                !member.materials.Any(m=>m.definitionId.StartsWith("R",StringComparison.Ordinal))?new[]{"R01","R02","F03","F02"}:new[]{"U04","F03","F02","U03","R01"};
            return priority.Select(id=>s.draftPool.FirstOrDefault(p=>p.definitionId==id)).FirstOrDefault(p=>Available(s,p))?.definitionId??s.draftPool.FirstOrDefault(p=>Available(s,p))?.definitionId;
        }
        public static SavedDesign Starter(HeightMatchMember member)
        {
            string bottle=member.materials.First(m=>m.definitionId.StartsWith("B",StringComparison.Ordinal)).definitionId,nozzle=member.materials.First(m=>m.definitionId.StartsWith("P",StringComparison.Ordinal)).definitionId;
            var d=new SavedDesign{name="废品号",saved=true,fill=.35f,preparedPressure=48,gasId="air",liquid="water",power=.65f,nozzleMode=1};
            d.pieces.Add(new BlueprintPart{id=bottle,slot=-1});d.pieces.Add(new BlueprintPart{id=nozzle,slot=1});return d;
        }
    }
    public sealed partial class HeightMatchRoom
    {
        void StartDraft(){FreezeWeather();HeightScrapDraft.Populate(State);State.phase=HeightMatchPhase.Drafting;State.deadline=clock()+HeightScrapDraft.TurnSeconds;State.reason=null;}
        bool PickMaterial(HeightMatchMember member,string id,out string error)
        {
            error="";if(member.id!=State.DraftTurn){error="还没轮到你选材";return false;}
            var stock=State.draftPool.FirstOrDefault(p=>p.definitionId==id);
            if(!HeightScrapDraft.Available(State,stock)){error=HeightScrapDraft.PickRound(State)==1?"首轮请选择瓶身":HeightScrapDraft.PickRound(State)==2?"第二轮请选择喷口":"这份材料已被选完";return false;}
            stock.remaining--;var item=member.materials.FirstOrDefault(m=>m.definitionId==id);if(item==null){item=new HeightDraftMaterial{definitionId=id};member.materials.Add(item);}item.quantity+=stock.packSize;
            State.draftStep++;if(State.draftStep>=State.draftOrder.Count*HeightScrapDraft.Rounds)StartBuilding();else State.deadline=clock()+HeightScrapDraft.TurnSeconds;
            return true;
        }
    }
}
