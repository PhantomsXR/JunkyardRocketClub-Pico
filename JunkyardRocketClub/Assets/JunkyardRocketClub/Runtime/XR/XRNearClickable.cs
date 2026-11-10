using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // Dock controls commit on contact. Within a reading region, the hand gesture
    // owns the tap candidate so capture changes cannot lose or duplicate clicks.
    public sealed class XRNearClickable:Clickable
    {
        bool committed,scrollTap,contactPending,contactLatched;
        int contactPointer;float pendingSince;IVisualElementScheduledItem contactTick;
        public Func<int,float?> ContactDepth;
        public Action BeforePress;
        public bool PhysicalContactActive=>(contactLatched||contactPending)&&(ContactDepth==null||ContactDepth(contactPointer).HasValue);
        public Func<int,float?> ReleaseDepth;
        public XRNearClickable(Action action):base(action){}
        protected override void ProcessDownEvent(EventBase evt,Vector2 position,int pointerId)
        {
            if(XRToolkitScrollGesture.IsScrolling(pointerId)){evt.StopImmediatePropagation();return;}
            BeforePress?.Invoke();
            base.ProcessDownEvent(evt,position,pointerId);
            scrollTap=pointerId>=PointerId.trackedPointerIdBase&&target.GetFirstAncestorOfType<ScrollView>()!=null;
            if(scrollTap)XRToolkitScrollGesture.TapCandidate(pointerId,CommitScrollTap,target);
            committed=active&&pointerId>=PointerId.trackedPointerIdBase&&!scrollTap;
            if(committed)
            {
                if(ContactDepth==null)Invoke(evt);
                else
                {
                    contactPointer=pointerId;
                    if(!contactLatched){contactPending=true;pendingSince=Time.unscaledTime;}
                    if(contactTick==null)contactTick=target.schedule.Execute(CheckContact).Every(10);
                    else contactTick.Resume();
                    CheckContact();
                }
            }
        }
        void CheckContact()
        {
            // Command acknowledgement can briefly disable a button and change
            // its meaning. Keep the physical contact latched across that interval.
            if(contactLatched)
            {var release=ReleaseDepth?.Invoke(contactPointer)??ContactDepth?.Invoke(contactPointer);if(!release.HasValue||release.Value>=.025f)EndContact();return;}
            var distance=target?.panel!=null&&target.enabledInHierarchy?ContactDepth?.Invoke(contactPointer):null;
            if(!distance.HasValue){EndContact();return;}
            if(!contactPending||Time.unscaledTime-pendingSince>1.2f){EndContact();return;}
            if(distance.Value<=.008f&&distance.Value>=-.055f)
            {contactPending=false;contactLatched=true;Invoke(null);}
        }
        void EndContact(){contactPending=contactLatched=false;contactTick?.Pause();}
        void CommitScrollTap(){if(target?.panel!=null&&target.enabledInHierarchy)Invoke(null);}
        public void CancelForScroll(EventBase evt,int pointerId)
        {committed=scrollTap=false;base.ProcessCancelEvent(evt,pointerId);}
        protected override void ProcessUpEvent(EventBase evt,Vector2 position,int pointerId)
        {
            if(XRToolkitScrollGesture.IsScrolling(pointerId)){ProcessCancelEvent(evt,pointerId);return;}
            bool handled=committed||scrollTap;
            if(scrollTap)XRToolkitScrollGesture.QueueTap(pointerId,CommitScrollTap,target);
            committed=scrollTap=false;
            if(handled)base.ProcessCancelEvent(evt,pointerId);else base.ProcessUpEvent(evt,position,pointerId);
        }
        protected override void ProcessCancelEvent(EventBase evt,int pointerId)
        {committed=scrollTap=false;base.ProcessCancelEvent(evt,pointerId);}
    }
}
