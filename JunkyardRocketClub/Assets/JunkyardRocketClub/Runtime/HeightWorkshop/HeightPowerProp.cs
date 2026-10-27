using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub
{
    public sealed class HeightPowerProp:MonoBehaviour
    {
        HeightWorkshop owner;Func<bool> action,available;XRGrabInteractable grab;Rigidbody body;Vector3 home;GameObject label;
        public void Setup(HeightWorkshop workshop,Func<bool> command,Func<bool> enabled,GameObject caption)
        {owner=workshop;action=command;available=enabled;label=caption;home=transform.position;grab=GetComponent<XRGrabInteractable>();body=GetComponent<Rigidbody>();grab.selectExited.AddListener(_=>ReturnHome());}
        public void Use(){if(available())action();else owner.session.Notify("请先完成当前动力步骤");}
        void ReturnHome(){body.isKinematic=true;body.useGravity=false;body.position=home;body.rotation=Quaternion.identity;}
        void Update()
        {
            bool enabled=available();label.SetActive(enabled);GetComponent<Renderer>().enabled=enabled;
            if(!grab.isSelected){foreach(var c in GetComponents<Collider>())c.enabled=enabled;}
            if(enabled&&grab.isSelected&&owner.session.bottle&&Vector3.Distance(transform.position,owner.session.bottle.transform.position+Vector3.up*owner.session.bottle.definition.height*.4f)<.22f)
            {action();}
            if(!grab.isSelected&&transform.position.y<.5f)ReturnHome();
        }
    }
}
