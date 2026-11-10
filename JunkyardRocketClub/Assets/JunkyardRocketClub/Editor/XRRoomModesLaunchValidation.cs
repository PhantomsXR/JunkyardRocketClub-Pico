#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyOtherRoomModes(WorkshopSession s,Action<bool,string> check)
        {
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomModesLaunch"));Directory.CreateDirectory(folder);
            foreach(var mode in new[]{HeightMatchMode.TeamCoop,HeightMatchMode.ScrapDraft,HeightMatchMode.Efficiency,HeightMatchMode.ClassicBudget,HeightMatchMode.Elimination})
            {
                var friends=s.heightWorkshop.Friends;var peers=new List<HeightLanSession>();HeightLanSession host=null;
                var phases=new List<string>();var seen=new Dictionary<int,HashSet<HeightMatchPhase>>();int rounds=0;
                void SaveTrace(){File.WriteAllText(Path.Combine(folder,mode+"-phases.txt"),string.Join("\n",phases));}
                try
                {
                    await friends.Enter(true,null,"模式回归",null,mode);host=friends.Network;await Until(()=>host.Connected,"Host did not connect: "+mode,10);
                    void Observe()
                    {
                        var state=host.State;if(state==null)return;string key=state.round+"/"+state.phase;
                        if(phases.Count==0||phases.Last()!=key){phases.Add(key);SaveTrace();}
                        if(!seen.TryGetValue(state.round,out var set))seen[state.round]=set=new HashSet<HeightMatchPhase>();set.Add(state.phase);
                    }
                    host.Changed+=Observe;Observe();var invite=new Uri(host.Invite);
                    int players=mode==HeightMatchMode.TeamCoop?4:mode==HeightMatchMode.Elimination?3:2;
                    for(int i=1;i<players;i++)
                    {
                        var peer=new GameObject("Mode launch peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                        await peer.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"玩家 "+(i+1));await Until(()=>peer.Connected,"Peer did not connect: "+mode,10);
                    }
                    var clients=new[]{host}.Concat(peers).ToArray();
                    async Task Send(HeightLanSession client,string action,SavedDesign design=null,int revision=-1)
                    {
                        await Until(()=>!client.CommandPending,"Pending command: "+mode+" "+action,10);await client.SendCommand(action,design,revision);
                        await Until(()=>!client.CommandPending,"Command did not settle: "+mode+" "+action,10);
                        if(client.Failure!=null)throw new InvalidOperationException(mode+" "+action+": "+client.Failure);
                    }
                    await Until(()=>host.State.members.Count==players,"Roster did not fill: "+mode,10);
                    foreach(var peer in peers)await Send(peer,"confirm");
                    await Until(()=>host.State.members.Where(m=>m.id!=host.ClientId).All(m=>m.confirmed),"Readiness did not propagate",10);await Send(host,"start");
                    if(mode==HeightMatchMode.ScrapDraft)
                    {
                        await Until(()=>host.State.phase==HeightMatchPhase.Drafting,"Draft did not start",10);
                        while(host.State.phase==HeightMatchPhase.Drafting)
                        {
                            var state=host.State;int step=state.draftStep;var actor=clients.Single(c=>c.ClientId==state.DraftTurn);
                            await Until(()=>actor.State.draftStep==step,"Draft turn did not propagate",8);
                            string[] order=HeightScrapDraft.PickRound(state)==1?new[]{"B02","B03","B07","B01"}:HeightScrapDraft.PickRound(state)==2?new[]{"P02","P01","P03"}:new[]{"F01","R01","N01","N02","R02","F02"};
                            var member=state.members.Single(m=>m.id==actor.ClientId);
                            var stock=order.Select(id=>state.draftPool.FirstOrDefault(p=>p.definitionId==id)).FirstOrDefault(p=>HeightScrapDraft.Available(state,p)&&HeightScrapDraft.Owned(member,p.definitionId)==0)
                                ??state.draftPool.First(p=>HeightScrapDraft.Available(state,p));
                            await Send(actor,"draft-pick/"+stock.definitionId,null,step);await Until(()=>host.State.phase!=HeightMatchPhase.Drafting||host.State.draftStep>step,"Draft pick did not advance",8);
                        }
                        check(host.State.members.All(m=>m.materials.Sum(p=>p.quantity)>=HeightScrapDraft.Rounds),mode+": six snake-draft rounds deliver actual material inventories");
                    }
                    while(true)
                    {
                        await Until(()=>host.State.phase==HeightMatchPhase.Building&&clients.All(c=>c.State?.round==host.State.round&&c.State.phase==HeightMatchPhase.Building),"Common building did not start: "+mode,10);
                        int round=host.State.round;rounds++;Observe();check(host.State.Budget==HeightMatchModes.Budget(mode,round),mode+": round "+round+" has the correct assembly budget");
                        if(mode==HeightMatchMode.TeamCoop)
                        {
                            await Until(()=>friends.Editing&&!host.CommandPending,"Local team editor did not become ready",10);await friends.Submit();await Until(()=>!host.CommandPending&&friends.Member.submitted,"Local team editor failed to submit",10);
                            int mine=friends.Member.team;var mate=peers.Single(p=>host.State.members.Single(m=>m.id==p.ClientId).team==mine);
                            await Until(()=>mate.State.members.Single(m=>m.id==host.ClientId).submitted,"Team confirmation did not receive editor submission",10);
                            await Send(mate,"submit",null,mate.State.teams.Single(t=>t.number==mine).revision);
                            var team=host.State.teams.Single(t=>t.number!=mine);var editor=peers.Single(p=>p.ClientId==team.editorId);var partner=peers.Single(p=>p!=editor&&host.State.members.Single(m=>m.id==p.ClientId).team==team.number);
                            await Send(editor,"submit",HeightMatchRules.Starter(s.shop.catalog),editor.State.teams.Single(t=>t.number==team.number).revision);
                            await Until(()=>partner.State.members.Single(m=>m.id==editor.ClientId).submitted,"Opposing partner did not receive editor confirmation",10);
                            await Send(partner,"submit",null,partner.State.teams.Single(t=>t.number==team.number).revision);
                            check(host.State.members.Count==4,mode+": both editors submit and both teammates confirm the shared versions");
                        }
                        else
                        {
                            foreach(var peer in peers.Where(p=>!host.State.members.Single(m=>m.id==p.ClientId).eliminated))
                            {
                                var member=host.State.members.Single(m=>m.id==peer.ClientId);var design=mode==HeightMatchMode.ScrapDraft?HeightScrapDraft.Starter(member):HeightMatchRules.Starter(s.shop.catalog);
                                if(mode==HeightMatchMode.Elimination)design.fill=member.seat==2?.55f:.65f;
                                await Send(peer,"submit",design);
                            }
                            if(!friends.Member.eliminated){await Until(()=>friends.Editing,"Local assembly did not unlock",10);await friends.Submit();}
                        }
                        int expected=mode==HeightMatchMode.TeamCoop?2:host.State.members.Count(m=>!m.eliminated);bool countdown=false,flying=false;
                        double end=UnityEditor.EditorApplication.timeSinceStartup+110;
                        while(host.State.phase!=HeightMatchPhase.Results&&host.State.phase!=HeightMatchPhase.Complete)
                        {
                            Observe();if(host.State.phase==HeightMatchPhase.Closed)throw new InvalidOperationException(mode+": "+host.State.reason+"\n"+host.Diagnostics);
                            if(UnityEditor.EditorApplication.timeSinceStartup>end)throw new TimeoutException(mode+" stalled at "+host.State.phase+"\n"+host.Diagnostics);
                            if(host.State.phase==HeightMatchPhase.Countdown)countdown|=s.Tabletop.Flights.Count==expected;
                            if(host.State.phase==HeightMatchPhase.Flying)flying|=s.Tabletop.Flights.Count==expected;
                            await Frames(1);
                        }
                        Observe();check(countdown&&flying,mode+": round "+round+" shows all "+expected+" MR rockets during countdown and flight");
                        check(seen[round].Contains(HeightMatchPhase.Computing)&&seen[round].Contains(HeightMatchPhase.Buffering),mode+": round "+round+" completes physical simulation and replay distribution");
                        await Until(()=>clients.All(c=>c.State.round==round&&(c.State.phase==HeightMatchPhase.Results||c.State.phase==HeightMatchPhase.Complete)&&c.Replays.Count==expected),"Peer settlement did not arrive: "+mode,10);
                        check(host.Replays.Count==expected&&host.Replays.Values.All(c=>c.duration>0&&c.frames.Count>=2),mode+": round "+round+" produces actual physical replays");
                        check(peers.All(p=>p.Replays.All(c=>host.Replays.TryGetValue(c.Key,out var clip)&&clip.score==c.Value.score&&clip.inputHash==c.Value.inputHash)),mode+": round "+round+" has identical frozen designs and scores on all clients");
                        File.WriteAllText(Path.Combine(folder,mode+"-round-"+round+".json"),JsonUtility.ToJson(host.State,true));
                        if(host.State.phase==HeightMatchPhase.Complete)break;
                        check(mode==HeightMatchMode.ClassicBudget||mode==HeightMatchMode.Elimination,mode+": a multi-round match waits for the next round instead of finishing early");
                        foreach(var client in clients.Where(c=>!host.State.members.Single(m=>m.id==c.ClientId).eliminated))await Send(client,"next");
                        await Until(()=>host.State.phase==HeightMatchPhase.Building&&host.State.round==round+1,"Next round did not start: "+mode,10);
                    }
                    check(mode!=HeightMatchMode.ClassicBudget||rounds==3,mode+": the match completes after its required round lifecycle");
                    if(mode==HeightMatchMode.Elimination)check(host.State.members.Count(m=>!m.eliminated)==1||rounds==5,mode+": elimination ends with one survivor or the five-round limit");
                }
                finally
                {
                    SaveTrace();if(host)File.WriteAllText(Path.Combine(folder,mode+"-diagnostics.txt"),host.Diagnostics);
                    foreach(var peer in peers){if(peer){await peer.LeaveRoom();UnityEngine.Object.DestroyImmediate(peer.gameObject);}}
                    if(friends.Active)friends.Leave();await Frames(8);
                }
            }
        }
    }
}
#endif
