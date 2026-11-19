using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace XRObserver
{
    // Read-only visual lifecycle shared by TCP, an application's existing network,
    // replay files or an Editor fixture. No input or gameplay command API exists.
    public sealed class ObserverReplicaWorld:MonoBehaviour
    {
        sealed class Item{public string visual,variant,image,payload;public bool appliedState,shown,visibilitySet;public Source source;public readonly ObserverPoseBuffer poses=new ObserverPoseBuffer();public ObserverVisualInstance instance;public Vector3 from,to,scale;public Quaternion fromRotation,toRotation;public float started;public bool visible;}
        sealed class Source{public string stream;public ObserverReferenceIdentity referenceIdentity;public bool physical;public int sequence=-1,lastEvent=-1;public float at;public bool worldSpace,timestamped;public double clockOffset,captureTime;public Transform frame;}
        readonly Dictionary<string,Item> items=new Dictionary<string,Item>();readonly Dictionary<string,Source> sources=new Dictionary<string,Source>();
        bool ownsReference;
        readonly HashSet<string> current=new HashSet<string>();IObserverVisualFactory factory;
        public Transform ReferenceRoot{get;private set;}public int Count=>items.Count;
        public float InterpolationSeconds=.1f,StaleSeconds=1.5f;
        public bool UseTimestampInterpolation=true;
        public int AcceptedSnapshots {get;private set;}
        public event Action<string,ObserverVisualEvent> VisualEvent;
        public Transform SourceFrame(string id)=>sources.TryGetValue(id,out var source)&&source.frame?source.frame:ReferenceRoot;
        static bool SameRegistration(Source source, ObserverSnapshot snapshot) =>
            source.stream == snapshot.streamId && source.worldSpace == snapshot.sourceWorldSpace &&
            source.physical == snapshot.physicalReference && source.referenceIdentity.Matches(snapshot.ReferenceIdentity);
        public bool HasSnapshot(ObserverSnapshot snapshot)=>snapshot!=null&&sources.TryGetValue(snapshot.sourceId,out var source)&&SameRegistration(source,snapshot)&&source.sequence>=snapshot.sequence;
        public void Setup(IObserverVisualFactory resolver,Transform root=null,bool destroyReferenceRoot=false)
        {
            if(factory!=null)throw new InvalidOperationException("Replica world already configured");factory=resolver??throw new ArgumentNullException(nameof(resolver));
            ownsReference=destroyReferenceRoot||!root;ReferenceRoot=root;if(!ReferenceRoot){ReferenceRoot=new GameObject("Observer reference").transform;ReferenceRoot.SetParent(transform,false);}
        }
        public bool Accept(ObserverSnapshot snapshot)=>Accept(snapshot,Time.unscaledTime);
        public bool Accept(ObserverSnapshot snapshot,float now)
        {
            if(factory==null||!ObserverProtocol.Finite(now)||snapshot==null||!snapshot.Valid()||snapshot.entities.Any(e=>!factory.Knows(e.visualKey)))return false;
            if(!sources.TryGetValue(snapshot.sourceId,out var source))sources[snapshot.sourceId]=source=new Source();
            bool restart=!SameRegistration(source,snapshot);
            if(!restart&&snapshot.sequence<=source.sequence)return false;
            if(restart)
            {
                RemoveSource(snapshot.sourceId);sources[snapshot.sourceId]=source;source.stream=snapshot.streamId;source.worldSpace=snapshot.sourceWorldSpace;source.physical=snapshot.physicalReference;source.referenceIdentity=snapshot.ReferenceIdentity;source.lastEvent=snapshot.events.Length==0?-1:snapshot.events.Max(e=>e.sequence);
                source.frame=ReferenceRoot;
                if(source.worldSpace){source.frame=new GameObject("Restored source world · "+snapshot.sourceId).transform;source.frame.SetParent(ReferenceRoot,false);}
            }
            if(source.worldSpace)source.frame.SetLocalPositionAndRotation(snapshot.worldOriginPosition,snapshot.worldOriginRotation);
            bool timestamped=snapshot.hasCaptureTime&&UseTimestampInterpolation;
            bool resetClock=restart||source.timestamped!=timestamped||timestamped&&snapshot.captureTime<source.captureTime;
            if(timestamped)source.clockOffset=resetClock?now-snapshot.captureTime:Math.Min(source.clockOffset,now-snapshot.captureTime);
            source.timestamped=timestamped;source.captureTime=snapshot.captureTime;
            source.at=now;source.sequence=snapshot.sequence;AcceptedSnapshots++;current.Clear();
            foreach(var state in snapshot.entities)
            {
                var key=snapshot.sourceId+"/"+state.id;current.Add(key);
                if(items.TryGetValue(key,out var item)&&(item.visual!=state.visualKey||(item.variant??"")!=(state.variant??""))){item.instance.Dispose();items.Remove(key);item=null;}
                if(item==null)
                {
                    var instance=factory.Create(state,source.frame);if(instance?.Root==null)throw new InvalidOperationException("Visual factory returned no root");
                    instance.Root.SetLocalPositionAndRotation(state.position,state.rotation);items[key]=item=new Item{instance=instance,visual=state.visualKey,variant=state.variant,source=source};
                }
                var target=item.instance.Root;item.from=target.localPosition;item.fromRotation=target.localRotation;item.to=state.position;item.toRotation=state.rotation;item.scale=state.scale;item.visible=state.visible;item.started=now;
                if(resetClock)item.poses.Clear();
                if(timestamped)item.poses.Add(snapshot.captureTime,state.position,state.rotation,state.scale);
                if(item.instance.ApplyUnchangedState||!item.appliedState||item.payload!=state.payload){item.instance.ApplyState?.Invoke(state.payload);item.payload=state.payload;item.appliedState=true;}
                if(state.image!=null&&!string.IsNullOrEmpty(state.image.png)&&item.image!=state.image.hash){item.instance.ApplyImage?.Invoke(state.image);item.image=state.image.hash;}
            }
            foreach(var key in items.Keys.Where(k=>k.StartsWith(snapshot.sourceId+"/",StringComparison.Ordinal)&&!current.Contains(k)).ToArray()){items[key].instance.Dispose();items.Remove(key);}
            if(!restart)foreach(var e in snapshot.events.OrderBy(e=>e.sequence))if(e.sequence>source.lastEvent){source.lastEvent=e.sequence;VisualEvent?.Invoke(snapshot.sourceId,e);}
            return true;
        }
        void Update()=>Tick(Time.unscaledTime);
        public void Tick(float now)
        {
            foreach(var pair in items)
            {
                var item=pair.Value;var root=item.instance.Root;if(!root)continue;var source=item.source;
                bool active=item.visible&&now-source.at<StaleSeconds;
                if(!item.visibilitySet||item.shown!=active){root.gameObject.SetActive(active);item.instance.VisibilityChanged?.Invoke(active);item.shown=active;item.visibilitySet=true;}
                if(!active)continue;float t=InterpolationSeconds<=0?1:Mathf.Clamp01((now-item.started)/InterpolationSeconds);
                if(source.timestamped&&item.poses.Evaluate(now-source.clockOffset-Math.Max(0,InterpolationSeconds),out var p,out var q,out var s))
                {root.SetLocalPositionAndRotation(p,q);root.localScale=s;}
                else {root.SetLocalPositionAndRotation(Vector3.Lerp(item.from,item.to,t),Quaternion.Slerp(item.fromRotation,item.toRotation,t));root.localScale=item.scale;}
                item.instance.AfterPose?.Invoke();
            }
        }
        public void RemoveSource(string id){foreach(var key in items.Keys.Where(k=>k.StartsWith(id+"/",StringComparison.Ordinal)).ToArray()){items[key].instance.Dispose();items.Remove(key);}if(sources.TryGetValue(id,out var source)&&source.worldSpace&&source.frame){source.frame.gameObject.SetActive(false);if(Application.isPlaying)Destroy(source.frame.gameObject);else DestroyImmediate(source.frame.gameObject);}sources.Remove(id);}
        public void ReconcileSources(IEnumerable<string> active){var ids=new HashSet<string>(active??Array.Empty<string>());foreach(var id in sources.Keys.ToArray())if(!ids.Contains(id))RemoveSource(id);}
        public void Clear(){foreach(var id in sources.Keys.ToArray())RemoveSource(id);}
        void OnDestroy(){Clear();if(ownsReference&&ReferenceRoot){if(Application.isPlaying)Destroy(ReferenceRoot.gameObject);else DestroyImmediate(ReferenceRoot.gameObject);}}
    }
}
