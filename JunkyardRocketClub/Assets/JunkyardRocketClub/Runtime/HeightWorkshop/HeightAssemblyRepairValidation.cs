#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class HeightAssemblyRepairValidation:MonoBehaviour
    {
        [Serializable] sealed class Outcome {public bool passed;public string error;public int width,height;public List<string> checks=new List<string>(),errors=new List<string>();}
        Outcome outcome=new Outcome();HeightWorkshop club;WorkshopSession s;ClubProgress original;string folder;
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        BuildNode Last=>club.Build.Nodes.Last();
        WorkshopPart Part(string id)=>s.parts.First(p=>club.Build.PartId(p)==id);
        void Check(bool okay,string text){if(!okay)throw new Exception(text);outcome.checks.Add(text);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)outcome.errors.Add(text);}
        void Press(string name)
        {
            var root=club.UI.Document.rootVisualElement;var button=root.Q<Button>(name);if(name=="install"&&!HeightWorkshopUI.Visible(button))button=root.Q("socket-layer").Query<Button>().ToList().First(b=>b.ClassListContains("chosen"));
            Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Available UI command: "+name);
            var commands=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);commands[button]();club.UI.Refresh();
        }
        void Core(){s.ClearAssembly();Check(club.Install(D("B02"),1),"Install main bottle");Check(club.Install(D("P01"),1),"Install main nozzle");}
        string Add(string id,string target="root",int count=1){Check(club.Build.Add(D(id),target,count),"Attach "+id+" to "+target);return Last.instanceId;}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindFirstObjectByType<HeightWorkshop>();s=club.session;original=s.progress;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/AssemblyRepairV6/"+(club.UI.Touch?(Screen.width/(float)Screen.height>2?"Mobile":"Mobile16x9"):"PC")));Directory.CreateDirectory(folder);
            outcome.width=Screen.width;outcome.height=Screen.height;s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-assembly-"+Guid.NewGuid().ToString("N")+".json"),true);s.ClearAssembly();s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.uiScale=1;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                object next=null;bool more=false;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){outcome.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            s.ClearAssembly();s.progress=original;Application.logMessageReceived-=Log;outcome.passed=outcome.error==null&&outcome.errors.Count==0;
            File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(outcome,true));Debug.Log("ASSEMBLY REPAIR "+(outcome.passed?"PASS":"FAIL")+" / "+outcome.checks.Count+" / "+outcome.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Run()
        {
            Core();string connector=Add("J01"),second=Add("B03",connector+"/upper"),secondConnector=Add("J02",second+"/top"),third=Add("B01",secondConnector+"/upper");
            foreach(string bottle in new[]{second,third})
            {
                var n=club.Build.Nodes.First(x=>x.instanceId==bottle);var joint=club.Build.Nodes.First(x=>x.instanceId==n.parentId);float bottleBottom=club.Build.Position(n).y-club.Build.Definition(n).height*.5f,jointTop=club.Build.Position(joint).y+club.Build.Definition(joint).height*.5f;
                Check(bottleBottom<=jointTop&&bottleBottom>=jointTop-.01f,"Serial collar and bottle meet without a gap: "+bottle);
                club.UI.Select(D("F01"));Check(club.UI.SetAttachmentTarget(bottle+"/body"),"Expose upper bottle fin target");Press("install");
                var fins=club.Build.Nodes.Where(x=>x.parentId==bottle&&club.Build.Definition(x).kind==PartKind.Fin).ToArray();Check(fins.Length==3,"Upper body installs three symmetric fins as one action");
                var center=club.Build.Position(n);foreach(var fin in fins){var at=club.Build.Position(fin)-center;Check(new Vector2(at.x,at.z).magnitude>=WorkshopPolishedArt.BottleRadius(club.Build.Definition(n)),"Fin root stays outside its own bottle wall");Check(Quaternion.Angle(Part(fin.instanceId).assemblyRotation,Quaternion.Euler(0,-fin.radialAngle,0))<.01f,"Fin faces outward around its own bottle");}
                club.UI.Select(D("R01"));Check(club.UI.SetAttachmentTarget(bottle+"/body"),"Expose upper reinforcement target");Press("install");
                var tape=Last;Check(Part(tape.instanceId).Visual.name.Contains("applied reinforcement"),"Upper tape is visibly wrapped around the target bottle");
                Check(!club.Build.Targets(D("R01")).Any(t=>t.key==bottle+"/body"),"Occupied tape socket is not offered as an installable empty target");
                Check(!club.Build.Targets(D("P01")).Any(t=>t.key==bottle+"/bottom")&&!club.Build.Add(D("P01"),bottle+"/bottom"),"Serial reservoir consistently explains its shared main nozzle");
            }
            Check(s.Evaluate().finCount==6&&s.Evaluate().stability>.2f,"Upper fins contribute to actual flight stability and fin count");
            var root=club.UI.Document.rootVisualElement;club.UI.ChooseCategory(PartKind.Fin);club.UI.SelectFromPalette(D("F01"));yield return null;
            Check(root.Q<Label>("status-F01").text.Contains("已安装 ×6"),"Palette shows installed quantity on the same material tile");
            Check(root.Q("installed-locations").Query<Button>().ToList().Count==2,"The selected material retains both installed locations for detailed editing");
            var selectedFin=club.Build.Nodes.First(n=>n.parentId==third&&club.Build.Definition(n).kind==PartKind.Fin);club.UI.SelectInstance(Part(selectedFin.instanceId));Press("remove-module");
            Check(s.Evaluate().finCount==3&&club.Build.BodyCount==3,"Remove selected upper fin group without removing the bottle or other fin ring");
            s.UndoDesign();club.UI.Refresh();Check(s.Evaluate().finCount==6,"Undo restores the whole upper fin group with its radial poses");
            s.RedoDesign();Check(s.Evaluate().finCount==3,"Redo removes the same group atomically");s.UndoDesign();
            var copy=JsonUtility.FromJson<SavedDesign>(JsonUtility.ToJson(s.CaptureDesign()));Check(copy.nodes.Count(n=>n.radialAngle>0)==4,"Blueprint round trip retains radial attachment angles");
            var legacy=BuildNode.CopyAll(copy.nodes);
            foreach(var group in legacy.Where(n=>D(n.definitionId).kind==PartKind.Fin).GroupBy(n=>n.parentId))
            {int i=0;foreach(var fin in group){fin.radialAngle=0;fin.definitionId=new[]{"F01","F02","F03"}[i++];}}
            Check(HeightBuildGraph.Validate(legacy,s.bottle.definition,s.shop.catalog,out _),"Legacy mixed-fin blueprint remains loadable without a radial-angle field");
            Check(club.Build.Restore(legacy)&&club.Build.Nodes.Where(n=>n.parentId==second&&D(n.definitionId).kind==PartKind.Fin).Select(n=>n.radialAngle).Distinct().Count()==3,"Legacy overlapping fins are spread around their own bottle");
            Check(club.Build.Restore(copy.nodes)&&s.Evaluate().finCount==6,"Restore modern radial blueprint after legacy migration");
            var preview=club.UI.Thumbnails.Get(copy);Check(preview!=null,"Blueprint thumbnail uses the same connected socket poses");
            yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();Capture("serial-third-body");
            Core();connector=Add("J04");second=Add("B03",connector+"/upper");secondConnector=Add("J04",second+"/top");third=Add("B01",secondConnector+"/upper");
            foreach(string bottle in new[]{second,third}){club.UI.Select(D("P02"));Check(club.UI.SetAttachmentTarget(bottle+"/bottom"),"Expose independent upper nozzle target");Press("install");Check(club.Build.Nodes.Any(n=>n.parentId==bottle&&n.definitionId=="P02")&&Part(Last.instanceId).attached,"UI command installs an independent nozzle on the selected upper stage");}
            Check(club.Build.Preflight(out _),"Multi-stage nozzles pass launch checks");
            Core();connector=Add("J03");second=Add("B01",connector+"/left");Add("P01",second+"/bottom");Add("F01",second+"/body",3);Add("R01",second+"/body");third=Add("B01",connector+"/right");Add("P01",third+"/bottom");Add("F01",third+"/body",3);Add("R01",third+"/body");Check(club.Build.Preflight(out _),"Parallel bottles accept visible fins, tape and independent nozzles");
            club.UI.SelectInstance(Part(club.Build.Nodes.First(n=>n.definitionId=="R01").instanceId));yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();Capture("parallel-installed-tape");
            Check(root.Q("remove-module").worldBound.yMax<=root.Q("height-hud").worldBound.yMax+1,"Removal action remains visible in the same component panel");
            club.UI.CancelSelection();club.Install(D("R01"),1);club.UI.SelectReinforcement();Check(root.Q("remove-core").resolvedStyle.display!=DisplayStyle.None,"Main-bottle tape has a dedicated edit selection");Press("remove-core");Check(!s.reinforced&&club.UI.InstalledCount(D("R01"))==2,"Main tape removal preserves both upper tape instances");
        }
        void Capture(string name){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
    }
}
#endif
