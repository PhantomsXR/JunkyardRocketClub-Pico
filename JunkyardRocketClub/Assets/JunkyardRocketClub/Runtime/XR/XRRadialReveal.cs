using UnityEngine;

namespace JunkyardRocketClub
{
    // A staggered entrance on each native Canvas. Raycasts stay blocked until
    // that item has reached its final, aligned interaction plane.
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class XRRadialReveal:MonoBehaviour
    {
        public const float TravelSeconds=.26f,BeatSeconds=.065f;
        // A short breath after every third item separates phrases without stopping the cascade.
        public static float DelayFor(int index)=>index*BeatSeconds+(index/3)*.045f;
        public bool Ready=>configured&&!playing&&!relocating&&!exiting&&!paging&&group.alpha>.999f&&isActiveAndEnabled;
        public bool Playing=>playing;
        public bool Hidden=>configured&&!playing&&!relocating&&!exiting&&!paging&&group.alpha<.001f;
        public bool Paging=>paging;public int PageDirection=>pageDirection;public bool PageAppearing=>pageAppearing;
        public Vector3 TargetPosition=>center.position+frame.rotation*offset;
        public float Progress {get;private set;}
        XRWorkshopUI owner;Transform frame,center;Vector3 offset;Quaternion rotation;
        CanvasGroup group;int order;float began,relocationBegan,exitBegan,exitAlpha,resumeAlpha;bool configured,playing,relocating,exiting,resuming;Vector3 relocationFrom,exitFrom;
        bool paging,pageAppearing,destroyAfterPage;int pageDirection;float pageBegan;
        public void Setup(XRWorkshopUI ui,Transform reference,Transform origin,Vector3 target,Quaternion facing,int index)
        {
            owner=ui;frame=reference;center=origin;offset=target;rotation=facing;order=index;group=GetComponent<CanvasGroup>();configured=true;
            if(gameObject.activeInHierarchy)Play();else Hide();
        }
        public void Place(Vector3 target,Quaternion facing)
        {offset=target;rotation=facing;if(configured&&!exiting&&!paging){if(relocating)ApplyRelocation();else Apply(playing?Ease(Progress):1);}}
        public void Relocate(Vector3 target,Quaternion facing)
        {
            if(!configured||!isActiveAndEnabled||playing){Place(target,facing);return;}
            relocationFrom=Quaternion.Inverse(frame.rotation)*(transform.position-center.position);
            offset=target;rotation=facing;relocationBegan=Time.unscaledTime;relocating=true;exiting=resuming=paging=false;
            group.interactable=false;group.blocksRaycasts=false;
        }
        public void Dismiss(float delay)
        {
            if(!configured||exiting||Hidden)return;
            exitFrom=Quaternion.Inverse(frame.rotation)*(transform.position-center.position);exitAlpha=group.alpha;
            exitBegan=Time.unscaledTime+delay;playing=relocating=resuming=paging=false;exiting=true;
            group.interactable=false;group.blocksRaycasts=false;
        }
        public void Resume()
        {float alpha=group.alpha;Relocate(offset,rotation);resuming=true;resumeAlpha=alpha;}
        public void SlidePage(int direction,bool appearing,bool destroy=false)
        {
            playing=relocating=exiting=resuming=false;paging=true;pageDirection=direction<0?-1:1;pageAppearing=appearing;destroyAfterPage=destroy;
            pageBegan=Time.unscaledTime+(appearing?.055f:0);group.alpha=appearing?0:1;group.interactable=false;group.blocksRaycasts=false;ApplyPage();
        }
        void OnEnable(){if(configured)Play();}
        void OnDisable(){if(configured)Hide();}
        void Play()
        {began=Time.unscaledTime;playing=true;relocating=exiting=resuming=paging=false;Progress=0;group.alpha=0;group.interactable=false;group.blocksRaycasts=false;Apply(0);}
        void Hide()
        {playing=relocating=exiting=resuming=paging=false;Progress=0;group.alpha=0;group.interactable=false;group.blocksRaycasts=false;Apply(1);}
        public void Complete()
        {if(!configured)return;playing=relocating=exiting=resuming=paging=false;Progress=1;Apply(1);group.alpha=1;group.interactable=true;group.blocksRaycasts=true;}
        void Update()
        {
            if(!configured)return;if(paging){ApplyPage();return;}if(exiting){ApplyExit();return;}if(relocating){ApplyRelocation();return;}if(!playing)return;
            Progress=Mathf.Clamp01((Time.unscaledTime-began-DelayFor(order))/TravelSeconds);
            Apply(Ease(Progress));group.alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01(Progress/.60f));
            if(Progress>=1)Complete();
        }
        void ApplyPage()
        {
            float t=Mathf.Clamp01((Time.unscaledTime-pageBegan)/(pageAppearing?.22f:.18f)),e=Ease(t);
            bool reduced=owner&&owner.Controller.Session.progress!=null&&owner.Controller.Session.progress.data.uiReduceMotion;
            var shift=reduced?Vector3.zero:Vector3.forward*.045f*pageDirection*(pageAppearing?e-1:e);
            transform.SetPositionAndRotation(center.position+frame.rotation*(offset+shift),frame.rotation*rotation);
            group.alpha=pageAppearing?Mathf.SmoothStep(0,1,t):1-Mathf.SmoothStep(0,1,t);
            if(t<1)return;
            if(pageAppearing)Complete();else{paging=false;group.alpha=0;if(destroyAfterPage)Destroy(gameObject);}
        }
        void ApplyRelocation()
        {
            bool reduced=owner&&owner.Controller.Session.progress!=null&&owner.Controller.Session.progress.data.uiReduceMotion;
            float t=reduced?1:Mathf.Clamp01((Time.unscaledTime-relocationBegan)/.20f);
            transform.SetPositionAndRotation(center.position+frame.rotation*Vector3.Lerp(relocationFrom,offset,Ease(t)),frame.rotation*rotation);
            if(resuming)group.alpha=Mathf.Lerp(resumeAlpha,1,Mathf.SmoothStep(0,1,t));
            if(t>=1)Complete();
        }
        void ApplyExit()
        {
            float t=Mathf.Clamp01((Time.unscaledTime-exitBegan)/.14f);var point=exitFrom;
            bool reduced=owner&&owner.Controller.Session.progress!=null&&owner.Controller.Session.progress.data.uiReduceMotion;
            if(!reduced)
            {
                float distance=t*t,radius=new Vector2(point.x,point.z).magnitude*Mathf.Lerp(1,.985f,distance);
                float angle=Mathf.Atan2(point.x,-point.z)+distance*5*Mathf.Deg2Rad;
                point.x=Mathf.Sin(angle)*radius;point.z=-Mathf.Cos(angle)*radius;
            }
            transform.SetPositionAndRotation(center.position+frame.rotation*point,frame.rotation*rotation);
            group.alpha=exitAlpha*(1-Mathf.SmoothStep(0,1,t));
            if(t>=1){exiting=false;Progress=0;}
        }
        // Material standard easing (0.4, 0, 0.2, 1): continuous acceleration and a soft arrival.
        static float Ease(float value)
        {
            if(value<=0||value>=1)return value;
            float lo=0,hi=1,t=value;
            for(int i=0;i<12;i++)
            {
                float u=1-t,x=3*u*u*t*.4f+3*u*t*t*.2f+t*t*t;
                if(x<value)lo=t;else hi=t;t=(lo+hi)*.5f;
            }
            return t*t*(3-2*t);
        }
        void Apply(float progress)
        {
            if(!frame||!center)return;var point=offset;
            bool reduced=owner&&owner.Controller.Session.progress!=null&&owner.Controller.Session.progress.data.uiReduceMotion;
            if(progress<1&&!reduced)
            {
                float radius=new Vector2(offset.x,offset.z).magnitude;
                float angle=Mathf.Atan2(offset.x,-offset.z)-(1-progress)*7*Mathf.Deg2Rad;
                radius*=Mathf.Lerp(.975f,1,progress);point.x=Mathf.Sin(angle)*radius;point.z=-Mathf.Cos(angle)*radius;
            }
            transform.SetPositionAndRotation(center.position+frame.rotation*point,frame.rotation*rotation);
        }
    }
}
