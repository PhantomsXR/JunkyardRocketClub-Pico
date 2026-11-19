using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using XRObserver.Transport;
namespace XRObserver
{
    public enum ObserverViewMode{Virtual3D,AlignedMixedReality}
    public sealed class ObserverViewer:MonoBehaviour
    {
        public ObserverVisualCatalog catalog;public ObserverViewMode mode;
        public ObserverAlignmentProvider alignment;public Transform presentationRoot;
        // Physical MR keeps the source's offset and orientation in the common
        // reference frame. Card-facing presentation is an explicit opt-in only.
        public bool followReferenceRotation;
        public bool requireSourceWorld;
        public IObserverVisualFactory VisualFactory{get;set;}
        ObserverTlsConnection connection;CancellationTokenSource lifetime;ObserverReplicaWorld world;string session,primarySource;float lastPacket,nextHeartbeat,lastSnapshotAt=-1;bool connecting,welcomed;
        public float LastSnapshotAge=>lastSnapshotAt<0?float.PositiveInfinity:Mathf.Max(0,Time.unscaledTime-lastSnapshotAt);
        public int ReceivedSnapshots {get;private set;}
        public int PendingNetworkMessages=>connection?.QueuedMessages??0;
        readonly Dictionary<string,ObserverSnapshot> pending=new Dictionary<string,ObserverSnapshot>();HashSet<string> activeSources;
        public ObserverReplicaWorld World=>world;public bool Connected=>welcomed&&connection!=null&&!connection.Closed;
        public string SessionId=>Connected?session:null;
        public IReadOnlyDictionary<string,ObserverSnapshot> Snapshots=>pending;
        public string Failure{get;private set;}public bool WaitingForReference{get;private set;}
        public string CompatibilityFailureCode { get; private set; }
        ObserverReferenceIdentity remoteReference;
        ObserverReferenceIdentity presentedReference;
        ObserverReferenceIdentity LocalReference => alignment ? alignment.ReferenceIdentity : default;
        public event Action Changed;public event Action<ObserverSnapshot> SnapshotReceived;
        public void Prepare()
        {
            if(world)return;if(!catalog)throw new InvalidOperationException("Assign an observer visual catalog");catalog.Validate();
            if(catalog.proceduralKeys.Length>0&&VisualFactory==null)throw new InvalidOperationException("Assign the application's procedural visual factory before preparing the viewer");
            var root=new GameObject("Observer registration frame").transform;root.SetParent(presentationRoot?presentationRoot:transform,false);world=gameObject.AddComponent<ObserverReplicaWorld>();world.Setup(VisualFactory??catalog,root,true);presentationRoot=root;
        }
        public async Task Connect(string invite,string password=null)
        {
            if(connecting)throw new InvalidOperationException("Already connecting");Prepare();Disconnect();connecting=true;Failure=null;lifetime=new CancellationTokenSource();var cancellation=lifetime.Token;
            try
            {
                await ObserverNetworkPermission.EnsurePermission();var address=ObserverInvite.Parse(invite);var socket=await ObserverTlsConnection.Connect(address.Address,address.Port,address.Pin,cancellation,ObserverProtocol.MaxPacketBytes);
                if(!this||cancellation.IsCancellationRequested){socket.Dispose();return;}connection=socket;lastPacket=Time.unscaledTime;
                bool physical = mode == ObserverViewMode.AlignedMixedReality;
                var hello = new ObserverWireMessage
                {
                    type = "hello", applicationId = catalog.applicationId, signature = catalog.Signature, password = password,
                    supportsCalibration = true, requestsPhysicalAlignment = physical,
                    reference = physical ? LocalReference : default
                };
                await socket.Send(JsonUtility.ToJson(hello));
            }
            catch(Exception e){Failure=e.Message;connection?.Dispose();throw;}finally{connecting=false;Changed?.Invoke();}
        }
        void Update()
        {
            if(connection==null)return;
            int count=0;while(count++<32&&connection.TryReceive(out var json))Receive(json);
            if(!connection.Closed&&Time.unscaledTime-lastPacket>8){Failure="Observer connection timed out";connection.Dispose();}
            if(connection.Closed){ClearPresentation();if(welcomed){welcomed=false;Changed?.Invoke();}return;}
            if(Connected&&Time.unscaledTime>=nextHeartbeat){nextHeartbeat=Time.unscaledTime+2;_ = Heartbeat();}
            Present();
        }
        void Receive(string json)
        {
            try
            {
                if(System.Text.Encoding.UTF8.GetByteCount(json)>ObserverProtocol.MaxPacketBytes)throw new ArgumentException("Observer packet exceeds budget");
                var message = ObserverWireMessage.Parse(json);
                if (message.protocol != ObserverProtocol.Version) RejectCompatibility(ObserverCompatibility.ProtocolMismatch);
                lastPacket = Time.unscaledTime;
                if (message.type == "error")
                {
                    if (ObserverCompatibility.Describe(message.errorCode) != null) RejectCompatibility(message.errorCode);
                    throw new ArgumentException(message.error);
                }
                if (!welcomed)
                {
                    if (message.type != "welcome" || !ObserverProtocol.Identifier(message.session))
                        throw new ArgumentException("Observer project/content handshake failed");

                    var code = ObserverCompatibility.Content(message.applicationId, message.signature, catalog);
                    if (code != null) RejectCompatibility(code);
                    remoteReference = message.reference;
                    if (!remoteReference.IsEmpty && (!message.supportsCalibration || !remoteReference.Valid))
                        RejectCompatibility(ObserverCompatibility.CalibrationMismatch);
                    if (mode == ObserverViewMode.AlignedMixedReality)
                    {
                        code = ObserverCompatibility.Calibration(remoteReference, LocalReference);
                        if (code != null) RejectCompatibility(code);
                    }
                    session = message.session;
                    welcomed = true;
                    Changed?.Invoke();
                    return;
                }
                if(message.session!=session)throw new ArgumentException("Observer session mismatch");
                if(message.type=="sources")
                {
                    if(message.sources==null||message.sources.Length>16||message.sources.Any(s=>!ObserverProtocol.Identifier(s))||message.sources.Distinct().Count()!=message.sources.Length)throw new ArgumentException("Invalid source manifest");
                    primarySource=message.sources.FirstOrDefault();activeSources=new HashSet<string>(message.sources);foreach(var id in pending.Keys.ToArray())if(!activeSources.Contains(id))pending.Remove(id);world.ReconcileSources(activeSources);return;
                }
                if(message.type!="snapshot"||message.snapshot==null||!message.snapshot.Valid()||message.snapshot.entities.Any(e=>!catalog.Knows(e.visualKey)))throw new ArgumentException("Invalid observer snapshot");
                var snapshot=message.snapshot;if(activeSources!=null&&!activeSources.Contains(snapshot.sourceId))throw new ArgumentException("Unregistered observer source");
                if (snapshot.physicalReference)
                {
                    var code = ObserverCompatibility.Calibration(remoteReference, snapshot.ReferenceIdentity);
                    if (code != null) RejectCompatibility(code);
                }
                if(requireSourceWorld&&snapshot.physicalReference&&!snapshot.sourceWorldSpace)throw new ArgumentException("Observer project/content handshake failed");
                if(!pending.ContainsKey(snapshot.sourceId)&&pending.Count>=16)throw new ArgumentException("Too many observer sources");
                if(pending.TryGetValue(snapshot.sourceId,out var previous)&&previous.streamId==snapshot.streamId&&snapshot.sequence<=previous.sequence)return;
                snapshot=ObserverImageTransfer.Coalesce(snapshot,previous);pending[snapshot.sourceId]=snapshot;lastSnapshotAt=Time.unscaledTime;ReceivedSnapshots++;SnapshotReceived?.Invoke(snapshot);
            }
            catch(Exception e)when(e is ArgumentException||e is NullReferenceException){Failure=e.Message;connection.Dispose();ClearPresentation();Changed?.Invoke();}
        }
        void RejectCompatibility(string code)
        {
            CompatibilityFailureCode = code;
            throw new ArgumentException(ObserverCompatibility.Describe(code));
        }

        void Present()
        {
            bool ready=mode==ObserverViewMode.Virtual3D;
            var localReference = mode == ObserverViewMode.AlignedMixedReality ? LocalReference : default;
            foreach(var snapshot in pending.Values)
            {
                bool aligned = mode == ObserverViewMode.Virtual3D || snapshot.physicalReference &&
                    alignment && alignment.Ready && localReference.Matches(snapshot.ReferenceIdentity);
                if(aligned){ready=true;if(!world.HasSnapshot(snapshot))world.Accept(snapshot);}else world.RemoveSource(snapshot.sourceId);
            }
            presentedReference = ready ? localReference : default;
            WaitingForReference=!ready;presentationRoot.gameObject.SetActive(ready);
            if(ready&&mode==ObserverViewMode.AlignedMixedReality)
            {
                ApplyReferencePose();
            }
        }
        void ApplyReferencePose()
        {
                // Registration frame only. Explicit source-world snapshots have
                // their own child origin = reference * inverse(source reference),
                // so neither their world origin nor their content is put on the card.
                var pose=alignment.Alignment.Pose;var rotation=pose.rotation;
                if(followReferenceRotation&&!pending.Values.Any(frame=>frame.sourceWorldSpace)&&primarySource!=null&&pending.TryGetValue(primarySource,out var primary)&&primary.hasContentOrientation)
                    rotation*=Quaternion.Inverse(primary.contentRotationInReference);
                presentationRoot.SetPositionAndRotation(pose.position,rotation);
        }
        void BeforeRender()
        {
            if(mode!=ObserverViewMode.AlignedMixedReality||!presentationRoot||!presentationRoot.gameObject.activeSelf)return;
            if(!alignment||!alignment.Ready||!LocalReference.Matches(presentedReference)){presentationRoot.gameObject.SetActive(false);return;}
            ApplyReferencePose();
        }
        void OnEnable()=>Application.onBeforeRender+=BeforeRender;
        void OnDisable()=>Application.onBeforeRender-=BeforeRender;
        async Task Heartbeat(){try{await connection.Send(JsonUtility.ToJson(new ObserverWireMessage{type="heartbeat"}));}catch(Exception e){Failure=e.Message;connection?.Dispose();}}
        void ClearPresentation(){pending.Clear();activeSources=null;lastSnapshotAt=-1;if(world)world.Clear();if(presentationRoot)presentationRoot.gameObject.SetActive(false);}
        public void Disconnect(){lifetime?.Cancel();connection?.Dispose();connection=null;welcomed=false;session=null;remoteReference=default;CompatibilityFailureCode=null;ClearPresentation();WaitingForReference=false;Changed?.Invoke();}
        void OnDestroy()=>Disconnect();
    }
}
