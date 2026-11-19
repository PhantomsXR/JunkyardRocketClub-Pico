using System;
using UnityEngine;
namespace XRObserver
{
    public sealed class ObservableEntity:MonoBehaviour
    {
        public string entityId,visualKey,variant;public Transform visual;public ObserverStateSource state;
        string transientId;
        public string Id=>!string.IsNullOrEmpty(entityId)?entityId:transientId??(transientId=Guid.NewGuid().ToString("N"));
        public ObserverEntityState Capture(Pose reference)
        {
            var target=visual?visual:transform;var scale=target.lossyScale;bool visible=target.gameObject.activeInHierarchy&&scale.sqrMagnitude>.0000001f;
            if(!visible)scale=Vector3.one;
            return new ObserverEntityState{id=Id,visualKey=visualKey,variant=variant,payload=state?state.CaptureObserverState():null,visible=visible,position=Quaternion.Inverse(reference.rotation)*(target.position-reference.position),rotation=Quaternion.Inverse(reference.rotation)*target.rotation,scale=scale};
        }
    }
}
