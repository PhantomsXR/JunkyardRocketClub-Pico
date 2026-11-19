using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace JunkyardRocketClub
{
    // Only hands and placement guidance exist before the continuous three-second hold.
    public sealed class XRPalmSceneEntrance:MonoBehaviour
    {
        public XRPalmPlacementSource Source {get;set;}
        public XRPalmPlacementHold Hold {get;}=new XRPalmPlacementHold();
        public Pose Placement {get;private set;}
        public Pose SurfacePlacement {get;private set;}
        public bool Placed=>Hold.Confirmed;
        WorkshopRig rig;XRAssemblySceneLayout layout;Action begin;Transform guide;LineRenderer progress;
        public XRStartupGuide StartupGuide {get;private set;}
        public XRPlaneAssistedPlacement PlanePlacement {get;private set;}
        readonly Dictionary<GameObject,bool> authored=new Dictionary<GameObject,bool>();
        public void Setup(WorkshopBoot boot,WorkshopRig owner,Action confirmed)
        {
            rig=owner;layout=boot.xrAssemblyLayout;begin=confirmed;Source=new XRTrackedPalmPlacementSource(owner);owner.enabled=false;
            Hide(boot.environmentInstance);Hide(boot.benchInstance);if(boot.xrAssemblyLayout)Hide(boot.xrAssemblyLayout.gameObject);
            rig.view.clearFlags=CameraClearFlags.SolidColor;rig.view.backgroundColor=XRDisplayPolicy.OpticalSeeThrough||UnityEngine.XR.XRSettings.isDeviceActive?Color.clear:new Color(.17f,.29f,.32f,1);XRQuestPassthrough.Apply(rig.view,!XRDisplayPolicy.OpticalSeeThrough);RenderSettings.fog=false;
            PlanePlacement=XRPlaneAssistedPlacement.For(rig);if(PlanePlacement)PlanePlacement.Begin();
            guide=new GameObject("Palm placement guidance · no gameplay content").transform;guide.SetParent(transform,false);
            progress=WorkshopArt.Line("Continuous palm hold",guide,new[]{Vector3.zero,Vector3.zero},Color.white,.0015f);progress.useWorldSpace=true;progress.enabled=false;
            var coach=new GameObject("MR startup coach");coach.transform.SetParent(transform,false);StartupGuide=coach.AddComponent<XRStartupGuide>();StartupGuide.Setup(rig.view);
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("JRC.XR.PalmFixtureNext",false)){UnityEditor.SessionState.SetBool("JRC.XR.PalmFixtureNext",false);Source=new EditorPalmSource();}
#endif
        }
        void Hide(GameObject value){if(!value||authored.ContainsKey(value))return;authored[value]=value.activeSelf;value.SetActive(false);}
        public void Loading(string message)
        {
            // Core initialization temporarily configures a skybox for the mobile
            // game. Keep the OST view transparent before its first yielded frame.
            if(XRDisplayPolicy.OpticalSeeThrough){rig.view.clearFlags=CameraClearFlags.SolidColor;rig.view.backgroundColor=Color.clear;}
            StartupGuide.Present(XRStartupGuide.Phase.Loading,message);progress.enabled=false;
        }
        public void RevealReady(){guide.gameObject.SetActive(false);StartupGuide.Dismiss();foreach(var pair in authored)if(pair.Key)pair.Key.SetActive(pair.Value);}
        void Update()
        {
            if(Placed)return;var sample=default(XRPalmPlacementSample);bool tracked=false;
            if(Hold.Hand!=Handedness.Invalid)tracked=Source.TryRead(Hold.Hand,out sample);
            else
            {
                tracked=Source.TryRead(Handedness.Left,out sample);
                if(!tracked||!XRPalmPlacementHold.Eligible(sample)||PlanePlacement&&!PlanePlacement.CanHold(sample)){bool right=Source.TryRead(Handedness.Right,out var other);if(right&&(!tracked||XRPalmPlacementHold.Eligible(other)&&(!PlanePlacement||PlanePlacement.CanHold(other)))){tracked=true;sample=other;}}
            }
            bool done=PlanePlacement?PlanePlacement.AdvanceHold(Hold,Source.Focused,tracked,sample,Time.unscaledDeltaTime):Hold.Advance(Source.Focused,tracked,sample,Time.unscaledDeltaTime);
            StartupGuide.SetScanning(PlanePlacement&&PlanePlacement.RequiresPlane&&PlanePlacement.DetectedPlaneCount==0);
            string surfacePrompt=PlanePlacement&&PlanePlacement.RequiresPlane?(PlanePlacement.DetectedPlaneCount==0?"移动视线扫描桌面":"手掌贴住平面，保持 3 秒"):null;
            if(tracked&&Source.Focused)
            {
                StartupGuide.Present(Hold.Hand==Handedness.Invalid?XRStartupGuide.Phase.Adjusting:XRStartupGuide.Phase.Holding,surfacePrompt);
                progress.enabled=Hold.Hand!=Handedness.Invalid;
                if(progress.enabled){int n=Mathf.Max(2,Mathf.CeilToInt(64*Hold.Elapsed/3));progress.positionCount=n;for(int i=0;i<n;i++){float a=i/(float)(n-1)*Mathf.PI*2*Hold.Elapsed/3;progress.SetPosition(i,sample.position+Vector3.up*.014f+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.055f);}}
            }
            else {StartupGuide.Present(XRStartupGuide.Phase.Waiting,surfacePrompt);progress.enabled=false;}
            if(!done)return;
            var forward=Vector3.ProjectOnPlane(rig.view.transform.forward,Vector3.up);if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            // Keep the palm fallback exactly; a reliable tracked plane may only
            // correct its height at confirmation, never the user's tracking space.
            SurfacePlacement=new Pose(Hold.Centre-Vector3.up*.018f,Quaternion.LookRotation(forward.normalized,Vector3.up));
            if(PlanePlacement){SurfacePlacement=PlanePlacement.Resolve(SurfacePlacement,rig.view.transform.position);PlanePlacement.End();}
            Placement=layout?layout.ResolvePalmPlacement(SurfacePlacement):new Pose(SurfacePlacement.position+SurfacePlacement.rotation*new Vector3(.04f,0,.345f),SurfacePlacement.rotation);
            Loading("正在准备桌面场景…");begin?.Invoke();begin=null;
        }
        void OnApplicationFocus(bool focused){if(!focused)Hold.Reset();}
        void OnDestroy(){if(PlanePlacement)PlanePlacement.End();if(progress&&progress.sharedMaterial)Destroy(progress.sharedMaterial);if(guide)Destroy(guide.gameObject);}
#if UNITY_EDITOR
        // Validation injects joint samples, then waits through the same real three-second hold.
        sealed class EditorPalmSource:XRPalmPlacementSource
        {
            public bool Focused=>true;
            public bool TryRead(Handedness hand,out XRPalmPlacementSample sample)
            {sample=new XRPalmPlacementSample{hand=hand,position=new Vector3(0,1.070f,.35f),normal=Vector3.up,head=new Vector3(0,1.62f,-.35f),open=true};return hand==Handedness.Left;}
        }
#endif
    }
}
