using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        static readonly PartKind[] fullMaterialKinds={PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility};
        static readonly PartKind[] tutorialMaterialKinds={PartKind.Bottle,PartKind.Nozzle,PartKind.Fin};
        PartKind[] MaterialKinds=>TutorialPractice?tutorialMaterialKinds:fullMaterialKinds;
        int materialCategoryPage;
        int MaterialCategoryPages=>Mathf.Max(1,Mathf.CeilToInt(MaterialKinds.Length/(float)MaterialItemsPerPage));
        List<Surface> BuildMaterialCategoryItems()
        {
            materialCategoryPage=Mathf.Clamp(materialCategoryPage,0,MaterialCategoryPages-1);
            var kinds=MaterialKinds.Skip(materialCategoryPage*MaterialItemsPerPage).Take(MaterialItemsPerPage).ToArray();var result=new List<Surface>(kinds.Length);
            for(int i=0;i<kinds.Length;i++)
            {var kind=kinds[i];result.Add(Tile(row,"category-"+kind,HeightWorkshopUI.CategoryName(kind),kind.ToString(),XRAssemblySceneLayout.InteractionRowRadius,(i-(kinds.Length-1)*.5f)*13,()=>Controller.ChooseCategory(kind)));}
            return result;
        }
        void ChangeMaterialCategoryPage(int delta)
        {
            if(rowMode!="categories"||rowChanging||rowEntering||pageSliding||Time.unscaledTime<pageReadyAt)return;
            int page=Mathf.Clamp(materialCategoryPage+delta,0,MaterialCategoryPages-1);if(page==materialCategoryPage)return;ClosePopover();
            pageDirection=page>materialCategoryPage?1:-1;pageAt=Time.unscaledTime;pageReadyAt=pageAt+.30f;pageSliding=true;
            foreach(var surface in row.ToArray())
            {
                if(surface.Root.name.StartsWith("category-",StringComparison.Ordinal))
                {Forget(surface.Root);SetInputReady(surface,false);row.Remove(surface);outgoingPage.Add(surface);}
                else{SetInputReady(surface,false);surface.Document.GetComponent<XRToolkitDocumentFilter>().ResetContacts();}
            }
            materialCategoryPage=page;incomingPage.AddRange(BuildMaterialCategoryItems());
            foreach(var surface in incomingPage){SetInputReady(surface,false);surface.Root.style.opacity=0;surface.MotionOffset=Vector3.back*(.045f*pageDirection);Place(surface);}
            Set("material-category-page",(materialCategoryPage+1)+" / "+MaterialCategoryPages);
        }
    }
}
