using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    // Moves a local presentation frame, never the tracked origin or simulation.
    // The current network protocol uses workstation-relative poses, not shared anchors.
    [DefaultExecutionOrder(270)]
    public sealed class XRTabletopRelocation:MonoBehaviour
    {
        public XRPalmPlacementSource Source {get;set;}
        public XRPalmPlacementHold Hold {get;private set;}=new();
        public bool Active {get;private set;}
        public bool HasPreview {get;private set;}
        public Pose PreviewPose {get;private set;}
        public int CommitCount {get;private set;}
        public GameObject PreviewRoot=>preview;
        public bool CanBegin=>!Active&&StateAllowsRelocation();
        XRTabletopWorkshop table;
        WorkshopSession S=>table.Session;
        XRToolkitWorkshopUI UI=>table.Workspace.UI.Toolkit;
        GameObject preview;LineRenderer boundary,assembly,progress;
        Material ink;bool suspendedBefore,freeAtStart;string roomAtStart;
        Vector3 heading;
        XRPlaneAssistedPlacement PlanePlacement=>XRPlaneAssistedPlacement.For(S.rig);
        readonly Vector3[] boundaryPoints=new Vector3[64],circlePoints=new Vector3[64],progressPoints=new Vector3[65];

        public void Setup(XRTabletopWorkshop owner)
        {table=owner;Source=new XRTrackedPalmPlacementSource(S.rig);}

        bool StateAllowsRelocation()
        {
            if(!table||S.progress==null||!table.Layout||!table.Layout.gameObject.activeInHierarchy||
               S.IsPaused||S.IsTransferring||S.Repeating||
               S.phase!=SessionPhase.Build&&S.phase!=SessionPhase.Result||
               table.Tutorial&&table.Tutorial.Active||UI.AvatarEditing||UI.PowerDragging||
               table.Spatial.Held||table.Spatial.PreparationHeld||table.FreeRoom&&table.FreeRoom.Placing||
               S.parts.Any(p=>p&&p.IsHeld)||table.Spatial.Materials.Tokens.Any(t=>t&&!t.Floating))return false;
            var friends=S.heightWorkshop.Friends;
            if(friends.Connecting)return false;
            if(friends.Active)
            {
                var net=friends.Network;var state=net?.State;
                if(net==null||!net.Connected||net.CommandPending||state==null||
                   state.phase==HeightMatchPhase.Countdown||state.phase==HeightMatchPhase.Flying||state.phase==HeightMatchPhase.Closed)return false;
            }
            return true;
        }

        public bool Begin()
        {
            if(!CanBegin)return false;
            Hold=new XRPalmPlacementHold();HasPreview=false;heading=Vector3.zero;
            freeAtStart=table.FreeRoom&&table.FreeRoom.Active;
            roomAtStart=S.heightWorkshop.Friends.Active?S.heightWorkshop.Friends.Network.State.roomId:null;
            suspendedBefore=table.Spatial.Materials.PresentationSuspended;
            UI.ShowRelocationPrompt();Active=true;
            if(PlanePlacement)PlanePlacement.Begin();
            table.Workspace.CloseKeyboard();table.Spatial.ClearTarget();
            table.Spatial.Materials.PresentationSuspended=true;table.Spatial.Materials.Refresh();
            BuildPreview();
            // Expose the real surface while choosing a new location, including
            // when the normal workshop uses its opaque gradient backdrop.
            XRQuestPassthrough.Apply(S.rig.view,true);
            if(UnityEngine.XR.XRSettings.isDeviceActive){S.rig.view.clearFlags=CameraClearFlags.SolidColor;S.rig.view.backgroundColor=Color.clear;}
            UI.Refresh();return true;
        }

        void BuildPreview()
        {
            preview=new GameObject("Relocation preview · no interaction targets");preview.layer=2;preview.transform.SetParent(transform,false);
            ink=new Material(Shader.Find("Universal Render Pipeline/Unlit")){name="Relocation footprint · unlit"};
            ink.color=table.Workspace.UI.ActivePalette.Resolve(XRUIColorRole.SocketAvailable,S.progress.data.uiHighContrast,S.progress.data.uiReduceTransparency);
            LineRenderer Line(string name,bool loop,int count,float width)
            {
                var go=new GameObject(name);go.layer=2;go.transform.SetParent(preview.transform,false);
                var line=go.AddComponent<LineRenderer>();line.sharedMaterial=ink;line.useWorldSpace=true;line.loop=loop;line.positionCount=count;
                line.startWidth=line.endWidth=width;line.numCapVertices=3;line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;return line;
            }
            boundary=Line("Tabletop footprint",true,64,.0015f);assembly=Line("Assembly reference",true,64,.0015f);progress=Line("Continuous palm hold",false,2,.0025f);
            preview.SetActive(false);
        }

        void Update()
        {
            if(!Active)return;
            if(!UI.RelocationPromptOpen||!StateAllowsRelocation()||
               freeAtStart!=(table.FreeRoom&&table.FreeRoom.Active)||
               roomAtStart!=(S.heightWorkshop.Friends.Active?S.heightWorkshop.Friends.Network.State?.roomId:null))
            {Cancel();return;}
            var sample=default(XRPalmPlacementSample);bool tracked=false;
            if(Hold.Hand!=Handedness.Invalid)tracked=Source.TryRead(Hold.Hand,out sample);
            else
            {
                tracked=Source.TryRead(Handedness.Left,out sample);
                if(!tracked||!XRPalmPlacementHold.Eligible(sample)||PlanePlacement&&!PlanePlacement.CanHold(sample))
                {bool right=Source.TryRead(Handedness.Right,out var other);if(right&&(!tracked||XRPalmPlacementHold.Eligible(other)&&(!PlanePlacement||PlanePlacement.CanHold(other)))){tracked=true;sample=other;}}
            }
            if(!Source.Focused){Cancel();return;}
            bool wasHolding=Hold.Hand!=Handedness.Invalid;
            bool done=PlanePlacement?PlanePlacement.AdvanceHold(Hold,true,tracked,sample,Time.unscaledDeltaTime):Hold.Advance(true,tracked,sample,Time.unscaledDeltaTime);
            HasPreview=tracked&&XRPalmPlacementHold.Eligible(sample)&&(!PlanePlacement||PlanePlacement.CanHold(sample));
            preview.SetActive(HasPreview);
            if(!HasPreview){heading=Vector3.zero;UI.SetRelocationProgress(0);return;}
            if(!wasHolding||Hold.Elapsed<=0||heading.sqrMagnitude<.001f)
            {heading=Vector3.ProjectOnPlane(S.rig.view.transform.forward,Vector3.up);if(heading.sqrMagnitude<.001f)heading=Vector3.forward;heading.Normalize();}
            // Use exactly the same palm-to-near-UI reference as first placement.
            var centre=Hold.Hand==Handedness.Invalid?sample.position:Hold.Centre;
            var surface=new Pose(centre-Vector3.up*.018f,Quaternion.LookRotation(heading,Vector3.up));
            if(PlanePlacement)surface=PlanePlacement.Resolve(surface,S.rig.view.transform.position);
            PreviewPose=table.Layout.ResolvePalmPlacement(surface);DrawPreview(sample.position);UI.SetRelocationProgress(Hold.Elapsed);
            if(done)Commit();
        }

        void DrawPreview(Vector3 palm)
        {
            var frame=table.Layout.playSpaceAnchor;var arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            var work=frame.InverseTransformPoint(table.Layout.assemblyAnchor.position);
            var minimum=new Vector2(work.x-.45f,work.z-.43f);var maximum=new Vector2(work.x+.45f,work.z+.18f);
            if(arena&&!(table.FreeRoom&&table.FreeRoom.Active))
            {var centre=frame.InverseTransformPoint(arena.Center);minimum=Vector2.Min(minimum,new Vector2(centre.x-arena.EffectiveWidthMetres*.5f,centre.z-arena.FieldDepthMetres*.5f));maximum=Vector2.Max(maximum,new Vector2(centre.x+arena.EffectiveWidthMetres*.5f,centre.z+arena.FieldDepthMetres*.5f));}
            Vector3 World(Vector3 local)=>PreviewPose.position+PreviewPose.rotation*local;
            var mid=(minimum+maximum)*.5f;var extent=(maximum-minimum)*.5f;const float round=.06f;
            for(int corner=0;corner<4;corner++)for(int j=0;j<16;j++)
            {
                float angle=(corner*90+j/15f*90)*Mathf.Deg2Rad;
                float x=mid.x+(corner==0||corner==3?1:-1)*(extent.x-round)+Mathf.Cos(angle)*round;
                float z=mid.y+(corner<2?1:-1)*(extent.y-round)+Mathf.Sin(angle)*round;
                boundaryPoints[corner*16+j]=World(new Vector3(x,.006f,z));
            }
            for(int i=0;i<64;i++){float a=i/64f*Mathf.PI*2;circlePoints[i]=World(new Vector3(work.x+Mathf.Cos(a)*XRAssemblySceneLayout.AssemblyFootprintRadius,.008f,work.z+Mathf.Sin(a)*XRAssemblySceneLayout.AssemblyFootprintRadius));}
            boundary.SetPositions(boundaryPoints);assembly.SetPositions(circlePoints);
            int count=Mathf.Max(2,Mathf.CeilToInt(64*Hold.Elapsed/XRPalmPlacementHold.Duration)+1);progress.positionCount=count;
            for(int i=0;i<count;i++){float a=i/(float)(count-1)*Mathf.PI*2*Hold.Elapsed/XRPalmPlacementHold.Duration;progressPoints[i]=palm+Vector3.up*.014f+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.055f;progress.SetPosition(i,progressPoints[i]);}
        }

        void Commit()
        {
            // Re-check immediately before moving: a network countdown or a held
            // object must never slip through the three-second confirmation.
            if(!StateAllowsRelocation()||!HasPreview){Cancel();return;}
            ApplyPresentationFrame(PreviewPose);
            CommitCount++;Finish();S.feedback.UIAudio("ui-on",.12f);
        }
        // A rigid coordinate correction after localization is not a user move.
        // Preserve local layout, animation state, simulation and tracked XR Origin.
        internal void RebasePhysicalReference(Pose before,Pose after)
        {
            var frame=table.Layout.playSpaceAnchor;
            var relative=XRObserver.ObserverReferenceMaintenance.Relative(before,new Pose(frame.position,frame.rotation));
            ApplyPresentationFrame(XRObserver.ObserverReferenceMaintenance.Compose(after,relative));
        }
        void ApplyPresentationFrame(Pose pose)
        {
            var frame=table.Layout.playSpaceAnchor;var previous=new Pose(frame.position,frame.rotation);
            foreach(var token in table.Spatial.Materials.GetComponentsInChildren<XRSpatialPartToken>(true))if(token)token.RelocatePresentation(previous,pose);
            table.Layout.Place(pose);UI.RelocateStationWindows(previous,pose);
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();if(arena)arena.ApplyDimensions();
        }
        public void Cancel(){if(Active)Finish();}
        void Finish()
        {
            Active=false;HasPreview=false;Hold=new XRPalmPlacementHold();
            if(PlanePlacement)PlanePlacement.End();
            if(preview){preview.SetActive(false);Destroy(preview);}preview=null;boundary=assembly=progress=null;
            if(ink)Destroy(ink);ink=null;
            table.Spatial.Materials.PresentationSuspended=suspendedBefore;table.Spatial.Materials.Refresh();
            table.Layout.ApplyBackdrop(S.rig.view);UI.CloseRelocationPrompt();UI.Refresh();
        }
        void OnApplicationFocus(bool focused){if(!focused)Cancel();}
        void OnApplicationPause(bool paused){if(paused)Cancel();}
        void OnDisable(){Cancel();}
        void OnDestroy(){if(preview)Destroy(preview);if(ink)Destroy(ink);}
    }
}
