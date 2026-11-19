using UnityEngine;
using System.Linq;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        RocketPartDefinition pendingMaterial,purchasedMaterial;
        Surface purchaseCueTag;
        internal void ConfirmMaterialPurchase(RocketPartDefinition definition)
        {
            purchasedMaterial=definition;
            // Keep the wallet counter, but let the reopened material card own the sound.
            TickWalletFeedback(false);
        }
        // World up keeps all reading surfaces free of head roll.
        public Quaternion UserFacingRotation(Vector3 position)
        {
            var direction=position-S.rig.view.transform.position;
            if(direction.sqrMagnitude<.0001f)direction=Table.Layout.playSpaceAnchor.forward;
            return Quaternion.LookRotation(direction,Vector3.up);
        }
        string ShortMaterialName(RocketPartDefinition definition)
        {
            if(definition.id=="B09")return "厚壁 1L";if(definition.id=="B10")return "超轻 500";
            if(definition.id=="J06")return "轻量并联";if(definition.id=="J08")return "大流量阀";if(definition.id=="U05")return "加长翼座";
            if(definition.kind==PartKind.Bottle)return Mathf.RoundToInt(definition.capacity*1000)+" mL";
            if(definition.kind==PartKind.Fin)return definition.title.Replace("尾翼","");
            if(definition.kind==PartKind.Nozzle)return definition.title.Replace("喷嘴","");
            switch(definition.ability){case ModuleAbility.Spring:return "弹簧";case ModuleAbility.Balloon:return "气球";case ModuleAbility.FinExtension:return "延长座";case ModuleAbility.Fairing:return "整流套";case ModuleAbility.DelayValve:return "延时阀";case ModuleAbility.Parallel:return "并联架";case ModuleAbility.Separation:return "快拆";case ModuleAbility.Serial:return definition.title.Replace("连接器","接头");}
            return definition.title;
        }
        Surface MaterialTag(RocketPartDefinition definition,float height)
        {
            var source=Buttons.TryGetValue("part-"+definition.id,out var item)?item:sourceButton;
            return ItemTag("material-tag",definition.title,source,height);
        }
        Surface ItemTag(string id,string title,VisualElement source,float height)
        {
            ClosePopover();Popup=NewSurface(id,new Vector2(276,height));MaterialPopover=true;Popup.Source=source;Popup.Root.AddToClassList("material-tag");
            TooltipShell(Popup,"material-tag-shell");Popup.Transform.localScale*=.82f;PositionMaterialTag(Popup,source);
            if(source?.panel!=null)Popup.Document.gameObject.AddComponent<XRToolkitTagTether>().Setup(this,Popup,source,Colour(XRUIColorRole.WindowIcon));
            Text(Popup.Root,"popover-title",title,19).AddToClassList("tag-title");FrameWindow(Popup);return Popup;
        }
        public void PositionMaterialTag(Surface tag,VisualElement source)
        {
            float workspace=XRDisplayPolicy.WorkspaceScale;
            var point=source?.panel!=null?WorldPoint(source):Table.Layout.assemblyAnchor.position+Table.Layout.playSpaceAnchor.rotation*(new Vector3(0,0,-.31f)*workspace);
            var bottom=point+Table.Layout.playSpaceAnchor.rotation*(new Vector3(0,.065f,.045f)*workspace);
            var center=bottom+Vector3.up*(tag.Size.y*tag.Transform.lossyScale.y/1000);
            tag.Transform.SetPositionAndRotation(center,UserFacingRotation(center));
        }
        public void Material(RocketPartDefinition d)
        {
            if(!Buttons.TryGetValue("part-"+d.id,out var item)||item.panel==null||!IsReady(item)){pendingMaterial=d;return;}
            pendingMaterial=null;
            bool quantity=d.kind==PartKind.Fin||d.kind==PartKind.Weight;var w=MaterialTag(d,quantity?204:148);
            bool purchased=purchasedMaterial==d;
            if(purchased){purchasedMaterial=null;purchaseCueTag=w;}
            string parameters=purchased?"✓ 已购买 · 库存 "+S.progress.StockCount(d.id):
                XRMaterialCard.Parameters(d)+(S.progress.HasPermanentWallet?"\n库存 "+S.progress.StockCount(d.id)+" · 单价 "+d.price+" 金币":"");
            var status=Text(w.Root,"material-parameters",parameters,15,true);status.AddToClassList("tag-parameters");
            if(purchased){themed.RemoveAll(t=>t.element==status&&t.kind==0);Theme(status,XRUIColorRole.SocketReady);}
            Theme(status,XRUIColorRole.WindowSection,1);
            var info=Button(w.Root,"material-info","i",()=>MaterialDetails(d));info.AddToClassList("tag-info");
            if(quantity)
            {
                var choices=new VisualElement();choices.AddToClassList("tag-quantities");w.Root.Add(choices);
                for(int i=1;i<=4;i++){int count=i;var b=Button(choices,"quantity-"+i,i.ToString(),()=>{Controller.SetQuantity(count);for(int n=1;n<=4;n++)Buttons["quantity-"+n].EnableInClassList("selected",n==count);});b.EnableInClassList("selected",Controller.Quantity==count);}
            }
            var take=Button(w.Root,"material-select",S.progress.Owns(d)?(TutorialPractice?"取用":"预装材料"):S.progress.HasPartAccess(d)?"购买 · "+S.progress.UnlockPrice(d)+" 币":"购买条件",()=>Controller.ChooseMaterial());take.AddToClassList("tag-take");MakePrimary(take);
        }
        public float SourceOpacity(VisualElement source)
        {
            if(source?.panel==null||!HeightWorkshopUI.Visible(source))return 0;
            var plane=surfaces.FirstOrDefault(s=>s.Root.Contains(source));
            return plane!=null&&plane.Visible&&!plane.Closing&&plane.Document.gameObject.activeInHierarchy?plane.Root.resolvedStyle.opacity:0;
        }
        void SyncMaterialTag()
        {
            if(purchasedMaterial&&(Controller.Selected!=purchasedMaterial||!MaterialsExpanded))purchasedMaterial=null;
            if(pendingMaterial)
            {
                if(Controller.Selected!=pendingMaterial||!MaterialsExpanded)pendingMaterial=null;
                else if(Buttons.TryGetValue("part-"+pendingMaterial.id,out var item)&&IsReady(item))Material(pendingMaterial);
            }
            foreach(var tag in surfaces.Where(s=>s.Source!=null).ToArray())
            {
                PositionMaterialTag(tag,tag.Source);
                float alpha=SourceOpacity(tag.Source);
                if(alpha<=.001f){if(Popup==tag)ClosePopover();tag.Root.style.display=DisplayStyle.None;continue;}
                if(tag.Closing){tag.Root.style.opacity=Mathf.Min(tag.Root.resolvedStyle.opacity,alpha);continue;}
                if(tag.IntroAt<0)tag.Root.style.opacity=alpha;
                else tag.Root.style.opacity=Mathf.Min(tag.Root.resolvedStyle.opacity,alpha);
                var source=surfaces.FirstOrDefault(s=>s.Root.Contains(tag.Source));SetInputReady(tag,tag.IntroAt<0&&source!=null&&source.InputReady&&tag.Source.enabledInHierarchy);
            }
            if(purchaseCueTag==null)return;
            if(Popup!=purchaseCueTag||purchaseCueTag.Closing){purchaseCueTag=null;return;}
            if(purchaseCueTag.Visible&&purchaseCueTag.InputReady&&SourceOpacity(purchaseCueTag.Source)>.001f)
            {
                var point=purchaseCueTag.Transform.position;
                purchaseCueTag=null;
                S.feedback.XRRewardAudio("ui-material-purchased",point);
            }
        }
        void MaterialDetails(RocketPartDefinition d)
        {
            var w=MaterialTag(d,288);Text(Body(w),"material-description",d.description,15);
            Button(w.Root,"material-info-back","返回",()=>Material(d)).AddToClassList("footer");
        }
    }
}
