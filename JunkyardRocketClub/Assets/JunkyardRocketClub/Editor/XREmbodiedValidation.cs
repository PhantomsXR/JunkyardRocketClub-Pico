#if UNITY_EDITOR
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRTabletopEditor
    {
        static XRDirectInteractor TestHand(Vector3 at)
        {
            var go=new GameObject("XR validation · native direct interactor");go.transform.position=at;go.AddComponent<SphereCollider>().isTrigger=true;go.GetComponent<SphereCollider>().radius=.015f;go.AddComponent<Rigidbody>().isKinematic=true;return go.AddComponent<XRDirectInteractor>();
        }
        static async Task ValidateSpatialAssembly(WorkshopSession s)
        {
            var table=s.Tabletop;var bench=table.Spatial;var ui=s.heightWorkshop.UI;
            if(table.ToolsOpen)table.ToggleTools();ui.CloseModal();ui.CancelSelection();bench.ChooseCategory(PartKind.Fin);await Frames(12);
            Check(!table.ToolsOpen&&!table.Console.Document.gameObject.activeInHierarchy,"Primary assembly proceeds with both flat panels closed");
            var token=bench.Tokens.First(p=>p.Definition.id=="F01");var hand=TestHand(token.transform.position);
            try
            {
                hand.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(8);
                Check(bench.Held==token&&ui.Selected==token.Definition,"Native grab of a 3D material sample selects its production definition");
                Check(bench.Sockets.Count>0&&bench.Sockets.All(p=>p is XRSocketInteractor),"Compatible targets are native XRI socket interactors");
                var target=ui.XRTargets().First();hand.transform.position=target.position;await Frames(16);token.transform.position=target.position;Physics.SyncTransforms();
                hand.EndManualInteraction();await Until(()=>s.parts.Count(p=>p.attached&&p.definition.id=="F01")==3,"Native socket receives released sample",8);
                Check(s.parts.Count(p=>p.attached&&p.definition.id=="F01")==3,"Grab, move and release installs a real three-fin assembly through a native socket");
                await Frames(20);Check(!token.Grab.isSelected&&Vector3.Distance(token.transform.position,target.position)>.08f,"Material sample returns to its cradle after installation");
                Check(!table.ToolsOpen,"Spatial installation never opens the 2D workshop");
                int installed=s.parts.Count(p=>p.attached);hand.transform.position=token.transform.position;hand.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(5);hand.transform.position=new Vector3(-.35f,1.45f,-.35f);await Frames(10);hand.EndManualInteraction();await Frames(25);
                Check(s.parts.Count(p=>p.attached)==installed&&!token.Grab.isSelected,"Releasing outside compatible sockets cancels without modifying the rocket");await ValidatePartAttachedControls(s);await Capture("00-embodied-workbench");
            }
            finally{if(hand){if(hand.hasSelection)hand.EndManualInteraction();UnityEngine.Object.Destroy(hand.gameObject);}}
        }
        static async Task ValidatePartAttachedControls(WorkshopSession s)
        {
            var club=s.heightWorkshop;var ui=club.UI;var design=s.CaptureDesign();
            try
            {
                var fin=s.parts.First(p=>p.attached&&p.definition.id=="F01");float y=fin.assemblyPosition.y;club.SelectPart(fin);await Frames(10);
                var controls=s.Tabletop.Spatial.Root.GetComponentsInChildren<XRSpatialControl>(true);
                controls.First(c=>c.Caption=="轴向位置").Set(.02f,true);
                Check(fin.assemblyPosition.y>y+.005f,"Part-attached position handle updates the actual fin assembly");
                var before=fin.assemblyRotation;controls.First(c=>c.Caption=="径向角度").Set(5,true);
                Check(Quaternion.Angle(before,fin.assemblyRotation)>1,"Part-attached rotation handle updates the actual fin angle");
                club.RemoveCore(PartKind.Nose);ui.CancelSelection();
                var stage=s.shop.catalog.First(p=>p.ability==ModuleAbility.Separation);var target=club.Build.Targets(stage).First();
                Check(club.Build.Add(stage,target.key),"Production graph creates a real separation stage for spatial timing controls");
                var node=club.Build.Nodes.Last(n=>n.definitionId==stage.id);club.SelectPart(club.Build.PartFor(node.instanceId));await Frames(12);
                controls.First(c=>c.Caption=="启动延时").Set(1.1f,true);controls.First(c=>c.Caption=="分离时刻").Set(3.2f,true);ui.XRSetTiming(separate:false);
                var saved=s.CaptureDesign().nodes.First(n=>n.instanceId==node.instanceId);
                Check(Mathf.Abs(saved.delay-1.1f)<.01f&&Mathf.Abs(saved.separation-3.2f)<.01f&&!saved.autoSeparate,"Part-attached event tools persist delay, separation and automatic latch in the real design");
                Check(!s.Tabletop.ToolsOpen,"Part adjustment and event timing work without opening a flat editor");
            }
            finally{ui.CancelSelection();s.RestoreDesign(design);s.ResetDesignHistory();await Frames(8);}
        }
        static async Task ValidateSpatialPump(WorkshopSession s)
        {
            var pump=s.pump;var hand=TestHand(pump.transform.position+Vector3.up*.65f);var grab=pump.handle.GetComponent<XRGrabInteractable>();int start=pump.completedStrokes;
            try
            {
                hand.StartManualInteraction((IXRSelectInteractable)grab);
                for(int i=0;i<3;i++){hand.transform.position=pump.transform.position+Vector3.up*.65f;await Frames(15);hand.transform.position=pump.transform.position+Vector3.up*.37f;await Frames(15);}
                hand.EndManualInteraction();Check(pump.completedStrokes>=start+2,"Native grabbed pump handle detects physical up/down strokes");
                Check(s.GetComponentsInChildren<WorkshopLiquidContainer>().All(c=>c.GetComponent<XRGrabInteractable>()&&c.gameObject.activeInHierarchy),"Existing pourable liquid prefabs remain native and active");await Capture("01b-physical-preparation");
            }
            finally{if(hand){if(hand.hasSelection)hand.EndManualInteraction();UnityEngine.Object.Destroy(hand.gameObject);}}
        }
    }
}
#endif
