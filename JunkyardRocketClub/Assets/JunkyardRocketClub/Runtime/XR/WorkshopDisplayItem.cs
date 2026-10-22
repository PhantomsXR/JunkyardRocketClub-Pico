using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    public sealed class WorkshopDisplayItem:MonoBehaviour
    {
        public WorkshopShop shop;public RocketPartDefinition definition;
        XRSimpleInteractable interact;Renderer[] renderers;MaterialPropertyBlock properties;float hoverUntil;
        public void Setup(WorkshopShop owner,RocketPartDefinition part)
        {
            shop=owner;definition=part;renderers=GetComponentsInChildren<Renderer>();properties=new MaterialPropertyBlock();
            var box=gameObject.AddComponent<BoxCollider>();box.isTrigger=true;var bounds=WorkshopArt.VisualBounds(gameObject);box.center=transform.InverseTransformPoint(bounds.center);
            Vector3 min=Vector3.one*float.MaxValue,max=Vector3.one*float.MinValue;
            for(int i=0;i<8;i++){var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var local=transform.InverseTransformPoint(corner);min=Vector3.Min(min,local);max=Vector3.Max(max,local);}
            box.size=Vector3.Max(max-min,Vector3.one*.06f);
            interact=gameObject.AddComponent<XRSimpleInteractable>();
            interact.hoverEntered.AddListener(_=>Hover());
            interact.selectEntered.AddListener(args=>
            {
                var supplied=shop.TakeDefinition(definition,WorkshopPart.Hand(args.interactorObject.transform));
                if(supplied)StartCoroutine(HandOff(args.interactorObject,supplied));
            });
        }
        IEnumerator HandOff(IXRSelectInteractor source,WorkshopPart supplied)
        {
            // Switch selection after XRI completes its current select pass.
            yield return null;var manager=interact.interactionManager;
            if(!manager||!supplied||!source.isSelectActive||!shop.session.CanEdit)yield break;
            if(interact.IsSelected(source))manager.SelectExit(source,interact);
            var attach=source.GetAttachTransform(supplied.grab);
            supplied.transform.SetPositionAndRotation(attach.position,attach.rotation);supplied.body.position=attach.position;supplied.body.rotation=attach.rotation;
            manager.SelectEnter(source,supplied.grab);
        }
        public void Hover(){hoverUntil=Time.unscaledTime+.15f;if(!WorkshopLooseLayout.UsesPointer(shop.session))shop.Inspect(definition,transform);}
        public void Take(){if(WorkshopLooseLayout.UsesPointer(shop.session))shop.Inspect(definition,transform,true);else shop.TakeDefinition(definition);}
        void Update()
        {
            if(renderers==null)return;if(properties==null)properties=new MaterialPropertyBlock();
            bool selected=Time.unscaledTime<hoverUntil||(interact&&interact.isHovered);
            foreach(var r in renderers){r.GetPropertyBlock(properties);properties.SetFloat("_Selection",selected?1:0);r.SetPropertyBlock(properties);}
        }
    }
}
