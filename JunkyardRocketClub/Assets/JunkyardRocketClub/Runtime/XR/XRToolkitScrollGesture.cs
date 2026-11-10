using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // XRI's press threshold can pulse while a hand sweeps across a panel. Once
    // scrolling starts, this hand owns the gesture until it physically lifts.
    public sealed class XRToolkitScrollGesture
    {
        const float LiftDistance=.025f,DragThreshold=22,TapSlop=14;
        static readonly Dictionary<int,XRToolkitScrollGesture> owners=new(),contacts=new();
        readonly ScrollView scroll;readonly VisualElement documentRoot;readonly Transform plane;
        readonly Func<int,XRPokeInteractor> resolveHand;readonly Func<XRPokeInteractor,bool> tracked;readonly Func<bool> available;
        int pointer=-1;Vector2 start;float pendingAt,lastMovementAt,lastMotionY,initialOffset,desired,lastApplied,smoothVelocity,swipeVelocity,previousDesired;
        Action pendingTap;VisualElement tapTarget;float deepestContact,contactStartedAt;Button pressedButton;VisualElement capturedTarget;XRPokeInteractor finger;bool dragging,settling,nativePressed,contacted,scrollIntent;
        public bool Attached=>scroll.panel!=null;public bool Dragging=>dragging;
        public int Starts,Moves,Ends;public Vector2 LastDelta;public float MaximumOffset;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){owners.Clear();contacts.Clear();}
        public static bool IsScrolling(int id)=>owners.TryGetValue(id,out var owner)&&owner.dragging;
        public static bool OwnsHand(XRPokeInteractor finger)
        {foreach(var owner in owners.Values)if(owner.dragging&&owner.finger==finger)return true;return false;}
        public static void TapCandidate(int id,Action action,VisualElement hitTarget=null)
        {
            if(!contacts.TryGetValue(id,out var contact)||contact.dragging||contact.scrollIntent)return;
            if(contact.contacted&&contact.tapTarget!=null&&hitTarget!=null&&contact.tapTarget!=hitTarget)return;
            contact.tapTarget=hitTarget??contact.pressedButton;contact.pendingTap=action;contact.pendingAt=Time.unscaledTime;
        }
        public static bool QueueTap(int id,Action action,VisualElement hitTarget=null)
        {
            if(!contacts.TryGetValue(id,out var contact))return false;
            if(contact.dragging||contact.scrollIntent||!contact.HandValid)return true;
            if(contact.tapTarget!=null&&hitTarget!=null&&contact.tapTarget!=hitTarget)return true;
            contact.tapTarget=hitTarget??contact.tapTarget??contact.pressedButton;contact.pendingTap=action;contact.pendingAt=Time.unscaledTime;contact.nativePressed=false;return true;
        }
        public static bool BlockPress(int id)
        {
            if(!owners.TryGetValue(id,out var owner)||!owner.dragging)return false;
            if(!owner.HandValid||owner.Distance>LiftDistance||(!owner.nativePressed&&Time.unscaledTime-owner.lastMovementAt>.15f)){owner.Finish(false);return false;}
            owner.nativePressed=true;
            if(!owner.scroll.HasPointerCapture(id))owner.scroll.CapturePointer(id);return true;
        }
        public XRToolkitScrollGesture(ScrollView view,VisualElement root,Transform frame,Func<int,XRPokeInteractor> hand,Func<XRPokeInteractor,bool> isTracked,Func<bool> isAvailable)
        {
            scroll=view;documentRoot=root;plane=frame;resolveHand=hand;tracked=isTracked;available=isAvailable;scroll.userData=this;desired=lastApplied=scroll.scrollOffset.y;
            scroll.RegisterCallback<PointerDownEvent>(Down,TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCaptureEvent>(e=>{if(e.pointerId==pointer&&e.target is VisualElement owner)Bind(owner);});
            scroll.RegisterCallback<PointerUpEvent>(Up,TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCancelEvent>(e=>{if(e.pointerId==pointer&&!HandValid)Cancel();});
            scroll.RegisterCallback<PointerCaptureOutEvent>(e=>{if(e.pointerId==pointer&&!dragging&&!HandValid&&e.target==scroll)Cancel();});
            scroll.RegisterCallback<DetachFromPanelEvent>(_=>Cancel());
        }
        bool HandValid=>finger&&finger.isActiveAndEnabled&&tracked(finger)&&available();
        Vector3 FingerPoint=>finger.GetAttachTransform(null).position;
        float Distance=>Vector3.Dot(FingerPoint-plane.position,-plane.forward);
        Vector2 HandPixels(){var p=plane.InverseTransformPoint(FingerPoint);return new Vector2(p.x*500,-p.y*500);}
        Vector2 Pixels(Vector3 eventPoint)=>documentRoot.worldTransform.inverse.MultiplyPoint3x4(eventPoint);
        static bool WantsDrag(Vector2 delta)=>Mathf.Abs(delta.y)>DragThreshold&&Mathf.Abs(delta.y)>Mathf.Abs(delta.x)*.75f;
        void Trace(string phase)=>XRUITouchTrace.Write(phase+" pointer="+pointer+" target="+pressedButton?.name+" drag="+dragging+" contact="+contacted+" delta="+LastDelta+" depth="+(HandValid?Distance:0).ToString("F3"));
        void Down(PointerDownEvent e)
        {
            if(e.pointerId<PointerId.trackedPointerIdBase)return;
            if(pointer==e.pointerId){nativePressed=true;if(!dragging)pendingTap=null;return;}if(pointer>=0)return;
            var target=e.target as VisualElement;if(target==null||scroll.verticalScroller.Contains(target))return;
            if((target as ScrollView??target.GetFirstAncestorOfType<ScrollView>())!=scroll)return;
            for(var p=target;p!=null&&p!=scroll;p=p.parent)if(p is Slider)return;
            finger=resolveHand(e.pointerId);nativePressed=true;lastMovementAt=Time.unscaledTime;lastMotionY=0;Starts++;pointer=e.pointerId;contacts[pointer]=this;pendingTap=null;tapTarget=null;contacted=scrollIntent=false;contactStartedAt=Time.unscaledTime;start=HandValid?HandPixels():Pixels(e.position);
            desired=initialOffset=previousDesired=lastApplied=scroll.scrollOffset.y;smoothVelocity=swipeVelocity=0;settling=false;
            pressedButton=target as Button??target.GetFirstAncestorOfType<Button>();dragging=false;Bind(target);EnsureContact();Trace("down");
        }
        bool EnsureContact()
        {
            if(!contacted&&HandValid&&Distance<=.008f&&Distance>=-.055f)
            {
                contacted=true;deepestContact=Distance;start=HandPixels();desired=initialOffset=previousDesired=lastApplied=scroll.scrollOffset.y;lastMotionY=0;lastMovementAt=Time.unscaledTime;
            }
            return contacted;
        }
        bool TapInside()
        {
            if(tapTarget==null||tapTarget.panel==null||!tapTarget.enabledInHierarchy)return false;
            var at=HandPixels()+new Vector2(documentRoot.layout.width*.5f,documentRoot.layout.height*.5f);
            return tapTarget.ContainsPoint(documentRoot.ChangeCoordinatesTo(tapTarget,at))&&scroll.contentViewport.ContainsPoint(documentRoot.ChangeCoordinatesTo(scroll.contentViewport,at));
        }
        void Bind(VisualElement element)
        {
            if(capturedTarget==element)return;Unbind();capturedTarget=element;
            capturedTarget.RegisterCallback<PointerMoveEvent>(Move);capturedTarget.RegisterCallback<PointerUpEvent>(Up);
        }
        void Unbind()
        {if(capturedTarget==null)return;capturedTarget.UnregisterCallback<PointerMoveEvent>(Move);capturedTarget.UnregisterCallback<PointerUpEvent>(Up);capturedTarget=null;}
        void BeginDrag(EventBase e)
        {
            if(dragging)return;pendingTap=null;if(e!=null&&pressedButton?.clickable is XRNearClickable click)click.CancelForScroll(e,pointer);
            dragging=true;Trace("drag");owners[pointer]=this;Bind(scroll);scroll.CapturePointer(pointer);
        }
        void Move(PointerMoveEvent e)
        {
            if(e.pointerId!=pointer)return;Moves++;EnsureContact();
            var point=HandValid?HandPixels():Pixels(e.position);var delta=point-start;
            if(!float.IsFinite(delta.x)||!float.IsFinite(delta.y)||delta.sqrMagnitude>4000000)return;
            LastDelta=delta;if(!dragging&&contacted&&Range>2&&WantsDrag(delta))BeginDrag(e);
            if(dragging)e.StopImmediatePropagation();
        }
        void Up(PointerUpEvent e)
        {
            if(e.pointerId!=pointer)return;EnsureContact();nativePressed=false;pendingAt=Time.unscaledTime;
            // Account for a fast swipe whose XRI release arrives before the next Update.
            if(!dragging&&contacted&&Range>2&&HandValid&&WantsDrag(HandPixels()-start))BeginDrag(e);
            if(dragging)e.StopImmediatePropagation();
        }
        public void Tick(float dt)
        {
            if(!Attached||!available()){Cancel();return;}dt=Mathf.Min(dt,.05f);
            if(!dragging&&pointer>=0)
            {
                if(!HandValid){Cancel();return;}
                EnsureContact();var delta=HandPixels()-start;
                // Horizontal hand jitter is not a vertical scroll. Retain one tap
                // target, and cancel intent before a slowly starting swipe can click.
                if(contacted)
                {
                    deepestContact=Mathf.Min(deepestContact,Distance);
                    if(Mathf.Abs(delta.y-lastMotionY)>3){lastMovementAt=Time.unscaledTime;lastMotionY=delta.y;}
                    if(Range>2&&Mathf.Abs(delta.y)>TapSlop&&Mathf.Abs(delta.y)>Mathf.Abs(delta.x)*.75f)scrollIntent=true;
                    if(scrollIntent||Mathf.Abs(delta.x)>DragThreshold*2)pendingTap=null;
                }
                if(contacted&&Range>2&&WantsDrag(delta))BeginDrag(null);
                bool lifted=contacted&&!scrollIntent&&Distance>=.009f&&Distance-deepestContact>=.003f;
                if(!dragging&&scrollIntent&&!nativePressed&&Time.unscaledTime-lastMovementAt>.20f){Finish(false);return;}
                if(!dragging&&(lifted||contacted&&(Distance<-.055f||Distance>LiftDistance)||!contacted&&(!nativePressed&&Distance>.06f||Time.unscaledTime-contactStartedAt>1.2f)))
                {var action=contacted&&TapInside()?pendingTap:null;Trace(action!=null?"tap":"empty-release");Finish(false);action?.Invoke();return;}
            }
            if(dragging)
            {
                if(!HandValid){Finish(false);return;}
                if(Distance>LiftDistance||Distance<-.055f){Finish(true);}
                else
                {
                    var delta=HandPixels()-start;LastDelta=delta;if(Mathf.Abs(delta.y-lastMotionY)>3){lastMovementAt=Time.unscaledTime;lastMotionY=delta.y;}
                    if(!nativePressed&&Time.unscaledTime-lastMovementAt>.20f){Finish(true);return;}float max=Range;
                    desired=Mathf.Clamp(initialOffset-delta.y*1.2f,0,max);
                    float velocity=(desired-previousDesired)/Mathf.Max(.001f,dt);
                    swipeVelocity=Mathf.Lerp(swipeVelocity,Mathf.Clamp(velocity,-2200,2200),1-Mathf.Exp(-20*dt));previousDesired=desired;
                    if(!scroll.HasPointerCapture(pointer))scroll.CapturePointer(pointer);
                }
            }
            if(!dragging)
            {
                // A programmatic ScrollTo or a scrollbar gesture takes precedence.
                if(Mathf.Abs(scroll.scrollOffset.y-lastApplied)>.1f){desired=lastApplied=scroll.scrollOffset.y;swipeVelocity=smoothVelocity=0;settling=false;}
                if(settling)
                {
                    desired=Mathf.Clamp(desired+swipeVelocity*dt,0,Range);swipeVelocity*=Mathf.Exp(-9*dt);
                    if(desired<=0||desired>=Range)swipeVelocity=0;
                }
            }
            if(!dragging&&!settling)return;
            float next=Mathf.SmoothDamp(scroll.scrollOffset.y,desired,ref smoothVelocity,dragging?.035f:.055f,Mathf.Infinity,dt);
            if(!dragging&&Mathf.Abs(swipeVelocity)<6&&Mathf.Abs(desired-next)<.1f){next=desired;settling=false;}
            scroll.scrollOffset=new Vector2(0,Mathf.Clamp(next,0,Range));lastApplied=scroll.scrollOffset.y;MaximumOffset=Mathf.Max(MaximumOffset,lastApplied);
        }
        float Range=>Mathf.Max(0,scroll.contentContainer.layout.height-scroll.contentViewport.layout.height);
        void Finish(bool inertia)
        {
            if(pointer>=0)Trace("finish");if(dragging)Ends++;int id=pointer;if(owners.TryGetValue(id,out var owner)&&owner==this)owners.Remove(id);if(contacts.TryGetValue(id,out var contact)&&contact==this)contacts.Remove(id);pendingTap=null;tapTarget=null;pointer=-1;nativePressed=false;dragging=scrollIntent=false;pressedButton=null;finger=null;Unbind();
            settling=inertia;if(!inertia)swipeVelocity=smoothVelocity=0;
            if(id>=0&&scroll.HasPointerCapture(id))scroll.ReleasePointer(id);
        }
        void Cancel(){Finish(false);settling=false;}
    }
}
