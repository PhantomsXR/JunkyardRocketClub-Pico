#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace JunkyardRocketClub
{
    // Editor-only placement aid. It supplies a pair of horizontal palm samples
    // through the same continuous hold as the headset; never bypasses game boot.
    public sealed class XRFreePlayEntrance:MonoBehaviour
    {
        public const string AutoPlacePreference="JRC.XR.FreePlay.AutoPlace";
        WorkshopBoot boot;WorkshopRig rig;SimulatedPalm palm;bool requested,started;float readyAt=-1;
        public bool Placing=>palm!=null&&palm.held&&boot&&boot.SceneEntrance&&!boot.SceneEntrance.Placed;
        public void Setup(WorkshopBoot value)
        {boot=value;requested=EditorPrefs.GetBool(AutoPlacePreference,true);}
        public void BeginPlacement(){if(Placing)return;requested=true;started=false;readyAt=-1;}
        void Update()
        {
            if(!boot||!SessionState.GetBool("JRC.XR.FreePlay",false)){enabled=false;return;}
            var gate=boot.SceneEntrance;if(!gate||gate.Placed){if(palm!=null)palm.held=false;return;}
            if(!rig)rig=UnityEngine.Object.FindAnyObjectByType<WorkshopRig>();
            if(!rig||!rig.Simulated||!rig.view||!XRInteractionSimulator.instance)return;
            // Let the simulated HMD publish its initial eye height before freezing
            // the palm location. Freezing the zero-height boot pose misplaces UI.
            if(rig.view.transform.position.y<.8f)return;
            if(readyAt<0)readyAt=Time.unscaledTime+.35f;
            if(Time.unscaledTime<readyAt)return;
            if(requested&&!started)
            {palm=new SimulatedPalm(gate.Source,rig.view);gate.Source=palm;started=true;}
            if(palm!=null)palm.held=requested;
        }
        void OnGUI()
        {
            if(!boot||!boot.SceneEntrance||boot.Ready||!SessionState.GetBool("JRC.XR.FreePlay",false))return;
            var gate=boot.SceneEntrance;float width=Mathf.Min(440,Screen.width-32);var area=new Rect((Screen.width-width)*.5f,Mathf.Max(18,Screen.height*.18f),width,gate.Placed?90:180);
            GUILayout.BeginArea(area,EditorStyles.helpBox);
            GUILayout.Label("Editor · MR 桌面模拟",EditorStyles.boldLabel);
            if(gate.Placed)GUILayout.Label("正在加载场景与 UI…",EditorStyles.wordWrappedLabel);
            else if(Placing)
            {
                GUILayout.Label("正在模拟双手平放。完成后显示场景和 UI。",EditorStyles.wordWrappedLabel);
                var bar=GUILayoutUtility.GetRect(40,24);EditorGUI.ProgressBar(bar,gate.Hold.Elapsed/3,gate.Hold.Elapsed.ToString("F1")+" / 3.0 秒");
            }
            else
            {
                GUILayout.Label("场景尚未放置，所以暂时只有模拟手柄。",EditorStyles.wordWrappedLabel);
                if(GUILayout.Button("模拟放置桌面场景（3 秒）",GUILayout.Height(34)))BeginPlacement();
            }
            GUILayout.Label("此辅助仅用于 Editor；头显仍使用真实双手放置。",EditorStyles.wordWrappedMiniLabel);
            GUILayout.EndArea();
        }
        void OnDestroy()
        {if(palm!=null&&boot&&boot.SceneEntrance&&ReferenceEquals(boot.SceneEntrance.Source,palm))boot.SceneEntrance.Source=palm.original;}
        sealed class SimulatedPalm:XRPalmPlacementSource
        {
            public readonly XRPalmPlacementSource original;readonly Vector3 position,head,halfSpan;public bool held;
            public SimulatedPalm(XRPalmPlacementSource fallback,Camera camera)
            {
                original=fallback;head=camera.transform.position;var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up);if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
                position=head+forward.normalized*.75f-Vector3.up*.45f;
                halfSpan=Vector3.Cross(Vector3.up,forward.normalized)*.12f;
            }
            public bool Focused=>held||original.Focused;
            public bool TryRead(Handedness hand,out XRPalmPlacementSample sample)
            {if(!held)return original.TryRead(hand,out sample);sample=new XRPalmPlacementSample{hand=hand,position=position+(hand==Handedness.Left?-halfSpan:halfSpan),normal=Vector3.up,head=head,open=true};return true;}
        }
    }
}
#endif
