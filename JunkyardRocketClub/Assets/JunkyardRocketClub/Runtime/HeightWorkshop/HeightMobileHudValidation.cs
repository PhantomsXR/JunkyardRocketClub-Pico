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
    public sealed class HeightMobileHudValidation:MonoBehaviour
    {
        [Serializable] sealed class Report {public bool passed;public int width,height;public float freeWorkshopPercent,trayPercent;public string error;public List<string> checks=new List<string>(),errors=new List<string>();}
        Report report=new Report();HeightWorkshop club;WorkshopSession s;ClubProgress original;string folder;VisualElement root;
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        void Check(bool value,string text){if(!value)throw new Exception(text);report.checks.Add(text);}
        static bool Inside(Rect a,Rect b)=>a.xMin>=b.xMin-1&&a.yMin>=b.yMin-1&&a.xMax<=b.xMax+1&&a.yMax<=b.yMax+1;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(message);}
        void Press(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Visible command: "+name);
            var commands=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(club.UI);commands[b]();club.UI.Refresh();
        }
        IEnumerator Settle(){club.UI.Refresh();for(int i=0;i<8;i++)yield return null;yield return new WaitForEndOfFrame();}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindFirstObjectByType<HeightWorkshop>();s=club.session;root=club.UI.Document.rootVisualElement;original=s.progress;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MobileHudV7/"+(Screen.width/(float)Screen.height>2?"Wide":"16x9")));Directory.CreateDirectory(folder);
            report.width=Screen.width;report.height=Screen.height;s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-hud-"+Guid.NewGuid().ToString("N")+".json"),true);s.ClearAssembly();s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.fill=.3f;s.pressure=0;s.liquid=WorkshopAssets.Active.liquids.First(d=>d.id=="water");club.RestorePreparation(0);
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            club.UI.CloseMobileCategories();club.UI.EditorSafeArea=null;s.ClearAssembly();s.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.error==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("PHONE HUD "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.error);UnityEditor.EditorApplication.isPlaying=false;
        }
        IEnumerator Run()
        {
            Check(club.UI.Touch,"Uses the independent phone HUD");club.Install(D("B02"),1);club.Install(D("P01"),1);
            string Add(string id,string target="root",int count=1){Check(club.Build.Add(D(id),target,count),"Fixture attach "+id);return club.Build.Nodes.Last().instanceId;}
            string joint=Add("J01"),second=Add("B03",joint+"/upper"),joint2=Add("J02",second+"/top"),third=Add("B01",joint2+"/upper");Add("F01",second+"/body",3);Add("R01",second+"/body");Add("F01",third+"/body",3);Add("R01",third+"/body");
            club.UI.ChooseCategory(PartKind.Fin);s.Notify("设计已返回 · 改一个零件再试试");yield return Settle();
            Check(!HeightWorkshopUI.Visible(root.Q("toast")),"Returning to the bench never shows the large floating notice");
            Check(root.Q<Label>("autosave").text=="已回到工作台","Routine feedback uses the existing header status line");
            Check(!HeightWorkshopUI.Visible(root.Q("toast-undo")),"Ordinary feedback does not acquire an unrelated undo action");
            Check(!HeightWorkshopUI.Visible(root.Q("goal-note"))&&!HeightWorkshopUI.Visible(root.Q("object-name"))&&!HeightWorkshopUI.Visible(root.Q("assembly-summary")),"Phone hides duplicate goal, object name and summary overlays");
            Check(root.Q("top-bar").Contains(root.Q("workshop-tools")),"Undo and camera tools live in the header instead of covering the scene");
            report.freeWorkshopPercent=club.UI.BenchArea.width*club.UI.BenchArea.height*100;report.trayPercent=root.Q("selection-panel").worldBound.height/root.Q("height-hud").worldBound.height*100;
            Check(report.freeWorkshopPercent>53&&report.trayPercent<19,"Default phone reserves most of the screen for the actual rocket");Capture("clean-hud");
            int undo=0;club.UI.Toast("已删除测试蓝图",()=>undo++);yield return Settle();
            Check(HeightWorkshopUI.Visible(root.Q("toast")),"A message with its own undo action can still appear");
            Check(root.Q("toast").worldBound.height<=root.Q("height-hud").worldBound.height*.16f&&root.Q("toast").worldBound.xMin>root.Q("height-hud").worldBound.center.x,"Action feedback stays compact at the edge");
            Press("toast-undo");Check(undo==1&&!HeightWorkshopUI.Visible(root.Q("toast")),"Explicit undo fires once and dismisses its message");
            foreach(float scale in new[]{1f,1.25f,1.5f})foreach(bool left in new[]{false,true})foreach(bool cutout in new[]{false,true})
            {
                s.progress.data.uiScale=scale;s.progress.data.uiLeftHanded=left;club.UI.EditorSafeArea=cutout?new Rect(Screen.width*.05f,Screen.height*.025f,Screen.width*.93f,Screen.height*.975f):new Rect(0,0,Screen.width,Screen.height);club.UI.CancelSelection();yield return Settle();
                string label=$"scale{scale} left{left} cutout{cutout}";var safe=root.Q("height-hud").worldBound;
                foreach(string name in new[]{"settings-open","collection-open","category-menu","camera-reset","undo","primary"})
                {var button=root.Q<Button>(name);Check(Inside(button.worldBound,safe),label+" safe control "+name);var picked=root.panel.Pick(button.worldBound.center);Check(picked==button||button.Contains(picked),label+" hittable control "+name);}
                Press("category-menu");yield return Settle();Check(club.UI.MobileCategoryOpen&&Inside(root.Q("category-popover").worldBound,safe),label+" category picker fits safe area");
                foreach(var b in root.Q("categories").Children().OfType<Button>())Check(HeightWorkshopUI.Visible(b)&&Inside(b.worldBound,root.Q("category-popover").worldBound),label+" reachable category "+b.userData);
                Check(club.UI.BlocksPointer(s.rig.view.WorldToScreenPoint(s.bottle.transform.position)),label+" open picker prevents click-through into the rocket");
                Press("category-Nozzle");Check(!club.UI.MobileCategoryOpen&&club.UI.Selected.kind==PartKind.Nozzle,label+" choosing a category dismisses the picker");
                club.UI.ChooseCategory(PartKind.Fin);
            }
            s.progress.data.uiScale=1;s.progress.data.uiLeftHanded=false;club.UI.EditorSafeArea=null;club.UI.ChooseCategory(PartKind.Fin);yield return Settle();Press("category-menu");yield return Settle();Capture("category-picker");
            var point=root.Q("height-hud").worldBound.center;var dismiss=root.panel.Pick(point);
            Check(dismiss==root.Q("mobile-menu-dismiss"),"Empty world space targets the transparent menu dismissal surface");
            using(var e=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,mousePosition=point,button=0}))dismiss.SendEvent(e);
            Check(!club.UI.MobileCategoryOpen&&club.UI.BlocksPointer(s.rig.view.WorldToScreenPoint(s.bottle.transform.position)),"Outside pointer event dismisses the picker without clicking through");
            club.UI.SelectFromPalette(D("F01"));yield return Settle();club.UI.Toast("当前接口已占用，请选择其他接口。",important:true);yield return Settle();
            Check(!HeightWorkshopUI.Visible(root.Q("toast"))&&root.Q("placement-bar").ClassListContains("placement-error")&&root.Q<Button>("placement-info").text=="原因","Actionable validation stays beside the component controls");Capture("component-feedback");
            club.UI.CancelSelection();Check(!root.Q<Label>("hint").text.Contains("接口已占用"),"Leaving the component clears its stale validation message");
        }
        void Capture(string name){var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
    }
}
#endif
