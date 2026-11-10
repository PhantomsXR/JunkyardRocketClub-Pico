#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string CameraArmed="JRC.XR.CameraOwnershipValidation";
        [Serializable]sealed class CameraSnapshot
        {
            public Vector3 originPosition,originScale,cameraPosition,offsetPosition;
            public Quaternion originRotation,cameraRotation;
            public string parentPath;public float fov,height;public int mode;public bool driverEnabled;
        }
        [Serializable]sealed class CameraReport
        {public bool passed,buildRun,headsetValidated;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        static string ParentPath(Transform t)=>t?ParentPath(t.parent)+"/"+t.name:"";
        [InitializeOnLoadMethod]static void RegisterCameraValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(CameraArmed,false)){SessionState.SetBool(CameraArmed,false);EditorApplication.delayCall+=RunCameraValidation;}};}
        static void ValidateCameraOwnership(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before checking authored camera ownership.");
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();
            if(!boot||!boot.xrTabletop||!boot.tabletopRigInstance)throw new InvalidOperationException("Open the authored XR scene with a native Origin first.");
            var origin=boot.tabletopRigInstance;var view=origin.Camera;var driver=view.GetComponent<TrackedPoseDriver>();
            var snapshot=new CameraSnapshot{originPosition=origin.transform.position,originRotation=origin.transform.rotation,originScale=origin.transform.lossyScale,parentPath=ParentPath(origin.transform.parent),cameraPosition=view.transform.localPosition,cameraRotation=view.transform.localRotation,fov=view.fieldOfView,offsetPosition=origin.CameraFloorOffsetObject.transform.localPosition,height=origin.CameraYOffset,mode=(int)origin.RequestedTrackingOriginMode,driverEnabled=driver&&driver.enabled};
            SessionState.SetString(CameraArmed+".snapshot",JsonUtility.ToJson(snapshot));SessionState.SetString(CameraArmed+".id",id);
            SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);
            busy=true;SessionState.SetBool(CameraArmed,true);EditorApplication.isPlaying=true;
        }
        static async void RunCameraValidation()
        {
            var report=new CameraReport();XRHMD device=null;
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityCameraOwnership"));Directory.CreateDirectory(output);
            void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.checks.Add(message);}
            bool Position(Vector3 a,Vector3 b)=>Vector3.Distance(a,b)<.001f;
            bool Rotation(Quaternion a,Quaternion b)=>Quaternion.Angle(a,b)<.02f;
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial?.Materials!=null,"Normal XR Play did not boot");await Frames(30);
                var snapshot=JsonUtility.FromJson<CameraSnapshot>(SessionState.GetString(CameraArmed+".snapshot",""));
                var session=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var origin=session.rig.NativeOrigin;var view=session.rig.view;var driver=view.GetComponent<TrackedPoseDriver>();
                Check(!session.rig.Simulated&&!InputSystem.devices.Any(d=>d.GetType().Name.StartsWith("XRSimulated")),"Normal Play does not automatically create simulated XR devices");
                Check(ParentPath(origin.transform.parent)==snapshot.parentPath,"Boot preserves the authored XR Origin parent instead of reparenting and zeroing it");
                Check(Position(origin.transform.position,snapshot.originPosition)&&Rotation(origin.transform.rotation,snapshot.originRotation)&&Position(origin.transform.lossyScale,snapshot.originScale),"Boot preserves the authored XR Origin world position, rotation and scale");
                Check(Position(view.transform.localPosition,snapshot.cameraPosition)&&Rotation(view.transform.localRotation,snapshot.cameraRotation)&&Mathf.Approximately(view.fieldOfView,snapshot.fov),"Without a tracked device, Play preserves the authored camera pose and field of view");
                Check(Position(origin.CameraFloorOffsetObject.transform.localPosition,snapshot.offsetPosition)&&Mathf.Approximately(origin.CameraYOffset,snapshot.height)&&(int)origin.RequestedTrackingOriginMode==snapshot.mode,"Boot does not replace authored tracking mode or force a new camera height");
                Check(driver&&driver.enabled==snapshot.driverEnabled&&driver.enabled,"The native camera pose driver remains enabled for real tracking");
                var manualPosition=view.transform.localPosition+new Vector3(.12f,.07f,-.09f);var manualRotation=Quaternion.Euler(13,17,0);
                view.transform.SetLocalPositionAndRotation(manualPosition,manualRotation);view.fieldOfView=61;await Frames(25);
                Check(Position(view.transform.localPosition,manualPosition)&&Rotation(view.transform.localRotation,manualRotation)&&Mathf.Approximately(view.fieldOfView,61),"Inspector camera adjustments without a device are not snapped back by gameplay");
                var input=session.heightWorkshop.GetComponent<HeightWorkshopInput>();input.ResetView();input.Zoom(1.5f);session.heightWorkshop.FlightCamera.Begin();await Frames(10);
                Check(Position(view.transform.localPosition,manualPosition)&&Rotation(view.transform.localRotation,manualRotation)&&Mathf.Approximately(view.fieldOfView,61)&&!session.heightWorkshop.FlightCamera.Active,"Mobile reset, zoom and spectator camera commands cannot take ownership of the native XR camera");
                var movedOrigin=origin.transform.position+new Vector3(.21f,0,-.17f);var turnedOrigin=Quaternion.Euler(0,12,0)*origin.transform.rotation;
                origin.transform.SetPositionAndRotation(movedOrigin,turnedOrigin);await Frames(25);
                Check(Position(origin.transform.position,movedOrigin)&&Rotation(origin.transform.rotation,turnedOrigin),"Runtime Origin placement remains editable and is not overwritten on later frames");
                device=InputSystem.AddDevice<XRHMD>();var headPosition=new Vector3(.03f,.11f,-.04f);var headRotation=Quaternion.Euler(5,-8,2);
                using(StateEvent.From(device,out var evt))
                {device.isTracked.WriteValueIntoEvent(1f,evt);device.trackingState.WriteValueIntoEvent(3,evt);device.centerEyePosition.WriteValueIntoEvent(headPosition,evt);device.centerEyeRotation.WriteValueIntoEvent(headRotation,evt);device.devicePosition.WriteValueIntoEvent(headPosition,evt);device.deviceRotation.WriteValueIntoEvent(headRotation,evt);InputSystem.QueueEvent(evt);}
                await Frames(15);
                Check(Position(view.transform.localPosition,headPosition)&&Rotation(view.transform.localRotation,headRotation),"A connected tracked HMD still drives the native camera through XRI input actions");
                Check(Position(origin.transform.position,movedOrigin)&&Rotation(origin.transform.rotation,turnedOrigin),"Head tracking updates the local head pose without relocating the authored Origin");
                Check(report.errors.Count==0,"No runtime errors during normal Play and camera ownership transitions");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(device!=null&&device.added)InputSystem.RemoveDevice(device);Application.logMessageReceived-=log;
                File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));
                Write(new Job{id=SessionState.GetString(CameraArmed+".id","camera"),command="validate-camera"},report.passed,report.failure??string.Join("\n",report.checks));
                busy=false;EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
