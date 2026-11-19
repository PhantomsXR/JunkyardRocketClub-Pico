using UnityEngine;
namespace XRObserver
{
    public sealed class ObserverColorVisual:ObserverVisualBehaviour
    {
        public override bool RequiresEverySnapshot=>false;
        public Renderer target;public string property="_BaseColor";MaterialPropertyBlock block;
        public override void ApplyObserverState(string payload)
        {
            if(string.IsNullOrEmpty(payload))return;var renderer=target?target:GetComponent<Renderer>();if(!renderer||!renderer.sharedMaterial)return;
            var state=JsonUtility.FromJson<ObserverColorState>(payload);block??=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor(renderer.sharedMaterial.HasProperty(property)?property:"_Color",state.color);renderer.SetPropertyBlock(block);
        }
    }
}
