using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class WorkshopLiquidContainer:MonoBehaviour
    {
        public WorkshopSession session;public RocketLiquidDefinition definition;
        public TMP_Text titleLabel,formulaLabel;
        public Renderer labelBand,liquidVolume,liquidSurface;
        Material bandMaterial;
        LineRenderer stream;Material streamMaterial;
        XRGrabInteractable grab;Rigidbody body;Vector3 home;bool poured;float soundTimer;
        public void Setup(WorkshopSession owner,RocketLiquidDefinition value,Vector3 location)
        {
            session=owner;definition=value;home=location;transform.position=location;grab=GetComponent<XRGrabInteractable>();body=GetComponent<Rigidbody>();
            if(titleLabel){ClubLocaleView.Set(titleLabel,value.title);titleLabel.font=WorkshopAssets.Get<TMP_FontAsset>("Fonts/ClubChinese");}
            if(formulaLabel)ClubLocaleView.Set(formulaLabel,value.id=="water"?"H2O":value.id=="cola"?"COLA":"FIZZ");
            if(labelBand){bandMaterial=new Material(labelBand.sharedMaterial);bandMaterial.color=value.color;labelBand.sharedMaterial=bandMaterial;}
            foreach(var renderer in new[]{liquidVolume,liquidSurface})if(renderer)
            {
                var properties=new MaterialPropertyBlock();properties.SetColor("_WaterTint",value.color);properties.SetFloat("_LiquidTop",renderer==liquidSurface?0:.065f);properties.SetFloat("_Radius",.046f);properties.SetVector("_Slosh",Vector4.zero);properties.SetFloat("_IsSurface",renderer==liquidSurface?1:0);renderer.SetPropertyBlock(properties);
            }
            var jet=new GameObject("Pour stream");jet.transform.SetParent(transform,false);stream=jet.AddComponent<LineRenderer>();stream.positionCount=8;stream.useWorldSpace=true;stream.startWidth=.012f;stream.endWidth=.008f;stream.enabled=false;
            streamMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=value.color};stream.sharedMaterial=streamMaterial;
            grab.hoverEntered.AddListener(_=>Hover());grab.selectEntered.AddListener(_=>Hover());
            grab.selectExited.AddListener(_=>{if(poured){session.SaveBlueprint();poured=false;}});
        }
        public void Relocate(Vector3 location){home=location;transform.position=location;var rb=GetComponent<Rigidbody>();if(rb){rb.position=location;if(!rb.isKinematic)rb.linearVelocity=Vector3.zero;}}
        public void Hover(){session.shop?.InspectLiquid(definition,transform);}
        public void DesktopPour()
        {
            if(!session.CanEdit||!session.bottle){session.Notify("先把瓶子放到拼装底座。");return;}
            if(session.heightWorkshop&&!session.heightWorkshop.CanAddPower){session.Notify("先完成组装，再添加动力");return;}
            session.heightWorkshop?.ResetAirCharge();session.SelectLiquid(definition);session.fill=.30f;session.SaveBlueprint();session.feedback.Play("vent",session.buildPosition);session.RefreshUI();
        }
        void OnDestroy(){if(streamMaterial)Destroy(streamMaterial);if(bandMaterial)Destroy(bandMaterial);}
        void Update()
        {
            if(!grab||!session)return;stream.enabled=false;if(grab.isSelected)Hover();
            if(grab.isSelected&&session.CanEdit&&session.bottle&&(!session.heightWorkshop||session.heightWorkshop.CanAddPower))
            {
                var tip=transform.TransformPoint(Vector3.up*.12f);
                var opening=session.bottle.transform.position+Vector3.up*session.bottle.definition.height*.45f;
                if(session.Tabletop&&session.Tabletop.Assembly.Active)opening=session.Tabletop.Assembly.Map(opening);
                if(Vector3.Dot(transform.up,Vector3.up)<.35f&&Vector3.Distance(tip,opening)<.28f)
                {
                    if(!poured)session.BeginDesignEdit();session.Pour(definition,Time.deltaTime*.25f);poured=true;stream.enabled=session.fill<.85f;
                    for(int i=0;i<8;i++){float t=i/7f;stream.SetPosition(i,Vector3.Lerp(tip,opening,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*.035f);}soundTimer-=Time.deltaTime;
                    if(soundTimer<=0){soundTimer=.3f;session.feedback.Play("vent",opening,null,1.3f);session.feedback.Halo(opening,definition.color,.045f);}
                }
            }
            if(!grab.isSelected&&(transform.position.y<.25f||Vector3.Distance(transform.position,home)>3))
            {body.isKinematic=true;body.position=home;body.rotation=Quaternion.identity;body.isKinematic=false;}
        }
    }
}
