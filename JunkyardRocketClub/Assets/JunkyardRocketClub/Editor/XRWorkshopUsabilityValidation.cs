#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string UsabilityValidation="JRC.XR.WorkshopUsabilityValidation";
        static readonly string UsabilityOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLessIsMore/Usability"));
        static async Task VerifyLooseMaterials(WorkshopSession s,Action<bool,string> check,Action away,Func<string,bool,Task> tap)
        {
            if(!SessionState.GetBool(UsabilityValidation,false))return;Directory.CreateDirectory(UsabilityOutput);
            var table=s.Tabletop;var ui=table.Workspace.UI;var controller=ui.Controller;var near=s.rig.NativeLeftHand.GetComponentsInChildren<NearFarInteractor>(true).First();
            var definition=s.shop.catalog.First(d=>d.id=="B01");controller.Inspect(definition);await Frames(5);
            check(((RectTransform)ui.Popover.transform).rect.width==320&&!ui.Popover.GetComponentInChildren<UnityEngine.UI.RawImage>()&&!ui.Popover.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.name=="material-description"),"Material quick view contains a name, key metrics and one take action, without a thumbnail or paragraph");
            CaptureDedicatedUI(s,"01-material-quick-view",UsabilityOutput);
            var card=(RectTransform)ui.Popover.transform;CaptureUsabilityDetail(s,"material-card-detail",card.TransformPoint(new Vector3(0,card.rect.height*.5f,0)),-card.forward*.32f+Vector3.up*.05f);
            await tap("material-info",false);check(ui.Popover.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.name=="material-description"),"Extended material information appears only after an explicit info press");
            await tap("material-info-back",false);await tap("material-select",false);var token=table.Spatial.Materials.Tokens.Last();var body=token.GetComponent<Rigidbody>();
            check(body.useGravity&&!body.isKinematic&&token.Grab.throwOnDetach,"Loose materials use dynamic gravity and native XRI release velocity");
            void MoveNear(Vector3 point){s.rig.NativeLeftHand.position+=point-near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();}
            async Task Grab()
            {
                near.selectInput.QueueManualState(false,0);away();await Frames(12);MoveNear(token.GetComponent<Collider>().bounds.center);await Frames(12);near.selectInput.QueueManualState(true,1);
                await Until(()=>token.Grab.isSelected,"Cannot regrab a rearranged material",5);await Frames(8);
            }
            async Task Release()
            {near.selectInput.QueueManualState(false,0);await Until(()=>!token.Grab.isSelected,"Native loose material did not release",3);away();await Frames(2);}
            await Grab();MoveNear(near.nearInteractionCaster.effectiveCastOrigin.position+Vector3.up*.18f);await Frames(30);float startY=token.transform.position.y;
            var trace=new System.Collections.Generic.List<string>{"HELD y="+startY+" body="+body.position+" tracked="+s.rig.IsInteractorTracked(near.transform)};
            bool falling=false;await Release();for(int i=0;i<6;i++){falling|=!body.isKinematic&&body.linearVelocity.y<-.15f;trace.Add("frame="+i+" selected="+token.Grab.isSelected+" kinematic="+body.isKinematic+" gravity="+body.useGravity+" y="+token.transform.position.y+" velocity="+body.linearVelocity+" held="+(table.Spatial.Held==token));await Frames(1);}
            File.WriteAllLines(Path.Combine(UsabilityOutput,"drop-physics-trace.txt"),trace);
            check(!body.isKinematic&&falling&&token.transform.position.y<startY-.012f,"A released part falls under gravity instead of freezing in mid-air");
            await Frames(50);check(table.Spatial.Held==null&&token.Grab.enabled,"A free drop clears the hand ownership and remains available for grabbing");
            var oldPoint=token.transform.position;controller.Inspect(definition);await Frames(10);await Grab();
            check(!ui.PopoverOpen,"Grabbing an existing part closes its material card instead of locking rearrangement");
            var delta=table.Layout.playSpaceAnchor.rotation*new Vector3(-.14f,0,-.08f);MoveNear(near.nearInteractionCaster.effectiveCastOrigin.position+delta+Vector3.up*.035f);await Frames(15);await Release();await Frames(75);
            var placed=token.transform.position;var floor=token.GetComponent<Collider>().bounds.min.y;
            check(Vector3.ProjectOnPlane(placed-oldPoint,Vector3.up).magnitude>.08f&&Mathf.Abs(floor-table.Spatial.Materials.SurfaceHeight)<.015f,"Repositioned material stays on the placed surface beyond the former snap-back timer");
            await Grab();await Release();await Frames(45);check(Vector3.Distance(placed,token.transform.position)<.025f,"A rearranged resting material can be grabbed again and keeps its new location");
            controller.Inspect(definition);controller.ChooseMaterial();await Frames(25);
            check(table.Spatial.Materials.Tokens.Count==2&&Vector3.Distance(placed,token.transform.position)<.025f,"Dispensing another material reserves current footprints without repacking the user's existing layout");
            CaptureDedicatedUI(s,"02-rearranged-materials",UsabilityOutput);table.Spatial.Materials.Clear();controller.CancelSelection();away();await Frames(8);
        }
        static void VerifyAssemblySeams(WorkshopSession s,Action<bool,string> check)
        {
            if(!SessionState.GetBool(UsabilityValidation,false))return;var root=s.Tabletop.Assembly.DisplayRoot;
            Transform Copy(string id)=>root.Cast<Transform>().First(t=>t.name=="Assembly display · "+id);
            var bottle=XRPartGeometry.BoundsIn(Copy("B01").gameObject,root);var nose=XRPartGeometry.BoundsIn(Copy("N01").gameObject,root);var nozzle=XRPartGeometry.BoundsIn(Copy("P01").gameObject,root);
            float noseGap=nose.min.y-bottle.max.y,nozzleGap=bottle.min.y-nozzle.max.y;
            check(noseGap<.003f&&noseGap>-.008f&&nozzleGap<.003f&&nozzleGap>-.008f,"Nose and nozzle meet the bottle within 3 mm with a shallow seating overlap");
            var fins=root.Cast<Transform>().Where(t=>t.name=="Assembly display · F01").ToArray();float radius=WorkshopPolishedArt.BottleRadius(s.bottle.definition);
            check(fins.All(fin=>Mathf.Abs(Vector3.ProjectOnPlane(fin.position-Copy("B01").position,Vector3.up).magnitude+XRPartGeometry.BoundsIn(fin.gameObject,fin).min.x-radius)<.003f),"Each fin's attachment edge seats against the real bottle radius within 3 mm");
            File.WriteAllText(Path.Combine(UsabilityOutput,"seam-measurements.json"),JsonUtility.ToJson(new SeamReport{noseGap=noseGap,nozzleGap=nozzleGap},true));CaptureDedicatedUI(s,"03-assembly-seams",UsabilityOutput);
        }
        [Serializable]sealed class SeamReport{public float noseGap,nozzleGap;}
        static void VerifyCountdownRing(WorkshopSession s,Action<bool,string> check)
        {
            if(!SessionState.GetBool(UsabilityValidation,false))return;var ui=s.Tabletop.Workspace.UI;var cancel=ui.Buttons["countdown-cancel"];var ring=cancel.GetComponentInParent<Canvas>();
            var origin=s.Tabletop.Flights.First().RootPosition;
            check(ring.gameObject.activeInHierarchy&&Vector3.ProjectOnPlane(ring.transform.position-origin,Vector3.up).magnitude<.002f&&Vector3.Dot(-ring.transform.forward,s.Tabletop.Layout.playSpaceAnchor.up)>.999f,"Countdown digits and cancel sit inside a horizontal ring at the miniature rocket's base");
            check(ring.transform.position.y>=s.Tabletop.Board.position.y+.003f,"Countdown is raised above the launch-pad surface so its digits cannot be buried by platform geometry");
            CaptureDedicatedUI(s,"04-countdown-base-ring",UsabilityOutput);
            CaptureUsabilityDetail(s,"countdown-detail",ring.transform.position,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(0,.25f,-.32f));
        }
        static void CaptureUsabilityDetail(WorkshopSession s,string name,Vector3 point,Vector3 offset,string outputOverride=null,float fieldOfView=45)
        {
            var go=new GameObject("Usability detail camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(s.rig.view);camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=fieldOfView;
            var data=camera.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=false;
            camera.transform.SetPositionAndRotation(point+offset,Quaternion.LookRotation(-offset));var texture=new RenderTexture(1200,850,24){antiAliasing=4};camera.targetTexture=texture;var previous=RenderTexture.active;
            try{camera.Render();RenderTexture.active=texture;var image=new Texture2D(1200,850,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,850),0,0);image.Apply();File.WriteAllBytes(Path.Combine(outputOverride??UsabilityOutput,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{RenderTexture.active=previous;camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
#endif
