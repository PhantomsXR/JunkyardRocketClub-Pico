using TMPro;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Visual upgrades and the fuse reflect the same progression/preparation state used by launch.
    public sealed class HeightWorkshopEffects:MonoBehaviour
    {
        HeightWorkshop owner;Transform pad,engine;LineRenderer ring,fuse;GameObject spark;TMP_Text label;int level;
        public void Setup(HeightWorkshop workshop)
        {
            owner=workshop;pad=new GameObject("Upgradable pad fittings").transform;pad.SetParent(transform,false);pad.position=owner.session.launchPosition+Vector3.down*.89f;
            var points=new Vector3[65];for(int i=0;i<65;i++){float a=i*Mathf.PI/32;points[i]=new Vector3(Mathf.Cos(a)*.76f,0,Mathf.Sin(a)*.76f);}
            ring=WorkshopArt.Line("Pad level stripe",pad,points,WorkshopArt.Teal,.024f);
            label=new GameObject("Pad level label").AddComponent<TextMeshPro>();label.transform.SetParent(pad,false);label.transform.localPosition=new Vector3(.68f,.37f,0);label.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");label.fontSize=.37f;label.rectTransform.sizeDelta=new Vector2(.48f,.15f);label.alignment=TextAlignmentOptions.Center;label.color=WorkshopArt.Cream;label.outlineWidth=.15f;
        }
        void Update()
        {
            if(owner.session.progress==null)return;
            if(level!=owner.Level)
            {
                level=owner.Level;ClubLocaleView.Set(label,"发射台 Lv."+level);ring.startColor=ring.endColor=level>=3?WorkshopArt.Orange:WorkshopArt.Teal;
                for(int i=0;i<3;i++)
                {
                    var t=pad.Find("Support "+i);if(!t)t=WorkshopArt.Shape("Support "+i,PrimitiveType.Cube,pad,new Vector3(Mathf.Cos(i*Mathf.PI*2/3)*.27f,.13f,Mathf.Sin(i*Mathf.PI*2/3)*.27f),new Vector3(.035f,.26f,.035f),WorkshopArt.TealMat).transform;
                    t.gameObject.SetActive(level>=2);t.localScale=new Vector3(.035f,.20f+level*.055f,.035f);
                }
            }
            if(owner.session.rig.view)label.transform.rotation=Quaternion.LookRotation(label.transform.position-owner.session.rig.view.transform.position);
            bool show=owner.ChemicalMode&&owner.ChemicalLoaded&&owner.session.bottle;
            if(show&&(!engine||engine.parent!=owner.session.bottle.transform))
            {
                if(engine)Destroy(engine.gameObject);
                engine=WorkshopArt.Shape("幻想动力舱",PrimitiveType.Cylinder,owner.session.bottle.transform,Vector3.down*(owner.session.bottle.definition.height*.5f),new Vector3(.063f,.035f,.063f),WorkshopArt.OrangeMat).transform;
                fuse=WorkshopArt.Line("引线",engine,new[]{new Vector3(0,-.6f,0),new Vector3(1,-.9f,0),new Vector3(2,-.7f,0)},WorkshopArt.Ink,.0035f);
                spark=WorkshopArt.Shape("点火端",PrimitiveType.Sphere,engine,new Vector3(2,-.7f,0),Vector3.one*.22f,WorkshopArt.OrangeMat);
            }
            if(engine)
            {
                engine.gameObject.SetActive(show);bool armed=owner.FuseAttached&&owner.session.phase!=SessionPhase.Flying&&owner.session.phase!=SessionPhase.Result;
                fuse.enabled=armed;spark.SetActive(armed);
                if(armed&&owner.session.phase==SessionPhase.Countdown){float amount=Mathf.Clamp01(owner.session.CountdownRemaining/3);fuse.SetPosition(2,new Vector3(1+amount,-.7f,0));spark.transform.localPosition=new Vector3(1+amount,-.7f,0);spark.transform.localScale=Vector3.one*(.2f+Mathf.PingPong(Time.time*3,.15f));}
            }
        }
        void OnDestroy(){if(fuse&&fuse.sharedMaterial)Destroy(fuse.sharedMaterial);if(engine)Destroy(engine.gameObject);if(ring&&ring.sharedMaterial)Destroy(ring.sharedMaterial);}
    }
}
