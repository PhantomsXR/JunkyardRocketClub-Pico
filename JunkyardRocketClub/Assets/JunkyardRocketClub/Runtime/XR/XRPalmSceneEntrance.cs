using System;
using System.Collections.Generic;
using TMPro;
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
        WorkshopRig rig;XRAssemblySceneLayout layout;Action begin;Transform guide;TMP_Text label;LineRenderer progress;
        readonly Dictionary<GameObject,bool> authored=new Dictionary<GameObject,bool>();
        public void Setup(WorkshopBoot boot,WorkshopRig owner,Action confirmed)
        {
            rig=owner;layout=boot.xrAssemblyLayout;begin=confirmed;Source=new XRTrackedPalmPlacementSource(owner);owner.enabled=false;
            Hide(boot.environmentInstance);Hide(boot.benchInstance);if(boot.xrAssemblyLayout)Hide(boot.xrAssemblyLayout.gameObject);
            rig.view.clearFlags=CameraClearFlags.SolidColor;rig.view.backgroundColor=UnityEngine.XR.XRSettings.isDeviceActive?Color.clear:new Color(.17f,.29f,.32f,1);XRQuestPassthrough.Apply(rig.view,true);RenderSettings.fog=false;
            guide=new GameObject("Palm placement guidance · no gameplay content").transform;guide.SetParent(transform,false);
            label=XRTabletopWorkshop.Text(guide,"手掌水平放在桌面\n保持 3 秒，让场景出现",.018f,new Vector2(.40f,.10f),new Color(.90f,.94f,.91f));label.textWrappingMode=TextWrappingModes.Normal;
            progress=WorkshopArt.Line("Continuous palm hold",guide,new[]{Vector3.zero,Vector3.zero},Color.white,.0015f);progress.useWorldSpace=true;progress.enabled=false;guide.gameObject.SetActive(false);
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("JRC.XR.PalmFixtureNext",false)){UnityEditor.SessionState.SetBool("JRC.XR.PalmFixtureNext",false);Source=new EditorPalmSource();}
#endif
        }
        void Hide(GameObject value){if(!value||authored.ContainsKey(value))return;authored[value]=value.activeSelf;value.SetActive(false);}
        public void Loading(string message){label.text=message;guide.gameObject.SetActive(true);progress.enabled=false;}
        public void RevealReady(){guide.gameObject.SetActive(false);foreach(var pair in authored)if(pair.Key)pair.Key.SetActive(pair.Value);}
        void Update()
        {
            if(Placed)return;var sample=default(XRPalmPlacementSample);bool tracked=false;
            if(Hold.Hand!=Handedness.Invalid)tracked=Source.TryRead(Hold.Hand,out sample);
            else
            {
                tracked=Source.TryRead(Handedness.Left,out sample);
                if(!tracked||!XRPalmPlacementHold.Eligible(sample)){bool right=Source.TryRead(Handedness.Right,out var other);if(right&&(!tracked||XRPalmPlacementHold.Eligible(other))){tracked=true;sample=other;}}
            }
            bool done=Hold.Advance(Source.Focused,tracked,sample,Time.unscaledDeltaTime);
            if(tracked&&Source.Focused)
            {
                var heading=Vector3.ProjectOnPlane(rig.view.transform.forward,Vector3.up);if(heading.sqrMagnitude<.001f)heading=Vector3.forward;heading.Normalize();
                guide.gameObject.SetActive(true);label.transform.SetPositionAndRotation(sample.position+heading*.10f+Vector3.up*.015f,Quaternion.LookRotation(heading)*Quaternion.Euler(90,0,0));
                label.text=Hold.Hand==Handedness.Invalid?"手掌水平放在桌面\n保持 3 秒，让场景出现":"保持手掌水平、静止\n"+Mathf.Min(3,Hold.Elapsed).ToString("F1")+" / 3.0 秒";
                progress.enabled=Hold.Hand!=Handedness.Invalid;
                if(progress.enabled){int n=Mathf.Max(2,Mathf.CeilToInt(64*Hold.Elapsed/3));progress.positionCount=n;for(int i=0;i<n;i++){float a=i/(float)(n-1)*Mathf.PI*2*Hold.Elapsed/3;progress.SetPosition(i,sample.position+Vector3.up*.014f+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.055f);}}
            }
            else {guide.gameObject.SetActive(false);progress.enabled=false;}
            if(!done)return;
            var forward=Vector3.ProjectOnPlane(rig.view.transform.forward,Vector3.up);if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            // The gesture defines the surface plane; it does not require a virtual table collider.
            SurfacePlacement=new Pose(Hold.Centre-Vector3.up*.018f,Quaternion.LookRotation(forward.normalized,Vector3.up));
            Placement=layout?layout.ResolvePalmPlacement(SurfacePlacement):new Pose(SurfacePlacement.position+SurfacePlacement.rotation*new Vector3(.04f,0,.345f),SurfacePlacement.rotation);
            Loading("正在准备桌面场景…");begin?.Invoke();begin=null;
        }
        void OnApplicationFocus(bool focused){if(!focused)Hold.Reset();}
        void OnDestroy(){if(progress&&progress.sharedMaterial)Destroy(progress.sharedMaterial);if(guide)Destroy(guide.gameObject);}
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
