using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // Independent capsule controls keep their painted and interactive silhouettes aligned.
    sealed class XRToolkitPagerDisk:VisualElement
    {public XRToolkitPagerDisk(){pickingMode=PickingMode.Ignore;}}
    sealed class XRToolkitHalfButton:Button
    {
        public XRToolkitHalfButton(int half){}
        public override bool ContainsPoint(Vector2 p)
        {
            float radius=layout.height*.5f;var centre=new Vector2(Mathf.Clamp(p.x,radius,layout.width-radius),radius);
            return base.ContainsPoint(p)&&(p-centre).sqrMagnitude<=radius*radius;
        }
    }
}
