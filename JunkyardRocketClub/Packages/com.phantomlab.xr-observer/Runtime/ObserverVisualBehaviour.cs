using UnityEngine;
namespace XRObserver
{
    public abstract class ObserverVisualBehaviour:MonoBehaviour
    {
        public virtual bool RequiresEverySnapshot=>true;
        public abstract void ApplyObserverState(string payload);
    }
}
