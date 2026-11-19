using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using XRObserver;
public static class ObserverAlignmentAudit
{
    [Serializable]class Result{public string scenario;public float positionErrorMetres,rotationErrorDegrees;public bool reproduced;public string note;}
    [Serializable]class Report{public bool auditCompleted;public bool productionCodeChanged;public bool nativeDeviceTested;public List<Result> results=new List<Result>();}
    sealed class Factory:IObserverVisualFactory
    {
        public bool Knows(string key)=>key=="probe";
        public ObserverVisualInstance Create(ObserverEntityState state,Transform parent){var t=new GameObject(state.id).transform;t.SetParent(parent,false);return new ObserverVisualInstance{Root=t};}
    }
    static readonly MethodInfo present=typeof(ObserverViewer).GetMethod("Present",BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly MethodInfo update=typeof(ObserverAlignmentProvider).GetMethod("Update",BindingFlags.NonPublic|BindingFlags.Instance);
    static Pose Compose(Pose a,Pose b)=>new Pose(a.position+a.rotation*b.position,a.rotation*b.rotation);
    sealed class Fixture:IDisposable
    {
        public GameObject root=new GameObject("Audit fixture");public ObserverViewer viewer;public ObserverPublisher publisher;public ExternalObserverAlignment phone,host;public Transform item;ObserverVisualCatalog catalog;public ObserverSnapshot frame;
        public Pose hostPose=new Pose(new Vector3(2,.8f,-1),Quaternion.Euler(0,35,0));public Pose phonePose=new Pose(new Vector3(-1,.4f,2),Quaternion.Euler(0,-27,0));
        public Fixture()
        {
            host=root.AddComponent<ExternalObserverAlignment>();host.enabled=false;host.referenceId="card";Lock(host,hostPose);
            phone=root.AddComponent<ExternalObserverAlignment>();phone.enabled=false;phone.referenceId="card";Lock(phone,phonePose);
            var entity=new GameObject("Probe").AddComponent<ObservableEntity>();entity.transform.SetParent(root.transform,false);entity.entityId="probe";entity.visualKey="probe";item=entity.transform;
            item.SetPositionAndRotation(hostPose.position+hostPose.rotation*new Vector3(.8f,.2f,.3f),hostPose.rotation*Quaternion.Euler(0,60,0));
            publisher=root.AddComponent<ObserverPublisher>();publisher.enabled=false;publisher.alignment=host;publisher.entities=new[]{entity};publisher.orientationReference=item;frame=publisher.Capture();
            catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();catalog.proceduralKeys=new[]{"probe"};viewer=root.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new Factory();viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.alignment=phone;viewer.Prepare();viewer.World.InterpolationSeconds=0;
            ((Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[frame.sourceId]=frame;typeof(ObserverViewer).GetField("primarySource",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(viewer,frame.sourceId);
        }
        public Pose Expected(Pose reference)=>Compose(reference,new Pose(frame.entities[0].position,frame.entities[0].rotation));
        public Pose Observe(bool follow=false){viewer.followReferenceRotation=follow;present.Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);var t=viewer.World.ReferenceRoot.GetChild(0);return new Pose(t.position,t.rotation);}
        public void Dispose(){UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(catalog);}
    }
    static void Lock(ExternalObserverAlignment p,Pose pose){p.Alignment.MinimumSeconds=0;for(int i=0;i<4;i++)p.Alignment.Observe(pose,i*.1f);if(!p.Ready)throw new Exception("Reference fixture not ready");}
    static Result Compare(string name,Pose actual,Pose expected,bool wantError,string note)
    {
        var r=new Result{scenario=name,positionErrorMetres=Vector3.Distance(actual.position,expected.position),rotationErrorDegrees=Quaternion.Angle(actual.rotation,expected.rotation),note=note};r.reproduced=wantError?r.positionErrorMetres>.01f||r.rotationErrorDegrees>1:r.positionErrorMetres<.0001f&&r.rotationErrorDegrees<.1f;if(!r.reproduced)throw new Exception("Audit expectation failed: "+name);return r;
    }
    public static void Run()
    {
        var report=new Report();
        using(var f=new Fixture())
        {
            report.results.Add(Compare("independent_worlds_correct_without_extra_rotation",f.Observe(),f.Expected(f.phonePose),false,"Different SLAM origins alone are handled by reference-local pose transport."));
            report.results.Add(Compare("card_direction_switch_breaks_physical_registration",f.Observe(true),f.Expected(f.phonePose),true,"Explicit switch rotates positions and rotations around the reference; this is a deterministic offset, not SLAM drift."));
            report.results.Add(Compare("switch_off_restores_physical_registration",f.Observe(),f.Expected(f.phonePose),false,"The default phone setting is off unless a saved user preference enables it."));
        }
        using(var f=new Fixture())
        {
            var corrected=new Pose(f.phonePose.position+Vector3.right*.05f,f.phonePose.rotation);
            f.phone.SubmitUnityWorldPose(corrected);update.Invoke(f.phone,null);
            report.results.Add(Compare("five_centimetre_position_correction_is_not_applied",f.Observe(),f.Expected(corrected),true,"Isolated position correction, not a measured phone drift value."));
        }
        using(var f=new Fixture())
        {
            var corrected=new Pose(f.phonePose.position,f.phonePose.rotation*Quaternion.Euler(0,3,0));
            f.phone.SubmitUnityWorldPose(corrected);update.Invoke(f.phone,null);
            report.results.Add(Compare("three_degree_reference_refinement_is_not_applied",f.Observe(),f.Expected(corrected),true,"An isolated 3 degree reference refinement causes centimetres of error at tabletop distance."));
        }
        using(var f=new Fixture())
        {
            var correction=new Pose(new Vector3(.08f,.02f,-.03f),Quaternion.Euler(0,4,0));var corrected=Compose(correction,f.phonePose);
            f.phone.SubmitUnityWorldPose(corrected);update.Invoke(f.phone,null);
            report.results.Add(Compare("reference_correction_ignored_after_ready",f.Observe(),f.Expected(corrected),true,"Real production provider base Update returns when Ready; reference stores a fixed world Pose and no anchor follows this correction."));
            report.results.Add(Compare("later_stable_observation_cannot_correct_locked_pose",f.Observe(),f.Expected(corrected),true,"Even submitting repeated corrected poses is ignored until ResetReference."));
            for(int i=0;i<20;i++)f.phone.Alignment.Observe(corrected,2+i*.1f);
            if(f.phone.Alignment.Pose!=f.phonePose)throw new Exception("Expected current lock behavior");
            f.phone.ResetReference();Lock(f.phone,corrected);
            report.results.Add(Compare("reset_and_reacquire_removes_correction_error",f.Observe(),f.Expected(corrected),false,"Reacquiring proves the stale world reference causes the synthetic drift; no network or mesh changes are needed."));
        }
        using(var f=new Fixture())
        {
            var corrected=new Pose(f.phonePose.position+new Vector3(.06f,0,-.04f),f.phonePose.rotation*Quaternion.Euler(0,3,0));
            f.phone.SubmitUnityWorldPose(corrected);update.Invoke(f.phone,null);
            report.results.Add(Compare("relocalization_state_is_not_a_reference_reset",f.Observe(),f.Expected(corrected),true,"No session tracking-loss/recovery handler in phone app invalidates Ready. Simulation represents a changed reference map after recovery, not a measured Android device error."));
        }
        report.auditCompleted=true;File.WriteAllText(Environment.GetEnvironmentVariable("JRC_ALIGNMENT_AUDIT_RESULT"),JsonUtility.ToJson(report,true));Debug.Log("OBSERVER_ALIGNMENT_AUDIT_COMPLETE "+report.results.Count+" scenarios");
    }
}
