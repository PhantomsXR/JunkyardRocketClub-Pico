using UnityEngine;
namespace JunkyardRocketClub
{
    public static partial class HeightModuleArt
    {
        public static GameObject Create(RocketPartDefinition d,Transform parent,RocketPartDefinition bottle=null,Vector3 mountOffset=default)
        {
            var root=new GameObject("Visual "+d.title);root.transform.SetParent(parent,false);var t=root.transform;
            if(d.ability==ModuleAbility.Recovery){RecoveryVisual(d,root);return root;}
            if(d.ability==ModuleAbility.ImpactProtection){HeightImpactPadVisual.Build(root);return root;}
            if(d.ability==ModuleAbility.FinExtension||d.ability==ModuleAbility.Fairing){FunctionalVisual(d,root,bottle);return root;}
            if(d.ability==ModuleAbility.Balloon)
            {
                WorkshopArt.Shape("Balloon bladder",PrimitiveType.Sphere,t,new Vector3(0,.08f,0),new Vector3(.14f,.21f,.14f),WorkshopArt.OrangeMat);
                WorkshopArt.Shape("Balloon outlet",PrimitiveType.Cylinder,t,new Vector3(0,-.045f,0),new Vector3(.018f,.03f,.018f),WorkshopArt.TealMat);
            }
            else if(d.ability==ModuleAbility.Spring)
            {
                WorkshopArt.Shape("Spring base",PrimitiveType.Cylinder,t,Vector3.down*.04f,new Vector3(.20f,.013f,.20f),WorkshopArt.TealMat);
                var points=new Vector3[65];for(int i=0;i<points.Length;i++){float a=i*Mathf.PI/4;points[i]=new Vector3(Mathf.Cos(a)*.045f,-.03f+i*.0012f,Mathf.Sin(a)*.045f);}
                WorkshopArt.Line("Coiled spring",t,points,WorkshopArt.Ink,.007f);
            }
            else if(d.ability==ModuleAbility.Parallel)
            {
                ParallelRack(t,bottle,mountOffset);
            }
            else
            {
                WorkshopPolishedArt.ConnectorCollar("Connector tube",t,Vector3.zero,new Vector3(.09f,d.height*.5f,.09f),WorkshopArt.TealMat);
                WorkshopPolishedArt.ConnectorCollar("Upper collar",t,Vector3.up*d.height*.4f,new Vector3(.14f,.009f,.14f));
                WorkshopPolishedArt.ConnectorCollar("Lower collar",t,Vector3.down*d.height*.4f,new Vector3(.14f,.009f,.14f));
                if(d.ability==ModuleAbility.DelayValve)ValveDial(t);
                if(d.ability==ModuleAbility.Separation)WorkshopArt.Shape("Release tab",PrimitiveType.Cube,t,new Vector3(.08f,0,0),new Vector3(.065f,.03f,.035f),WorkshopArt.OrangeMat);
            }
            return root;
        }
    }
}
