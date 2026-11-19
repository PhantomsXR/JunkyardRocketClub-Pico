using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using XRObserver.Transport;
namespace XRObserver
{
    public sealed class ObserverHost:MonoBehaviour
    {
        sealed class Peer{public ObserverTlsConnection socket;public bool welcomed,sending,rejected;public float at;public int imageRound;public string sourceManifest;public readonly Dictionary<string,string> images=new();}
        sealed class Source{public ObserverSnapshot snapshot;public float at;}
        public string sessionName="XR Observer";
        public ObserverVisualCatalog catalog;public ObserverPublisher publisher;public ObserverCertificateProvider certificates;
        [Range(1,4)]public int maximumViewers=2;[Range(1,30)]public float snapshotsPerSecond=10;
        public bool Suspended;public float sourceTimeout=1.5f;
        // Shared across all sources in one viewer batch. A single maximum-size
        // image must always fit so deferred images eventually make progress.
        public int imageCharactersPerBatch=393216;
        readonly Dictionary<string,Source> upstream=new Dictionary<string,Source>();
        XRObserver.Discovery.ObserverDiscovery discovery;bool advertised;ObserverTlsServer server;CancellationTokenSource lifetime;readonly List<Peer> peers=new List<Peer>();string session,passwordHash;float next;bool starting;
        public bool Listening=>server!=null;public int ViewerCount=>peers.Count(p=>p.welcomed&&!p.socket.Closed);public string Invite{get;private set;}public string Failure{get;private set;}
        // Set before hosting when the publisher alignment is assigned later.
        public ObserverReferenceIdentity ReferenceIdentity { get; set; }
        ObserverReferenceIdentity sessionReference;
        public event Action Changed;

        bool AcceptsRegistration(ObserverSnapshot snapshot)
        {
            if (!snapshot.physicalReference) return true;
            var expected = Listening ? sessionReference :
                !ReferenceIdentity.IsEmpty ? ReferenceIdentity :
                publisher && publisher.alignment ? publisher.alignment.ReferenceIdentity : default;
            return ObserverCompatibility.Calibration(expected, snapshot.ReferenceIdentity) == null;
        }
        // Main-thread trusted application adapter only. A viewer cannot call this
        // through the wire protocol. Applications authenticate upstream identity.
        public bool SubmitSource(ObserverSnapshot snapshot)
        {
            if(snapshot==null||!snapshot.Valid()||!AcceptsRegistration(snapshot)||!catalog||snapshot.entities.Any(e=>!catalog.Knows(e.visualKey))||publisher&&snapshot.sourceId==publisher.SourceId)return false;
            if(upstream.TryGetValue(snapshot.sourceId,out var previous)&&previous.snapshot.streamId==snapshot.streamId&&snapshot.sequence<=previous.snapshot.sequence)return false;
            if(!upstream.ContainsKey(snapshot.sourceId)&&upstream.Count>=15)
            {
                var oldest=upstream.Where(s=>Time.unscaledTime-s.Value.at>sourceTimeout).OrderBy(s=>s.Value.at).FirstOrDefault();if(oldest.Key==null)return false;upstream.Remove(oldest.Key);
            }
            upstream[snapshot.sourceId]=new Source{snapshot=ObserverImageTransfer.Restore(snapshot,previous?.snapshot),at=Time.unscaledTime};return true;
        }
        public void RemoveSource(string id)=>upstream.Remove(id);
        public bool TryGetSource(string id,out ObserverSnapshot snapshot)
        {snapshot=null;if(!upstream.TryGetValue(id,out var source)||Time.unscaledTime-source.at>sourceTimeout)return false;snapshot=source.snapshot;return true;}
        public async Task StartHosting(string password=null)
        {
            if(starting||Listening)throw new InvalidOperationException("Already hosting");if(!catalog||!publisher||!certificates)throw new InvalidOperationException("Assign observer catalog, publisher and certificate provider");catalog.Validate();
            if(string.IsNullOrWhiteSpace(sessionName)||sessionName.Length>24)throw new ArgumentException("Session name must contain 1–24 characters");
            if(password?.Length>64)throw new ArgumentException("Observer password is too long");
#if UNITY_WEBGL && !UNITY_EDITOR
            throw new PlatformNotSupportedException("Provide a WebSocket/WebRTC adapter on WebGL");
#else
            var configured = ReferenceIdentity;
            if (configured.IsEmpty && publisher.alignment) configured = publisher.alignment.ReferenceIdentity;
            if (!configured.IsEmpty && !configured.Valid)
                throw new InvalidOperationException("Invalid observer host reference identity");

            sessionReference = configured;
            starting=true;Failure=null;lifetime=new CancellationTokenSource();var cancellation=lifetime.Token;session=Guid.NewGuid().ToString("N");passwordHash=string.IsNullOrEmpty(password)?null:ObserverProtocol.Hash(session+"/"+password);
            try{await ObserverNetworkPermission.EnsurePermission();var address=Task.Run(ObserverInvite.LocalAddress,cancellation);var created=await ObserverTlsServer.StartAsync(certificates.CreateCertificate,cancellation);try{var localAddress=await address;if(!this||cancellation.IsCancellationRequested){created.Dispose();return;}server=created;discovery=new XRObserver.Discovery.ObserverDiscovery(catalog.Signature);Invite=ObserverInvite.Create(localAddress,server.Port,server.Fingerprint);}catch{created.Dispose();throw;}}
            catch(Exception e){Failure=e.Message;throw;}finally{starting=false;Changed?.Invoke();}
#endif
        }
        void Update()
        {
            if(server==null)return;
            bool announce=!Suspended&&ViewerCount<maximumViewers;
            if(announce&&!advertised){discovery.Publish(sessionName,session,server.Port,server.Fingerprint,passwordHash!=null);advertised=true;}
            else if(!announce&&advertised){discovery.StopPublish();advertised=false;}discovery.Tick();
            while(server.TryAccept(out var socket)){if(peers.Count>=maximumViewers+2)socket.Dispose();else peers.Add(new Peer{socket=socket,at=Time.unscaledTime});}
            foreach(var peer in peers.ToArray())
            {
                int count=0;while(!peer.rejected&&count++<8&&peer.socket.TryReceive(out var json))Receive(peer,json);
                if(Time.unscaledTime-peer.at>(peer.welcomed?8:10))peer.socket.Dispose();if(peer.socket.Closed){peers.Remove(peer);Changed?.Invoke();}
            }
            if(Suspended||ViewerCount==0||Time.unscaledTime<next)return;next=Time.unscaledTime+1/Mathf.Max(1,snapshotsPerSecond);
            try
            {
                var local=publisher.Capture();if(!local.Valid()||local.entities.Any(e=>!catalog.Knows(e.visualKey)))throw new InvalidOperationException("Publisher produced invalid or unknown visuals");
                if (!AcceptsRegistration(local))
                    throw new InvalidOperationException("Publisher physical reference differs from the observer session calibration");
                // Retain at most 15 source baselines for delta recovery, while
                // inactive sources still disappear from the public manifest.
                var frames=new[]{local}.Concat(upstream.Values.Where(s=>Time.unscaledTime-s.at<=sourceTimeout&&AcceptsRegistration(s.snapshot)).Select(s=>s.snapshot)).ToArray();
                foreach(var peer in peers.Where(p=>p.welcomed&&!p.sending&&!p.rejected))
                {
                    var batch=new ObserverSnapshotBatch(session,frames,peer.images,peer.sourceManifest,Math.Max(262144,imageCharactersPerBatch),peer.imageRound);
                    _ = SendSnapshots(peer,batch);
                }
            }
            catch(Exception e){Failure=e.Message;Changed?.Invoke();}
        }
        void Receive(Peer peer,string json)
        {
            try
            {
                var message = ObserverWireMessage.Parse(json);
                if (message.protocol != ObserverProtocol.Version)
                {
                    _ = Reject(peer, ObserverCompatibility.Describe(ObserverCompatibility.ProtocolMismatch),
                        ObserverCompatibility.ProtocolMismatch);
                    return;
                }
                peer.at = Time.unscaledTime;
                if (!peer.welcomed)
                {
                    if (message.type != "hello") throw new ArgumentException("Expected observer hello");
                    var code = ObserverCompatibility.Content(message.applicationId, message.signature, catalog);
                    if (code != null) { _ = Reject(peer, ObserverCompatibility.Describe(code), code); return; }
                    if (ViewerCount >= maximumViewers) throw new ArgumentException("Observer capacity reached");
                    if (passwordHash != null && !SecretMatches(message.password)) throw new ArgumentException("Incorrect observer password");

                    if (sessionReference.IsCalibrated && !message.supportsCalibration)
                        code = ObserverCompatibility.CalibrationRequired;
                    else if (message.requestsPhysicalAlignment || message.reference.IsCalibrated)
                        code = ObserverCompatibility.Calibration(sessionReference, message.reference);
                    if (code != null) { _ = Reject(peer, ObserverCompatibility.Describe(code), code); return; }

                    peer.welcomed = true;
                    var welcome = new ObserverWireMessage
                    {
                        type = "welcome", session = session, applicationId = catalog.applicationId,
                        signature = catalog.Signature, supportsCalibration = true,
                        reference = sessionReference.IsCalibrated ? sessionReference : default
                    };
                    _ = SendBatch(peer, new[] { JsonUtility.ToJson(welcome) });
                    Changed?.Invoke();
                    return;
                }
                if(message.type=="leave"){peer.socket.Dispose();return;}
                if(message.type!="heartbeat")throw new ArgumentException("Observer connection is read-only");
            }
            catch(Exception e)when(e is ArgumentException||e is NullReferenceException){_ = Reject(peer,e.Message);}
        }
        bool SecretMatches(string password){var hash=ObserverProtocol.Hash(session+"/"+password);int difference=0;for(int i=0;i<hash.Length;i++)difference|=hash[i]^passwordHash[i];return difference==0;}
        async Task Reject(Peer peer,string reason,string code=null){peer.rejected=true;try{await peer.socket.Send(JsonUtility.ToJson(new ObserverWireMessage{type="error",error=reason,errorCode=code}));}catch(Exception){}finally{peer.socket.Dispose();}}
        async Task SendBatch(Peer peer,IEnumerable<string> messages){peer.sending=true;try{foreach(var json in messages)await peer.socket.Send(json);}catch(Exception e){Failure=e.Message;peer.socket.Dispose();}finally{peer.sending=false;}}
        async Task SendSnapshots(Peer peer,ObserverSnapshotBatch batch)
        {
            peer.sending=true;
            try{foreach(var json in batch.Messages)await peer.socket.Send(json);batch.Commit(peer.images);peer.sourceManifest=batch.Manifest;peer.imageRound=peer.imageRound==int.MaxValue?0:peer.imageRound+1;}
            catch(Exception e){Failure=e.Message;peer.socket.Dispose();}
            finally{peer.sending=false;}
        }
        public void StopHosting(){lifetime?.Cancel();discovery?.Dispose();discovery=null;advertised=false;foreach(var peer in peers)peer.socket.Dispose();peers.Clear();upstream.Clear();server?.Dispose();server=null;Invite=null;passwordHash=null;Changed?.Invoke();}
        void OnApplicationPause(bool paused)=>Suspended=paused;
        void OnDestroy()=>StopHosting();
    }
}
