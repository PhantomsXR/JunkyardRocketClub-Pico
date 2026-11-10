#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyFourItemMaterialPages(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var controller=s.Tabletop.Workspace.Controller;
            async Task Settled()=>await Until(()=>!ui.MaterialRowTransitioning,"Four-item material row did not settle",8);
            async Task Tap(string id)
            {await Until(()=>ui.Buttons.TryGetValue(id,out var button)&&ui.IsReady(button),"Four-item paging control unavailable: "+id,8);typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui.Buttons[id].clickable,new object[]{null});await Frames(2);await Settled();}
            foreach(PartKind kind in Enum.GetValues(typeof(PartKind)))
            {
                var expected=s.shop.catalog.Where(part=>part.kind==kind).Select(part=>part.id).ToArray();controller.ChooseCategory(kind);ui.EnsureMaterialsVisible();await Settled();await Frames(8);
                int pages=Mathf.Max(1,Mathf.CeilToInt(expected.Length/4f));check(ui.MaterialPages==pages,kind+": material page count is based on four items");
                var seen=new HashSet<string>();
                for(int page=0;page<pages;page++)
                {
                    var actual=ui.Buttons.Keys.Where(id=>id.StartsWith("part-",StringComparison.Ordinal)&&s.shop.catalog.Any(part=>id=="part-"+part.id)).Select(id=>id.Substring(5)).ToArray();
                    check(actual.Length<=4&&new HashSet<string>(actual).SetEquals(expected.Skip(page*4).Take(4)),kind+": page "+(page+1)+" displays the correct four-or-fewer items without skipping materials");foreach(var id in actual)if(!seen.Add(id))throw new InvalidOperationException("Repeated material across pages: "+id);
                    check(ui.Buttons.ContainsKey("material-next")== (pages>1),kind+": page controls exist only for a multi-page catalog");
                    if(page<pages-1)await Tap("material-next");
                }
                check(seen.SetEquals(expected),kind+": every material remains reachable after changing page size");
            }
            ui.ShowCategories();await Settled();await Frames(8);
            if(ui.Buttons.TryGetValue("material-category-previous",out var previous)&&previous.enabledSelf)await Tap("material-category-previous");
            var categories=new HashSet<string>();var pager=ui.Surfaces.Single(surface=>surface.Root.name=="material-category-page-plane"&&!surface.Closing);var position=pager.Transform.position;
            for(int page=0;page<2;page++)
            {
                var visible=ui.Buttons.Keys.Where(id=>id.StartsWith("category-",StringComparison.Ordinal)&&id!="category-menu").ToArray();check(visible.Length==4,"Material categories page "+(page+1)+" contains exactly four choices");foreach(var id in visible)categories.Add(id);
                if(page==0)await Tap("material-category-next");
            }
            check(categories.Count==8&&pager.Transform.position==position,"All eight material categories remain reachable while their pager keeps its authored position");
            await Tap("category-Weight");check(controller.Category==PartKind.Weight&&!ui.MaterialCategoriesVisible,"Selecting a second-page category directly restores its material items without adding a back button");
        }
    }
}
#endif
