using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    public sealed class WorkshopPump : MonoBehaviour
    {
        public WorkshopSession session;
        public Transform handle,rod;
        XRGrabInteractable grab;
        Transform hand;
        bool armed;
        float cooldown;
        float strokeAge=1;
        const float Travel=.28f;
        public int completedStrokes;
        public void Setup(WorkshopSession owner)
        {
            session=owner;
            var housing=WorkshopArt.Prop("PumpHousing",transform,Vector3.zero,Vector3.one);
            foreach(var r in housing.GetComponentsInChildren<MeshRenderer>())r.sharedMaterials=System.Array.ConvertAll(r.sharedMaterials,m=>r.name.Contains("Body")?WorkshopArt.Material(new Color(.91f,.12f,.035f)):r.name.Contains("Rubber")||r.name.Contains("Foot")?WorkshopArt.InkMat:WorkshopArt.CreamMat);
            rod=WorkshopArt.Shape("Pump piston",PrimitiveType.Cylinder,transform,new Vector3(0,.50f,0),new Vector3(.023f,.13f,.023f),WorkshopArt.Material(new Color(.66f,.72f,.73f))).transform;
            rod.GetComponent<Renderer>().sharedMaterial.SetFloat("_Metallic",.85f);rod.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness",.8f);
            handle=new GameObject("Pump grip").transform;handle.SetParent(transform,false);handle.localPosition=new Vector3(0,.65f,0);
            WorkshopArt.Shape("Soft grip",PrimitiveType.Capsule,handle,Vector3.zero,new Vector3(.065f,.14f,.065f),WorkshopArt.InkMat).transform.localRotation=Quaternion.Euler(0,0,90);
            var box=handle.gameObject.AddComponent<BoxCollider>();box.size=new Vector3(.3f,.07f,.07f);
            var rb=handle.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            grab=handle.gameObject.AddComponent<XRGrabInteractable>();grab.trackPosition=false;grab.trackRotation=false;grab.throwOnDetach=false;
            grab.selectEntered.AddListener(e=>{hand=e.interactorObject.transform;armed=false;if(session.CanEdit&&!session.heightWorkshop)session.Mount(WorkshopPart.Hand(hand));});
            grab.selectExited.AddListener(e=>{hand=null;armed=false;});
            WorkshopArt.Line("Air hose",transform,new[]{new Vector3(0,.08f,0),new Vector3(-.25f,.02f,.1f),new Vector3(-.4f,.02f,.45f),new Vector3(-.3f,.1f,.65f)},WorkshopArt.Ink,.019f);
        }
        void Update()
        {
            if(!handle)return;
            var fraction=1f;
            strokeAge+=Time.deltaTime;
            if(!hand&&strokeAge<.34f)fraction=1-.92f*Mathf.Sin(strokeAge/.34f*Mathf.PI);
            var currentHand=hand?hand.GetComponentInParent<WorkshopHand>():null;
            if(hand && session.rig.IsInteractorTracked(hand) && (currentHand==null || currentHand.tracked) && !session.IsPaused)
            {
                fraction=Mathf.Clamp01((transform.InverseTransformPoint(hand.position).y-(.65f-Travel))/Travel);
                SampleStroke(fraction,WorkshopPart.Hand(hand));
            }
            else armed=false;
            handle.position=transform.TransformPoint(new Vector3(0,.65f-Travel+fraction*Travel,0));
            rod.localPosition=new Vector3(0,.38f+fraction*.12f,0);rod.localScale=new Vector3(.023f,.04f+fraction*.09f,.023f);
        }
        public void Use(XRNode? node=null)
        {
            if(session.heightWorkshop){if(session.AddPump(node))completedStrokes++;return;}
            if(session.CanEdit){session.Mount(node);session.Notify("火箭上架后，点击泵或拉压泵柄打气。");return;}
            if(session.IsTransferring){session.Notify("火箭正在上架，请稍候。");return;}
            if(session.AddPump(node))completedStrokes++;
        }
        public void Pulse(){strokeAge=0;session.feedback.Halo(transform.position+Vector3.up*.04f,WorkshopArt.Teal,.08f);}
        public void SampleStroke(float fraction,XRNode? node)
        {
            if(session.IsPaused){armed=false;return;}
            if(fraction>.85f)armed=true;
            if(fraction<.15f && armed && Time.unscaledTime>=cooldown)
            {
                armed=false;cooldown=Time.unscaledTime+.25f;
                if(session.AddPump(node))completedStrokes++;
            }
        }
        public void CancelStroke(){armed=false;}
    }
}
