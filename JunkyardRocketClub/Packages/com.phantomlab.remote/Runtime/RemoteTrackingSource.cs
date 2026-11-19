using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.InputSystem.Controls;

namespace PhantomLab.Remote
{
    public interface IRemoteTrackingSource : IDisposable
    {
        bool TryViews(out Pose left,out Matrix4x4 leftProjection,out Pose right,out Matrix4x4 rightProjection,out Vector2Int size,out float refresh);
        bool TryCapabilities(bool optical,out RemoteCapabilities capabilities);
        RemoteTracking Capture();
    }
    public sealed class RemoteTrackingSource : IRemoteTrackingSource
    {
        readonly Camera camera;
        readonly Transform origin;
        readonly List<XRDisplaySubsystem> displays=new List<XRDisplaySubsystem>();
        readonly List<XRHandSubsystem> hands=new List<XRHandSubsystem>();
        readonly List<XRInputSubsystem> inputs=new List<XRInputSubsystem>();
        readonly List<UnityEngine.XR.InputDevice> handDevices=new List<UnityEngine.XR.InputDevice>();
        static readonly string[] PinchAxes={"pinchValue","pinchStrengthIndex","trigger"},PinchButtons={"pinchTouched","indexPressed","TriggerButton","triggerPressed"};
        static readonly string[] GraspAxes={"graspValue","grip"},GraspButtons={"graspFirm","GripButton","gripPressed"};
        uint sequence,originVersion=1;
        public RemoteTrackingSource(Camera camera,Transform origin)
        {
            this.camera=camera;this.origin=origin;
            SubsystemManager.GetSubsystems(inputs);foreach(var input in inputs)input.trackingOriginUpdated+=OriginChanged;
        }
        void OriginChanged(XRInputSubsystem input)=>originVersion++;
        public void Dispose(){foreach(var input in inputs)input.trackingOriginUpdated-=OriginChanged;}
        public bool TryViews(out Pose left,out Matrix4x4 leftProjection,out Pose right,out Matrix4x4 rightProjection,out Vector2Int size,out float refresh)
        {
            left=right=Pose.identity;leftProjection=rightProjection=Matrix4x4.identity;size=Vector2Int.zero;refresh=60;
            SubsystemManager.GetSubsystems(displays);int count=0;
            foreach(var display in displays)
            {
                if(!display.running)continue;
                for(int p=0;p<display.GetRenderPassCount();p++)
                {
                    display.GetRenderPass(p,out var pass);
                    for(int eye=0;eye<pass.GetRenderParameterCount()&&count<2;eye++)
                    {
                        pass.GetRenderParameter(camera,eye,out var parameter);
                        if(!RemoteWire.ValidProjection(parameter.projection))return false;
                        var world=parameter.view.inverse;
                        var pose=new Pose(origin.InverseTransformPoint(world.GetColumn(3)),Quaternion.Inverse(origin.rotation)*Quaternion.LookRotation(-world.GetColumn(2),world.GetColumn(1)));
                        if(count++==0){left=pose;leftProjection=parameter.projection;}else{right=pose;rightProjection=parameter.projection;}
                        // XRRenderParameter.viewport is normalized, as in SRP's XRSystem.CreateXRView.
                        // Rounding it directly advertised 1 x 1 and failed capabilities on Rokid.
                        size=Vector2Int.Max(size,EyePixelSize(parameter.viewport,pass.renderTargetDesc.width,pass.renderTargetDesc.height));
                    }
                }
                if(count==2){if(display.TryGetDisplayRefreshRate(out var rate)&&rate>=30)refresh=rate;return true;}
            }
            return false;
        }
        public static Vector2Int EyePixelSize(Rect viewport,int targetWidth,int targetHeight)=>
            new Vector2Int(Mathf.RoundToInt(viewport.width*targetWidth),Mathf.RoundToInt(viewport.height*targetHeight));
        Pose InTracking(Transform t)=>new Pose(origin.InverseTransformPoint(t.position),Quaternion.Inverse(origin.rotation)*t.rotation);
        public bool TryCapabilities(bool optical,out RemoteCapabilities caps)
        {
            caps=null;
            if(!TryViews(out var left,out var lp,out var right,out var rp,out var size,out float refresh))return false;
            var head=InTracking(camera.transform);
            Pose Relative(Pose eye)=>new Pose(Quaternion.Inverse(head.rotation)*(eye.position-head.position),Quaternion.Inverse(head.rotation)*eye.rotation);
            caps=new RemoteCapabilities{device=SystemInfo.deviceModel,eyeWidth=size.x,eyeHeight=size.y,refreshRate=refresh,opticalSeeThrough=optical,
                leftEye=Relative(left),rightEye=Relative(right),leftProjection=lp,rightProjection=rp};
            RemoteCodecSupport.ReadDecoderLimits(caps);caps.Validate();return true;
        }
        public RemoteTracking Capture()
        {
            var t=new RemoteTracking{sequence=++sequence,origin=originVersion,clientTime=Time.realtimeSinceStartupAsDouble,head=InTracking(camera.transform)};
            var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);
            t.headTracked=head.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&tracked;
            var inputHead=UnityEngine.InputSystem.InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRHMD>();
            if(!t.headTracked&&inputHead!=null)t.headTracked=inputHead.enabled&&inputHead.isTracked.isPressed&&(inputHead.trackingState.ReadValue()&3)==3;
            t.headTracked&=Application.isFocused;
            CaptureController(XRNode.LeftHand,t.left);CaptureController(XRNode.RightHand,t.right);
            SubsystemManager.GetSubsystems(hands);
            foreach(var subsystem in hands)
            {
                if(!subsystem.running||subsystem is RemoteHandSubsystem)continue;
                // Providers can expose one hand each. An idle provider must not
                // hide a tracked hand belonging to a later running subsystem.
                if(!t.left.tracked||t.left.controller||t.left.jointMask==0)if(ValidHand(subsystem.leftHand))CaptureHand(subsystem.leftHand,subsystem.leftHandCommonGestures,t.left);
                if(!t.right.tracked||t.right.controller||t.right.jointMask==0)if(ValidHand(subsystem.rightHand))CaptureHand(subsystem.rightHand,subsystem.rightHandCommonGestures,t.right);
            }
            return t;
        }
        static void CaptureController(XRNode node,RemoteHand h)
        {
            var device=InputDevices.GetDeviceAtXRNode(node);
            if((device.characteristics&InputDeviceCharacteristics.HandTracking)!=0)return;
            h.tracked=device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&tracked;
            if(!h.tracked)return;
            device.TryGetFeatureValue(CommonUsages.devicePosition,out var pos);device.TryGetFeatureValue(CommonUsages.deviceRotation,out var rot);
            h.grip=new Pose(pos,rot);h.aim=h.grip;h.controller=true;
            if(!device.TryGetFeatureValue(CommonUsages.trigger,out h.trigger)&&device.TryGetFeatureValue(CommonUsages.triggerButton,out bool trigger))h.trigger=trigger?1:0;
            if(!device.TryGetFeatureValue(CommonUsages.grip,out h.squeeze)&&device.TryGetFeatureValue(CommonUsages.gripButton,out bool grip))h.squeeze=grip?1:0;
            device.TryGetFeatureValue(CommonUsages.primary2DAxis,out h.stick);
            if(device.TryGetFeatureValue(CommonUsages.primaryButton,out bool primary)&&primary)h.buttons|=1;
            if(device.TryGetFeatureValue(CommonUsages.secondaryButton,out bool secondary)&&secondary)h.buttons|=2;
            if(device.TryGetFeatureValue(CommonUsages.menuButton,out bool menu)&&menu)h.buttons|=4;
            if(device.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out bool click)&&click)h.buttons|=8;
        }
        static bool ValidHand(XRHand hand)=>hand.isTracked&&hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out _);
        void CaptureHand(XRHand source,XRCommonHandGestures gestures,RemoteHand h)
        {
            h.tracked=true;h.controller=false;h.grip=source.rootPose;h.aim=h.grip;h.buttons=0;h.stick=Vector2.zero;h.trigger=h.squeeze=0;
            for(int i=0;i<26;i++)
            {
                var joint=source.GetJoint(XRHandJointIDUtility.FromIndex(i));
                if(!joint.TryGetPose(out var pose))continue;
                h.jointMask|=1u<<i;h.joints[i]=pose;if(joint.TryGetRadius(out var radius))h.radii[i]=Mathf.Clamp(radius,0,.1f);
                if((joint.trackingState&XRHandJointTrackingState.HighFidelityPose)!=0)h.jointTrackingMask|=1u<<i;
            }
            var thumb=source.GetJoint(XRHandJointID.ThumbTip);var index=source.GetJoint(XRHandJointID.IndexTip);
            if(thumb.TryGetPose(out var tp)&&index.TryGetPose(out var ip))h.trigger=1-Mathf.InverseLerp(.015f,.065f,Vector3.Distance(tp.position,ip.position));
            if(source.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out var middle)&&source.GetJoint(XRHandJointID.Palm).TryGetPose(out var palm))
                h.squeeze=1-Mathf.InverseLerp(.035f,.11f,Vector3.Distance(middle.position,palm.position));
            bool pinch=false,grasp=false,aim=false;
            if(gestures!=null)
            {
                if(gestures.TryGetPinchValue(out var value)){h.trigger=Mathf.Clamp01(value);pinch=true;}
                if(gestures.TryGetPinchTouchedState(out var pressed)){h.trigger=pressed?Mathf.Max(.51f,h.trigger):Mathf.Min(.49f,h.trigger);pinch=true;}
                if(gestures.TryGetGraspValue(out value)){h.squeeze=Mathf.Clamp01(value);grasp=true;}
                if(gestures.TryGetGraspFirmState(out pressed)){h.squeeze=pressed?Mathf.Max(.51f,h.squeeze):Mathf.Min(.49f,h.squeeze);grasp=true;}
                if(gestures.GetAimPoseIsTracked()&&gestures.TryGetAimPose(out var pose)&&RemoteWire.ValidPose(pose)){h.aim=pose;aim=true;}
            }
            // Rokid's RokiHandTracking is an OpenXRDevice, not an XRController.
            // Its actions are binary TriggerButton/GripButton and devicePose.
            // Enumerate hand-tracking devices rather than assuming XRController.
            var side=source.handedness==Handedness.Left?UnityEngine.InputSystem.CommonUsages.LeftHand:UnityEngine.InputSystem.CommonUsages.RightHand;
            foreach(var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                bool correctSide=false;foreach(var usage in device.usages)if(usage==side){correctSide=true;break;}
                if(!device.enabled||device is RemoteController||device is XRHandDevice||!correctSide)continue;
                bool hand=device.TryGetChildControl<AxisControl>("pinchValue")!=null||device.TryGetChildControl<AxisControl>("pinchStrengthIndex")!=null||device.TryGetChildControl<ButtonControl>("TriggerButton")!=null;
                if(!hand)continue;
                string posePath=device.TryGetChildControl<Vector3Control>("pointerPosition")!=null?"pointer":device.TryGetChildControl<Vector3Control>("aimPosition")!=null?"aim":"devicePose";
                var rootTracked=device.TryGetChildControl<ButtonControl>("isTracked");
                var poseTracked=device.TryGetChildControl<ButtonControl>(posePath+"/isTracked")??device.TryGetChildControl<ButtonControl>(posePath+"IsTracked");
                // Some Rokid layouts expose only buttons. In that case the
                // matching, currently tracked skeleton is the tracking authority.
                bool tracked=rootTracked==null&&poseTracked==null||rootTracked?.isPressed==true||poseTracked?.isPressed==true;
                if(!tracked)continue;
                if(!pinch&&Scalar(device,PinchAxes,PinchButtons,out var value)){h.trigger=value;pinch=true;}
                if(!grasp&&Scalar(device,GraspAxes,GraspButtons,out value)){h.squeeze=value;grasp=true;}
                if(!aim&&TryAim(device,posePath,out var pose)){h.aim=pose;aim=true;}
            }
            // Older XR backends expose only the legacy feature usages.
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HandTracking|(source.handedness==Handedness.Left?InputDeviceCharacteristics.Left:InputDeviceCharacteristics.Right),handDevices);
            foreach(var device in handDevices)
            {
                if(device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked)continue;
                if(!pinch){if(device.TryGetFeatureValue(CommonUsages.triggerButton,out bool pressed)){h.trigger=pressed?1:0;pinch=true;}else if(device.TryGetFeatureValue(CommonUsages.trigger,out float value)){h.trigger=Mathf.Clamp01(value);pinch=true;}}
                if(!grasp){if(device.TryGetFeatureValue(CommonUsages.gripButton,out bool pressed)){h.squeeze=pressed?1:0;grasp=true;}else if(device.TryGetFeatureValue(CommonUsages.grip,out float value)){h.squeeze=Mathf.Clamp01(value);grasp=true;}}
                if(!aim&&device.TryGetFeatureValue(CommonUsages.devicePosition,out var position)&&device.TryGetFeatureValue(CommonUsages.deviceRotation,out var rotation)){var pose=new Pose(position,rotation);if(RemoteWire.ValidPose(pose)){h.aim=pose;aim=true;}}
            }
        }
        static bool Scalar(UnityEngine.InputSystem.InputDevice device,string[] axes,string[] buttons,out float value)
        {
            bool available=false;value=0;
            foreach(var name in axes){var axis=device.TryGetChildControl<AxisControl>(name);if(axis==null)continue;var sample=axis.ReadValue();if(!float.IsFinite(sample))continue;value=Mathf.Clamp01(sample);available=true;break;}
            foreach(var name in buttons){var button=device.TryGetChildControl<ButtonControl>(name);if(button==null)continue;value=available?(button.isPressed?Mathf.Max(.51f,value):Mathf.Min(.49f,value)):(button.isPressed?1:0);return true;}
            return available;
        }
        static bool TryAim(UnityEngine.InputSystem.InputDevice device,string path,out Pose pose)
        {
            var position=device.TryGetChildControl<Vector3Control>(path+"/position")??device.TryGetChildControl<Vector3Control>(path+"Position");
            var rotation=device.TryGetChildControl<QuaternionControl>(path+"/rotation")??device.TryGetChildControl<QuaternionControl>(path+"Rotation");
            if(position==null||rotation==null){position=device.TryGetChildControl<Vector3Control>("devicePosition");rotation=device.TryGetChildControl<QuaternionControl>("deviceRotation");}
            pose=position!=null&&rotation!=null?new Pose(position.ReadValue(),rotation.ReadValue()):Pose.identity;
            return position!=null&&rotation!=null&&RemoteWire.ValidPose(pose);
        }
    }
}
