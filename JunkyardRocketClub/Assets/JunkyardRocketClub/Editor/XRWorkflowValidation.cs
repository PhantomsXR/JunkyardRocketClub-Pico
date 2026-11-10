#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string WorkflowOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRUIWorkflowV2"));
        static async Task VerifyMaterialRowWorkflow(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            Directory.CreateDirectory(WorkflowOutput);var ui=s.Tabletop.Workspace.UI;var anchor=s.Tabletop.Layout.assemblyAnchor;var up=s.Tabletop.Layout.playSpaceAnchor.up;
            var wallet=ui.Buttons["points"];var primary=ui.Buttons["primary"];var menu=ui.Buttons["dock-menu"];
            check(wallet.transform.parent.parent==primary.transform.parent.parent&&wallet.transform.parent.GetSiblingIndex()>menu.transform.parent.GetSiblingIndex()&&Mathf.Abs(Vector3.Dot(wallet.transform.position-primary.transform.position,up))<.0001f,"Coins occupy the aligned last slot in the permanent first row, outside the menu");
            check(wallet.GetComponentInChildren<TMP_Text>().text==s.progress.data.coins.ToString(),"The permanent wallet displays the current coin amount");
            var outgoing=ui.Buttons["part-B01"].GetComponentInParent<XRRadialReveal>().transform.parent.GetComponentsInChildren<CanvasGroup>();
            bool overlap=false;var switching=tap("category-menu",false);
            while(!switching.IsCompleted)
            {
                bool old=outgoing.Any(g=>g&&g.alpha>.01f);
                bool incoming=ui.Buttons.TryGetValue("category-Fin",out var choice)&&choice&&choice.gameObject.activeInHierarchy&&choice.GetComponentInParent<CanvasGroup>(true).alpha>.01f;
                overlap|=old&&incoming;await Frames(1);
            }
            await switching;await Frames(95);
            check(ui.MaterialCategoriesVisible&&!ui.PopoverOpen&&!overlap&&!ui.Buttons.ContainsKey("part-B01"),"Category choices replace the old material row only after its exit animation, without a popup or overlapping rows");
            CaptureDedicatedUI(s,"01-inline-categories",WorkflowOutput);
            await tap("category-Fin",false);await Frames(85);
            check(!ui.MaterialCategoriesVisible&&!ui.MaterialRowTransitioning&&!ui.PopoverOpen&&ui.Buttons.ContainsKey("part-F01")&&!ui.Buttons.ContainsKey("category-Fin"),"Selecting a category animates its choices out and brings the corresponding material items into the same row");
            CaptureDedicatedUI(s,"02-category-items",WorkflowOutput);
            await tap("category-menu",false);await Frames(95);await tap("category-Bottle",false);await Frames(85);
            check(ui.Buttons["points"]==wallet&&Vector3.Distance(anchor.position,s.Tabletop.Layout.assemblyAnchor.position)<.0001f,"Inline row changes preserve the wallet and assembly anchor");
            await VerifyCenteredUnlock(s,check,tap);
        }
        static async Task VerifyPreparationWorkflow(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            var ui=s.Tabletop.Workspace.UI;var club=s.heightWorkshop;var up=s.Tabletop.Layout.playSpaceAnchor.up;
            check(ui.Buttons["liquid-options"].gameObject.activeInHierarchy&&ui.Buttons["gas-options"].gameObject.activeInHierarchy,"Completing assembly reveals liquid and gas categories in the second row");
            var pressure=(XRArcSlider)ui.Sliders["pressure-slider"];var water=(XRArcSlider)ui.Sliders["water-slider"];var dock=ui.Buttons["primary"].transform;
            check(new[]{pressure,water}.All(a=>Mathf.Abs(Vector3.Dot(a.transform.position-dock.position,up))<.0001f&&Mathf.Abs(Vector3.Dot(a.GetComponentInParent<Canvas>().transform.forward,up))>.999f),"Both preparation sliders share the first-row height and stay horizontal to the table");
            var value=water.transform.parent.GetComponentsInChildren<TMP_Text>().First(t=>t.name=="water-value");var caption=pressure.transform.parent.GetComponentsInChildren<TMP_Text>().First(t=>t.name=="pressure-slider-title");
            var valuePose=new Pose(value.transform.position,value.transform.rotation);var captionPose=new Pose(caption.transform.position,caption.transform.rotation);
            s.heightWorkshop.SetFill(.3f);club.SetPressure(20);ui.RefreshNow();await Frames(4);
            var originalLiquid=s.liquid;string originalGas=s.gasId;var liquid=WorkshopAssets.Active.liquids.First(l=>l!=originalLiquid);
            await tap("liquid-options",false);await Frames(85);await tap("liquid-"+liquid.id,false);
            check(s.liquid==originalLiquid&&club.PreparedPressure==20&&ui.PopoverOpen&&ui.Popover.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="propellant-description"&&t.text.Contains(liquid.description)),"A liquid choice shows its tooltip without changing the liquid or pressure before confirmation");
            var pop=(RectTransform)ui.Popover.transform;CaptureUsabilityDetail(s,"03-liquid-tooltip",pop.TransformPoint(new Vector3(0,pop.rect.height*.5f,0)),-pop.forward*.40f,WorkflowOutput);
            await tap("propellant-confirm",false);await Frames(85);
            check(s.liquid==liquid&&club.PreparedPressure==0&&!ui.PopoverOpen,"Confirming a liquid switch changes the liquid and safely clears the prepared pressure");
            club.SetPressure(20);ui.RefreshNow();await tap("gas-options",false);await Frames(85);await tap("gas-helium",false);
            check(s.gasId==originalGas&&club.PreparedPressure==20&&ui.PopoverOpen,"A gas tooltip likewise leaves the current gas and pressure intact until confirmed");
            await tap("propellant-confirm",false);await Frames(85);
            check(s.gasId=="helium"&&club.PreparedPressure==0,"Confirming a gas switch selects the requested gas and clears its previous charge");
            check(Vector3.Distance(valuePose.position,value.transform.position)<.0001f&&Quaternion.Angle(valuePose.rotation,value.transform.rotation)<.01f&&Vector3.Distance(captionPose.position,caption.transform.position)<.0001f&&value.rectTransform.anchoredPosition.y<water.LocalPoint(0).y,"Liquid/gas captions and values remain fixed below the arcs rather than following the handle");
            var arc=pressure.Arc;check(arc.PressureScale&&arc.ColourAt(0).r>.9f&&arc.ColourAt(0).g>.9f&&(arc.DangerStart>=.999f||arc.ColourAt(1).r>arc.ColourAt(1).g*2),"The pressure scale uses white safe, orange warning and red danger colours at the actual structure limits");
            Canvas.ForceUpdateCanvases();var mesh=arc.canvasRenderer.GetMesh();
            check(mesh&&mesh.vertexCount>100&&mesh.vertices.All(v=>Mathf.Abs(v.z)<.0001f)&&mesh.colors.Select(c=>(Color32)c).Distinct().Count()>5,"The rendered pressure mesh has a real colour gradient and no raised slider geometry");
            s.SelectLiquid(originalLiquid);s.gasId=originalGas;club.ResetAirCharge();s.SaveBlueprint();ui.RefreshNow();await Frames(5);
            CaptureDedicatedUI(s,"04-tabletop-preparation",WorkflowOutput);
            CaptureUsabilityDetail(s,"05-pressure-scale",s.Tabletop.Layout.assemblyAnchor.position,s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(0,.48f,-.44f),WorkflowOutput);
        }
        static void VerifyMountedCountdown(WorkshopSession s,Action<bool,string> check)
        {
            var table=s.Tabletop;var ui=table.Workspace.UI;var pad=table.Diorama.LaunchPad.position;var rocket=table.Flights.First().RootPosition;
            check(s.phase==SessionPhase.Countdown&&!s.IsTransferring&&s.CountdownRemaining>0,"Sending the prepared rocket to the pad automatically starts countdown after transfer, with no second launch click");
            check(Vector3.ProjectOnPlane(rocket-pad,table.Layout.playSpaceAnchor.up).magnitude<.005f&&Mathf.Abs(rocket.y-pad.y)<.006f&&Vector3.Distance(rocket,table.Layout.assemblyAnchor.position)>.15f,"The countdown rocket is seated on the actual launch pad, clear of the assembly position and pad surface");
            check(ui.Turntable.gameObject.activeInHierarchy&&ui.Turntable.Counting&&!ui.Turntable.CanRotate,"The bottom annulus remains visible during countdown while rotation input is locked");
            CaptureDedicatedUI(s,"06-mounted-countdown",WorkflowOutput);
            CaptureUsabilityDetail(s,"07-rocket-on-pad",rocket,table.Layout.playSpaceAnchor.rotation*new Vector3(.16f,.19f,-.23f),WorkflowOutput);
        }
        static async Task VerifyHeadResult(WorkshopSession s,Action<bool,string> check,Func<string,bool,Task> tap)
        {
            var table=s.Tabletop;var ui=table.Workspace.UI;var canvas=ui.ResultCanvas;var head=s.rig.view.transform;var frame=table.Layout.playSpaceAnchor;var framePose=new Pose(frame.position,frame.rotation);var pose=new Pose(head.position,head.rotation);
            check(ui.ResultWindowOpen&&canvas.GetComponentsInChildren<Button>().Select(b=>b.name).OrderBy(n=>n).SequenceEqual(new[]{"result-edit","result-save"})&&!ui.Sliders.ContainsKey("replay-time")&&canvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="result-height"&&t.text==s.LastReport.peak.ToString("F1")+" m"),"The results window directly displays flight details and contains only Return to modify and Save blueprint actions");
            check(!canvas.GetComponent<XRHeadFollowPanel>().enabled&&canvas.GetComponent<XRHeadFollowPanel>().ChestFollow&&Mathf.Abs(canvas.transform.position.y-head.position.y+.16f)<.005f&&((RectTransform)canvas.transform).rect.width*canvas.transform.lossyScale.x<.32f&&Mathf.Abs(canvas.GetComponent<XRHeadFollowPanel>().Distance-.38f)<.001f&&((RectTransform)canvas.transform).pivot==new Vector2(.5f,.5f),"The results pivot rests at chin height, preserving its 38 cm forward distance without following subsequent head movement");
            try
            {
                var before=canvas.transform.position;var fixedRotation=canvas.transform.rotation;head.rotation=pose.rotation*Quaternion.Euler(24,0,0);await Frames(30);
                check(Vector3.Distance(before,canvas.transform.position)<.008f,"Looking up or down does not drag the chin-height results window through the gaze");
                head.SetPositionAndRotation(pose.position+new Vector3(.08f,.05f,.03f),pose.rotation);await Frames(60);
                check(Vector3.Distance(canvas.transform.position,before)<.0001f&&Quaternion.Angle(canvas.transform.rotation,fixedRotation)<.01f&&frame.position==framePose.position&&Quaternion.Angle(frame.rotation,framePose.rotation)<.01f,"Head translation leaves both the settled window and MR tabletop anchor fixed in the world");
            }
            finally{head.SetPositionAndRotation(pose.position,pose.rotation);canvas.GetComponent<XRHeadFollowPanel>().Snap();await Frames(5);}
            await VerifyCompleteSettlement(s,check);
            CaptureUsabilityDetail(s,"08-world-anchored-results",canvas.transform.position,-canvas.transform.forward*.35f,WorkflowOutput,60);
            await tap("result-save",false);check(ui.PopoverOpen&&!ui.Popover.GetComponent<XRHeadFollowPanel>(),"Save blueprint opens a centered world-anchored modal from the results window");
            int count=s.heightWorkshop.Library.Designs.Count;var field=ui.Popover.GetComponentsInChildren<TMP_InputField>().Single();field.text="XR UI 工作流验证";await tap("save-blueprint",false);await Frames(5);
            check(s.heightWorkshop.Library.Designs.Count==count+1&&!ui.PopoverOpen&&ui.ResultWindowOpen,"The native Save action creates a blueprint and returns to the compact results window");
            await tap("result-edit",false);await Until(()=>s.heightWorkshop.CanAssemble&&!s.IsTransferring,"Return to modify did not restore the assembly",12);await Frames(5);
            check(s.phase==SessionPhase.Build&&table.Assembly.Active&&!ui.ResultWindowOpen,"Return to modify restores the existing rocket at the tabletop assembly position");
        }
    }
}
#endif
