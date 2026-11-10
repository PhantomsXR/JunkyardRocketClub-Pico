#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyMaterialUiRestore(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialUiRestore"));Directory.CreateDirectory(folder);
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            async Task Tap(string id)
            {
                await Until(()=>ui.Buttons.TryGetValue(id,out var b)&&ui.IsReady(b),"Material control unavailable: "+id,8);
                var button=ui.Buttons[id];typeof(Clickable).GetMethod("Invoke",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(button.clickable,new object[]{null});
            }
            var controller=s.Tabletop.Workspace.Controller;controller.ChooseCategory(PartKind.Bottle);ui.EnsureMaterialsVisible();await Until(()=>ui.Buttons.ContainsKey("category-menu")&&ui.IsReady(ui.Buttons["category-menu"]),"Material row did not open",8);await Frames(20);
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            void Field(string name,object value)=>typeof(XRToolkitWorkshopUI).GetField(name,flags).SetValue(ui,value);
            void Sample(string clock,float elapsed,string method){Field(clock,Time.unscaledTime-elapsed);typeof(XRToolkitWorkshopUI).GetMethod(method,flags).Invoke(ui,null);}
            var animatedRow=(System.Collections.Generic.List<XRToolkitWorkshopUI.Surface>)typeof(XRToolkitWorkshopUI).GetField("row",flags).GetValue(ui);
            bool reduceMotion=s.progress.data.uiReduceMotion;s.progress.data.uiReduceMotion=false;
            Field("rowEntering",true);Sample("rowAt",0,"AnimateRow");
            float AngleAt(Vector3 p)=>Mathf.Atan2(p.x,-p.z)*Mathf.Rad2Deg;
            var first=animatedRow[0];
            check(Mathf.Abs(Mathf.DeltaAngle(AngleAt(first.Offset),AngleAt(first.Offset+first.MotionOffset))+7)<.02f,"Original row entrance begins seven degrees along the arc, rather than the shortened two-degree motion");
            Sample("rowAt",.10f,"AnimateRow");
            check(animatedRow[0].Root.style.opacity.value>animatedRow[1].Root.style.opacity.value&&animatedRow[1].Root.style.opacity.value>0&&animatedRow[2].Root.style.opacity.value==0,"Row entrance retains the original 65 ms stagger instead of appearing almost simultaneously");
            Sample("rowAt",XRRadialReveal.DelayFor(animatedRow.Count-1)+XRRadialReveal.TravelSeconds+.01f,"AnimateRow");
            check(animatedRow.All(p=>p.InputReady&&p.MotionOffset.sqrMagnitude<.00000001f),"The original entrance settles each item at its authored interactive position");
            var category=ui.Surfaces.Single(p=>p.Root.Contains(ui.Buttons["category-menu"]));var pager=ui.Surfaces.Single(p=>p.Root.name=="material-page-plane"&&p.Visible);
            float Angle(XRToolkitWorkshopUI.Surface p)=>Mathf.Atan2(p.Offset.x,-p.Offset.z)*Mathf.Rad2Deg;
            check(Mathf.Abs(Angle(category)+42)<.1f&&Mathf.Abs(Angle(pager)-42)<.1f,"Material category and paging controls keep their original authored positions");
            var categoryAt=category.Transform.position;var pagerAt=pager.Transform.position;
            ui.ChangeMaterialPage(1);
            check(ui.MaterialPageSliding&&ui.OutgoingMaterialPage.Count>0&&ui.OutgoingMaterialPage.All(p=>p.Root.name.StartsWith("part-",StringComparison.Ordinal)),"Paging animates material items only");
            check(category.Visible&&pager.Visible&&category.Transform.position==categoryAt&&pager.Transform.position==pagerAt,"Category and paging controls do not leave or move when changing page");
            var newPage=animatedRow.Where(p=>p.Root.name.StartsWith("part-",StringComparison.Ordinal)).ToArray();
            check(newPage.Length>0&&newPage.All(p=>Mathf.Abs(p.MotionOffset.z+.045f)<.0001f),"Original paging starts incoming items 45 mm away in the authored tabletop coordinates");
            Sample("pageAt",.10f,"AnimateMaterialPage");
            check(ui.OutgoingMaterialPage.All(p=>p.Root.style.opacity.value>0&&p.Root.style.opacity.value<1&&!p.InputReady)&&newPage.All(p=>p.Root.style.opacity.value>0&&p.Root.style.opacity.value<1&&!p.InputReady),"Paging retains the original overlapping outgoing and incoming motion at 100 ms");
            await Until(()=>!ui.MaterialPageSliding,"Material page did not settle",8);await Frames(20);
            check(category.Transform.position==categoryAt&&pager.Transform.position==pagerAt&&Mathf.Abs(Angle(category)+42)<.1f&&Mathf.Abs(Angle(pager)-42)<.1f,"A shorter last page cannot trigger row compaction or change the original animation endpoints");
            check(!ui.Buttons.ContainsKey("materials-stow-all")&&!ui.Surfaces.Any(p=>p.Root.name=="materials-stow-all-plane"),"The unwanted all-stow button and its plane are removed");
            CaptureUsabilityDetail(s,"01-material-page",s.Tabletop.Layout.assemblyAnchor.position,new Vector3(0,.5f,-.5f),folder,60);
            await Tap("category-menu");var oldRow=animatedRow.ToArray();Sample("rowAt",.05f,"AnimateRow");
            check(oldRow[0].Root.style.opacity.value==1&&oldRow.Last().Root.style.opacity.value<1&&oldRow.Last().Root.style.opacity.value>0&&!ui.Buttons.ContainsKey("category-Bottle"),"Original exit runs from the last item backward and finishes before the next row is built");
            await Until(()=>ui.Buttons.ContainsKey("category-Bottle")&&ui.IsReady(ui.Buttons["category-Bottle"]),"Categories did not replace material items",8);
            check(!ui.Buttons.ContainsKey("category-items"),"The unwanted return-to-materials entry is removed");
            check(!ui.Surfaces.Any(p=>p.Visible&&p.Root.name.StartsWith("part-",StringComparison.Ordinal)),"Category selection replaces the material row rather than adding another row");
            CaptureUsabilityDetail(s,"02-categories",s.Tabletop.Layout.assemblyAnchor.position,new Vector3(0,.5f,-.5f),folder,60);
            await Tap("category-Bottle");await Until(()=>ui.Buttons.ContainsKey("category-menu")&&ui.IsReady(ui.Buttons["category-menu"]),"Selecting a category did not restore material items",8);
            check(!ui.Buttons.ContainsKey("category-items")&&!ui.Surfaces.Any(p=>p.Visible&&p.Root.name.StartsWith("category-",StringComparison.Ordinal)&&p.Root.name!="category-menu-plane"),"Choosing a category returns directly to materials with the original row transition");
            var window=ui.Window("动画验证",260,300);window.IntroAt=Time.unscaledTime;typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);
            check(window.Root.style.opacity.value==0&&Mathf.Abs(window.Root.style.translate.value.y.value-6)<.001f,"Window entrance restores its original six-pixel starting offset");
            window.IntroAt=Time.unscaledTime-.201f;typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);
            check(window.IntroAt<0&&window.InputReady&&window.Root.style.opacity.value==1,"Window entrance completes at its original 200 ms duration");
            // Refresh runs at 20 Hz; two very fast Editor frames need not include
            // that tick. Observe the open state before testing the closing edge.
            await Frames(2);ui.Refresh();
            var hiddenDock=(System.Collections.Generic.List<XRToolkitWorkshopUI.Surface>)typeof(XRToolkitWorkshopUI).GetField("dock",flags).GetValue(ui);
            check(hiddenDock.All(p=>!p.Visible),"An open window hides the dock before testing its restored entrance");
            ui.ClosePopover();window.CloseAt=Time.unscaledTime-.07f;typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);
            check(Mathf.Abs(window.Root.style.opacity.value-.5f)<.002f,"Window exit reaches half opacity at the original 70 ms midpoint");
            window.CloseAt=Time.unscaledTime-.141f;typeof(XRToolkitWorkshopUI).GetMethod("AnimatePresentation",flags).Invoke(ui,null);ui.Refresh();
            var dock=(System.Collections.Generic.List<XRToolkitWorkshopUI.Surface>)typeof(XRToolkitWorkshopUI).GetField("dock",flags).GetValue(ui);
            check(dock.All(p=>p.Visible&&!p.InputReady&&p.Root.style.opacity.value==0),"Closing a window replays the original dock entrance instead of displaying buttons instantly");
            Sample("dockAt",.10f,"AnimateRow");
            check(dock[0].Root.style.opacity.value>dock[1].Root.style.opacity.value&&dock[1].Root.style.opacity.value>0&&dock[2].Root.style.opacity.value==0,"Repeated dock entrance retains the same original stagger as first display");
            Sample("dockAt",XRRadialReveal.DelayFor(dock.Count-1)+XRRadialReveal.TravelSeconds+.01f,"AnimateRow");s.progress.data.uiReduceMotion=reduceMotion;
            await VerifyFourItemMaterialPages(s,ui,check);
        }
    }
}
#endif
