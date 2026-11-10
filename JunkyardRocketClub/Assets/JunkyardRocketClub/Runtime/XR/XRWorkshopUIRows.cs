using System.Collections;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        bool materialCategories,materialSwap,powerSwap;
        Coroutine materialRowRoutine,powerRowRoutine;
        public bool MaterialCategoriesVisible=>Toolkit?Toolkit.MaterialCategoriesVisible:MaterialsExpanded&&materialCategories&&!materialSwap;
        public bool MaterialRowTransitioning=>Toolkit?Toolkit.MaterialRowTransitioning:materialSwap;
        void SwitchMaterialRow(bool categories)
        {
            if(materialRowRoutine!=null)StopCoroutine(materialRowRoutine);
            if(!materials.gameObject.activeInHierarchy)
            {materialCategories=categories;materialSwap=false;RebuildMaterialFan();return;}
            materialRowRoutine=StartCoroutine(ReplaceMaterialRow(categories));
        }
        IEnumerator ReplaceMaterialRow(bool categories)
        {
            materialSwap=true;
            do{SetRadialGroupVisible(materials,false);yield return null;}while(materials.gameObject.activeSelf);
            materialCategories=categories;RebuildMaterialFan();materialSwap=false;materialRowRoutine=null;
        }
        void BuildCategoryRow()
        {
            var kinds=new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility};
            var back=FanPlane(materials,"Material category back",MaterialRadius,-52,Vector2.one*TileSize,revealIndex:0);
            AddCircleIcon(MakeButton(back.transform,"category-items","返回材料",()=>SwitchMaterialRow(false),Vector2.zero,Vector2.one*TileSize),"arrow-up");
            for(int i=0;i<kinds.Length;i++)
            {
                var kind=kinds[i];var plane=FanPlane(materials,"Material category · "+kind,MaterialRadius,-39+i*13,Vector2.one*TileSize,revealIndex:i+1);
                var button=MakeButton(plane.transform,"category-"+kind,WorkshopShop.CategoryName(kind),()=>Controller.ChooseCategory(kind),Vector2.zero,Vector2.one*TileSize);AddCircleIcon(button,kind.ToString().ToLowerInvariant());
            }
        }
        public void ShowMaterialWhenReady(RocketPartDefinition definition,RectTransform anchor)
        {if(Toolkit){Toolkit.Material(definition);return;}
            if(materialSwap){StartCoroutine(WaitForMaterialRow(definition));return;}
            ShowMaterial(definition,anchor?anchor:FindMaterialAnchor(definition));
        }
        IEnumerator WaitForMaterialRow(RocketPartDefinition definition)
        {
            while(materialSwap&&Controller.Selected==definition&&Club.CanAssemble)yield return null;
            if(Controller.Selected==definition&&Club.CanAssemble)ShowMaterial(definition,FindMaterialAnchor(definition));
        }
        enum PreparationRow { Overview,Liquids,Gases }
        PreparationRow preparationRow;
        RectTransform preparationOptions;
        void BuildPreparationRow()
        {
            foreach(var p in radialPlanes.Keys.Where(p=>!p||p.IsChildOf(preparationOptions)).ToArray())radialPlanes.Remove(p);
            Clear(preparationOptions);
            void Choice(int i,int count,string id,string title,string icon,System.Action action)
            {
                var plane=FanPlane(preparationOptions,id+" plane",MaterialRadius,(i-(count-1)*.5f)*SlotStep,Vector2.one*TileSize,revealIndex:i);
                AddCircleIcon(MakeButton(plane.transform,id,title,action,Vector2.zero,Vector2.one*TileSize),icon);
            }
            if(preparationRow==PreparationRow.Overview)
            {
                Choice(0,2,"liquid-options","液体类别","bottle",()=>SwitchPreparationRow(PreparationRow.Liquids));
                Choice(1,2,"gas-options","气体类别","utility",()=>SwitchPreparationRow(PreparationRow.Gases));return;
            }
            int count=1+(preparationRow==PreparationRow.Liquids?WorkshopAssets.Active.liquids.Length:RocketGasDefinition.All.Length);
            Choice(0,count,"propellant-back","返回动力","arrow-up",()=>SwitchPreparationRow(PreparationRow.Overview));int index=1;
            if(preparationRow==PreparationRow.Liquids)
                foreach(var liquid in WorkshopAssets.Active.liquids)
                {var value=liquid;Choice(index++,count,"liquid-"+value.id,value.title,"bottle",()=>DescribeLiquid(value));}
            else foreach(var gas in RocketGasDefinition.All)
                {var value=gas;Choice(index++,count,"gas-"+value.id,value.title,"utility",()=>DescribeGas(value));}
        }
        void SwitchPreparationRow(PreparationRow row)
        {
            if(powerRowRoutine!=null)StopCoroutine(powerRowRoutine);
            if(!preparationOptions.gameObject.activeInHierarchy){preparationRow=row;powerSwap=false;BuildPreparationRow();return;}
            powerRowRoutine=StartCoroutine(ReplacePreparationRow(row));
        }
        IEnumerator ReplacePreparationRow(PreparationRow row)
        {
            powerSwap=true;
            do{SetRadialGroupVisible(preparationOptions,false);yield return null;}while(preparationOptions.gameObject.activeSelf);
            preparationRow=row;BuildPreparationRow();powerSwap=false;powerRowRoutine=null;
        }
        void DescribeLiquid(RocketLiquidDefinition value)
        {
            ShowPropellantTooltip(value.title,value.description+"\n\n密度 "+value.density.ToString("F2")+" kg/L · 流量效率 "+(value.flowEfficiency*100).ToString("F0")+"%\n切换液体后会泄压。",()=>{if(S.liquid!=value)S.SelectLiquid(value);});
        }
        void DescribeGas(RocketGasDefinition value)
        {
            ShowPropellantTooltip(value.title,value.description+"\n\n切换气体后会泄压，请重新加压。",()=>{if(S.gasId==value.id)return;S.BeginDesignEdit();S.gasId=value.id;Club.ResetAirCharge();S.SaveBlueprint();});
        }
        void ShowPropellantTooltip(string title,string description,System.Action change)
        {
            if(!Club.CanAddPower)return;BeginPopover(title,sourceAnchor,300,360);
            MakeText(popup,"propellant-description",description,new Vector2(0,12),new Vector2(320,174),18,XRUIColorRole.Text);
            MakeButton(popup,"propellant-confirm","确认切换",()=>{if(!Club.CanAddPower){ClosePopover();return;}change();ClosePopover();SwitchPreparationRow(PreparationRow.Overview);RefreshNow();},new Vector2(0,-108),new Vector2(292,48));
        }
    }
}
