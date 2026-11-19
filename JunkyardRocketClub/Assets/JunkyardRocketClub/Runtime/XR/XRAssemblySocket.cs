using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    public sealed class XRAssemblySocket:XRSocketInteractor
    {
        public const float SnapDistance=.065f;
        public XRSpatialWorkbench Bench {get;private set;}
        public string Key {get;private set;}
        internal BuildNode BottleTarget {get;private set;}
        internal string BottlePortLabel=>BottleTarget?.socket switch {"upper"=>"顶部","left"=>"左侧","right"=>"右侧",_=>null};
        public void Setup(XRSpatialWorkbench bench,string key)
        {
            Bench=bench;Key=key;showInteractableHoverMeshes=false;hoverSocketSnapping=false;recycleDelayTime=0;
            hoverEntered.AddListener(e=>{var token=e.interactableObject.transform.GetComponent<XRSpatialPartToken>();if(token)Bench.PreviewSocket(Key);});
            selectEntered.AddListener(e=>{var token=e.interactableObject.transform.GetComponent<XRSpatialPartToken>();if(token)Bench.CommitSocket(this,token);});
        }
        internal void SetBottleTarget(BuildNode target)
        {
            if(BottleTarget?.parentId==target?.parentId&&BottleTarget?.socket==target?.socket)return;
            BottleTarget=target;
        }
        public override bool CanHover(IXRHoverInteractable item)
        {var token=item.transform.GetComponent<XRSpatialPartToken>();return Bench&&Bench.CanPlace(token,Key)&&base.CanHover(item);}
        public override bool CanSelect(IXRSelectInteractable item)
        {
            var token=item.transform.GetComponent<XRSpatialPartToken>();
            return token&&token.ReleasedTo(this)&&
                Vector3.Distance(token.transform.position,transform.position)<=SnapDistance&&Bench&&Bench.CanPlace(token,Key)&&base.CanSelect(item);
        }
    }
}
