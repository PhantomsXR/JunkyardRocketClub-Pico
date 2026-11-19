using UnityEngine;
namespace XRObserver
{
    [System.Serializable]public sealed class ObserverColorState{public Color color=Color.white;}
    public sealed class ObserverColorSource:ObserverStateSource
    {
        public Renderer target;public string property="_BaseColor";MaterialPropertyBlock block;
        public override string CaptureObserverState()
        {
            var renderer=target?target:GetComponent<Renderer>();if(!renderer||!renderer.sharedMaterial)return "";
            string key=renderer.sharedMaterial.HasProperty(property)?property:"_Color";block??=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
            var color=block.HasColor(key)?block.GetColor(key):renderer.sharedMaterial.GetColor(key);return JsonUtility.ToJson(new ObserverColorState{color=color});
        }
    }
}
