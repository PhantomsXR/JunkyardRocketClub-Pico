using UnityEngine;
using UnityEngine.InputSystem;
namespace JunkyardRocketClub
{
    // A desktop view of the same authored gloves. XR models remain driven by tracked controllers.
    public sealed class WorkshopDesktopGloves:MonoBehaviour
    {
        Transform left,right;Vector3 leftRest,rightRest;float press;
        public void Setup()
        {
            if(!WorkshopAssets.Active.glovePrefab)return;
            left=Instantiate(WorkshopAssets.Active.glovePrefab,transform).transform;right=Instantiate(WorkshopAssets.Active.glovePrefab,transform).transform;
            left.name="Desktop glove left";right.name="Desktop glove right";left.localScale=new Vector3(-1,1,1);
            left.localPosition=leftRest=new Vector3(-.42f,-.45f,.54f);right.localPosition=rightRest=new Vector3(.42f,-.45f,.54f);
            left.localRotation=Quaternion.Euler(-15,20,-12);right.localRotation=Quaternion.Euler(-15,-20,12);
        }
        void Update()
        {
            if(!right)return;press=Mathf.MoveTowards(press,Mouse.current!=null&&Mouse.current.leftButton.isPressed?1:0,Time.unscaledDeltaTime*7);
            right.localPosition=rightRest+new Vector3(-.018f,press*.019f,press*.035f);left.localPosition=leftRest+Vector3.up*(Mathf.Sin(Time.unscaledTime*.9f)*.0007f);
        }
    }
}
