using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.ProviderImplementation;
using UnityEngine.XR.Hands.Configuration;

namespace PhantomLab.Remote
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RemoteControllerState : IInputStateTypeInfo
    {
        public FourCC format=>new FourCC('R','M','C','T');
        [InputControl(layout="Button",name="isTracked")] public float tracked;
        [InputControl(layout="Integer",name="trackingState")] public uint tracking;
        [InputControl(name="devicePosition",layout="Vector3")] public Vector3 position;
        [InputControl(name="deviceRotation",layout="Quaternion")] public Quaternion rotation;
        [InputControl(name="pointerPosition",layout="Vector3")] public Vector3 aimPosition;
        [InputControl(name="pointerRotation",layout="Quaternion")] public Quaternion aimRotation;
        [InputControl(layout="Axis",name="trigger",aliases=new[]{"select","pinchValue","pointerActivateValue"})]
        [InputControl(layout="Button",name="triggerPressed",aliases=new[]{"selectPressed","pinchTouched","pointerActivated"})] public float trigger;
        [InputControl(layout="Axis",name="grip",aliases=new[]{"graspValue"})]
        [InputControl(layout="Button",name="gripPressed",aliases=new[]{"graspFirm"})] public float grip;
        [InputControl(layout="Vector2",name="primary2DAxis",aliases=new[]{"thumbstick"})] public Vector2 stick;
        [InputControl(layout="Button",name="primaryButton",bit=0)]
        [InputControl(layout="Button",name="secondaryButton",bit=1)]
        [InputControl(layout="Button",name="menu",bit=2)]
        [InputControl(layout="Button",name="primary2DAxisClick",bit=3)] public uint buttons;
    }
    [InputControlLayout(stateType=typeof(RemoteControllerState),displayName="XR Remote Controller",commonUsages=new[]{"LeftHand","RightHand"})]
    public sealed class RemoteController : XRControllerWithRumble
    {
        public AxisControl trigger {get;private set;}
        public ButtonControl triggerPressed {get;private set;}
        protected override void FinishSetup(){base.FinishSetup();trigger=GetChildControl<AxisControl>("trigger");triggerPressed=GetChildControl<ButtonControl>("triggerPressed");}
    }
    public sealed class RemoteInput : IDisposable
    {
        readonly XRHMD head;
        RemoteController left,right;
        readonly RemoteHandSubsystem hands;
        readonly XRHandProviderUtility.SubsystemUpdater handUpdater;
        bool leftHandWasTracked,rightHandWasTracked;
        public RemoteInput()
        {
            if(XRHandDevice.leftHand!=null||XRHandDevice.rightHand!=null)throw new InvalidOperationException("The Remote host requires exclusive ownership of XR hand input. Stop local XR tracking before hosting.");
            InputSystem.RegisterLayout<RemoteController>();
            head=InputSystem.AddDevice<XRHMD>("XR Remote Head");
            hands=RemoteHandSubsystem.CreateRemote();hands.UpdateHandsConfiguration(new XRHandSubsystemConfiguration{xrHandDevicePoseSource=XRHandDevicePoseSource.CommonGestures});hands.Start();
            handUpdater=new XRHandProviderUtility.SubsystemUpdater(hands);handUpdater.Start();
        }
        public void Apply(RemoteTracking t)
        {
            InputSystem.QueueDeltaStateEvent(head.isTracked,(byte)(t.headTracked?1:0));
            InputSystem.QueueDeltaStateEvent(head.trackingState,t.headTracked?3:0);
            InputSystem.QueueDeltaStateEvent(head.devicePosition,t.head.position);InputSystem.QueueDeltaStateEvent(head.deviceRotation,t.head.rotation);
            InputSystem.QueueDeltaStateEvent(head.centerEyePosition,t.head.position);InputSystem.QueueDeltaStateEvent(head.centerEyeRotation,t.head.rotation);
            void Hand(ref RemoteController d,RemoteHand h,InternedString usage,string name)
            {
                // XRI prioritizes controller presence over hand tracking, even
                // for an untracked controller. Never create placeholder devices.
                if(!h.tracked||!h.controller){if(d!=null&&d.added)InputSystem.RemoveDevice(d);d=null;return;}
                if(d==null){d=InputSystem.AddDevice<RemoteController>(name);InputSystem.SetDeviceUsage(d,usage);}
                InputSystem.QueueStateEvent(d,new RemoteControllerState{tracked=1f,tracking=3u,
                position=h.grip.position,rotation=h.grip.rotation,aimPosition=h.aim.position,aimRotation=h.aim.rotation,
                trigger=h.trigger,grip=h.squeeze,stick=h.stick,buttons=h.buttons});
            }
            Hand(ref left,t.left,UnityEngine.InputSystem.CommonUsages.LeftHand,"XR Remote Left");Hand(ref right,t.right,UnityEngine.InputSystem.CommonUsages.RightHand,"XR Remote Right");hands.Submit(t);hands.TryUpdateHands(XRHandSubsystem.UpdateType.Dynamic);
            // XR Hands marks lost poses untracked but can retain gesture values.
            // Cancel pressed actions on the transition so a lost pinch cannot hold a grab.
            bool leftTracked=t.left.tracked&&!t.left.controller&&t.left.jointMask!=0;
            bool rightTracked=t.right.tracked&&!t.right.controller&&t.right.jointMask!=0;
            if(leftHandWasTracked&&!leftTracked&&XRHandDevice.leftHand!=null)CancelHand(XRHandDevice.leftHand);
            if(rightHandWasTracked&&!rightTracked&&XRHandDevice.rightHand!=null)CancelHand(XRHandDevice.rightHand);
            leftHandWasTracked=leftTracked;rightHandWasTracked=rightTracked;
        }
        static void CancelHand(XRHandDevice device)
        {
            InputSystem.ResetDevice(device,alsoResetDontResetControls:true);
            // Hands may already have queued a final untracked state containing
            // the previous pinch value. Append an explicit released snapshot.
            using(var reset=StateEvent.From(device,out var eventPtr))
            {
                foreach(var control in new AxisControl[]{device.isTracked,device.gripIsTracked,device.pokeIsTracked,device.pinchIsTracked,device.aimIsTracked,device.wristIsTracked,
                    device.pinchValue,device.pinchTouched,device.pinchReady,device.graspValue,device.graspFirm,device.graspReady,device.aimActivateValue,device.aimActivated,device.aimActivateReady})
                    control.WriteValueIntoEvent(0f,eventPtr);
                foreach(var control in new[]{device.trackingState,device.gripTrackingState,device.pokeTrackingState,device.pinchTrackingState,device.aimTrackingState,device.wristTrackingState})
                    control.WriteValueIntoEvent(0,eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }
        public void Release()
        {
            Apply(new RemoteTracking());hands.Submit(null);hands.TryUpdateHands(XRHandSubsystem.UpdateType.Dynamic);
        }
        public void BeforeRender()=>hands.TryUpdateHands(XRHandSubsystem.UpdateType.BeforeRender);
        public void Dispose()
        {
            Release();handUpdater.Destroy();hands.Stop();hands.Destroy();
            if(head.added)InputSystem.RemoveDevice(head);if(left!=null&&left.added)InputSystem.RemoveDevice(left);if(right!=null&&right.added)InputSystem.RemoveDevice(right);
        }
    }
}
