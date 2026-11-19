using System;
using System.Linq;
using UnityEngine;
namespace XRObserver
{
    public sealed class ObserverVisualInstance:IDisposable
    {
        // Existing binders may use repeated payloads as a liveness heartbeat.
        // State-only binders can explicitly opt out of unchanged payload calls.
        public bool ApplyUnchangedState=true;
        public Transform Root;public Action<string> ApplyState;public Action<ObserverImageFrame> ApplyImage;public Action AfterPose,DisposeExtras;public Action<bool> VisibilityChanged;
        public void Dispose(){DisposeExtras?.Invoke();if(Root){Root.gameObject.SetActive(false);if(Application.isPlaying)UnityEngine.Object.Destroy(Root.gameObject);else UnityEngine.Object.DestroyImmediate(Root.gameObject);}}
    }
    public interface IObserverVisualFactory
    {
        bool Knows(string visualKey);
        ObserverVisualInstance Create(ObserverEntityState state,Transform parent);
    }
    [CreateAssetMenu(menuName="XR Observer/Visual Catalog")]
    public sealed class ObserverVisualCatalog:ScriptableObject,IObserverVisualFactory
    {
        [Serializable]public sealed class Entry{public string key;public GameObject prefab;}
        public string applicationId="com.example.xrapp",contentRevision="1";
        public Entry[] visuals=Array.Empty<Entry>();
        // Keys resolved exclusively by a trusted application visual factory.
        public string[] proceduralKeys=Array.Empty<string>();
        public System.Collections.Generic.IEnumerable<string> Keys=>visuals.Select(v=>v.key).Concat(proceduralKeys);
        public string Signature=>ObserverProtocol.Hash(applicationId+"\n"+contentRevision+"\n"+string.Join("\n",Keys.OrderBy(k=>k,StringComparer.Ordinal)));
        public bool Knows(string key)=>proceduralKeys.Contains(key)||visuals.Any(v=>v!=null&&v.key==key&&v.prefab);
        public void Validate()
        {
            if(!ObserverProtocol.Identifier(applicationId)||!ObserverProtocol.Identifier(contentRevision)||visuals==null||visuals.Length>ObserverProtocol.MaxEntities||visuals.Any(v=>v==null||!ObserverProtocol.Identifier(v.key)||!v.prefab)||proceduralKeys==null||proceduralKeys.Any(k=>!ObserverProtocol.Identifier(k))||Keys.Count()>ObserverProtocol.MaxEntities||Keys.Distinct().Count()!=Keys.Count())throw new InvalidOperationException("Invalid observer catalog");
            foreach(var entry in visuals)ValidateVisual(entry.prefab);
        }
        public static void ValidateVisual(GameObject prefab)
        {
            if(!prefab.transform)throw new InvalidOperationException("Observer visual needs a Transform: "+prefab.name);
            if(prefab.GetComponentsInChildren<Collider>(true).Length>0||prefab.GetComponentsInChildren<Rigidbody>(true).Length>0||prefab.GetComponentsInChildren<Collider2D>(true).Length>0||prefab.GetComponentsInChildren<Rigidbody2D>(true).Length>0)throw new InvalidOperationException("Observer prefabs must contain visual components only: "+prefab.name);
            foreach(var script in prefab.GetComponentsInChildren<MonoBehaviour>(true))if(!script||script is not ObserverVisualBehaviour)throw new InvalidOperationException("Unapproved observer prefab behaviour: "+prefab.name);
            foreach(var animator in prefab.GetComponentsInChildren<Animator>(true))
            {
                if(animator.GetBehaviours<StateMachineBehaviour>().Length>0||animator.runtimeAnimatorController&&animator.runtimeAnimatorController.animationClips.Any(c=>c.events.Length>0))throw new InvalidOperationException("Observer animation must not invoke gameplay callbacks");
            }
            if(prefab.GetComponentsInChildren<Animation>(true).Length>0)throw new InvalidOperationException("Use an explicit visual binder for legacy Animation components");
        }
        public ObserverVisualInstance Create(ObserverEntityState state,Transform parent)
        {
            var entry=visuals.FirstOrDefault(v=>v.key==state.visualKey);if(entry==null||!entry.prefab)throw new InvalidOperationException("Unknown observer visual");ValidateVisual(entry.prefab);
            var root=Instantiate(entry.prefab,parent).transform;root.name="Observed · "+state.id;var binders=root.GetComponentsInChildren<ObserverVisualBehaviour>(true);
            return new ObserverVisualInstance{Root=root,ApplyUnchangedState=binders.Any(binder=>binder&&binder.RequiresEverySnapshot),ApplyState=payload=>{foreach(var binder in binders)if(binder)binder.ApplyObserverState(payload);}};
        }
    }
}
