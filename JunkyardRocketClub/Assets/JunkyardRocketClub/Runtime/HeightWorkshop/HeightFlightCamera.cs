using UnityEngine;
namespace JunkyardRocketClub
{
    // Desktop spectator camera. Tracked XR poses are never written by this component.
    [DefaultExecutionOrder(220)]
    public sealed class HeightFlightCamera:MonoBehaviour
    {
        WorkshopSession session;Camera view;bool watching,returning,poseReturned;
        Vector3 savedLocalPosition,savedWorldPosition,focus,focusVelocity;Quaternion savedLocalRotation,savedWorldRotation;
        float wideBlend=1;
        float savedFov,approach,returnTime,flightTime,landedAt=-1;
        GameObject leftGlove,rightGlove;bool leftVisible,rightVisible;
        WorkshopLookDevelopment lookDevelopment;
        static readonly Vector3 Offset=new Vector3(1.5f,.85f,-3.2f);
        static readonly Vector3 FlightOffset=new Vector3(1.7f,-.35f,-4f);
        public bool Wide {get;private set;}
        public void SetWide(bool value){Wide=value;}
        public bool Active=>watching;
        public bool ResultsReady=>!watching;
        public bool Following=>watching&&!returning&&session.phase==SessionPhase.Flying;
        public float Fade {get;private set;}
        public float DistanceToRocket=>view&&session.bottle?Vector3.Distance(view.transform.position,session.bottle.transform.position):0;
        public Vector3 RocketViewport=>view&&session.bottle?view.WorldToViewportPoint(session.bottle.transform.position):Vector3.zero;
        public float ProjectedRocketPixels
        {
            get
            {
                if(!view||!session.bottle)return 0;var p=session.bottle.transform;var half=p.up*session.bottle.definition.height*.5f;
                return Vector2.Distance(view.WorldToScreenPoint(p.position+half),view.WorldToScreenPoint(p.position-half));
            }
        }
        public void Setup(WorkshopSession owner){session=owner;view=owner.rig.view;}
        public void Begin()
        {
            if(session.Tabletop||session.rig.NativeOrigin)return;
            if(!(session.rig.desktop||session.rig.touch)||watching)return;
            lookDevelopment=FindAnyObjectByType<WorkshopLookDevelopment>();if(lookDevelopment)lookDevelopment.SetFlightFocus(true);
            savedLocalPosition=view.transform.localPosition;savedLocalRotation=view.transform.localRotation;
            savedWorldPosition=view.transform.position;savedWorldRotation=view.transform.rotation;savedFov=view.fieldOfView;
            leftGlove=view.transform.Find("Desktop glove left")?.gameObject;rightGlove=view.transform.Find("Desktop glove right")?.gameObject;
            leftVisible=leftGlove&&leftGlove.activeSelf;rightVisible=rightGlove&&rightGlove.activeSelf;
            if(leftGlove)leftGlove.SetActive(false);if(rightGlove)rightGlove.SetActive(false);
            wideBlend=Wide?2.5f:1;focus=session.launchPosition;focusVelocity=Vector3.zero;approach=returnTime=flightTime=0;landedAt=-1;Fade=0;returning=poseReturned=false;watching=true;
        }
        public void ReturnToBench(bool immediate=false)
        {
            if(!watching)return;
            if(immediate||session.progress.data.uiReduceMotion){RestorePose();Finish();return;}
            if(returning)return;returning=true;returnTime=0;poseReturned=false;
        }
        void RestorePose()
        {
            if(!view)return;view.transform.localPosition=savedLocalPosition;view.transform.localRotation=savedLocalRotation;view.fieldOfView=savedFov;
        }
        void Finish()
        {
            if(lookDevelopment)lookDevelopment.SetFlightFocus(false);
            if(leftGlove)leftGlove.SetActive(leftVisible);if(rightGlove)rightGlove.SetActive(rightVisible);
            watching=returning=false;Fade=0;
        }
        void LateUpdate()
        {
            if(!watching||!session||!view)return;
            if(!session.rig||!(session.rig.desktop||session.rig.touch)){ReturnToBench(true);return;}
            float dt=Time.unscaledDeltaTime;
            if(returning)
            {
                returnTime+=dt;float t=Mathf.Clamp01(returnTime/.5f);Fade=Mathf.SmoothStep(0,1,t<.5f?t*2:(1-t)*2);
                if(t>=.5f&&!poseReturned){RestorePose();poseReturned=true;}
                if(t>=1)Finish();return;
            }
            if(session.phase==SessionPhase.Result)
            {
                if(landedAt<0)landedAt=Time.unscaledTime;
                if(Time.unscaledTime-landedAt>=1.0f&&Time.unscaledTime>=(session.feedback.Flight?session.feedback.Flight.EffectHoldUntil:0))ReturnToBench();return;
            }
            if(session.phase==SessionPhase.Build){ReturnToBench();return;}
            if(session.phase!=SessionPhase.Flying)
            {
                approach+=dt;float t=session.progress.data.uiReduceMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01(approach/.6f));
                view.transform.position=Vector3.Lerp(savedWorldPosition,session.launchPosition+Offset,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*.5f;
                var look=Quaternion.LookRotation(session.launchPosition+Vector3.up*.07f-view.transform.position,Vector3.up);
                view.transform.rotation=Quaternion.Slerp(savedWorldRotation,look,t);view.fieldOfView=Mathf.Lerp(savedFov,48,t);return;
            }
            if(!session.bottle)return;
            // Bound the positional lag so even a fast motor cannot outrun the framing.
            var bounds=session.heightWorkshop.Build.LocalBounds();var point=session.bottle.transform.TransformPoint(bounds.center);float gameDt=Mathf.Max(.001f,Time.deltaTime);
            float fit=Mathf.Max(.9f,Mathf.Max(bounds.size.y,bounds.size.x/view.aspect)/(2*Mathf.Tan(24*Mathf.Deg2Rad)*.36f));
            focus=session.progress.data.uiReduceMotion?point:Vector3.SmoothDamp(focus,point,ref focusVelocity,.10f,Mathf.Infinity,gameDt);
            focus=point+Vector3.ClampMagnitude(focus-point,Mathf.Min(.65f,fit*.12f));
            wideBlend=session.progress.data.uiReduceMotion?(Wide?2.5f:1):Mathf.Lerp(wideBlend,Wide?2.5f:1,1-Mathf.Exp(-dt*10));
            flightTime+=dt;float framing=session.progress.data.uiReduceMotion?1:Mathf.SmoothStep(0,1,Mathf.Clamp01(flightTime/.7f));var offset=Vector3.Lerp(Offset,FlightOffset,framing);
            // Frame the actual design at a readable screen size; the wide view remains 2.5x farther.
            var cameraPosition=focus+offset.normalized*Mathf.Lerp(Offset.magnitude,fit,framing)*wideBlend;
            cameraPosition.y=Mathf.Max(cameraPosition.y,.65f);view.transform.position=cameraPosition;
            var rotation=Quaternion.LookRotation(point+Vector3.up*.06f-view.transform.position,Vector3.up);
            view.transform.rotation=session.progress.data.uiReduceMotion?rotation:Quaternion.Slerp(view.transform.rotation,rotation,1-Mathf.Exp(-22*gameDt));view.fieldOfView=48;
        }
        void OnDisable(){ReturnToBench(true);}
        void OnDestroy(){ReturnToBench(true);}
    }
}
