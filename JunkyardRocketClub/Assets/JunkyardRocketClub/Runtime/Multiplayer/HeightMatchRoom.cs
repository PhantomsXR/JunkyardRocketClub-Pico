using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    public enum HeightMatchPhase { Lobby,Building,Computing,Buffering,Countdown,Flying,Results,Complete,Closed,Drafting }
    [Serializable] public sealed class HeightMatchMember
    {
        public string id,name;public bool confirmed,submitted,nextReady,connected=true,ack,eliminated,returnedToRoom;
        public List<HeightDraftMaterial> materials=new List<HeightDraftMaterial>();
        public int seat,team,goldUsed,totalPoints,totalHeight,bestHeight,priorBest,roundScore,roundPoints,eliminatedRound;public double lastSeen,disconnectedAt;
    }
    [Serializable] public sealed class HeightMatchTeam
    {
        public int number,revision;public string editorId,requestedEditorId;public SavedDesign draft;
    }
    [Serializable] public sealed class HeightMatchSnapshot
    {
        public string roomId,hostId,version=HeightMatchRules.Version,reason,runId,sceneTheme="daylight";
        public RocketWeatherSnapshot weather;public string weatherHash;public double weatherAt;
        public HeightMatchMode mode;public HeightMatchPhase phase;public int revision,round,rosterSize;public int matchIndex=1;public double serverTime,deadline;
        public bool publicMatch,modeChosen,waitingForPublicPlayers;
        public List<HeightMatchMember> members=new List<HeightMatchMember>();
        public List<HeightMatchTeam> teams=new List<HeightMatchTeam>();
        public List<HeightDraftStock> draftPool=new List<HeightDraftStock>();public List<string> draftOrder=new List<string>();public int draftStep;
        public string DraftTurn=>HeightScrapDraft.Turn(this);
        public int Budget=>HeightMatchModes.Budget(mode,round);
        public bool AwaitingMode=>publicMatch&&!modeChosen;
    }
    // Authority-thread-only state machine. Transport and rendering never award points.
    public sealed partial class HeightMatchRoom
    {
        readonly RocketPartDefinition[] catalog;readonly Func<double> clock;
        readonly int assignedPlayers;
        readonly double publicJoinDeadline;
        readonly RocketWeatherLibrary weatherLibrary;int weatherRound=-1,weatherMatch=-1;
        readonly Dictionary<string,SavedDesign> designs=new Dictionary<string,SavedDesign>(),previousDesigns=new Dictionary<string,SavedDesign>();
        readonly Dictionary<string,(int seq,string hash)> commands=new Dictionary<string,(int,string)>();
        readonly HashSet<string> settled=new HashSet<string>();
        public readonly HeightMatchSnapshot State=new HeightMatchSnapshot{roomId=Guid.NewGuid().ToString("N")};
        public IReadOnlyDictionary<string,SavedDesign> Frozen=>designs.ToDictionary(k=>k.Key,v=>v.Value.Copy());
        public HeightMatchRoom(RocketPartDefinition[] parts,Func<double> time,HeightMatchMode mode=HeightMatchMode.ClassicBudget,RocketWeatherLibrary weather=null,int assignedPlayers=0)
        {
            if(!HeightMatchModes.Valid(mode))throw new ArgumentOutOfRangeException(nameof(mode));
            if(assignedPlayers!=0&&(assignedPlayers<2||assignedPlayers>4))throw new ArgumentOutOfRangeException(nameof(assignedPlayers));
            weatherLibrary=weather;catalog=parts;clock=time;State.mode=mode;
            this.assignedPlayers=assignedPlayers;publicJoinDeadline=assignedPlayers>0?clock()+25:0;
            State.waitingForPublicPlayers=State.publicMatch=assignedPlayers>0;State.modeChosen=!State.publicMatch;
            FreezeWeather();
        }
        void FreezeWeather()
        {
            int round=Math.Max(1,State.round);if(weatherRound==round&&weatherMatch==State.matchIndex)return;
            weatherRound=round;weatherMatch=State.matchIndex;if(!weatherLibrary)return;
            var seed=HeightMatchRules.Hash(State.roomId+"/"+State.matchIndex+"/"+round);
            State.weather=weatherLibrary.Draw(Convert.ToInt32(seed.Substring(0,7),16));State.weatherHash=State.weather.Hash;State.weatherAt=clock();
        }
        void Changed(){State.revision++;State.serverTime=clock();}
        public bool SetSceneTheme(string sender,string theme)
        {
            if(sender!=State.hostId||!ClubSceneAppearance.Known(theme))return false;
            if(State.sceneTheme!=theme){State.sceneTheme=theme;Changed();}return true;
        }
        public HeightMatchSnapshot Snapshot(string viewer=null)
        {
            State.serverTime=clock();var copy=JsonUtility.FromJson<HeightMatchSnapshot>(JsonUtility.ToJson(State));
            if(viewer!=null){int team=State.members.FirstOrDefault(p=>p.id==viewer)?.team??0;foreach(var t in copy.teams)if(t.number!=team)t.draft=null;}
            return copy;
        }
        public bool Join(string id,string name,out string error)
        {
            error="";if(State.phase!=HeightMatchPhase.Lobby){error="本局已经开始，请等下一局";return false;}
            if(string.IsNullOrEmpty(id)||id.Length>64||State.members.Any(p=>p.id==id)||string.IsNullOrWhiteSpace(name)||name.Length>24||name.Any(char.IsControl)){error="玩家名称或身份无效";return false;}
            if(State.members.Count>=4){error="房间已满";return false;}
            int seat=Enumerable.Range(1,4).First(n=>!State.members.Any(m=>m.seat==n));
            int team=State.mode==HeightMatchMode.TeamCoop?(State.members.Count(m=>m.team==1)<=State.members.Count(m=>m.team==2)?1:2):0;
            State.members.Add(new HeightMatchMember{id=id,name=name.Trim(),seat=seat,team=team,lastSeen=clock()});if(State.hostId==null)State.hostId=id;Changed();return true;
        }
        public bool Command(string id,int sequence,string action,int round,SavedDesign design,out string error,int expectedRevision=-1,int matchIndex=-1)
        {
            error="";var p=State.members.FirstOrDefault(x=>x.id==id);if(p==null||!p.connected){error="不在当前房间中";return false;}
            string hash=HeightMatchRules.Hash(action+"/"+round+"/"+expectedRevision+"/"+matchIndex+"/"+(design==null?"":JsonUtility.ToJson(design)));
            if(commands.TryGetValue(id,out var previous))
            {if(sequence<previous.seq){error="过期请求";return false;}if(sequence==previous.seq){if(hash==previous.hash)return true;error="重复编号的内容不同";return false;}}
            if(sequence<=0||sequence>int.MaxValue-1){error="请求编号无效";return false;}
            if(matchIndex>=0&&matchIndex!=State.matchIndex){error="本局已经结束，请使用最新房间状态";return false;}
            if(State.publicMatch&&id==State.hostId&&State.phase==HeightMatchPhase.Lobby&&action!=null&&action.StartsWith("mode/",StringComparison.Ordinal))
            {
                if(!int.TryParse(action.Substring(5),out int raw)||!HeightMatchModes.Valid((HeightMatchMode)raw))
                {error="请选择有效的玩法";return false;}
                var chosen=(HeightMatchMode)raw;
                if(chosen==HeightMatchMode.TeamCoop&&State.members.Count(m=>m.connected)<4)
                {error="合作赛需要四人";return false;}
                State.mode=chosen;State.modeChosen=true;
                int seat=0;
                foreach(var member in State.members.OrderBy(m=>m.seat))
                {member.confirmed=false;member.team=chosen==HeightMatchMode.TeamCoop?1+(seat++%2):0;}
            }
            else if(State.AwaitingMode&&State.phase==HeightMatchPhase.Lobby)
            {error="请等房主选择玩法";return false;}
            else if(action=="confirm"&&State.phase==HeightMatchPhase.Lobby)p.confirmed=true;
            else if(action=="unconfirm"&&State.phase==HeightMatchPhase.Lobby)p.confirmed=false;
            else if((action=="team-1"||action=="team-2")&&State.mode==HeightMatchMode.TeamCoop&&State.phase==HeightMatchPhase.Lobby)
            {int team=action=="team-1"?1:2;if(p.team!=team&&State.members.Count(m=>m.team==team)>=2){error="这支队伍已有两人";return false;}p.team=team;foreach(var m in State.members)m.confirmed=false;}
            else if(action!=null&&action.StartsWith("swap-team/",StringComparison.Ordinal)&&State.mode==HeightMatchMode.TeamCoop&&State.phase==HeightMatchPhase.Lobby)
            {var other=State.members.FirstOrDefault(m=>m.id==action.Substring(10));if(other==null||other.team==p.team){error="请选择另一队的玩家交换";return false;}int team=p.team;p.team=other.team;other.team=team;foreach(var m in State.members)m.confirmed=false;}
            else if(action=="start"&&id==State.hostId&&State.phase==HeightMatchPhase.Lobby)
            {
                if(State.waitingForPublicPlayers){error="正在等待匹配的玩家进房";return false;}
                p.confirmed=true;if(State.members.Count<2||State.members.Any(x=>!x.confirmed||!x.connected)){error="请等所有玩家确认规则";return false;}
                if(State.mode==HeightMatchMode.TeamCoop&&(State.members.Count!=4||State.members.Count(x=>x.team==1)!=2||State.members.Count(x=>x.team==2)!=2)){error="合作赛需要四人，A/B 两队各两人";return false;}
                State.rosterSize=State.members.Count;State.round=1;if(State.mode==HeightMatchMode.ScrapDraft)StartDraft();else StartBuilding();
            }
            else if(State.phase==HeightMatchPhase.Drafting&&round==State.round&&action!=null&&action.StartsWith("draft-pick/",StringComparison.Ordinal))
            {
                if(clock()>=State.deadline){error="本手已超时，请等待最新选材结果";return false;}
                if(expectedRevision!=State.draftStep){error="选材回合已改变，请重新选择";return false;}
                if(!PickMaterial(p,action.Substring(11),out error))return false;
            }
            else if(State.phase==HeightMatchPhase.Building&&round==State.round&&clock()<State.deadline&&!p.eliminated)
            {
                if(State.mode==HeightMatchMode.TeamCoop){if(!TeamCommand(p,action,design,expectedRevision,out error))return false;}
                else if(action=="submit")
                {
                    if(!HeightMatchRules.Validate(design,catalog,out error,out int cost,State.Budget))return false;
                    if(p.submitted){error="取消提交后才能更改设计";return false;}
                    if(State.mode==HeightMatchMode.ScrapDraft&&!HeightScrapDraft.ValidateInventory(design,p,out error,catalog))return false;
                    if(State.mode==HeightMatchMode.Elimination&&previousDesigns.TryGetValue(id,out var old)&&Root(old)!=Root(design)){error="淘汰赛需要保留上一轮的主瓶，其他部件可以改装";return false;}
                    designs[id]=design.Copy();p.submitted=true;p.goldUsed=cost;
                }
                else if(action=="unready"){designs.Remove(id);p.submitted=false;p.goldUsed=0;}
                else{error="当前操作不可用";return false;}
            }
            else if(action=="replay-ready"&&State.phase==HeightMatchPhase.Buffering&&round==State.round)p.ack=true;
            else if(action=="next"&&State.phase==HeightMatchPhase.Results&&round==State.round)p.nextReady=true;
            else if(action=="return-room"&&State.phase==HeightMatchPhase.Complete){p.returnedToRoom=true;p.confirmed=false;}
            else{error=p.eliminated?"你已淘汰，可以继续观赛":"比赛阶段已经改变，请刷新状态";return false;}
            commands[id]=(sequence,hash);p.lastSeen=clock();Changed();Tick();return true;
        }
        string Root(SavedDesign d)=>d.pieces.FirstOrDefault(p=>catalog.Any(c=>c.id==p.id&&c.kind==PartKind.Bottle))?.id;
        bool TeamCommand(HeightMatchMember p,string action,SavedDesign design,int revision,out string error)
        {
            error="";var team=State.teams.First(t=>t.number==p.team);var members=State.members.Where(m=>m.team==p.team).ToArray();string key="team-"+p.team;
            if(action=="unready")
            {foreach(var m in members){m.submitted=false;m.goldUsed=0;}designs.Remove(key);return true;}
            if(action=="request-edit")
            {if(members.Any(m=>m.submitted)){error="请先取消确认，再交接改装";return false;}if(team.editorId==p.id)return true;team.requestedEditorId=p.id;
                if(!members.Any(m=>m.id==team.editorId&&m.connected)){team.editorId=p.id;team.requestedEditorId=null;}return true;}
            if(action=="pass-edit")
            {if(team.editorId!=p.id||members.Any(m=>m.submitted)){error="只有当前改装者可以交接；请先取消确认";return false;}
                var next=members.FirstOrDefault(m=>m.id!=p.id&&m.connected);if(next==null){error="队友尚未连接";return false;}team.editorId=next.id;team.requestedEditorId=null;return true;}
            if(action!="submit"&&action!="draft"){error="当前操作不可用";return false;}
            if(revision!=team.revision){error="队伍设计已更新，请检查新版本再确认";return false;}
            if(action=="draft"||team.editorId==p.id)
            {
                if(team.editorId!=p.id||members.Any(m=>m.submitted)){error="当前设计已锁定或改装权已交接";return false;}
                if(!HeightMatchRules.Validate(design,catalog,out error,out int cost,State.Budget))return false;
                team.draft=design.Copy();team.revision++;foreach(var m in members)m.goldUsed=cost;
                if(action=="draft")return true;
            }
            else if(!members.Any(m=>m.id==team.editorId&&m.submitted)){error="等待改装者先提交设计";return false;}
            p.submitted=true;
            if(members.All(m=>m.submitted))designs[key]=team.draft.Copy();return true;
        }
        public bool Resume(string id){var p=State.members.FirstOrDefault(x=>x.id==id);if(p==null||!p.connected&&clock()-p.disconnectedAt>30||State.phase==HeightMatchPhase.Closed)return false;p.connected=true;p.lastSeen=clock();Changed();return true;}
        public void Heartbeat(string id){var p=State.members.FirstOrDefault(x=>x.id==id);if(p!=null&&p.connected)p.lastSeen=clock();}
        public void Disconnect(string id,bool voluntary=false)
        {
            var p=State.members.FirstOrDefault(x=>x.id==id);if(p==null)return;
            if((State.phase==HeightMatchPhase.Lobby||State.phase==HeightMatchPhase.Complete)&&voluntary){State.members.Remove(p);commands.Remove(id);if(State.hostId==id)Close(State.publicMatch?"房主已离开":"局域网房主已离开");}
            else{p.connected=false;p.disconnectedAt=clock()-(voluntary?31:0);}Changed();
        }
        void StartBuilding()
        {
            FreezeWeather();
            designs.Clear();State.phase=HeightMatchPhase.Building;State.deadline=clock()+HeightMatchModes.BuildSeconds(State.mode,State.round);State.runId=null;State.reason=null;
            foreach(var p in State.members){p.submitted=p.nextReady=p.ack=false;p.priorBest=p.bestHeight;if(!p.eliminated)p.goldUsed=p.roundScore=p.roundPoints=0;}
            if(State.mode==HeightMatchMode.TeamCoop)
            {State.teams.Clear();for(int n=1;n<=2;n++)State.teams.Add(new HeightMatchTeam{number=n,editorId=State.members.First(p=>p.team==n).id,draft=HeightMatchRules.Starter(catalog),revision=1});}
        }
        IEnumerable<HeightMatchMember> Active=>State.members.Where(p=>!p.eliminated);
        public void Tick()
        {
            double now=clock();State.serverTime=now;
            if(State.phase==HeightMatchPhase.Closed)return;
            foreach(var p in State.members)if(p.connected&&now-p.lastSeen>8){p.connected=false;p.disconnectedAt=now;Changed();}
            // Give all assigned players time to complete the Relay handshake before starting.
            if(State.waitingForPublicPlayers&&(now>=publicJoinDeadline||State.members.Count(p=>p.connected)>=assignedPlayers))
            {State.waitingForPublicPlayers=false;Changed();}
            if(State.phase==HeightMatchPhase.Lobby||State.phase==HeightMatchPhase.Complete)foreach(var expired in State.members.Where(p=>p.id!=State.hostId&&!p.connected&&now-p.disconnectedAt>30).ToArray()){State.members.Remove(expired);commands.Remove(expired.id);Changed();}
            var host=State.members.FirstOrDefault(p=>p.id==State.hostId);
            if(host!=null&&!host.connected&&now-host.disconnectedAt>30){Close("房主未能恢复连接，本局未完成；已确认轮次保留");return;}
            if(State.phase==HeightMatchPhase.Complete){if(State.members.Count>0&&State.members.All(p=>p.returnedToRoom))ResetToRoom();return;}
            if(State.phase==HeightMatchPhase.Drafting&&now>=State.deadline)
            {var current=State.members.First(p=>p.id==State.DraftTurn);var choice=HeightScrapDraft.AutoPick(State,current);if(choice==null){Close("材料池异常，本局未完成");return;}PickMaterial(current,choice,out _);Changed();}
            else if(State.phase==HeightMatchPhase.Building&&(now>=State.deadline||Active.All(p=>p.submitted)))
            {
                if(designs.Count<2){Close("有效提交不足两枚火箭，本轮作废，本局未完成");return;}
                State.phase=HeightMatchPhase.Computing;State.runId=Guid.NewGuid().ToString("N");State.deadline=now+20;Changed();
            }
            else if(State.phase==HeightMatchPhase.Computing&&now>=State.deadline)Close("发射准备超时，本轮未生成成绩，已完成轮次保留");
            else if(State.phase==HeightMatchPhase.Buffering&&(State.members.Where(p=>p.submitted&&p.connected).All(p=>p.ack)||now>=State.deadline))
            {State.phase=HeightMatchPhase.Countdown;State.deadline=now+3;Changed();}
            else if(State.phase==HeightMatchPhase.Countdown&&now>=State.deadline)
            {State.phase=HeightMatchPhase.Flying;State.deadline=now+flightDuration;Changed();}
            else if(State.phase==HeightMatchPhase.Flying&&now>=State.deadline)Settle();
            else if(State.phase==HeightMatchPhase.Results&&(now>=State.deadline||Active.All(p=>p.connected&&p.nextReady)))
            {
                if(Active.Any(p=>!p.connected&&now-p.disconnectedAt<=30))return;
                if(Active.Count(p=>p.connected)<2){Close("在线参赛玩家不足两人，本局未完成");return;}
                State.round++;StartBuilding();Changed();
            }
        }
        void ResetToRoom()
        {
            // Keep room ID, host, seats, teams and transport credentials; reset match-owned data.
            designs.Clear();previousDesigns.Clear();settled.Clear();State.teams.Clear();State.draftPool.Clear();State.draftOrder.Clear();State.draftStep=0;
            State.phase=HeightMatchPhase.Lobby;State.matchIndex++;State.round=State.rosterSize=0;State.runId=State.reason=null;State.deadline=0;flightDuration=0;FreezeWeather();
            if(State.publicMatch)State.modeChosen=false;
            foreach(var p in State.members)
            {p.confirmed=p.submitted=p.nextReady=p.ack=p.eliminated=p.returnedToRoom=false;p.goldUsed=p.totalPoints=p.totalHeight=p.bestHeight=p.priorBest=p.roundScore=p.roundPoints=p.eliminatedRound=0;p.materials.Clear();}
            Changed();
        }
        float flightDuration;
        public bool SupplyReplays(string runId,IReadOnlyDictionary<string,HeightMatchReplay> clips)
        {
            if(State.phase!=HeightMatchPhase.Computing||runId!=State.runId||clock()>=State.deadline)return false;
            if(clips.Count!=designs.Count||designs.Keys.Any(id=>!clips.ContainsKey(id)))throw new InvalidOperationException("缺少参赛轨迹");
            foreach(var item in clips)
            {HeightMatchReplayCodec.Validate(item.Value);if(item.Value.runId!=runId+"-"+item.Key||item.Value.inputHash!=HeightMatchRules.Hash(JsonUtility.ToJson(designs[item.Key]))||item.Value.weatherHash!=State.weatherHash)throw new InvalidOperationException("轨迹和冻结设计不匹配");}
            foreach(var p in State.members){if(!p.eliminated)p.roundScore=clips.TryGetValue(HeightMatchModes.ReplayKey(State,p),out var clip)?clip.score:0;p.ack=false;}
            flightDuration=clips.Values.Max(c=>c.duration);State.phase=HeightMatchPhase.Buffering;State.deadline=clock()+15;Changed();return true;
        }
        void Settle()
        {
            if(!settled.Add(State.runId))return;
            foreach(var p in Active)
            {
                p.roundPoints=State.mode==HeightMatchMode.ClassicBudget&&p.submitted?HeightMatchRules.Points(State.rosterSize,1+State.members.Count(other=>other.submitted&&other.roundScore>p.roundScore)):0;
                p.totalPoints+=p.roundPoints;p.totalHeight+=p.roundScore;p.bestHeight=Math.Max(p.bestHeight,p.roundScore);
                if(designs.TryGetValue(p.id,out var d))previousDesigns[p.id]=d.Copy();
            }
            if(State.mode==HeightMatchMode.Elimination)
            {
                var active=Active.ToArray();var worst=active.OrderBy(p=>p,Comparer<HeightMatchMember>.Create((a,b)=>HeightMatchModes.Compare(State,a,b,false))).Last();
                var tied=active.Where(p=>HeightMatchModes.Compare(State,p,worst,false)==0).ToArray();
                // Never choose an arbitrary seat as the loser. A tied last group gets another round.
                if(tied.Length==1){worst.eliminated=true;worst.eliminatedRound=State.round;State.reason=worst.name+" 本轮淘汰 · 下一轮追加 30 金币";}
                else State.reason="末位同分，本轮无人淘汰 · 下一轮追加 30 金币";
            }
            bool done=State.round>=HeightMatchModes.RoundLimit(State.mode)||State.mode==HeightMatchMode.Elimination&&Active.Count()<=1;
            if(done&&State.mode==HeightMatchMode.Elimination)State.reason=Active.Count()==1?Active.First().name+" 获胜":"五轮结束，按本轮高度、花费和历史最高排名";
            State.phase=done?HeightMatchPhase.Complete:HeightMatchPhase.Results;State.deadline=clock()+20;Changed();
        }
        public HeightMatchMember[] FinalOrder()=>State.members.OrderBy(p=>p,Comparer<HeightMatchMember>.Create((a,b)=>HeightMatchModes.Compare(State,a,b,true))).ToArray();
        public void Abort(string reason){if(State.phase!=HeightMatchPhase.Closed&&State.phase!=HeightMatchPhase.Complete)Close(reason);}
        void Close(string reason){State.phase=HeightMatchPhase.Closed;State.reason=reason;State.deadline=0;Changed();}
    }
}
