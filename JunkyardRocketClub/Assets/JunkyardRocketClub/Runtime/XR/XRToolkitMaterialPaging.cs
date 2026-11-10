using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        readonly List<Surface> outgoingPage=new(),incomingPage=new();bool pageSliding;float pageAt,pageReadyAt;int pageDirection;
        public bool MaterialPageSliding=>pageSliding;
        public IReadOnlyList<Surface> OutgoingMaterialPage=>outgoingPage;
        List<Surface> BuildMaterialItems()
        {
            MaterialPage=Mathf.Clamp(MaterialPage,0,MaterialPages-1);var items=MaterialCatalog.Where(d=>d.kind==Controller.Category).Skip(MaterialPage*MaterialItemsPerPage).Take(MaterialItemsPerPage).ToArray();var result=new List<Surface>(items.Length);
            for(int i=0;i<items.Length;i++)
            {
                var part=items[i];var tile=Tile(row,"part-"+part.id,ShortMaterialName(part),part.kind.ToString(),XRAssemblySceneLayout.InteractionRowRadius,(i-(items.Length-1)*.5f)*14,
                    ()=>{if(MaterialPopover&&Controller.Selected==part)Controller.CancelSelection();else Controller.Inspect(part);});
                row.Remove(tile);row.Insert(Mathf.Min(1+i,row.Count),tile);result.Add(tile);
            }
            return result;
        }
        void SlideMaterialPage(int delta)
        {
            if(rowMode!="materials"||rowChanging||rowEntering||pageSliding||Time.unscaledTime<pageReadyAt)return;
            int page=Mathf.Clamp(MaterialPage+delta,0,MaterialPages-1);if(page==MaterialPage)return;ClosePopover();
            pageDirection=page>MaterialPage?1:-1;pageAt=Time.unscaledTime;pageReadyAt=pageAt+.30f;pageSliding=true;
            foreach(var s in row.ToArray())
            {
                if(s.Root.name.StartsWith("part-",StringComparison.Ordinal)){Forget(s.Root);SetInputReady(s,false);row.Remove(s);outgoingPage.Add(s);}
                else{SetInputReady(s,false);s.Document.GetComponent<XRToolkitDocumentFilter>().ResetContacts();}
            }
            MaterialPage=page;incomingPage.AddRange(BuildMaterialItems());
            foreach(var s in incomingPage){SetInputReady(s,false);s.Root.style.opacity=0;s.MotionOffset=Vector3.back*(.045f*pageDirection);Place(s);}
            Set("material-page",(MaterialPage+1)+" / "+MaterialPages);
        }
        void AnimateMaterialPage()
        {
            if(!pageSliding)return;bool reduced=S.progress.data.uiReduceMotion;
            float exit=Mathf.Clamp01((Time.unscaledTime-pageAt)/.18f),enter=Mathf.Clamp01((Time.unscaledTime-pageAt-.055f)/.22f);
            foreach(var s in outgoingPage){s.MotionOffset=reduced?Vector3.zero:Vector3.forward*(.045f*pageDirection*Ease(exit));s.Root.style.opacity=1-Mathf.SmoothStep(0,1,exit);Place(s);}
            foreach(var s in incomingPage){s.MotionOffset=reduced?Vector3.zero:Vector3.forward*(.045f*pageDirection*(Ease(enter)-1));s.Root.style.opacity=Mathf.SmoothStep(0,1,enter);Place(s);}
            if(exit>=1){foreach(var s in outgoingPage.ToArray())Remove(s);outgoingPage.Clear();}
            if(enter>=1)FinishMaterialPage();
        }
        void FinishMaterialPage()
        {
            if(!pageSliding)return;foreach(var s in outgoingPage.ToArray())Remove(s);outgoingPage.Clear();
            foreach(var s in incomingPage){s.MotionOffset=Vector3.zero;s.Root.style.opacity=1;Place(s);}incomingPage.Clear();pageSliding=false;
            foreach(var s in row)SetInputReady(s,true);
        }
    }
}
