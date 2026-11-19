using XRObserver.Transport;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using JunkyardRocketClub.Verification;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    [Serializable] public sealed class HeightLanMessage
    {
        public string type,version,id,token,ownerKey,name,error,action,runId,playerId,clip,password,voiceInvite;
        public int sequence,round,matchIndex,poseEpoch,expectedRevision=-1;public double clientTime;public SavedDesign design;public HeightMatchSnapshot state;
        public XRTabletopPose pose;
        public int spectatorViewers;public XRObserver.ObserverSnapshot spectatorSource;public JrcObserverWorkstation spectatorWorkstation;public bool spectatorVirtualWorkstation;public SharedTabletopAnchor tabletopAnchor;
    }
    // All Room/JsonUtility/Unity work is delivered on Unity's main thread by Update.
    // The socket layer only frames bytes, encrypts via TLS and queues bounded packets.
    public sealed partial class HeightLanSession:MonoBehaviour,IDisposable
    {
        sealed class Peer {public IHeightRoomChannel socket;public string id,token,replayRun;public bool sending;public double opened;public int poseEpoch;public readonly HashSet<string> poseSenders=new(),workstationSenders=new();public double workstationAt=-100;public string workstationStream;public int workstationSequence=-1;}
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly List<Peer> peers=new List<Peer>();readonly Dictionary<string,string> credentials=new Dictionary<string,string>();
        readonly Dictionary<string,HeightMatchReplay> clips=new Dictionary<string,HeightMatchReplay>();
        readonly Dictionary<string,string> encoded=new Dictionary<string,string>();
        ObserverTlsServer server;IHeightRoomChannel connection;HeightMatchRoom room;HeightLanDiscovery advertisement;bool advertising,suspended;
        HeightPublicMatch publicRoom;
        RocketPartDefinition[] catalog;HeightVerificationWorld world;CancellationTokenSource lifetime,computation;
        string signature,ownerKey,ownerId,connectingAddress,displayName,processingRun,encodedRun,passwordHash,joiningPassword,advertisedAddress;
        bool startingHost;public bool TransportInitializedOffThread {get;private set;}public double HostSetupMilliseconds {get;private set;}
        double publishAt,heartbeatAt,retryAt,clockOffset,disconnectedAt=-1,lastServerPacket;int sentSequence,publishedRevision=-1;bool connecting,hadWelcome,stopped;
        public string ClientId {get;private set;}public string ResumeToken {get;private set;}
        public string Invite {get;private set;}public string Failure {get;private set;}
        public HeightMatchSnapshot State {get;private set;}
        public bool IsHost=>server!=null||publicRoom?.Transport.IsHost==true;
        public bool IsPublic=>publicRoom!=null;
        public bool CommandPending {get;private set;}HeightLanMessage pendingCommand;
        public bool HasPassword=>!string.IsNullOrEmpty(passwordHash);
        public bool Connected=>connection!=null&&!connection.Closed&&hadWelcome;
        public double ServerNow=>clock.Elapsed.TotalSeconds+clockOffset;
        public IReadOnlyDictionary<string,HeightMatchReplay> Replays=>clips;
        public event Action Changed;
        readonly Queue<string> diagnostic=new Queue<string>();
        void Trace(string value){if(diagnostic.Count>=64)diagnostic.Dequeue();diagnostic.Enqueue(clock.Elapsed.TotalSeconds.ToString("F2")+" "+value);}
        public string Diagnostics=>string.Join("\n",diagnostic);
        string Json(HeightLanMessage m)=>JsonUtility.ToJson(m);
        RocketWeatherLibrary weatherLibrary;
        public void Configure(RocketPartDefinition[] parts,HeightVerificationWorld environment,RocketWeatherLibrary weather=null)
        {
            if(lifetime!=null)throw new InvalidOperationException("Session already configured");catalog=parts;world=environment;weatherLibrary=weather;lifetime=new CancellationTokenSource();
            signature=CompatibilitySignature(environment);
        }
        public static string CompatibilitySignature(JunkyardRocketClub.Verification.HeightVerificationWorld environment)=>HeightMatchRules.Hash(HeightMatchRules.Version+"/ui-seats-v1/room-password-v1/scene-themes-v1/weather-model-1/xr-observer-package-v3/shared-physical-space-1/source-world-origin-1/virtual-workstation-1/headset-workstations-1/"+RocketWeatherLibraryCompatibility()+"/"+XRWorkshopCard.CurrentCalibrationSignature()+"/"+Application.unityVersion+"/"+FlightReport.CurrentPhysicsVersion+"/"+HeightMatchRules.Hash(Resources.Load<TextAsset>("HeightParts").text)+"/"+environment.contentHash);
        static string RocketWeatherLibraryCompatibility(){var library=Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource);return library?library.Signature:"standard";}
        public string DiscoveryError=>advertisement?.Error;
        static string Secret(){var data=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(data);return Convert.ToBase64String(data);}
        public static bool ValidPassword(string password)=>string.IsNullOrEmpty(password)||password.Length>=4&&password.Length<=32&&!password.Any(char.IsControl)&&!string.IsNullOrWhiteSpace(password);
        public async Task Host(string name,string password=null,HeightMatchMode mode=HeightMatchMode.ClassicBudget)
        {
            if(startingHost||server!=null||connection!=null)throw new InvalidOperationException("Already in a room");
            if(!ValidPassword(password))throw new ArgumentException("密码需为 4–32 个字符，也可以留空");
            displayName=name;ownerId=Guid.NewGuid().ToString("N");ownerKey=Secret();room=new HeightMatchRoom(catalog,()=>clock.Elapsed.TotalSeconds,mode,weatherLibrary);if(!room.Join(ownerId,name,out var nameError))throw new ArgumentException(nameError);
            passwordHash=string.IsNullOrEmpty(password)?null:HeightMatchRules.Hash(room.State.roomId+"/"+password);
            startingHost=true;var timer=Stopwatch.StartNew();int mainThread=Thread.CurrentThread.ManagedThreadId;
            var spectator=StartSpectatorHosting(name,password);var control=ObserverTlsServer.StartAsync(XRObserver.Security.BouncyCastleObserverCertificate.Create,lifetime.Token);var voice=ObserverTlsServer.StartAsync(XRObserver.Security.BouncyCastleObserverCertificate.Create,lifetime.Token);var address=Task.Run(LocalAddress,lifetime.Token);
            try
            {
                // Both endpoints are ready before the first welcome; joining a peer
                // never generates another certificate or enumerates NICs in Update.
                await Task.WhenAll(control,voice,address,spectator);lifetime.Token.ThrowIfCancellationRequested();
                if(stopped)throw new OperationCanceledException();
                server=control.Result;voiceServer=voice.Result;advertisedAddress=address.Result;
                TransportInitializedOffThread=server.CreationThreadId!=mainThread&&voiceServer.CreationThreadId!=mainThread;
                Invite=MakeInvite(advertisedAddress,server.Port,server.Fingerprint);connectingAddress=MakeInvite("127.0.0.1",server.Port,server.Fingerprint);
                await ConnectInternal();
            }
            finally
            {
                if(control.Status==TaskStatus.RanToCompletion&&!ReferenceEquals(server,control.Result))control.Result.Dispose();
                if(voice.Status==TaskStatus.RanToCompletion&&!ReferenceEquals(voiceServer,voice.Result))voice.Result.Dispose();
                HostSetupMilliseconds=timer.Elapsed.TotalMilliseconds;startingHost=false;
            }
        }
        public async Task Join(string invite,string name,string password=null)
        {if(startingHost||server!=null||connection!=null)throw new InvalidOperationException("Already in a room");if(password!=null&&password.Length>32)throw new ArgumentException("密码最多 32 个字符");joiningPassword=password;displayName=name;connectingAddress=invite.Trim();Invite=invite.Trim();await ConnectInternal();}
        internal async Task JoinPublic(HeightPublicMatch match,string name)
        {
            if(startingHost||server!=null||connection!=null||publicRoom!=null)throw new InvalidOperationException("Already in a room");
            publicRoom=match;displayName=name;
            if(IsHost)
            {
                ownerId=Guid.NewGuid().ToString("N");ownerKey=Secret();
                room=new HeightMatchRoom(catalog,()=>clock.Elapsed.TotalSeconds,weather:weatherLibrary,assignedPlayers:match.AssignedPlayers);
                if(!room.Join(ownerId,name,out var error))throw new ArgumentException(error);
            }
            await ConnectInternal();
        }
        public static string MakeInvite(string host,int port,string pin)=>"jrc://"+host+":"+port+"/"+pin;
        static bool PrivateV4(IPAddress address)
        {
            if(address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(address))return false;
            var b=address.GetAddressBytes();return b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254;
        }
        public static string LocalAddress()
        {
            try
            {
                var candidates=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&n.NetworkInterfaceType!=NetworkInterfaceType.Tunnel)
                    .OrderByDescending(n=>n.Name=="en0"||n.Name.StartsWith("wlan",StringComparison.OrdinalIgnoreCase)).ThenBy(n=>n.Name.StartsWith("bridge",StringComparison.OrdinalIgnoreCase));
                foreach(var nic in candidates){var found=nic.GetIPProperties().UnicastAddresses.Select(a=>a.Address).FirstOrDefault(PrivateV4);if(found!=null)return found.ToString();}
            }
            catch(Exception e) when(e is NetworkInformationException||e is NotSupportedException||e is NotImplementedException){}
            try{return Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(PrivateV4)?.ToString()??"127.0.0.1";}catch(SocketException){return "127.0.0.1";}
        }
        static void ParseInvite(string text,out string host,out int port,out string pin)
        {
            if(!Uri.TryCreate(text,UriKind.Absolute,out var uri)||uri.Scheme!="jrc"||uri.Port<1||uri.Port>65535||!IPAddress.TryParse(uri.Host,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork)throw new ArgumentException("请复制并粘贴房主完整的局域网邀请地址");
            var b=ip.GetAddressBytes();if(!(b[0]==10||b[0]==127||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==169&&b[1]==254))throw new ArgumentException("请使用同一网络中的局域网地址");
            host=uri.Host;port=uri.Port;pin=uri.AbsolutePath.Trim('/');
        }
        async Task ConnectInternal()
        {
            if(connecting||stopped)return;connecting=true;hadWelcome=false;Failure=null;
            try
            {
                if(IsPublic)
                {
                    if(IsHost)
                    {
                        connection=HeightLocalRoomChannel.Pair(out var localHost);
                        peers.Add(new Peer{socket=localHost,opened=clock.Elapsed.TotalSeconds});
                    }
                    else connection=await publicRoom.Transport.OpenClient(lifetime.Token);
                }
                else
                {
                    ParseInvite(connectingAddress,out var host,out var port,out var pin);
                    connection=new HeightTlsRoomChannel(await ObserverTlsConnection.Connect(host,port,pin,lifetime.Token));
                }
                // A fast authority can reject hello before this await resumes.
                // Never erase an error already delivered by HandleClient.
                await connection.Send(Json(new HeightLanMessage{type="hello",version=signature,name=displayName,id=ClientId,token=ResumeToken,ownerKey=IsHost?ownerKey:null,password=joiningPassword,clientTime=clock.Elapsed.TotalSeconds}));
            }
            catch(Exception e) when(e is IOException||e is SocketException||e is System.Security.Authentication.AuthenticationException||e is ArgumentException||e is TimeoutException||e is OperationCanceledException){Failure=e is System.Security.Authentication.AuthenticationException?"房间验证失败，请重新复制房主邀请地址":e.Message;connection?.Dispose();connection=null;}
            finally{connecting=false;retryAt=clock.Elapsed.TotalSeconds+2;Changed?.Invoke();}
        }
        public async Task SendCommand(string action,SavedDesign design=null,int expectedRevision=-1)
        {
            if(!Connected)throw new IOException("房间尚未连接");
            if(CommandPending)throw new InvalidOperationException("正在同步上一项操作，请稍候");
            pendingCommand=new HeightLanMessage{type="command",sequence=++sentSequence,action=action,expectedRevision=expectedRevision,matchIndex=State?.matchIndex??1,round=State?.round??0,design=design,clientTime=clock.Elapsed.TotalSeconds};CommandPending=true;
            try{await connection.Send(Json(pendingCommand));}catch{CommandPending=false;throw;}
        }
        public bool SetSceneTheme(string id)=>room!=null&&room.SetSceneTheme(ownerId,id);
        void Update()
        {
            if(stopped||lifetime==null)return;double now=clock.Elapsed.TotalSeconds;
            if(IsPublic)
            {
                if(publicRoom.HostChanged)
                {
                    if(State!=null&&State.phase!=HeightMatchPhase.Closed)
                    {State.phase=HeightMatchPhase.Closed;State.reason="房主已离开，本局未完成";CommandPending=false;pendingCommand=null;Changed?.Invoke();}
                    else if(State==null&&Failure==null){Failure="公开房间的房主已离开，请重新匹配";Changed?.Invoke();}
                    connection?.Dispose();
                    return;
                }
                publicRoom.Transport.Tick();
            }
            if(IsHost)
            {
                if(server!=null)
                    while(server.TryAccept(out var socket))AddPeer(new HeightTlsRoomChannel(socket),now);
                else
                    while(publicRoom.Transport.TryAccept(out var relay))AddPeer(relay,now);
                foreach(var peer in peers.ToArray())
                {
                    if(peer.id==null&&now-peer.opened>10)peer.socket.Dispose();
                    int n=0;while(n++<8&&peer.socket.TryReceive(out var text))HandleServer(peer,text);
                    if(peer.socket.Closed){Trace("Server peer closed "+(peer.id==null?"hello":peer.id.Substring(0,4))+" "+peer.socket.Error);peers.Remove(peer);if(peer.id!=null&&!peers.Any(p=>p.id==peer.id)){room.Disconnect(peer.id);SpectatorHost?.RemoveSource(peer.id);}}
                }
                room.Heartbeat(ownerId);room.Tick();
                if(server!=null)
                {
                    if(advertisement==null)advertisement=new HeightLanDiscovery(signature);
                    bool announce=!suspended&&room.State.phase==HeightMatchPhase.Lobby&&room.State.members.Count<4;
                    if(announce&&!advertising){advertisement.Publish(displayName,room.State.roomId,server.Port,server.Fingerprint,HasPassword,room.State.mode);advertising=true;}
                    else if(!announce&&advertising){advertisement.StopPublish();advertising=false;}
                    advertisement.Tick();TickSpectatorBridge();
                }
                foreach(var peer in peers.Where(p=>p.id!=null&&!room.State.members.Any(m=>m.id==p.id&&m.connected)).ToArray())peer.socket.Dispose();
                if(room.State.phase==HeightMatchPhase.Computing&&processingRun!=room.State.runId){processingRun=room.State.runId;_ = Compute(processingRun);}
                if(room.State.phase==HeightMatchPhase.Closed)computation?.Cancel();
                if(now>=publishAt||publishedRevision!=room.State.revision)
                {
                    publishAt=now+.5;publishedRevision=room.State.revision;
                    foreach(var peer in peers.Where(p=>p.id!=null&&!p.sending))_ = Publish(peer);
                }
            }
            if(Connected&&now-lastServerPacket>(IsPublic?25:8)){Trace("No recent authority packet");connection.Dispose();}
            if(connection!=null)
            {
                if(Connected&&!CommandPending&&State?.phase==HeightMatchPhase.Buffering&&clips.Count==HeightMatchModes.ReplayKeys(State).Count()&&sentAckRun!=State.runId){sentAckRun=State.runId;_ = SendCommand("replay-ready");}
                int n=0;while(n++<12&&connection.TryReceive(out var text))HandleClient(text);
                if(connection.Closed&&!hadWelcome&&Failure==null){Failure=IsPublic?"公开房间连接已关闭，请重新匹配":"房间连接已关闭，请检查邀请地址后重试";Changed?.Invoke();}
                if(hadWelcome&&now>=heartbeatAt&&!connection.Closed){heartbeatAt=now+2;_ = SafeSend(new HeightLanMessage{type="heartbeat",clientTime=now});}
            }
            PruneWorkstationScenes();TickVoice(now);
            if((connection==null||connection.Closed)&&ClientId!=null&&State!=null&&State.phase!=HeightMatchPhase.Closed)
            {
                if(disconnectedAt<0){disconnectedAt=now;Trace("Client connection closed: "+connection?.Error);}
                if(now-disconnectedAt>30){State.phase=HeightMatchPhase.Closed;State.reason="30 秒内未能恢复连接，本局未完成；已确认轮次保留";Failure=null;CommandPending=false;pendingCommand=null;Changed?.Invoke();}
                else if(now>=retryAt&&!connecting)_ = ConnectInternal();
            }
        }
        void AddPeer(IHeightRoomChannel socket,double now)
        {
            if(peers.Count(p=>!p.socket.Closed)>=8)socket.Dispose();
            else peers.Add(new Peer{socket=socket,opened=now});
        }
        void HandleServer(Peer peer,string text)
        {
            try
            {
                var m=JsonUtility.FromJson<HeightLanMessage>(text);if(m==null)throw new InvalidDataException();
                if(peer.id==null)
                {
                    if(m.type!="hello"||m.version!=signature){_ = Reply(peer,new HeightLanMessage{type="error",error="游戏、材料或规则版本不同，无法加入"});return;}
                    string id=null,token=null;
                    if(m.ownerKey!=null&&m.ownerKey==ownerKey){id=ownerId;room.Resume(id);credentials.TryGetValue(id,out token);token=token??Secret();}
                    else if(m.id!=null&&credentials.TryGetValue(m.id,out var known)&&known==m.token&&room.Resume(m.id)){id=m.id;token=known;}
                    else
                    {
                        if(HasPassword&&!PasswordMatches(m.password)){_ = RejectHello(peer,"房间密码错误，请重试");return;}
                        id=Guid.NewGuid().ToString("N");if(!room.Join(id,m.name,out var joinError)){_ = Reply(peer,new HeightLanMessage{type="error",error=joinError});return;}token=Secret();
                    }
                    foreach(var old in peers.Where(p=>p.id==id&&p!=peer).ToArray()){old.id=null;old.socket.Dispose();}
                    Trace("Server welcome "+id.Substring(0,4)+" "+room.State.phase);peer.id=id;peer.token=token;credentials[id]=token;room.Heartbeat(id);ResetPeerPose(peer);
                    _ = Reply(peer,new HeightLanMessage{type="welcome",id=id,token=token,state=room.Snapshot(peer.id),clientTime=m.clientTime,spectatorViewers=SpectatorViewerCount,tabletopAnchor=SharedTabletopAnchor,voiceInvite=VoiceEndpoint()});return;
                }
                if(m.type=="xr-shared-tabletop-v2"){AcceptSharedTabletopAnchor(peer,m.tabletopAnchor);}
                else if(m.type=="xr-workstation-scene-v1"){RelayWorkstationScene(peer,m);}
                else if(m.type=="xr-observer-source-v2"){AcceptSpectatorContribution(peer,m.spectatorSource,m.spectatorVirtualWorkstation?m.spectatorWorkstation:null);}
                else if(m.type=="xr-tabletop-pose-v1"||m.type=="xr-tabletop-pose-v2"){RelayTabletopPose(peer,m.pose);}
                else if(m.type=="heartbeat"){room.Heartbeat(peer.id);_ = Reply(peer,new HeightLanMessage{type="state",state=room.Snapshot(peer.id),spectatorViewers=SpectatorViewerCount,clientTime=m.clientTime});}
                else if(m.type=="command")
                {
                    bool ok=room.Command(peer.id,m.sequence,m.action,m.round,m.design,out var error,m.expectedRevision,m.matchIndex);_ = Reply(peer,new HeightLanMessage{type=ok?"ack":"error",sequence=m.sequence,error=error,state=room.Snapshot(peer.id),spectatorViewers=SpectatorViewerCount,tabletopAnchor=SharedTabletopAnchor});
                }
                else if(m.type=="leave"){room.Disconnect(peer.id,true);peer.id=null;peer.socket.Dispose();}
                else throw new InvalidDataException();
            }
            catch(Exception e) when(e is ArgumentException||e is InvalidDataException||e is NullReferenceException){Trace("Server rejected packet "+e.GetType().Name+" "+e.Message);peer.socket.Dispose();}
        }
        bool PasswordMatches(string password)
        {
            if(password==null||password.Length>32)return false;
            var candidate=HeightMatchRules.Hash(room.State.roomId+"/"+password);int mismatch=0;
            for(int i=0;i<passwordHash.Length;i++)mismatch|=passwordHash[i]^candidate[i];return mismatch==0;
        }
        async Task RejectHello(Peer peer,string error)
        {await Reply(peer,new HeightLanMessage{type="error",error=error});peer.socket.Dispose();}
        async Task Reply(Peer peer,HeightLanMessage m)
        {try{await peer.socket.Send(Json(m));}catch(IOException){peer.socket.Dispose();}catch(ObjectDisposedException){peer.socket.Dispose();}}
        async Task Publish(Peer peer)
        {
            peer.sending=true;
            // Never read mutable round/run fields after an awaited socket write. A next-round
            // command may arrive while the previous result's replay is still being transmitted.
            var snapshot=room.Snapshot(peer.id);var payload=snapshot.runId==encodedRun?encoded.ToArray():Array.Empty<KeyValuePair<string,string>>();
            bool sendClips=snapshot.phase>=HeightMatchPhase.Buffering&&snapshot.phase<=HeightMatchPhase.Complete&&peer.replayRun!=snapshot.runId&&payload.Length>0;
            try
            {
                await peer.socket.Send(Json(new HeightLanMessage{type="state",state=snapshot,spectatorViewers=SpectatorViewerCount,tabletopAnchor=SharedTabletopAnchor}));
                if(sendClips)
                {
                    foreach(var item in payload)await peer.socket.Send(Json(new HeightLanMessage{type="replay",runId=snapshot.runId,round=snapshot.round,playerId=item.Key,clip=item.Value}));
                    peer.replayRun=snapshot.runId;
                }
            }
            catch(IOException){peer.socket.Dispose();}catch(ObjectDisposedException){peer.socket.Dispose();}
            finally{peer.sending=false;}
        }
        async Task Compute(string run)
        {
            computation?.Dispose();computation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);var ct=computation.Token;
            try
            {
                int budget=room.State.Budget;var result=new Dictionary<string,HeightMatchReplay>();foreach(var entry in room.Frozen)result.Add(entry.Key,await HeightMatchSimulation.Run(entry.Value,catalog,world,run+"-"+entry.Key,ct,budget,room.State.weather));
                var payload=result.ToDictionary(k=>k.Key,v=>Convert.ToBase64String(HeightMatchReplayCodec.Encode(v.Value)));
                if(room.SupplyReplays(run,result)){encodedRun=run;encoded.Clear();foreach(var item in payload)encoded.Add(item.Key,item.Value);}
            }
            catch(OperationCanceledException){}catch(Exception error){Trace("Match simulation failed: "+error);room.Abort("发射准备失败，本轮作废；请保留设计重试");}
        }
        bool ApplySnapshot(HeightMatchSnapshot incoming,double clientTime=0)
        {
            if(incoming==null||string.IsNullOrEmpty(incoming.roomId))return false;
            if(!double.IsFinite(incoming.weatherAt)||incoming.weatherAt<0||!RocketWeatherSnapshot.Matches(incoming.weather,incoming.weatherHash))throw new InvalidDataException("Invalid room weather");
            if(State!=null&&incoming.roomId==State.roomId&&incoming.revision<State.revision)return false;
            bool newRun=State?.runId!=incoming.runId||State?.matchIndex!=incoming.matchIndex;State=incoming;
            PruneTabletopPoses();
            if(newRun){clips.Clear();sentAckRun=null;}
            if(clientTime>0)clockOffset=State.serverTime-(clientTime+clock.Elapsed.TotalSeconds)*.5;
            return true;
        }
        void HandleClient(string text)
        {
            try
            {
                lastServerPacket=clock.Elapsed.TotalSeconds;var m=JsonUtility.FromJson<HeightLanMessage>(text);
                if(m.type=="xr-workstation-scene-v1"){ReceiveWorkstationScene(m);return;}
                if(m.type=="xr-tabletop-pose-v1"||m.type=="xr-tabletop-pose-v2"){ReceiveTabletopPose(m);return;}
                if(m.type=="error"){if(m.sequence==0||m.sequence==pendingCommand?.sequence){CommandPending=false;pendingCommand=null;Failure=m.error;}ApplySnapshot(m.state);Changed?.Invoke();return;}
                if(m.type=="ack"&&m.sequence==pendingCommand?.sequence){CommandPending=false;pendingCommand=null;Failure=null;}
                if(m.type=="welcome"){VoiceWelcome(m.voiceInvite);Trace("Client welcomed");joiningPassword=null;ClientId=m.id;ResumeToken=m.token;hadWelcome=true;lastServerPacket=clock.Elapsed.TotalSeconds;Failure=null;disconnectedAt=-1;if(CommandPending&&pendingCommand!=null)_ = SafeSend(pendingCommand);}
                if((m.type=="welcome"||m.type=="state"||m.type=="ack")&&m.state!=null&&!string.IsNullOrEmpty(m.state.roomId))
                {
                    if(!ApplySnapshot(m.state,m.clientTime))return;
                    spectatorViewers=Mathf.Clamp(m.spectatorViewers,0,2);
                    if(m.tabletopAnchor?.Matches(State.roomId,XRWorkshopCard.ReferenceId,SpatialCalibration)==true&&m.tabletopAnchor.playerId==State.hostId)SharedTabletopAnchor=m.tabletopAnchor;
                }
                if(m.type=="replay"&&State!=null&&!string.IsNullOrEmpty(m.runId)&&m.runId==State.runId&&m.round==State.round)
                {
                    if(m.playerId==null||!HeightMatchModes.ReplayKeys(State).Contains(m.playerId))throw new InvalidDataException();
                    var clip=HeightMatchReplayCodec.Decode(Convert.FromBase64String(m.clip));if(clip.runId!=m.runId+"-"+m.playerId||clip.weatherHash!=State.weatherHash)throw new InvalidDataException();clips[m.playerId]=clip;
                    if(!CommandPending&&State.phase==HeightMatchPhase.Buffering&&clips.Count==HeightMatchModes.ReplayKeys(State).Count()&&sentAckRun!=State.runId){sentAckRun=State.runId;_ = SendCommand("replay-ready");}
                }
                Changed?.Invoke();
            }
            catch(Exception e) when(e is ArgumentException||e is InvalidDataException||e is FormatException||e is NullReferenceException){Trace("Client rejected packet "+e.GetType().Name+" "+e.Message);Failure="收到的房间数据无效，请重新连接";connection?.Dispose();Changed?.Invoke();}
        }
        string sentAckRun;
        async Task SafeSend(HeightLanMessage m){try{if(connection!=null)await connection.Send(Json(m));}catch(IOException){}catch(ObjectDisposedException){}}
        void OnApplicationPause(bool pause)
        {suspended=pause;if(SpectatorHost)SpectatorHost.Suspended=pause;if(pause&&advertising){advertisement?.StopPublish();advertising=false;}if(room!=null){if(pause)room.Disconnect(ownerId);else{room.Resume(ownerId);room.Tick();}}}
        public async Task LeaveRoom()
        {
            try
            {
                if(Connected)
                {
                    var send=SafeSend(new HeightLanMessage{type="leave"});
                    if(IsPublic){await Task.WhenAny(send,Task.Delay(500));if(send.IsCompleted)await send;}
                    else await send;
                }
            }
            finally
            {
                Dispose();
                if(IsPublic)await publicRoom.Leave();
            }
        }
        public void Dispose()
        {
            if(stopped)return;stopped=true;ClearWorkstationScenes();DisposeVoice();joiningPassword=passwordHash=null;advertisement?.Dispose();advertisement=null;DisposeSpectatorBridge();lifetime?.Cancel();computation?.Cancel();connection?.Dispose();server?.Dispose();foreach(var p in peers)p.socket.Dispose();peers.Clear();
            if(IsPublic)_ = publicRoom.Leave();
            tabletopPoses.Clear();receivedPoseAt.Clear();receivedPoseEpochs.Clear();poseAt.Clear();poseSequences.Clear();poseEpochs.Clear();
            // Async simulation owns its cancellation cleanup; do not dispose its token source early.
        }
        void OnDestroy(){Dispose();}
    }
}
