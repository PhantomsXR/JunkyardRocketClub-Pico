#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class NativeRecoveryReport{public List<string> passed=new(),findings=new(),gripDetails=new(),toggleDetails=new();}
        static async Task VerifyNativeRecovery(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRNativeRecovery"));Directory.CreateDirectory(folder);var report=new NativeRecoveryReport();
            void Save()=>File.WriteAllText(Path.Combine(folder,"recovery.json"),JsonUtility.ToJson(report,true));
            void Record(bool value,string text){(value?report.passed:report.findings).Add(text);Save();}
            var table=s.Tabletop;var club=s.heightWorkshop;var tray=table.Spatial.Materials;var control=table.Workspace.Controller;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            near.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;
            void Restore(){near.selectInput.QueueManualState(false,0);away();control.CancelSelection();ui.ClosePopover();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
            Restore();await Frames(15);
            foreach(var kind in new[]{PartKind.Nozzle,PartKind.Bottle,PartKind.Fin})
            {
                control.CancelSelection();tray.Clear();var definition=s.shop.catalog.First(d=>d.kind==kind);Record(tray.Dispense(definition),"Dispense native grip sample "+kind);await Frames(6);var token=tray.Tokens.Single();
                for(int i=0;i<3;i++){move(poke.GetAttachTransform(null).position+token.GetComponent<Collider>().bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(5);}
                var hits=new List<Collider>();near.nearInteractionCaster.TryGetColliderTargets(near.interactionManager,hits);var valid=new List<IXRInteractable>();near.GetValidTargets(valid);
                report.gripDetails.Add(kind+" hit="+hits.Any(c=>c==token.GetComponent<Collider>())+" valid="+valid.Contains(token.Grab)+" canSelect="+near.CanSelect((IXRSelectInteractable)token.Grab)+" pokeHover="+string.Join(",",poke.interactablesHovered.Select(x=>x.transform.name))+" hits="+string.Join(",",hits.Select(c=>c.name))+" mask="+(near.nearInteractionCaster as SphereInteractionCaster)?.physicsLayerMask.value);Save();
                near.selectInput.QueueManualState(true,1);await Frames(12);Record(token.Grab.interactorsSelecting.Contains(near)&&table.Spatial.Held==token,"Native cast and pinch acquire the physical "+kind+" without manual selection");
                near.selectInput.QueueManualState(false,0);away();await Frames(45);
                foreach(var actor in token.Grab.interactorsSelecting.ToArray())token.Grab.interactionManager.SelectExit(actor,token.Grab);table.Spatial.ReleaseMaterial(token);tray.Clear();await Frames(5);
            }
            Restore();await Frames(10);
            var mounted=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Where(h=>h.Part&&h.Part.definition.kind==PartKind.Fin).OrderByDescending(h=>h.GetComponent<Collider>().bounds.center.x).First();
            var mountedDefinition=mounted.Part.definition;var mountBounds=mounted.GetComponent<Collider>().bounds;var gripPoint=new Vector3(mountBounds.max.x+.005f,mountBounds.center.y,mountBounds.center.z);
            move(poke.GetAttachTransform(null).position+gripPoint-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(10);near.selectInput.QueueManualState(true,1);await Frames(12);
            var detached=table.Spatial.Held;Record(detached&&detached.Definition==mountedDefinition&&detached.AssemblyQuantity==3&&detached.Grab.interactorsSelecting.Contains(near),"Native casting and pinch detach an installed fin as a complete group");
            near.selectInput.QueueManualState(false,0);away();await Frames(45);
            Restore();await Frames(10);var ring=ui.Surfaces.First(p=>p.Root.name=="rotation-ring");Record(Mathf.Abs(ring.Transform.position.y-tray.SurfaceHeight)<.001f,"The assembly disk and stock area share the same tabletop height");
            ui.OpenUtility("settings-open");await Frames(12);InvokeAuditButton(ui.Buttons["settings-tab-1"]);await Frames(12);
            var scroll=ui.Popup.Root.Q<ScrollView>("modal-body");
            async Task FingerTap(VisualElement target,float lift,float jitter)
            {
                var surface=ui.Popup;var p=ui.WorldPoint(target);var n=-surface.Transform.forward;move(p+n*.06f);await Frames(12);
                for(int i=0;i<=16;i++){move(p+n*Mathf.Lerp(.04f,-.004f,i/16f));await Frames(2);}
                for(int i=0;i<5;i++){move(p+surface.Transform.right*(jitter*(i%2==0?1:-1))-n*.004f);await Frames(2);}
                move(p+n*lift);await Frames(16);away();await Frames(8);
            }
            foreach(string id in new[]{"settings-reduce-motion","settings-contrast"})
            {
                var toggle=ui.Popup.Root.Q<Toggle>(id);var row=toggle.parent;
                while(row.parent!=null&&!row.ClassListContains("settings-option"))row=row.parent;
                var top=scroll.contentContainer.WorldToLocal(row.LocalToWorld(Vector2.zero)).y;
                scroll.scrollOffset=new Vector2(0,Mathf.Clamp(top+row.layout.height-scroll.contentViewport.layout.height+8,0,scroll.contentContainer.layout.height-scroll.contentViewport.layout.height));await Frames(8);
                for(int trial=0;trial<4;trial++)
                {
                    if(ui.Popup==null){Record(false,"Tapping a toggle must not close its window");break;}
                    bool before=toggle.value;int events=0;EventCallback<ChangeEvent<bool>> changed=_=>events++;toggle.RegisterValueChangedCallback(changed);
                    VisualElement target=trial%2==0?toggle:ui.Popup.Root.Q(id+"-copy");await FingerTap(target,.010f,trial<2?.002f:.010f);toggle.UnregisterValueChangedCallback(changed);
                    report.toggleDetails.Add(id+" trial="+trial+" target="+target.name+" events="+events+" before="+before+" after="+toggle.value);Record(toggle.value!=before&&events==1,"A single shallow native tap toggles "+id+" exactly once, trial "+trial);
                }
            }
            ui.ClosePopover();Restore();await Frames(6);Save();check(report.findings.Count==0,"Native recovery review: "+report.passed.Count+" checks passed; "+report.findings.Count+" findings");
        }
    }
}
#endif
