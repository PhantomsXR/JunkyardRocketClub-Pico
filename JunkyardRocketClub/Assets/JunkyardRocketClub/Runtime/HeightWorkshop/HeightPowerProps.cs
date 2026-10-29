using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub
{
    public sealed class HeightPowerProps:MonoBehaviour
    {
        public void Setup(HeightWorkshop owner)
        {
            Make(owner,"曼妥思",new Vector3(.68f,1.05f,-.05f),WorkshopArt.Cream,()=>owner.AddMentos(),()=>owner.CanAddPower&&!owner.MentosAdded);
            Make(owner,"幻想燃料",new Vector3(.91f,1.05f,-.05f),WorkshopArt.Orange,()=>owner.LoadChemical(),()=>owner.ChemicalMode&&owner.Step==HeightStep.Power&&!owner.ChemicalLoaded);
            Make(owner,"引线",new Vector3(1.12f,1.05f,-.05f),WorkshopArt.Teal,()=>owner.AttachFuse(),()=>owner.ChemicalMode&&owner.Step==HeightStep.Power&&owner.ChemicalLoaded&&!owner.FuseAttached);
        }
        void Make(HeightWorkshop owner,string name,Vector3 position,Color color,Func<bool> action,Func<bool> available)
        {
            var go=WorkshopArt.Shape(name,PrimitiveType.Cylinder,transform,position,new Vector3(.065f,.065f,.065f),WorkshopArt.Material(color));
            go.AddComponent<CapsuleCollider>();var body=go.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            var grab=go.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.throwOnDetach=false;
            var label=new GameObject(name+" 标签").AddComponent<TMPro.TextMeshPro>();label.transform.SetParent(transform,false);label.transform.position=position+new Vector3(0,.11f,-.04f);label.font=WorkshopAssets.Get<TMPro.TMP_FontAsset>("Fonts/ClubChinese");ClubLocaleView.Set(label,name);label.fontSize=.27f;label.rectTransform.sizeDelta=new Vector2(.22f,.06f);label.alignment=TMPro.TextAlignmentOptions.Center;label.color=WorkshopArt.Ink;
            go.AddComponent<HeightPowerProp>().Setup(owner,action,available,label.gameObject);
        }
    }
}
