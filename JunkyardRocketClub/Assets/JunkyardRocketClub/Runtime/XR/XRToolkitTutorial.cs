using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        XRFirstRunTutorial Guide=>Table?Table.Tutorial:null;
        bool TutorialActive=>Guide&&Guide.Active;
        bool TutorialPractice=>Guide&&Guide.Practicing;
        System.Collections.Generic.IEnumerable<RocketPartDefinition> MaterialCatalog=>S.shop.catalog.Where(d=>!TutorialPractice||d.id=="B01"||d.id=="P01"||d.id=="F01");
        Surface tutorialTip;Label tutorialInstruction;VisualElement tutorialHighlight;LineRenderer tutorialLine;Material tutorialInk;
        readonly Vector3[] tutorialPoints=new Vector3[25];
        public bool TutorialWelcomeOpen=>Popup?.Root.name=="tutorial-welcome";
        public void ShowTutorialWelcome(bool replay)
        {
            var w=Window(replay?"入门练习":"欢迎来到火箭工坊",300,440);w.Root.name="tutorial-welcome";
            Text(Body(w),"tutorial-intro","练习取用、抓取、装配和发射。练习材料免费，正式进度保留。",19);
            var start=Button(w.Root,"tutorial-start","开始练习",()=>Guide.BeginPractice());start.AddToClassList("footer");MakePrimary(start);
            Button(w.Root,"tutorial-skip",replay?"返回":"跳过教程",()=>Guide.End(false)).AddToClassList("footer");ApplyWindowFocus();
        }
        public void ShowTutorialComplete()
        {
            var w=Window("入门练习完成",290,440);w.Root.name="tutorial-complete";
            var report=S.CurrentReport?.completed==true?S.CurrentReport:S.LastReport;
            string outcome=report==null?"练习已完成。":report.failure=="BOTTLE BURST"?"这次瓶体爆裂，回到工坊先检查承压。":"本次飞到 "+report.peak.ToString("F1")+" m。";
            Text(Body(w),"tutorial-completion",outcome+"\n回到工坊，从瓶体和喷嘴开始试一次自己的设计。",19);
            var done=Button(w.Root,"tutorial-finish","进入工坊",()=>Guide.End(true));done.AddToClassList("footer");MakePrimary(done);
            // Closing completion also finishes, rather than leaving practice without an exit.
            Buttons["popover-close"].clicked+=()=>Guide.End(true);ApplyWindowFocus();
        }
        public void ResetTutorialNavigation()
        {ClosePopover();ClearPartApproach();FinishMaterialPage();pendingMaterial=null;MenuExpanded=MaterialsExpanded=false;MaterialPage=0;RequestRow(Club.CanAddPower?"power":"none",true);state=null;}
        public void CloseTutorialUI()
        {waterArc?.CancelGesture();pressureArc?.CancelGesture();foreach(var surface in surfaces)surface.Document.GetComponent<XRToolkitDocumentFilter>()?.ResetContacts();ClosePopover();if(tutorialTip!=null)Show(tutorialTip,false);if(tutorialLine)tutorialLine.enabled=false;ClearTutorialHighlight();}
        void CreateTutorialTip()
        {
            tutorialTip=NewSurface("tutorial-instruction",new Vector2(360,190));TooltipShell(tutorialTip,"tutorial-instruction-card",true);
            var title=Text(tutorialTip.Root,"tutorial-heading","入门练习",21);Absolute(title,new Vector2(18,14),new Vector2(324,30));
            tutorialInstruction=Text(tutorialTip.Root,"tutorial-instruction-copy","",19);Absolute(tutorialInstruction,new Vector2(18,52),new Vector2(324,64));tutorialInstruction.style.whiteSpace=WhiteSpace.Normal;
            var exit=Button(tutorialTip.Root,"tutorial-exit","退出教程",()=>Guide.End(false));Absolute(exit,new Vector2(18,130),new Vector2(130,44));
            var line=new GameObject("Tutorial · current action tether");line.layer=2;line.transform.SetParent(transform,false);tutorialLine=line.AddComponent<LineRenderer>();tutorialInk=new Material(Shader.Find("Universal Render Pipeline/Unlit"));tutorialLine.sharedMaterial=tutorialInk;tutorialLine.positionCount=tutorialPoints.Length;tutorialLine.startWidth=tutorialLine.endWidth=.0008f;tutorialLine.numCapVertices=4;tutorialLine.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;tutorialLine.enabled=false;Show(tutorialTip,false);
        }
        public void RefreshTutorial()
        {
            if(!TutorialPractice){if(tutorialTip!=null)Show(tutorialTip,false);if(tutorialLine)tutorialLine.enabled=false;ClearTutorialHighlight();return;}
            if(tutorialTip==null)CreateTutorialTip();
            bool show=!WindowFocused&&Guide.Step!=XRFirstRunTutorial.Stage.Complete;
            Show(tutorialTip,show);tutorialLine.enabled=show;if(!show){ClearTutorialHighlight();return;}
            Set("tutorial-instruction-copy",Guide.Instruction);PositionTutorial();
            var menu=dock.FirstOrDefault(p=>p.Root.name=="dock-menu-plane");if(menu!=null)Show(menu,false);
            if(Guide.Step>=XRFirstRunTutorial.Stage.Rotate)
            {
                foreach(var tile in row)Show(tile,false);
                var materials=dock.FirstOrDefault(p=>p.Root.name=="dock-materials-plane");if(materials!=null)Show(materials,false);
            }
            if(Buttons.TryGetValue("primary",out var primary))primary.SetEnabled(primary.enabledInHierarchy&&Guide.AllowsPrimary);
        }
        VisualElement TutorialTarget()
        {
            if((Guide.Step==XRFirstRunTutorial.Stage.Nozzle||Guide.Step==XRFirstRunTutorial.Stage.Fins)&&
                (Table.Spatial.Held||Table.Spatial.Materials.Tokens.Any(p=>p&&p.Definition.id==Guide.TargetPart)))return null;
            if(Guide.Step==XRFirstRunTutorial.Stage.Fins&&MaterialPopover&&Controller.Quantity!=3&&Buttons.TryGetValue("quantity-3",out var quantity))return quantity;
            string id=Guide.Step switch
            {
                XRFirstRunTutorial.Stage.Materials=>"dock-materials",
                XRFirstRunTutorial.Stage.Bottle=>"part-B01",
                XRFirstRunTutorial.Stage.Take=>"material-select",
                XRFirstRunTutorial.Stage.Nozzle=>Controller.Category==PartKind.Nozzle?(MaterialPopover?"material-select":"part-P01"):(categories?"category-Nozzle":"category-menu"),
                XRFirstRunTutorial.Stage.Fins=>Controller.Category==PartKind.Fin?(MaterialPopover?"material-select":"part-F01"):(categories?"category-Fin":"category-menu"),
                XRFirstRunTutorial.Stage.Assembly or XRFirstRunTutorial.Stage.Launch=>"primary",
                _=>null
            };
            if(Guide.Step==XRFirstRunTutorial.Stage.Water)return waterArc;
            if(Guide.Step==XRFirstRunTutorial.Stage.Air)return pressureArc;
            if(Guide.Step==XRFirstRunTutorial.Stage.Rotate)return ring;
            return id!=null&&Buttons.TryGetValue(id,out var target)&&IsReady(target)?target:null;
        }
        void ClearTutorialHighlight(){if(tutorialHighlight!=null)tutorialHighlight.RemoveFromClassList("tutorial-target");tutorialHighlight=null;}
        void PositionTutorial()
        {
            if(!TutorialPractice||tutorialTip==null||!tutorialTip.Visible)return;
            float scale=Mathf.Clamp(S.progress.data.uiScale,1,1.5f);var pose=GoalPose(scale);tutorialTip.Transform.localScale=Vector3.one*.32f*.82f*scale;tutorialTip.Transform.SetPositionAndRotation(pose.position,pose.rotation);
            var target=TutorialTarget();var highlight=target as Button;if(highlight!=tutorialHighlight){ClearTutorialHighlight();tutorialHighlight=highlight;tutorialHighlight?.AddToClassList("tutorial-target");}
            var point=Table.Layout.assemblyAnchor.position;
            if(target is XRToolkitArc arc)
            {
                var surface=arc.Pressure?pressureSurface:waterSurface;var p=arc.Point(arc.Value);
                point=surface.Transform.TransformPoint(new Vector3((p.x-380)/500,(380-p.y)/500,0));
            }
            else if(target!=null)point=WorldPoint(target);
            else if(Table.Spatial.Held)
            {
                var socket=Table.Spatial.Sockets.FirstOrDefault(p=>p.Key==Table.Spatial.LockedTarget)??Table.Spatial.Sockets.FirstOrDefault();
                point=socket?socket.transform.position:Table.Spatial.Held.GetComponent<Collider>().bounds.center;
            }
            else
            {
                var token=Table.Spatial.Materials.Tokens.LastOrDefault(p=>p&&p.Definition.id==Guide.TargetPart);
                if(token)point=token.GetComponent<Collider>().bounds.center;
            }
            tutorialLine.enabled=Guide.Step!=XRFirstRunTutorial.Stage.Flight;
            if(!tutorialLine.enabled)return;
            var start=tutorialTip.Transform.TransformPoint(new Vector3((tutorialTip.Size.x*.5f-18)/500,(18-tutorialTip.Size.y*.5f)/500,0));
            for(int i=0;i<tutorialPoints.Length;i++){float t=i/(float)(tutorialPoints.Length-1);tutorialPoints[i]=Vector3.Lerp(start,point,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.008f);}tutorialLine.SetPositions(tutorialPoints);tutorialInk.color=Colour(XRUIColorRole.Action);
        }
        void DisposeTutorial(){ClearTutorialHighlight();if(tutorialLine)Destroy(tutorialLine.gameObject);if(tutorialInk)Destroy(tutorialInk);}
    }
}
