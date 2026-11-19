using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // Visual feedback only. This never selects an object, opens a modal or owns input.
    public sealed class XRPartHoverTarget:MonoBehaviour
    {
        public RocketPartDefinition Definition {get;private set;}
        public WorkshopPart Part {get;private set;}
        public XRSpatialPartToken Token {get;private set;}
        public XRBaseInteractable Interactable {get;private set;}
        public Collider Shape {get;private set;}
        public bool Highlighted {get;private set;}
        public bool Mounted=>Part;
        public bool Available=>isActiveAndEnabled&&Shape&&Shape.enabled&&Interactable&&Interactable.enabled&&!Interactable.isSelected&&(!Part||Part.attached);
        XRToolkitWorkshopUI ui;Color applied;Renderer[] linkRenderers;
        struct Paint{public Renderer renderer;public int index,property;public Color colour;public MaterialPropertyBlock original;}
        readonly List<Paint> paints=new();MaterialPropertyBlock scratch;
        public void Setup(XRTabletopWorkshop table,XRBaseInteractable interactable,RocketPartDefinition definition,WorkshopPart part,XRSpatialPartToken token)
        {scratch=new MaterialPropertyBlock();ui=table.Workspace.UI.Toolkit;Interactable=interactable;Definition=definition;Part=part;Token=token;Shape=GetComponent<Collider>();linkRenderers=GetComponentsInChildren<Renderer>(true);ui.RegisterPartApproach(this);}
        public Vector3 LinkPoint(Vector3 towards)
        {
            Vector3 result=Shape.bounds.center;float best=float.PositiveInfinity;
            foreach(var renderer in linkRenderers)if(renderer&&(renderer is MeshRenderer||renderer is SkinnedMeshRenderer||renderer is LineRenderer)&&renderer.enabled&&renderer.gameObject.activeInHierarchy&&!renderer.forceRenderingOff&&!renderer.GetComponentInParent<WorkshopBottleLiquid>())
            {var point=renderer.bounds.center;float distance=(point-towards).sqrMagnitude;if(distance<best){best=distance;result=point;}}
            return result;
        }
        public float Distance(Vector3 point)=>(Shape.ClosestPoint(point)-point).magnitude;
        public void Highlight(bool on,Color tint)
        {
            if(!on){Restore();return;}if(Highlighted&&applied==tint&&paints.Count>0)return;
            if(!Highlighted||paints.Count==0)
            {
                foreach(var renderer in GetComponentsInChildren<Renderer>(true))
                {
                    if(renderer is not MeshRenderer&&renderer is not SkinnedMeshRenderer&&renderer is not LineRenderer||renderer.GetComponentInParent<WorkshopBottleLiquid>())continue;
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                    {
                        var material=materials[i];if(!material)continue;int property=Shader.PropertyToID(material.HasProperty("_BaseColor")?"_BaseColor":material.HasProperty("_Color")?"_Color":"_Tint");if(!material.HasProperty(property))continue;
                        var original=new MaterialPropertyBlock();renderer.GetPropertyBlock(original,i);
                        var effective=original;
                        if(original.isEmpty){renderer.GetPropertyBlock(scratch);effective=scratch;}
                        var colour=effective.HasProperty(property)?effective.GetColor(property):material.GetColor(property);
                        paints.Add(new Paint{renderer=renderer,index=i,property=property,colour=colour,original=original});
                    }
                }
            }
            Highlighted=true;applied=tint;
            foreach(var paint in paints)if(paint.renderer)
            {
                paint.renderer.GetPropertyBlock(scratch,paint.index);
                // A slot override replaces the renderer block, so carry its assembly finish into the tint.
                if(scratch.isEmpty)paint.renderer.GetPropertyBlock(scratch);
                var bright=Color.Lerp(paint.colour,Color.Lerp(tint,Color.white,.25f),.38f);bright.a=paint.colour.a;scratch.SetColor(paint.property,bright);paint.renderer.SetPropertyBlock(scratch,paint.index);
            }
        }
        void Restore(){if(!Highlighted)return;foreach(var paint in paints)if(paint.renderer)paint.renderer.SetPropertyBlock(paint.original.isEmpty?null:paint.original,paint.index);paints.Clear();Highlighted=false;}
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();if(ui)ui.UnregisterPartApproach(this);}
    }
}
