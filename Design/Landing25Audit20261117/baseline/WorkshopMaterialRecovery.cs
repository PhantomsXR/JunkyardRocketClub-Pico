using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        public int ApprovedMaterialCost {get;set;}
        public string MaterialPartId(WorkshopPart part)=>part==bottle?"root":heightWorkshop?.Build.PartId(part)??"core-"+part.instanceNumber;
        public ClubMaterialFlight CaptureMaterialManifest()
        {
            var manifest=new ClubMaterialFlight{gasId=gasId,fill=fill,pressure=heightWorkshop?heightWorkshop.PreparedPressure:pressure};
            foreach(var part in parts.Where(p=>p&&p.attached))
            {
                string id=MaterialPartId(part);var node=heightWorkshop?.Build.Nodes.FirstOrDefault(n=>n.instanceId==id);
                manifest.items.Add(new ClubMaterialItem{id=id,definitionId=part.definition.id,parentId=node?.parentId??(part==bottle?null:"root")});
            }
            if(reinforced&&tape)manifest.items.Add(new ClubMaterialItem{id="root-tape",definitionId=tape.id,parentId="root"});
            return manifest;
        }
        // Settlement already owns inventory refunds and losses. This only reconciles
        // the editable scene; it must never repurchase or revive a damaged item.
        internal void ApplyMaterialReturnsAtBench()
        {
            var report=LastReport;
            if(report?.materials==null||report.supportFlight||progress.SupportActive)return;
            var items=report.materials.items;
            bool Unusable(ClubMaterialItem item)=>item!=null&&(item.state==MaterialReturn.Damaged||item.state==MaterialReturn.Lost||item.state==MaterialReturn.Consumed);
            if(!items.Any(Unusable))return;
            var loose=new List<RocketPartDefinition>();
            var graph=heightWorkshop.Build;
            if(Unusable(items.FirstOrDefault(i=>i.id=="root")))
            {
                foreach(var part in parts.Where(p=>p&&p.attached&&p!=bottle))
                    if(items.Any(i=>i.id==MaterialPartId(part)&&i.state==MaterialReturn.Recovered))loose.Add(part.definition);
                ClearAssembly();
            }
            else
            {
                var nodes=graph.Capture();var removed=nodes.Where(n=>Unusable(items.FirstOrDefault(i=>i.id==n.instanceId))).Select(n=>n.instanceId).ToHashSet();
                bool changed;do{changed=false;foreach(var node in nodes)if(removed.Contains(node.parentId)&&removed.Add(node.instanceId))changed=true;}while(changed);
                foreach(var node in nodes.Where(n=>removed.Contains(n.instanceId)))
                    if(items.Any(i=>i.id==node.instanceId&&i.state==MaterialReturn.Recovered))
                    {var d=shop.catalog.FirstOrDefault(d=>d.id==node.definitionId);if(d)loose.Add(d);}
                if(removed.Count>0)graph.Restore(nodes.Where(n=>!removed.Contains(n.instanceId)).ToList());
                foreach(var part in installed.Where(p=>p&&!graph.OwnsPart(p)).ToArray())
                    if(Unusable(items.FirstOrDefault(i=>i.id==MaterialPartId(part))))Detach(part,true);
                if(Unusable(items.FirstOrDefault(i=>i.id=="root-tape")))
                {reinforced=false;tape=null;var seam=bottle?bottle.transform.Find("Reinforced seam"):null;if(seam)Destroy(seam.gameObject);}
            }
            if(loose.Count>0&&Tabletop?.Spatial?.Materials)Tabletop.Spatial.Materials.ReserveDetached(loose,out _);
            ResetDesignHistory();SaveBlueprint();
        }
        internal void MaterialContact(IEnumerable<WorkshopPart> landed,float speed,Vector3 point,bool water,float time)
        {
            var report=CurrentReport;if(report?.materials==null)return;bool changed=false;
            var pieces=landed.Where(p=>p).ToArray();float transmittedEnergy=1;
            var pad=pieces.FirstOrDefault(p=>p.definition.ability==ModuleAbility.ImpactProtection);
            var padItem=pad?report.materials.items.FirstOrDefault(i=>i.id==MaterialPartId(pad)):null;
            // A single root-mounted crush pad absorbs a bounded amount of the
            // first ground impact. Rotation, large impacts and separated bodies
            // retain their own damage risk. Flight velocity is never rewritten.
            if(!water&&speed>2&&pieces.Contains(bottle)&&padItem?.state==MaterialReturn.InFlight)
            {
                var rb=bottle.GetComponent<Rigidbody>();float mass=rb?rb.mass:pieces.Sum(p=>p.definition.mass);
                var omega=rb?Quaternion.Inverse(rb.rotation*rb.inertiaTensorRotation)*rb.angularVelocity:Vector3.zero;
                float rotational=rb?.5f*Vector3.Dot(omega,Vector3.Scale(rb.inertiaTensor,omega)):0;
                float energy=.5f*mass*speed*speed+rotational,absorbed=Mathf.Min(pad.definition.impactAbsorption,energy);
                transmittedEnergy=Mathf.Clamp01(1-absorbed/Mathf.Max(.00001f,energy));
                padItem.state=MaterialReturn.Consumed;padItem.reason="蜂窝压溃 · 吸收 "+absorbed.ToString("F2")+" J";padItem.impactSpeed=speed;padItem.time=time;changed=true;
                report.events.Add(new FlightEvent{kind="MATERIAL_CONSUMED",partId=padItem.id,time=time,height=point.y-launchPosition.y});
                HeightImpactPadVisual.SetUsed(pad.Visual,true);
            }
            foreach(var part in pieces)
            {
                var item=report.materials.items.FirstOrDefault(i=>i.id==MaterialPartId(part));
                if(item==null||item.state!=MaterialReturn.InFlight)continue;
                var d=ClubMaterialCatalog.Get(item.definitionId);if(d==null)continue;
                Rigidbody rb=null;
                for(var cursor=part.transform;cursor;cursor=cursor.parent)
                {var candidate=cursor.GetComponent<Rigidbody>();if(candidate&&!candidate.isKinematic){rb=candidate;break;}}
                // Transform positions may be interpolated at the render frame;
                // collision data and Rigidbody pose describe the physics step.
                // Derive the lever arm in body-local coordinates before using
                // the physics rotation, so interpolation cannot invent spin.
                var local=rb?rb.transform.InverseTransformPoint(part.transform.position):Vector3.zero;
                if(rb&&bottle&&rb==bottle.GetComponent<Rigidbody>())local=part==bottle?Vector3.zero:part.MountPosition;
                var actualPosition=rb?rb.position+rb.rotation*local:part.transform.position;
                float spin=rb?Vector3.Cross(rb.angularVelocity,rb.rotation*(local-rb.centerOfMass)).magnitude:0;
                float pointSpeed=Mathf.Sqrt(speed*speed+spin*spin);
                float exposure=Mathf.Lerp(.6f,1,Mathf.Clamp01(1-Vector3.Distance(point,actualPosition)/.6f));
                float energy=.5f*Mathf.Max(.001f,d.mass)*pointSpeed*pointSpeed*exposure*(water?.22f:1)*transmittedEnergy;
                float tolerance=.5f*Mathf.Max(.001f,d.mass)*d.SafeImpactSpeed*d.SafeImpactSpeed;
                item.state=energy>tolerance?MaterialReturn.Damaged:MaterialReturn.Recovered;
                item.reason=item.state==MaterialReturn.Damaged?(water?"入水冲击":"接地冲击"):(water?"落水打捞":"陆地回收");
                item.impactSpeed=pointSpeed;item.time=time;changed=true;
                if(item.state==MaterialReturn.Recovered&&d.consumable&&d.ability!=ModuleAbility.ImpactProtection)
                {item.state=MaterialReturn.Consumed;item.reason="一次性加固带已使用";report.events.Add(new FlightEvent{kind="MATERIAL_CONSUMED",partId=item.id,time=time});}
                if(item.state==MaterialReturn.Damaged)
                {
                    report.events.Add(new FlightEvent{kind="MATERIAL_DAMAGED",partId=item.id,time=time,height=actualPosition.y-launchPosition.y});
                    HeightMaterialDamageVisual.Mark(part.Visual,part.definition);
                }
            }
            var root=report.materials.items.FirstOrDefault(i=>i.id=="root");var band=report.materials.items.FirstOrDefault(i=>i.id=="root-tape");
            if(band?.state==MaterialReturn.InFlight&&root!=null&&root.state!=MaterialReturn.InFlight)
            {
                band.state=root.state==MaterialReturn.Recovered?MaterialReturn.Recovered:MaterialReturn.Damaged;band.reason="随主瓶";band.time=time;changed=true;
                if(band.state==MaterialReturn.Recovered&&ClubMaterialCatalog.Get(band.definitionId)?.consumable==true)
                {band.state=MaterialReturn.Consumed;band.reason="一次性加固带已使用";report.events.Add(new FlightEvent{kind="MATERIAL_CONSUMED",partId=band.id,time=time});}
            }
            if(changed)progress?.RememberMaterialReturns(report);
        }
        internal void MaterialBurst(IEnumerable<WorkshopPart> pieces,float time)
        {
            var report=CurrentReport;if(report?.materials==null)return;
            foreach(var part in pieces.Where(p=>p&&p.definition.kind==PartKind.Bottle))
            {
                var item=report.materials.items.FirstOrDefault(i=>i.id==MaterialPartId(part));if(item==null)continue;
                item.state=MaterialReturn.Damaged;item.reason="瓶体爆裂";item.time=time;
                HeightMaterialDamageVisual.Mark(part.Visual,part.definition);
                foreach(var tapeItem in report.materials.items.Where(i=>i.parentId==item.id&&ClubMaterialCatalog.Get(i.definitionId)?.kind==PartKind.Tape))
                {tapeItem.state=MaterialReturn.Damaged;tapeItem.reason="随瓶体爆裂";tapeItem.time=time;}
            }
            progress?.RememberMaterialReturns(report);
        }
        internal void MaterialStationaryFailure(string reason)
        {
            if(CurrentReport?.materials==null)return;
            if(reason=="BOTTLE BURST")MaterialBurst(new[]{bottle},0);
            MaterialContact(parts.Where(p=>p&&p.attached),0,launchPosition,false,0);
        }
    }
    public sealed class HeightMaterialDamageVisual:MonoBehaviour
    {
        Transform visual;Quaternion original;GameObject cracks;
        public static void Mark(Transform visual,RocketPartDefinition definition)
        {
            if(!visual||visual.GetComponent<HeightMaterialDamageVisual>())return;
            var marker=visual.gameObject.AddComponent<HeightMaterialDamageVisual>();marker.visual=visual;marker.original=visual.localRotation;
            marker.cracks=new GameObject("Material impact fractures");marker.cracks.transform.SetParent(visual,false);
            float size=definition.kind==PartKind.Bottle?.07f:.035f;
            for(int i=0;i<3;i++)WorkshopArt.Line("Visible impact fracture",marker.cracks.transform,new[]{new Vector3(-size*.6f,(i-1)*size*.45f,-size),new Vector3(0,(i-1)*size*.45f+size*.15f,-size*1.01f),new Vector3(size*.4f,(i-1)*size*.45f-size*.2f,-size)},WorkshopArt.Ink,.003f);
            if(definition.kind==PartKind.Fin||definition.kind==PartKind.Nose)visual.localRotation*=Quaternion.Euler(0,0,12);
        }
        public static void Reset(Transform visual)
        {
            if(!visual)return;HeightImpactPadVisual.SetUsed(visual,false);var marker=visual.GetComponent<HeightMaterialDamageVisual>();if(!marker)return;
            visual.localRotation=marker.original;if(marker.cracks)Destroy(marker.cracks);Destroy(marker);
        }
        public static void Recorded(Transform anchor,RocketPartDefinition d,List<FlightEvent> events,string id,float time)
        {
            var visual=anchor.childCount>0?anchor.GetChild(0):null;if(!visual)return;
            if(events.Any(e=>e.kind=="MATERIAL_DAMAGED"&&e.partId==id&&e.time<=time))Mark(visual,d);else Reset(visual);
            HeightImpactPadVisual.SetUsed(visual,events.Any(e=>e.kind=="MATERIAL_CONSUMED"&&e.partId==id&&e.time<=time));
        }
    }
    // Each actually detached rigidbody reports its own first ground/water impact.
    // A planned separation is not automatically a material loss.
    public sealed class MaterialReturnBody:MonoBehaviour
    {
        WorkshopSession owner;WorkshopPart[] parts;Rigidbody body;WorkshopLakeSurface lake;float time;bool resolved;
        Collider[] shapes;readonly RaycastHit[] contacts=new RaycastHit[24];float previousSpeed;
        public bool Pending=>!resolved&&parts.Any(p=>p&&owner.CurrentReport?.materials?.items.Any(i=>i.id==owner.MaterialPartId(p)&&i.state==MaterialReturn.InFlight)==true);
        public void Setup(WorkshopSession s,WorkshopPart[] pieces,WorkshopLakeSurface water)
        {owner=s;parts=pieces;body=GetComponent<Rigidbody>();lake=water;shapes=GetComponentsInChildren<Collider>();resolved=false;time=0;previousSpeed=body?body.linearVelocity.magnitude:0;}
        public void Tick(float elapsed)
        {
            time=elapsed;if(resolved)return;if(!Pending){resolved=true;return;}
            if(!body||body.position.y<-.5f)
            {
                resolved=true;
                foreach(var part in parts.Where(p=>p))
                {var item=owner.CurrentReport.materials.items.FirstOrDefault(i=>i.id==owner.MaterialPartId(part)&&i.state==MaterialReturn.InFlight);if(item==null)continue;item.state=MaterialReturn.Lost;item.reason="落出回收范围";item.time=time;owner.CurrentReport.events.Add(new FlightEvent{kind="MATERIAL_LOST",partId=item.id,time=time});}
                owner.progress?.RememberMaterialReturns(owner.CurrentReport);return;
            }
            if(lake&&lake.Contains(body.position))
            {
                float level=lake.HeightAt(body.position,elapsed),low=body.position.y;
                foreach(var shape in shapes)if(shape&&shape.enabled&&!shape.isTrigger&&shape.attachedRigidbody==body)low=Mathf.Min(low,shape.bounds.min.y);
                // A floating or sleeping piece has already touched the water;
                // its origin can remain above it and its vertical speed be zero.
                if(low<=level){Resolve(Mathf.Max(previousSpeed,body.linearVelocity.magnitude),new Vector3(body.position.x,level,body.position.z),true);return;}
            }
            if(Mathf.Abs(body.linearVelocity.y)<=.15f&&RocketLandingContacts.TrySupport(body,shapes,contacts,out var point))Resolve(Mathf.Max(previousSpeed,body.linearVelocity.magnitude),point,false);
            else previousSpeed=body.linearVelocity.magnitude;
        }
        void OnCollisionEnter(Collision collision)=>Contact(collision);
        void OnCollisionStay(Collision collision)=>Contact(collision);
        void Contact(Collision collision)
        {
            if(resolved||collision.contactCount==0||!RocketLandingContacts.IsSupport(collision.collider))return;
            for(int i=0;i<collision.contactCount;i++)if(collision.GetContact(i).normal.y>.2f)
            {Resolve(collision.relativeVelocity.magnitude,collision.GetContact(i).point,false);break;}
        }
        void Resolve(float speed,Vector3 point,bool water){resolved=true;owner.MaterialContact(parts,speed,point,water,time);}
    }
    public sealed partial class RocketPhysics
    {
        readonly List<MaterialReturnBody> materialReturns=new List<MaterialReturnBody>();
        void TrackMaterialBody(GameObject root,WorkshopPart[] parts)
        {
            var tracker=root.GetComponent<MaterialReturnBody>()??root.AddComponent<MaterialReturnBody>();tracker.Setup(session,parts,lake);materialReturns.Add(tracker);
        }
        bool PendingMaterialBodies=>materialReturns.Any(t=>t&&t.Pending);
    }
}
