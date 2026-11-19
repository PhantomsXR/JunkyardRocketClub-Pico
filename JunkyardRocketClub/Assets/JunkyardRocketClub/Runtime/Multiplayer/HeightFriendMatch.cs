using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    public sealed class HeightFriendMatch:MonoBehaviour
    {
        HeightWorkshop owner;ClubProgress freeProgress;SavedDesign freeDesign,lastDesign;float freeBest;bool background;int appliedRound,appliedMatch;
        HeightMatchPresentation presentation;string lookId,lastSentDraft;int appliedDraft;bool applyingShared,syncing;float syncAt;
        public HeightLanSession Network {get;private set;}
        public bool Active=>Network!=null;
        public ClubProgress PermanentProgress=>freeProgress??S.progress;
        public bool Editing=>applyingShared||AssemblySurface&&!Network.CommandPending&&!syncing&&(Network.State.mode!=HeightMatchMode.TeamCoop||Team?.editorId==Network.ClientId&&!Network.State.members.Any(p=>p.team==Member.team&&p.submitted));
        public bool AssemblySurface=>Active&&Network.State?.phase==HeightMatchPhase.Building&&Network.Connected&&Member!=null&&!Member.eliminated&&!Member.submitted;
        public HeightMatchTeam Team=>Network?.State?.teams.FirstOrDefault(t=>t.number==Member?.team);
        public int Budget=>Network?.State?.Budget??HeightMatchRules.Gold;
        public string OwnReplayKey=>Network?.State!=null&&Member!=null?HeightMatchModes.ReplayKey(Network.State,Member):Network?.ClientId;
        public bool InRoom=>Active&&(Network.State?.phase==HeightMatchPhase.Lobby||Network.State?.phase==HeightMatchPhase.Complete&&Member?.returnedToRoom==true);
        public bool Watching=>Active&&(Network.State?.phase==HeightMatchPhase.Countdown||Network.State?.phase==HeightMatchPhase.Flying);
        public HeightMatchMember Member=>Network?.State?.members.FirstOrDefault(m=>m.id==Network.ClientId);
        public string BusyError {get;private set;}
        WorkshopSession S=>owner.session;
        public void Setup(HeightWorkshop workshop){owner=workshop;owner.UI?.SetupFriendsUI(this);}
        public bool LimitedMaterials=>Active&&Network.State?.mode==HeightMatchMode.ScrapDraft;
        public bool Allows(RocketPartDefinition part)=>!Active||HeightMatchRules.Allows(part)&&(!LimitedMaterials||HeightScrapDraft.Owned(Member,part.id)>0);
        public int MaterialOwned(RocketPartDefinition part)=>HeightScrapDraft.Owned(Member,part.id);
        public int MaterialsRemaining=>Member==null?0:Member.materials.Sum(m=>m.quantity)-HeightScrapDraft.Counts(S.CaptureDesign()).Values.Sum();
        public bool CheckMaterials(SavedDesign design,bool notify=true)
        {
            if(!LimitedMaterials||HeightScrapDraft.ValidateInventory(design,Member,out var error,S.shop.catalog))return true;
            if(notify)S.Notify(error);return false;
        }
        public bool CanAddMaterial(RocketPartDefinition part,int count=1)
        {if(!LimitedMaterials)return true;var d=S.CaptureDesign();for(int i=0;i<count;i++)d.pieces.Add(new BlueprintPart{id=part.id});return CheckMaterials(d);}
        public bool CanInstallCore(RocketPartDefinition part,int count)
        {
            if(!LimitedMaterials)return true;var d=S.CaptureDesign();
            if(part.kind==PartKind.Tape)d.tape=part.id;
            else{d.pieces.RemoveAll(p=>S.shop.catalog.Any(x=>x.id==p.id&&x.kind==part.kind));for(int i=0;i<(part.kind==PartKind.Fin||part.kind==PartKind.Weight?Mathf.Clamp(count,1,4):1);i++)d.pieces.Add(new BlueprintPart{id=part.id});}
            return CheckMaterials(d);
        }
        public bool CanReplaceMaterial(WorkshopPart part,RocketPartDefinition definition)
        {
            if(!LimitedMaterials)return true;var d=S.CaptureDesign();string key=owner.Build.PartId(part);var node=d.nodes.FirstOrDefault(n=>n.instanceId==key);
            if(node!=null)node.definitionId=definition.id;else{var piece=d.pieces.FirstOrDefault(p=>p.slot==part.slot&&p.id==part.definition.id);if(piece!=null)piece.id=definition.id;}
            return CheckMaterials(d);
        }
        public bool CheckNodes(System.Collections.Generic.List<BuildNode> nodes)
        {if(!LimitedMaterials)return true;var d=S.CaptureDesign();d.nodes=nodes;return CheckMaterials(d);}
        public bool Connecting {get;private set;}
        public bool CreatingRoom {get;private set;}
        void ValidateRoomEntry()
        {
            if(Connecting)throw new InvalidOperationException("正在连接房间");
            if(S.Tabletop&&S.Tabletop.FreeRoom&&S.Tabletop.FreeRoom.Placing)throw new InvalidOperationException("请先返回组装台");
            if(S.Tabletop&&S.Tabletop.Tutorial&&S.Tabletop.Tutorial.Active)throw new InvalidOperationException("请先退出入门练习");
            if(Active||!S.CanEdit||owner.Step!=HeightStep.Assembly||owner.Rankings.Participating)throw new InvalidOperationException("请先返回自由工坊的组装台，再加入好友房");
            if(!WorkshopAssets.Active.matchWorld)throw new InvalidOperationException("缺少比赛物理环境，请刷新项目配置");
        }
        public async Task Enter(bool host,string invite,string name,string password=null,HeightMatchMode mode=HeightMatchMode.ClassicBudget)
        {
            ValidateRoomEntry();
            Connecting=true;CreatingRoom=host;owner.XRUI?.Toolkit?.Refresh();
            try
            {
                // Paint the existing connection surface before starting any work.
                int frame=Time.frameCount;while(Time.frameCount<frame+2){await Task.Yield();if(!this)throw new OperationCanceledException();}
                await EnterRoom(host,invite,name,password,mode);
            }
            finally{Connecting=false;if(owner&&S)owner.XRUI?.Toolkit?.Refresh();}
        }
        public async Task EnterPublic(string name,CancellationToken cancellation,Action matched)
        {
            ValidateRoomEntry();
            var signature=HeightLanSession.CompatibilitySignature(WorkshopAssets.Active.matchWorld);
            var match=await HeightPublicMatch.Find(owner.Rankings.Source,signature,S.Tabletop!=null,cancellation);
            bool entering=false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                if(!this)throw new OperationCanceledException();
                ValidateRoomEntry();
                matched();
                Connecting=entering=true;CreatingRoom=match.Session.IsHost;owner.XRUI?.Toolkit?.Refresh();
                await EnterRoom(CreatingRoom,null,name,null,HeightMatchMode.ClassicBudget,match,cancellation);
                match=null;
            }
            finally
            {
                if(entering){Connecting=false;if(owner&&S)owner.XRUI?.Toolkit?.Refresh();}
                if(match!=null)await match.Leave();
            }
        }
        async Task EnterRoom(bool host,string invite,string name,string password,HeightMatchMode mode,HeightPublicMatch match=null,CancellationToken cancellation=default)
        {
            if(match==null)await HeightLanPlatform.EnsurePermission();
            var avatars=S.Tabletop?Task.WhenAll(XRAvatarCatalog.PrepareAsync(),XRAvatarParts.PrepareAsync()):Task.CompletedTask;
            S.SaveBlueprint();freeProgress=S.progress;freeDesign=S.CaptureDesign();freeBest=S.bestHeight;background=Application.runInBackground;
            try
            {
                var roomProgress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"jrc-friend-"+Guid.NewGuid().ToString("N")+".json"),true);
                roomProgress.IsolateEconomy();
                roomProgress.data.owned=HeightMatchRules.Pool.ToList();roomProgress.data.coins=HeightMatchRules.Gold;roomProgress.data.tutorialSkipped=true;roomProgress.data.waterRocketHelpIntroduced=true;
                roomProgress.data.uiScale=freeProgress.data.uiScale;roomProgress.data.uiLeftHanded=freeProgress.data.uiLeftHanded;roomProgress.data.uiHighContrast=freeProgress.data.uiHighContrast;roomProgress.data.uiReduceMotion=freeProgress.data.uiReduceMotion;roomProgress.data.muted=freeProgress.data.muted;roomProgress.data.xrMusicMuted=freeProgress.data.xrMusicMuted;roomProgress.data.xrAmbienceMuted=freeProgress.data.xrAmbienceMuted;
                S.progress=roomProgress;S.bestHeight=0;lastDesign=HeightMatchRules.Starter(S.shop.catalog);appliedRound=0;appliedMatch=0;appliedDraft=0;lastSentDraft=null;S.ClearAssembly();
                Application.runInBackground=true;Network=gameObject.AddComponent<HeightLanSession>();Network.Configure(S.shop.catalog,WorkshopAssets.Active.matchWorld,S.Tabletop?Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource):null);Network.Changed+=OnChanged;BusyError=null;
                if(match!=null)await Network.JoinPublic(match,name);
                else if(host)await Network.Host(name,password,mode);else await Network.Join(invite,name,password);
                float until=Time.realtimeSinceStartup+15;
                while(Network&&!Network.Connected)
                {cancellation.ThrowIfCancellationRequested();if(Network.Failure!=null)throw new InvalidOperationException(Network.Failure);if(Time.realtimeSinceStartup>until)throw new TimeoutException("房间未响应，请重试");await Task.Yield();}
                if(!Network)throw new OperationCanceledException("已取消加入房间");
                await avatars;cancellation.ThrowIfCancellationRequested();if(!this||!Network)throw new OperationCanceledException("已取消加入房间");
                owner.UI?.RefreshFriendCatalog();OnChanged();
            }
            catch{Leave();throw;}
        }
        void OnChanged()
        {
            if(!Active)return;
            var state=Network.State;
            if(state!=null&&freeProgress!=null)
            {
                int earned=freeProgress.RewardFriendRound(state,Network.ClientId);
                if(earned>0)S.Notify("比赛奖励 · 个人金币 +"+earned);
            }
            if(state!=null&&appliedMatch!=state.matchIndex)
            {
                appliedMatch=state.matchIndex;appliedRound=appliedDraft=0;lastSentDraft=lookId=null;lastDesign=HeightMatchRules.Starter(S.shop.catalog);
                S.progress.data.owned=HeightMatchRules.Pool.ToList();BusyError=null;
            }
            if(state?.phase==HeightMatchPhase.Building&&appliedRound!=state.round)
            {
                // No edit/save is made before the authority's common start event.
                presentation?.Dispose();presentation=null;appliedRound=state.round;S.phase=SessionPhase.Build;owner.Back();
                S.progress.data.coins=state.Budget;
                if(state.mode==HeightMatchMode.ScrapDraft)S.progress.data.owned=Member.materials.Select(m=>m.definitionId).ToList();
                ApplyDesign((state.mode==HeightMatchMode.ScrapDraft?HeightScrapDraft.Starter(Member):state.mode==HeightMatchMode.TeamCoop?Team?.draft:state.round==1?HeightMatchRules.Starter(S.shop.catalog):lastDesign)?.Copy());
                owner.UI?.RefreshFriendCatalog();
            }
            if(state?.phase==HeightMatchPhase.Building&&state.mode==HeightMatchMode.TeamCoop&&Team?.draft!=null&&appliedDraft!=Team.revision)
            {
                appliedDraft=Team.revision;
                if(Team.editorId!=Network.ClientId||lastSentDraft==null)ApplyDesign(Team.draft);
                lastSentDraft=HeightMatchRules.Hash(JsonUtility.ToJson(Team.draft));
            }
            owner.UI?.RefreshFriends();
        }
        void ApplyDesign(SavedDesign d)
        {
            if(d==null)return;applyingShared=true;
            try{if(!S.RestoreDesign(d))throw new InvalidOperationException("无法读取房间设计");S.ResetDesignHistory();}
            finally{applyingShared=false;}
        }
        public SavedDesign Submission()
        {var d=S.CaptureDesign();d.gasId="air";d.liquid="water";d.power=.65f;d.nozzleMode=1;d.preparedPressure=48;d.name=(d.name??"一起向上");if(d.name.Length>48)d.name=d.name.Substring(0,48);return d;}
        public string Preflight(out int cost)
        {var d=Submission();if(!HeightMatchRules.Validate(d,S.shop.catalog,out var error,out cost,Budget))return error;return LimitedMaterials&&!HeightScrapDraft.ValidateInventory(d,Member,out error,S.shop.catalog)?error:null;}
        public void SetFill(float fill)
        {if(!Editing)return;S.BeginDesignEdit();S.fill=Mathf.Clamp(fill,.1f,.7f);S.SaveBlueprint();owner.UI?.RefreshFriends();}
        public async Task Submit()
        {
            if(!Editing)throw new InvalidOperationException("请等待共同搭建阶段");
            var d=Submission();if(!HeightMatchRules.Validate(d,S.shop.catalog,out var error,out _,Budget))throw new InvalidOperationException(error);
            if(!CheckMaterials(d,false))throw new InvalidOperationException("实际装配超出已选材料数量");
            lastDesign=d.Copy();lastSentDraft=HeightMatchRules.Hash(JsonUtility.ToJson(d));await Network.SendCommand("submit",d,Team?.revision??-1);
        }
        async Task SendAndWait(string action,SavedDesign d=null,int revision=-1)
        {
            await Network.SendCommand(action,d,revision);float until=Time.realtimeSinceStartup+10;
            while(Active&&Network.CommandPending){if(Time.realtimeSinceStartup>until)throw new TimeoutException("房间同步超时，请检查连接");await Task.Yield();}
            if(!Active)throw new OperationCanceledException();if(Network.Failure!=null)throw new InvalidOperationException(Network.Failure);
        }
        public async void Action(string action)
        {
            if(syncing)return;
            try
            {
                if(action.StartsWith("draft-pick/",StringComparison.Ordinal))await Network.SendCommand(action,null,Network.State.draftStep);
                else if(action=="submit"&&Network.State.mode==HeightMatchMode.TeamCoop&&Team?.editorId!=Network.ClientId)
                    await Network.SendCommand("submit",null,Team?.revision??-1);
                else if(action=="submit")await Submit();
                else if(action=="pass-edit")
                {
                    var d=Submission();if(!HeightMatchRules.Validate(d,S.shop.catalog,out var error,out _,Budget))throw new InvalidOperationException("交接前请补齐设计："+error);
                    syncing=true;lastSentDraft=HeightMatchRules.Hash(JsonUtility.ToJson(d));await SendAndWait("draft",d,Team.revision);await SendAndWait("pass-edit");
                }
                else await Network.SendCommand(action);
                BusyError=null;
            }
            catch(Exception e){BusyError=e.Message;}finally{syncing=false;}owner.UI?.RefreshFriends();
        }
        async void SyncDraft(SavedDesign d)
        {
            syncing=true;lastSentDraft=HeightMatchRules.Hash(JsonUtility.ToJson(d));
            try{await SendAndWait("draft",d,Team.revision);BusyError=null;}
            catch(Exception e){lastSentDraft=null;BusyError=e.Message;}
            finally{syncing=false;}
        }
        public float FlightTime=>Network?.State?.phase==HeightMatchPhase.Flying&&Network.Replays.Count>0?
            Mathf.Max(0,(float)(Network.ServerNow-(Network.State.deadline-Network.Replays.Values.Max(c=>c.duration)))):0;
        public bool TryGetScreenAnchor(string id,out Vector3 screen)
        {
            if(S.Tabletop)return S.Tabletop.TryScreenAnchor(id,out screen);
            screen=default;if(presentation==null||!presentation.View||!presentation.TryAnchor(id,out var world))return false;
            screen=presentation.View.WorldToScreenPoint(world);return screen.z>presentation.View.nearClipPlane;
        }
        public void LookAt(string id){lookId=id;presentation?.Follow(id);}
        void LateUpdate()
        {
            if(!Active)return;
            if(Editing&&Network.State.mode==HeightMatchMode.TeamCoop&&Time.unscaledTime>=syncAt&&!S.EditingAssemblyPose)
            {
                syncAt=Time.unscaledTime+.35f;var draft=Submission();
                if(HeightMatchRules.Validate(draft,S.shop.catalog,out _,out _,Budget)&&HeightMatchRules.Hash(JsonUtility.ToJson(draft))!=lastSentDraft)SyncDraft(draft);
            }
            if(!S.Tabletop&&Watching&&Network.Replays.Count>0&&Network.Replays.Count==HeightMatchModes.ReplayKeys(Network.State).Count())
            {
                if(presentation==null){presentation=new HeightMatchPresentation(S,Network.Replays,OwnReplayKey);presentation.Follow(lookId);}
                float time=Network.State.phase==HeightMatchPhase.Countdown?0:Mathf.Max(0,(float)(Network.ServerNow-(Network.State.deadline-Network.Replays.Values.Max(c=>c.duration))));
                presentation.Render(time,Network.State.phase==HeightMatchPhase.Flying);
            }
            else if(presentation!=null){presentation.Dispose();presentation=null;}
            owner.UI?.RefreshFriends();
        }
        public void Leave()
        {
            presentation?.Dispose();presentation=null;lookId=null;
            if(Network){var leaving=Network;leaving.Changed-=OnChanged;Network=null;_ = FinishLeave(leaving);}
            if(freeProgress!=null&&owner&&S)
            {
                S.ClearAssembly();S.phase=SessionPhase.Build;S.progress=freeProgress;S.bestHeight=freeBest;owner.Back();
                if(freeDesign?.saved==true)S.RestoreDesign(freeDesign);S.ResetDesignHistory();freeProgress=null;freeDesign=null;S.ReloadFlightReports();
                Application.runInBackground=background;owner.UI?.RefreshFriendCatalog();owner.UI?.RefreshFriends();
            }
        }
        async Task FinishLeave(HeightLanSession leaving)
        {try{await leaving.LeaveRoom();}finally{if(leaving)Destroy(leaving);}}
        void OnDestroy(){Leave();}
    }
}
